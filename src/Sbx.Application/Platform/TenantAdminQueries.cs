using Sbx.Application.Abstractions;

namespace Sbx.Application.Platform;

public interface ITenantAdminQueries
{
    Task<IReadOnlyList<TenantAdminListItem>> ListAsync(
        CancellationToken cancellationToken);

    Task<TenantAdminDetailsDto?> GetByIdAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<TenantAdminRecordDto?> GetRecordAsync(
        int tenantId,
        CancellationToken cancellationToken);
}

public sealed class TenantAdminQueries(
    ITenantAdminRepository repository,
    IPlatformAdminContext platformAdmin) : ITenantAdminQueries
{
    public Task<IReadOnlyList<TenantAdminListItem>> ListAsync(
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        return repository.ListAsync(cancellationToken);
    }

    public Task<TenantAdminDetailsDto?> GetByIdAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        return repository.GetByIdAsync(tenantId, cancellationToken);
    }

    public Task<TenantAdminRecordDto?> GetRecordAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        return repository.GetRecordAsync(tenantId, cancellationToken);
    }

    private void EnsurePlatformAdmin()
    {
        if (!platformAdmin.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("No tiene permiso de administración de plataforma.");
        }
    }
}
