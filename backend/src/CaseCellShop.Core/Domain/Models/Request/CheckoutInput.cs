namespace CaseCellShop.Core.Domain.Models.Request
{
    public class CheckoutInput
    {
     
        public string? ProductId { get; set; }
        public int? Quantity { get; set; }
        public string? IdempotencyKey { get; set; }
    }
}
