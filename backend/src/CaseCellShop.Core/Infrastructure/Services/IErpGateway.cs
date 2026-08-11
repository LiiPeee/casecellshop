using CaseCellShop.Core.Domain.Entities;

namespace CaseCellShop.Core.Infrastructure.Services
{
    public interface IErpGateway
    {
        Task ProcessOrderAsync(Order order);
    }
}
