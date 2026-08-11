using CaseCellShop.Core.Domain.Service;
using Microsoft.AspNetCore.Mvc;

namespace CaseCellShop.WebApi.Controllers
{
    [ApiController]
    public class ProductsController(IListProductsAppService listProductsAppService) : ControllerBase
    {
        private readonly IListProductsAppService _listProductsAppService = listProductsAppService;

        [HttpGet("/products")]
        public async Task<ActionResult> ListAsync()
        {
            var products = await _listProductsAppService.ExecuteAsync();

            return Ok(new
            {
                data = products.Select(p => new
                {
                    id = p.Id,
                    name = p.Name,
                    priceInCents = p.PriceInCents,
                    stock = p.Stock,
                }),
            });
        }
    }
}
