namespace Sbx.Application.Cash;

public interface ICashPaymentRepository
{
    Task<IReadOnlyList<CashPaymentDto>> ListBySessionAsync(
        int idTienda,
        int? idUser,
        int sessionId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CashPaymentDto>> ListAsync(
        int idTienda,
        int? idUser,
        CashPaymentFilter filter,
        CancellationToken cancellationToken);

    Task<CashPaymentDto?> GetByIdAsync(
        int idTienda,
        int paymentId,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        int idTienda,
        int sessionId,
        int idUser,
        CreateCashPaymentCommand command,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> VoidAsync(
        int idTienda,
        int paymentId,
        int idUser,
        string? reason,
        DateTime now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SupplierLookupItem>> SearchSuppliersAsync(
        string? term,
        int take,
        CancellationToken cancellationToken);
}
