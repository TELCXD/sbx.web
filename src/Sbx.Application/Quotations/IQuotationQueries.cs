namespace Sbx.Application.Quotations;

public interface IQuotationQueries
{
    Task<QuotationSaleDto?> GetForSaleAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<QuotationListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<QuotationDetailDto?> GetByIdAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken);
}
