using CaseCellShop.Core.Domain.Entities;
using CaseCellShop.Core.Domain.Enum;
using CaseCellShop.Core.Infrastructure.Services;

namespace CaseCellShop.Infrastructure.Services
{
    public class FakeErpGateway : IErpGateway
    {
        private readonly ErpScenario _scenario;
        private readonly int _slowDelayMs;

        public FakeErpGateway(ErpScenario scenario, int slowDelayMs = 2000)
        {
            _scenario = scenario;
            _slowDelayMs = slowDelayMs;
        }

        public async Task ProcessOrderAsync(Order order)
        {
            if (_scenario == ErpScenario.Fail)
            {
                throw new InvalidOperationException("Fake ERP temporary failure");
            }
            if (_scenario == ErpScenario.Slow)
            {
                await Task.Delay(_slowDelayMs);
            }
        }
    }
}
