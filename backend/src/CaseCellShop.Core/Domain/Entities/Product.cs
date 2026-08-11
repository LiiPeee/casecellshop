using CaseCellShop.Core.Domain.Errors;

namespace CaseCellShop.Core.Domain.Entities
{
    public class Product
    {
        private readonly object _stockLock = new();
        private int _stock;

        public Product(string id, string name, int priceInCents, int initialStock)
        {
            Id = id;
            Name = name;
            PriceInCents = priceInCents;
            _stock = initialStock;
        }

        public string Id { get; }
        public string Name { get; }
        public int PriceInCents { get; }

        public int Stock
        {
            get
            {
                lock (_stockLock)
                {
                    return _stock;
                }
            }
        }

        public void Reserve(int quantity)
        {
            lock (_stockLock)
            {
                if (quantity > _stock)
                {
                    throw new InsufficientStockError(Id);
                }
                _stock -= quantity;
            }
        }

        public void Release(int quantity)
        {
            lock (_stockLock)
            {
                _stock += quantity;
            }
        }
    }
}
