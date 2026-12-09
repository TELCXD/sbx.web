using Sbx.Domain.Sales;

namespace Sbx.Application.Quotations;

public interface IQuotationRepository
{
    Task<Quotation?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        bool forUpdate,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<QuotationListItem>> ListAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<QuotationDetailDto?> GetDetailAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        CancellationToken cancellationToken);

    Task<QuotationSaleDto?> GetForSaleAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        Quotation quotation,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        Quotation quotation,
        CancellationToken cancellationToken);

    Task<bool> CancelAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> MarkConvertedAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int idVenta,
        int? idUser,
        DateTime now,
        CancellationToken cancellationToken);
}
