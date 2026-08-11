using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Domain.Service;
using CaseCellShop.Core.Infrastructure.Repository;

namespace CaseCellShop.Application.Service
{
    public class ListProductsAppService(IProductRepository productRepository) : IListProductsAppService
    {
        private readonly IProductRepository _productRepository = productRepository;

        public Task<IReadOnlyList<Product>> ExecuteAsync()
        {
            return _productRepository.FindAllAsync();
        }
    }
}
