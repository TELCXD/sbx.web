namespace Sbx.Application.Configuration;

public interface IPermisosRepository
{
    Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(int idUser, CancellationToken cancellationToken);
    Task<bool> UserExistsAsync(int idUser, CancellationToken cancellationToken);
    Task SaveAsync(
        PermissionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
