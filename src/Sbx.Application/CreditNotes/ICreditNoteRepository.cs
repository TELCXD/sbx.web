using Sbx.Domain.Sales;

namespace Sbx.Application.CreditNotes;

public interface ICreditNoteRepository
{
    Task<IReadOnlyList<CreditNoteSaleListItem>> SearchSalesAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        int take,
        CancellationToken cancellationToken);

    Task<CreditNoteSaleDto?> GetSaleAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int? idUser,
        bool forUpdate,
        CancellationToken cancellationToken);

    Task<bool> ExistsForSaleAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        CreditNote creditNote,
        CancellationToken cancellationToken);

    Task MarkSaleAnnuledAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CreditNoteListItem>> ListAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<CreditNoteDetailDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idNotaCredito,
        int? idUser,
        CancellationToken cancellationToken);
}
