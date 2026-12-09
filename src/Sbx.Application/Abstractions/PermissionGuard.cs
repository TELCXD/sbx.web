namespace Sbx.Application.Abstractions;

public static class PermissionGuard
{
    public static void Ensure(ICurrentUser currentUser, string menuUrl, string action)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        if (!currentUser.HasPermission(menuUrl, action))
        {
            throw new UnauthorizedAccessException(
                $"No tiene permiso para {action} en {menuUrl}.");
        }
    }
}
