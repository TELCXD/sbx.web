namespace Sbx.Application.Reports;

public interface IGastoReportRepository
{
    Task<GastoReportResult> GetAsync(
        int idTienda,
        int? idUser,
        GastoReportFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportLookupOption>> GetCategoriesAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportLookupOption>> GetSubcategoriesAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportSupplierOption>> SearchSuppliersAsync(
        string? term,
        int take,
        CancellationToken cancellationToken);
}
