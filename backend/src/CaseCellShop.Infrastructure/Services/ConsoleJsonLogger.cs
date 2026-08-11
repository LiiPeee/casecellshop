using System.Text.Json;
using CaseCellShop.Core.Infrastructure.Services;

namespace CaseCellShop.Infrastructure.Services
{
    public class ConsoleJsonLogger : IAppLogger
    {
        public void Info(string eventName, IReadOnlyDictionary<string, object?>? data = null)
        {
            var entry = new Dictionary<string, object?>
            {
                ["level"] = "info",
                ["event"] = eventName,
                ["timestamp"] = DateTimeOffset.UtcNow.ToString("o"),
            };
            if (data is not null)
            {
                foreach (var (key, value) in data)
                {
                    entry[key] = value;
                }
            }
            Console.WriteLine(JsonSerializer.Serialize(entry));
        }
    }
}
