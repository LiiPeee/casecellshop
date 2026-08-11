using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Infrastructure.Repository;

namespace CaseCellShop.Infrastructure.Persistence.Repository
{
    public class InMemoryProductRepository : IProductRepository
    {
        private readonly List<Product> _items;

        public InMemoryProductRepository(IEnumerable<Product>? seed = null)
        {
            _items = (seed ?? DefaultProducts()).ToList();
        }

        public static IReadOnlyList<Product> DefaultProducts()
        {
            return new List<Product>
            {
                new("product-1", "Capinha Transparente", 2990, 5),
                new("product-2", "Capinha Antichoque", 5990, 1),
                new("product-3", "Capinha Carteira", 7990, 0),
            };
        }

        public Task<IReadOnlyList<Product>> FindAllAsync()
        {
            return Task.FromResult<IReadOnlyList<Product>>(_items.ToList());
        }

        public Task<Product?> FindByIdAsync(string id)
        {
            return Task.FromResult(_items.FirstOrDefault(p => p.Id == id));
        }
    }
}
