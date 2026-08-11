using CaseCellShop.Core.Domain.Entities;

namespace CaseCellShop.Core.Domain.Models.Output
{
    public class CheckoutResult
    {
        public Order Order { get; set; } = new Order();
        public bool Replayed { get; set; }
    }
}
