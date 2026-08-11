using CaseCellShop.Core.Domain.Enum;

namespace CaseCellShop.Core.Domain.Utils
{
    public static class ErpScenarioParser
    {
        public static ErpScenario Parse(string? header)
        {
            switch (header)
            {
                case "slow":
                    return ErpScenario.Slow;
                case "fail":
                    return ErpScenario.Fail;
                default:
                    return ErpScenario.Success;
            }
        }
    }
}
