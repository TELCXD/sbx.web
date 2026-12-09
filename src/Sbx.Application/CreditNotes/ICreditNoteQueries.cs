namespace Sbx.Application.CreditNotes;

public interface ICreditNoteQueries
{
    Task<IReadOnlyList<CreditNoteSaleListItem>> SearchSalesAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken);

    Task<CreditNoteSaleDto?> GetSaleAsync(
        int idTienda,
        int idVenta,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CreditNoteListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<CreditNoteDetailDto?> GetByIdAsync(
        int idTienda,
        int idNotaCredito,
        CancellationToken cancellationToken);
}
