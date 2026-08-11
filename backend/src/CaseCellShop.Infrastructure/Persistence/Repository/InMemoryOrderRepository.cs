using System.Collections.Concurrent;
using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Infrastructure.Repository;

namespace CaseCellShop.Infrastructure.Persistence.Repository
{
    public class InMemoryOrderRepository : IOrderRepository
    {
        private readonly ConcurrentDictionary<string, Order> _byId = new();
        private readonly ConcurrentDictionary<string, string> _orderIdByIdempotencyKey = new();

        public Task SaveAsync(Order order)
        {
            _byId[order.Id] = order;
            _orderIdByIdempotencyKey[order.IdempotencyKey] = order.Id;
            return Task.CompletedTask;
        }

        public Task<Order?> FindByIdempotencyKeyAsync(string key)
        {
            if (_orderIdByIdempotencyKey.TryGetValue(key, out var orderId)
                && _byId.TryGetValue(orderId, out var order))
            {
                return Task.FromResult<Order?>(order);
            }
            return Task.FromResult<Order?>(null);
        }

        public Task RemoveAsync(string orderId)
        {
            if (_byId.TryRemove(orderId, out var order))
            {
                _orderIdByIdempotencyKey.TryRemove(order.IdempotencyKey, out _);
            }
            return Task.CompletedTask;
        }
    }
}
