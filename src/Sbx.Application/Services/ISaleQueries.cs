using Sbx.Application.Sales;

namespace Sbx.Application.Services;

public interface ISaleQueries
{
    Task<IReadOnlyList<SellerListItem>> GetSellersAsync(CancellationToken cancellationToken);

    Task<ClientListItem?> GetDefaultClientAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
        string? term,
        int take,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<SaleDetailDto?> GetByIdAsync(int idTienda, int idVenta, CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
        int idTienda,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken);
}
