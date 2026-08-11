using CaseCellShop.Core.Domain.Enum;
using CaseCellShop.Core.Infrastructure.Repository;
using CaseCellShop.Core.Infrastructure.Services;
using CaseCellShop.Infrastructure.Persistence.Repository;
using CaseCellShop.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CaseCellShop.Infrastructure
{
    public static class InfrastructureDependencyWebApi
    {
        public static IServiceCollection AddInfrastructureWebApi(this IServiceCollection services, IConfiguration configuration)
        {
            return services
                .AddSingleton<IProductRepository>(new InMemoryProductRepository())
                .AddSingleton<IOrderRepository, InMemoryOrderRepository>()
                .AddSingleton<IAppLogger, ConsoleJsonLogger>()
                .AddSingleton<Func<ErpScenario, IErpGateway>>(_ =>
                {
                    return scenario =>
                    {
                        return new FakeErpGateway(scenario);
                    };
                });
        }
    }
}
