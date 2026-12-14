namespace Sbx.Application.Platform;

public interface ITenantAdminRepository
{
    Task<IReadOnlyList<TenantAdminListItem>> ListAsync(
        CancellationToken cancellationToken);

    Task<TenantAdminDetailsDto?> GetByIdAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<TenantAdminRecordDto?> GetRecordAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        TenantProvisionRequest request,
        string passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int tenantId,
        TenantUpdateRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int tenantId,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task ResetDataAsync(
        int tenantId,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> IsTenantActiveAsync(
        int tenantId,
        CancellationToken cancellationToken);
}
