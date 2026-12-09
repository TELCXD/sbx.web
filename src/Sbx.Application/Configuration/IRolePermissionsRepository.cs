namespace Sbx.Application.Configuration;

public interface IRolePermissionsRepository
{
    Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(
        int idRole,
        CancellationToken cancellationToken);

    Task<bool> RoleExistsAsync(int idRole, CancellationToken cancellationToken);

    Task SaveAsync(
        RolePermissionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
