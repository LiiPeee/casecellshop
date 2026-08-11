using CaseCellShop.Core.Domain.Entities;

namespace CaseCellShop.Core.Infrastructure.Repository
{
    public interface IOrderRepository
    {
        Task SaveAsync(Order order);
        Task<Order?> FindByIdempotencyKeyAsync(string key);
        Task RemoveAsync(string orderId);
    }
}
