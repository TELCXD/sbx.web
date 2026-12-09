using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.Application.Sales;

public interface ISaleRepository
{
    Task<IReadOnlyList<SellerListItem>> GetSellersAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<ClientListItem?> GetDefaultClientAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
        int tenantId,
        string term,
        int take,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken);

    Task<int> CreateAsync(
        Sale sale,
        IReadOnlyList<(int IdProducto, StockAllocation Allocation)> decrements,
        int idUserAction,
        bool allowNegativeStock,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleListItem>> ListAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<SaleDetailDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int? idUser,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
        int tenantId,
        int idTienda,
        IReadOnlyList<int> ids,
        int? idUser,
        CancellationToken cancellationToken);
}
