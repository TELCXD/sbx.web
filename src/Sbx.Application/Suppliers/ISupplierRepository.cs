namespace Sbx.Application.Suppliers;

public interface ISupplierRepository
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

    Task<int> CreateAsync(
        SupplierWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idProveedor,
        SupplierWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int idProveedor,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> IsDefaultSupplierAsync(
        int idProveedor,
        CancellationToken cancellationToken);
}
