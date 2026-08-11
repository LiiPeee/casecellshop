using CaseCellShop.Core.Domain.Models.Request;
using CaseCellShop.Core.Domain.Service;
using CaseCellShop.Core.Domain.Utils;
using Microsoft.AspNetCore.Mvc;

namespace CaseCellShop.WebApi.Controllers
{
    [ApiController]
    public class CheckoutController(ICheckoutAppService checkoutAppService) : ControllerBase
    {
        private readonly ICheckoutAppService _checkoutAppService = checkoutAppService;

        [HttpPost("/checkout")]
        public async Task<ActionResult> CheckoutAsync([FromBody] CheckoutInput? request)
        {
            var scenario = ErpScenarioParser.Parse(Request.Headers["x-erp-simulation"]);

            var result = await _checkoutAppService.ExecuteAsync(request ?? new CheckoutInput(), scenario);

            var body = new
            {
                data = new
                {
                    orderId = result.Order.Id,
                    productId = result.Order.ProductId,
                    quantity = result.Order.Quantity,
                    totalPriceInCents = result.Order.TotalPriceInCents,
                    status = result.Order.Status,
                    idempotencyKey = result.Order.IdempotencyKey,
                },
            };

            if (result.Replayed)
            {
                return Ok(body);
            }

            return StatusCode(StatusCodes.Status201Created, body);
        }
    }
}
