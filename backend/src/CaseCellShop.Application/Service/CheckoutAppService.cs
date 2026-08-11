using System.Collections.Concurrent;
using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Domain.Enum;
using CaseCellShop.Core.Domain.Errors;
using CaseCellShop.Core.Domain.Models.Output;
using CaseCellShop.Core.Domain.Models.Request;
using CaseCellShop.Core.Domain.Service;
using CaseCellShop.Core.Infrastructure.Repository;
using CaseCellShop.Core.Infrastructure.Services;

namespace CaseCellShop.Application.Service
{
    public class CheckoutAppService(
        IProductRepository productRepository,
        IOrderRepository orderRepository,
        Func<ErpScenario, IErpGateway> erpFactory,
        IAppLogger logger) : ICheckoutAppService
    {
        private readonly IProductRepository _productRepository = productRepository;
        private readonly IOrderRepository _orderRepository = orderRepository;
        private readonly Func<ErpScenario, IErpGateway> _erpFactory = erpFactory;
        private readonly IAppLogger _logger = logger;

        private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new();

        public async Task<CheckoutResult> ExecuteAsync(CheckoutInput input, ErpScenario scenario)
        {
            var (productId, quantity, idempotencyKey) = Validate(input);

            var keyLock = _keyLocks.GetOrAdd(idempotencyKey, _ => new SemaphoreSlim(1, 1));
            await keyLock.WaitAsync();
            try
            {
                var existing = await _orderRepository.FindByIdempotencyKeyAsync(idempotencyKey);
                if (existing is not null)
                {
                    if (existing.ProductId != productId || existing.Quantity != quantity)
                    {
                        throw new IdempotencyConflictError();
                    }
                    return new CheckoutResult { Order = existing, Replayed = true };
                }

                var product = await _productRepository.FindByIdAsync(productId)
                    ?? throw new ProductNotFoundError(productId);

                _logger.Info("checkout_started", new Dictionary<string, object?>
                {
                    ["productId"] = productId,
                    ["quantity"] = quantity,
                    ["idempotencyKey"] = idempotencyKey,
                });

                try
                {
                    product.Reserve(quantity);
                }
                catch
                {
                    _logger.Info("stock_unavailable", new Dictionary<string, object?>
                    {
                        ["productId"] = productId,
                        ["quantity"] = quantity,
                        ["idempotencyKey"] = idempotencyKey,
                    });
                    throw;
                }

                var order = new Order
                {
                    Id = Guid.NewGuid().ToString(),
                    ProductId = productId,
                    Quantity = quantity,
                    TotalPriceInCents = product.PriceInCents * quantity,
                    IdempotencyKey = idempotencyKey,
                    Status = OrderStatus.Pending,
                };
                await _orderRepository.SaveAsync(order);

                try
                {
                    await _erpFactory(scenario).ProcessOrderAsync(order);
                }
                catch
                {
                    product.Release(quantity);
                    await _orderRepository.RemoveAsync(order.Id);
                    order.Status = OrderStatus.Failed;
                    _logger.Info("erp_failure", new Dictionary<string, object?>
                    {
                        ["orderId"] = order.Id,
                        ["idempotencyKey"] = idempotencyKey,
                    });
                    throw new ErpTemporaryError();
                }

                order.Status = OrderStatus.Completed;
                _logger.Info("checkout_completed", new Dictionary<string, object?>
                {
                    ["orderId"] = order.Id,
                    ["idempotencyKey"] = idempotencyKey,
                });
                return new CheckoutResult { Order = order, Replayed = false };
            }
            finally
            {
                keyLock.Release();
            }
        }

        private static (string ProductId, int Quantity, string IdempotencyKey) Validate(CheckoutInput input)
        {
            if (string.IsNullOrWhiteSpace(input.ProductId))
            {
                throw new ValidationError("productId is required");
            }
            if (input.Quantity is null or <= 0)
            {
                throw new ValidationError("quantity must be a positive integer");
            }
            if (string.IsNullOrWhiteSpace(input.IdempotencyKey))
            {
                throw new ValidationError("idempotencyKey is required");
            }
            return (input.ProductId, input.Quantity.Value, input.IdempotencyKey);
        }
    }
}
