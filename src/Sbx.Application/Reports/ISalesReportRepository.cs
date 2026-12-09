namespace Sbx.Application.Reports;

public interface ISalesReportRepository
{
    Task<SalesReportResult> GetAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        SalesReportFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
        int tenantId,
        CancellationToken cancellationToken);
}
