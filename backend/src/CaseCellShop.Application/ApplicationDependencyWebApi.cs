using CaseCellShop.Application.Service;
using CaseCellShop.Core.Domain.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CaseCellShop.Application
{
    public static class ApplicationDependencyWebApi
    {
        public static IServiceCollection ConfigureApplicationServicesWebApi(this IServiceCollection services, IConfiguration configuration)
        {
            return services
                .AddSingleton<ICheckoutAppService, CheckoutAppService>()
                .AddSingleton<IListProductsAppService, ListProductsAppService>();
        }
    }
}
