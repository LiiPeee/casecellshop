using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CaseCellShop.Tests.WebApi
{
    [TestFixture]
    public class HttpIntegrationTests
    {
        private static HttpClient NewClient()
        {
            return new WebApplicationFactory<Program>().CreateClient();
        }

        private static StringContent CheckoutBody(string productId, int quantity, string key)
        {
            return new StringContent(
                JsonSerializer.Serialize(new { productId, quantity, idempotencyKey = key }),
                Encoding.UTF8,
                "application/json");
        }

        private static string ErrorCode(string body)
        {
            return JsonDocument.Parse(body).RootElement.GetProperty("error").GetProperty("code").GetString()!;
        }

        [Test]
        public async Task Dado_ApiNoAr_Quando_ConsultarHealth_Entao_RetornaOk()
        {
            var response = await NewClient().GetAsync("/health");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var status = JsonDocument.Parse(await response.Content.ReadAsStringAsync())
                .RootElement.GetProperty("status").GetString();
            Assert.That(status, Is.EqualTo("ok"));
        }

        [Test]
        public async Task Dado_ApiNoAr_Quando_ListarProdutos_Entao_RetornaSeed()
        {
            var response = await NewClient().GetAsync("/products");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data");
            Assert.Multiple(() =>
            {
                Assert.That(data.GetArrayLength(), Is.EqualTo(3));
                Assert.That(data[0].GetProperty("id").GetString(), Is.EqualTo("product-1"));
                Assert.That(data[0].GetProperty("stock").GetInt32(), Is.EqualTo(5));
            });
        }

        [Test]
        public async Task Dado_CompraValida_Quando_Finalizar_Entao_Retorna201EBaixaEstoque()
        {
            var client = NewClient();
            var key = $"it-{Guid.NewGuid()}";

            var response = await client.PostAsync("/checkout", CheckoutBody("product-1", 2, key));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data");
            Assert.Multiple(() =>
            {
                Assert.That(data.GetProperty("productId").GetString(), Is.EqualTo("product-1"));
                Assert.That(data.GetProperty("totalPriceInCents").GetInt32(), Is.EqualTo(5980));
                Assert.That(data.GetProperty("status").GetString(), Is.EqualTo("COMPLETED"));
            });

            var products = await client.GetAsync("/products");
            var list = JsonDocument.Parse(await products.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data");
            Assert.That(list[0].GetProperty("stock").GetInt32(), Is.EqualTo(3));
        }

        [Test]
        public async Task Dado_QuantidadeZero_Quando_Finalizar_Entao_Retorna400()
        {
            var response = await NewClient().PostAsync("/checkout", CheckoutBody("product-1", 0, "it-val"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("VALIDATION_ERROR"));
        }

        [Test]
        public async Task Dado_SemIdempotencyKey_Quando_Finalizar_Entao_Retorna400()
        {
            var body = new StringContent(
                JsonSerializer.Serialize(new { productId = "product-1", quantity = 1 }),
                Encoding.UTF8,
                "application/json");

            var response = await NewClient().PostAsync("/checkout", body);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("VALIDATION_ERROR"));
        }

        [Test]
        public async Task Dado_JsonMalformado_Quando_Finalizar_Entao_Retorna400()
        {
            var body = new StringContent("{ not json", Encoding.UTF8, "application/json");

            var response = await NewClient().PostAsync("/checkout", body);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("VALIDATION_ERROR"));
        }

        [Test]
        public async Task Dado_ProdutoInexistente_Quando_Finalizar_Entao_Retorna400()
        {
            var response = await NewClient().PostAsync("/checkout", CheckoutBody("nope", 1, "it-404"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("PRODUCT_NOT_FOUND"));
        }

        [Test]
        public async Task Dado_EstoqueInsuficiente_Quando_Finalizar_Entao_Retorna409()
        {
            var response = await NewClient().PostAsync("/checkout", CheckoutBody("product-2", 5, "it-stock"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("INSUFFICIENT_STOCK"));
        }

        [Test]
        public async Task Dado_MesmaChaveEMesmoPayload_Quando_Repetir_Entao_Retorna200ComMesmoPedido()
        {
            var client = NewClient();
            var key = $"it-{Guid.NewGuid()}";

            var first = await client.PostAsync("/checkout", CheckoutBody("product-1", 1, key));
            var second = await client.PostAsync("/checkout", CheckoutBody("product-1", 1, key));

            Assert.Multiple(() =>
            {
                Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
                Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            });

            var firstId = JsonDocument.Parse(await first.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("orderId").GetString();
            var secondId = JsonDocument.Parse(await second.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data").GetProperty("orderId").GetString();
            Assert.That(secondId, Is.EqualTo(firstId));
        }

        [Test]
        public async Task Dado_MesmaChaveComPayloadDiferente_Quando_Repetir_Entao_Retorna409()
        {
            var client = NewClient();
            var key = $"it-{Guid.NewGuid()}";

            await client.PostAsync("/checkout", CheckoutBody("product-1", 1, key));
            var response = await client.PostAsync("/checkout", CheckoutBody("product-1", 2, key));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(ErrorCode(await response.Content.ReadAsStringAsync()), Is.EqualTo("IDEMPOTENCY_CONFLICT"));
        }

        [Test]
        public async Task Dado_FalhaDoErp_Quando_FinalizarERetentar_Entao_Retorna503EDepois201()
        {
            var client = NewClient();
            var key = $"it-{Guid.NewGuid()}";

            var failRequest = new HttpRequestMessage(HttpMethod.Post, "/checkout")
            {
                Content = CheckoutBody("product-2", 1, key),
            };
            failRequest.Headers.Add("x-erp-simulation", "fail");
            var failed = await client.SendAsync(failRequest);

            Assert.Multiple(() =>
            {
                Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            });
            Assert.That(ErrorCode(await failed.Content.ReadAsStringAsync()), Is.EqualTo("ERP_TEMPORARY_FAILURE"));

            var retried = await client.PostAsync("/checkout", CheckoutBody("product-2", 1, key));

            Assert.That(retried.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            var data = JsonDocument.Parse(await retried.Content.ReadAsStringAsync())
                .RootElement.GetProperty("data");
            Assert.That(data.GetProperty("status").GetString(), Is.EqualTo("COMPLETED"));
        }
    }
}
