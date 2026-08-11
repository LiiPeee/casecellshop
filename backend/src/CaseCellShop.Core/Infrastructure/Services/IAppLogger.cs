namespace CaseCellShop.Core.Infrastructure.Services
{
    public interface IAppLogger
    {
        void Info(string eventName, IReadOnlyDictionary<string, object?>? data = null);
    }
}
