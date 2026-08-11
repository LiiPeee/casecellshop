using CaseCellShop.Core.Domain.Enum;

namespace CaseCellShop.Core.Domain.Entities
{
    public class Order
    {
        public string Id { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public int TotalPriceInCents { get; set; }
        public string IdempotencyKey { get; set; } = string.Empty;
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
    }
}
