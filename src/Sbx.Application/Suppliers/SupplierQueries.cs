using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Suppliers;

public sealed class SupplierQueries(
    ISupplierRepository repository,
    ICurrentUser currentUser) : ISupplierQueries
{
    public Task<IReadOnlyList<SupplierRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.ListAsync(
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            active,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public Task<SupplierDetailsDto?> GetByIdAsync(
        int idProveedor,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetByIdAsync(idProveedor, cancellationToken);
    }

    public Task<SupplierFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetFormOptionsAsync(cancellationToken);
    }
}
