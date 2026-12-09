namespace Sbx.Application.Suppliers;

public interface ISupplierQueries
{
    Task<IReadOnlyList<SupplierRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken);

    Task<SupplierDetailsDto?> GetByIdAsync(
        int idProveedor,
        CancellationToken cancellationToken);

    Task<SupplierFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}
