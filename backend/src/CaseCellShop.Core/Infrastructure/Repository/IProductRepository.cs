using CaseCellShop.Core.Domain.Entities;

namespace CaseCellShop.Core.Infrastructure.Repository
{
    public interface IProductRepository
    {
        Task<IReadOnlyList<Product>> FindAllAsync();
        Task<Product?> FindByIdAsync(string id);
    }
}
