using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Sellers;

public interface ISellerQueries
{
    Task<IReadOnlyList<SellerRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken);

    Task<SellerDetailsDto?> GetByIdAsync(
        int idVendedor,
        CancellationToken cancellationToken);

    Task<SellerFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}

public sealed class SellerQueries(
    ISellerRepository repository,
    ICurrentUser currentUser) : ISellerQueries
{
    public Task<IReadOnlyList<SellerRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.ListAsync(
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            active,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public Task<SellerDetailsDto?> GetByIdAsync(
        int idVendedor,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetByIdAsync(idVendedor, cancellationToken);
    }

    public Task<SellerFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetFormOptionsAsync(cancellationToken);
    }
}
