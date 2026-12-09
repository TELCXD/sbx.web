using Sbx.Application.Abstractions;
using Sbx.Application.Auth;
using Sbx.Domain.Identity;

namespace Sbx.Application.Services;

public sealed class AuthService(IUserRepository users, IPasswordHasher passwordHasher) : IAuthService
{
    public async Task<LoginResult?> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await users.GetByUserNameAsync(request.UserName.Trim(), cancellationToken);
        if (user is null
            || !user.Active
            || user.TenantId <= 0
            || user.IdTienda <= 0
            || !passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            return null;
        }

        if (!user.TenantActive)
        {
            throw new InvalidOperationException("La empresa se encuentra bloqueada.");
        }

        var permissions = await users.GetPermissionsAsync(user.Id, user.IsAdmin, cancellationToken);
        var dto = permissions
            .Select(permission => new PermissionDto(
                permission.MenuId,
                permission.MenuName,
                permission.MenuUrl,
                BuildActions(permission)))
            .Where(permission => permission.Actions.Count > 0)
            .ToList();

        return new LoginResult(
            user.Id,
            user.UserName,
            string.IsNullOrWhiteSpace(user.FullName) ? user.UserName : user.FullName,
            user.TenantId,
            user.IdTienda,
            user.IdRole,
            user.IsAdmin,
            dto,
            user.IsPlatformAdmin);
    }

    private static IReadOnlyList<string> BuildActions(Permission permission)
    {
        var actions = new List<string>(4);
        if (permission.CanRead) actions.Add("read");
        if (permission.CanCreate) actions.Add("create");
        if (permission.CanUpdate) actions.Add("update");
        if (permission.CanDelete) actions.Add("delete");
        return actions;
    }
}
