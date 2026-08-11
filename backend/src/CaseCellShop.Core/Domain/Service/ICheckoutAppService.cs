using CaseCellShop.Core.Domain.Enum;
using CaseCellShop.Core.Domain.Models.Output;
using CaseCellShop.Core.Domain.Models.Request;

namespace CaseCellShop.Core.Domain.Service
{
    public interface ICheckoutAppService
    {
        Task<CheckoutResult> ExecuteAsync(CheckoutInput input, ErpScenario scenario);
    }
}
