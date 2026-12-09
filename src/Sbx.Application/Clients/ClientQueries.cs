using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Clients;

public sealed class ClientQueries(
    IClientRepository repository,
    ICurrentUser currentUser) : IClientQueries
{
    public Task<IReadOnlyList<ClientRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.ListAsync(
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            active,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public Task<ClientDetailsDto?> GetByIdAsync(
        int idCliente,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetByIdAsync(idCliente, cancellationToken);
    }

    public Task<ClientFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return repository.GetFormOptionsAsync(cancellationToken);
    }
}
