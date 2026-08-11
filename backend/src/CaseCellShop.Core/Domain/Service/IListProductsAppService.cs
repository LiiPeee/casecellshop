using CaseCellShop.Core.Domain.Entities;

namespace CaseCellShop.Core.Domain.Service
{
    public interface IListProductsAppService
    {
        Task<IReadOnlyList<Product>> ExecuteAsync();
    }
}
