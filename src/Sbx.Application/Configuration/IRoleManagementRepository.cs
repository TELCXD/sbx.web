namespace Sbx.Application.Configuration;

public interface IRoleManagementRepository
{
    Task<IReadOnlyList<RoleItem>> ListAsync(CancellationToken cancellationToken);

    Task<RoleItem?> GetAsync(int id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string name, int? exceptId, CancellationToken cancellationToken);

    Task<bool?> GetProfileAdministratorAsync(int idProfile, CancellationToken cancellationToken);

    Task<int> CreateAsync(
        RoleWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int id,
        RoleWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> DeactivateAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<int> CountUsersAsync(int id, CancellationToken cancellationToken);

    Task<int> CountActiveUsersAsync(int id, CancellationToken cancellationToken);

    Task<int> CountOtherAdministratorRolesAsync(int id, CancellationToken cancellationToken);
}
