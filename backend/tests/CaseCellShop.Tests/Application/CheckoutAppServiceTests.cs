using CaseCellShop.Application.Service;
using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Domain.Enum;
using CaseCellShop.Core.Domain.Errors;
using CaseCellShop.Core.Domain.Models.Request;
using CaseCellShop.Core.Infrastructure.Services;
using CaseCellShop.Infrastructure.Persistence.Repository;
using CaseCellShop.Infrastructure.Services;
using Moq;

namespace CaseCellShop.Tests.Application
{
    [TestFixture]
    public class CheckoutAppServiceTests
    {
        private static (InMemoryProductRepository Products, InMemoryOrderRepository Orders, CheckoutAppService Service)
            Setup(Product[] seed, ErpScenario scenario = ErpScenario.Success)
        {
            var products = new InMemoryProductRepository(seed);
            var orders = new InMemoryOrderRepository();
            var service = BuildService(products, orders, scenario);
            return (products, orders, service);
        }

        private static CheckoutAppService BuildService(
            InMemoryProductRepository products,
            InMemoryOrderRepository orders,
            ErpScenario scenario)
        {
            var logger = new Mock<IAppLogger>();

            return new CheckoutAppService(
                products,
                orders,
                _ => new FakeErpGateway(scenario, slowDelayMs: 20),
                logger.Object);
        }

        [Test]
        public async Task Dado_CompraValida_Quando_Finalizar_Entao_ConcluiEBaixaEstoque()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 3) });

            var result = await service.ExecuteAsync(new CheckoutInput("p1", 2, "key-1"), ErpScenario.Success);

            Assert.Multiple(() =>
            {
                Assert.That(result.Order.Status, Is.EqualTo(OrderStatus.Completed));
                Assert.That(result.Order.TotalPriceInCents, Is.EqualTo(2000));
                Assert.That(result.Replayed, Is.False);
            });
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(1));
        }

        [Test]
        public void Dado_ProdutoInexistente_Quando_Finalizar_Entao_LancaProductNotFound()
        {
            var (_, _, service) = Setup(Array.Empty<Product>());

            Assert.ThrowsAsync<ProductNotFoundError>(async () =>
            {
                await service.ExecuteAsync(new CheckoutInput("nope", 1, "k"), ErpScenario.Success);
            });
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void Dado_QuantidadeInvalida_Quando_Finalizar_Entao_LancaValidationError(int quantity)
        {
            var (_, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 3) });

            Assert.ThrowsAsync<ValidationError>(async () =>
            {
                await service.ExecuteAsync(new CheckoutInput("p1", quantity, "k"), ErpScenario.Success);
            });
        }

        [Test]
        public void Dado_SemIdempotencyKey_Quando_Finalizar_Entao_LancaValidationError()
        {
            var (_, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 3) });

            Assert.ThrowsAsync<ValidationError>(async () =>
            {
                await service.ExecuteAsync(new CheckoutInput("p1", 1, ""), ErpScenario.Success);
            });
        }

        [Test]
        public async Task Dado_EstoqueInsuficiente_Quando_Finalizar_Entao_LancaErroEMantemEstoque()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 1) });

            Assert.ThrowsAsync<InsufficientStockError>(async () =>
            {
                await service.ExecuteAsync(new CheckoutInput("p1", 2, "k"), ErpScenario.Success);
            });

            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(1));
        }

        [Test]
        public async Task Dado_QuantidadeIgualAoEstoque_Quando_Finalizar_Entao_ConcluiEZeraEstoque()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 2) });

            var result = await service.ExecuteAsync(new CheckoutInput("p1", 2, "k"), ErpScenario.Success);

            Assert.That(result.Order.Status, Is.EqualTo(OrderStatus.Completed));
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(0));
        }

        [Test]
        public async Task Dado_MesmaChaveEMesmoPayload_Quando_Repetir_Entao_FazReplaySemBaixarEstoque()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 3) });

            var first = await service.ExecuteAsync(new CheckoutInput("p1", 1, "abc"), ErpScenario.Success);
            var second = await service.ExecuteAsync(new CheckoutInput("p1", 1, "abc"), ErpScenario.Success);

            Assert.Multiple(() =>
            {
                Assert.That(second.Replayed, Is.True);
                Assert.That(second.Order.Id, Is.EqualTo(first.Order.Id));
            });
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(2));
        }

        [Test]
        public async Task Dado_MesmaChaveComPayloadDiferente_Quando_Repetir_Entao_LancaConflito()
        {
            var (_, _, service) = Setup(new[]
            {
                new Product("p1", "Capinha A", 1000, 3),
                new Product("p2", "Capinha B", 2000, 3),
            });

            await service.ExecuteAsync(new CheckoutInput("p1", 1, "abc"), ErpScenario.Success);

            Assert.ThrowsAsync<IdempotencyConflictError>(async () =>
            {
                await service.ExecuteAsync(new CheckoutInput("p2", 5, "abc"), ErpScenario.Success);
            });
        }

        [Test]
        public async Task Dado_FalhaTemporariaDoErp_Quando_Finalizar_Entao_DevolveReservaEPermiteRetryComMesmaChave()
        {
            var (products, orders, failing) = Setup(
                new[] { new Product("p1", "Capinha", 1000, 2) }, ErpScenario.Fail);

            Assert.ThrowsAsync<ErpTemporaryError>(async () =>
            {
                await failing.ExecuteAsync(new CheckoutInput("p1", 1, "k"), ErpScenario.Fail);
            });

            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(2));
            Assert.That(await orders.FindByIdempotencyKeyAsync("k"), Is.Null);

            var succeeding = BuildService(products, orders, ErpScenario.Success);
            var result = await succeeding.ExecuteAsync(new CheckoutInput("p1", 1, "k"), ErpScenario.Success);

            Assert.That(result.Order.Status, Is.EqualTo(OrderStatus.Completed));
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(1));
        }

        [Test]
        public async Task Dado_ErpLento_Quando_Finalizar_Entao_Conclui()
        {
            var (_, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 1) }, ErpScenario.Slow);

            var result = await service.ExecuteAsync(new CheckoutInput("p1", 1, "k"), ErpScenario.Slow);

            Assert.That(result.Order.Status, Is.EqualTo(OrderStatus.Completed));
        }

        [Test]
        public async Task Dado_DuasComprasConcorrentes_Quando_EstoqueEhUm_Entao_ApenasUmaTemSucesso()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 1) });

            async Task<(bool Ok, Exception? Error)> Buy(string key)
            {
                try
                {
                    await service.ExecuteAsync(new CheckoutInput("p1", 1, key), ErpScenario.Success);
                    return (true, null);
                }
                catch (Exception ex)
                {
                    return (false, ex);
                }
            }

            var results = await Task.WhenAll(Buy("key-a"), Buy("key-b"));

            Assert.Multiple(() =>
            {
                Assert.That(results.Count(r => r.Ok), Is.EqualTo(1));
                Assert.That(results.Count(r => r.Error is InsufficientStockError), Is.EqualTo(1));
            });
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(0));
        }

        [Test]
        public async Task Dado_DuasRequisicoesConcorrentesComMesmaChave_Quando_Finalizar_Entao_SerializaEFazReplay()
        {
            var (products, _, service) = Setup(new[] { new Product("p1", "Capinha", 1000, 3) });

            var results = await Task.WhenAll(
                service.ExecuteAsync(new CheckoutInput("p1", 1, "same-key"), ErpScenario.Success),
                service.ExecuteAsync(new CheckoutInput("p1", 1, "same-key"), ErpScenario.Success));

            Assert.Multiple(() =>
            {
                Assert.That(results.Count(r => !r.Replayed), Is.EqualTo(1));
                Assert.That(results.Count(r => r.Replayed), Is.EqualTo(1));
                Assert.That(results[0].Order.Id, Is.EqualTo(results[1].Order.Id));
            });
            Assert.That((await products.FindByIdAsync("p1"))!.Stock, Is.EqualTo(2));
        }
    }
}
