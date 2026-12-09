using Sbx.Application.Abstractions;
using Sbx.Application.Auth;

namespace Sbx.Web.Authentication;

public sealed class CurrentUser : ICurrentUser, IPlatformAdminContext
{
    private readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);
    private string? _permissionsSource;

    public int? UserId { get; private set; }
    public int? TenantId { get; private set; }
    public string UserName { get; private set; } = string.Empty;
    public int? IdTienda { get; private set; }
    public bool IsAdmin { get; private set; }
    public bool IsPlatformAdmin { get; private set; }

    public bool HasPermission(string menuUrl, string action)
        => IsAdmin || _permissions.Contains(SbxClaims.MenuPermissionKey(menuUrl, action));

    public void Set(int userId, int tenantId, string userName, int idTienda)
    {
        UserId = userId;
        TenantId = tenantId;
        UserName = userName;
        IdTienda = idTienda;
    }

    public void SetPlatformAdmin(bool isPlatformAdmin)
        => IsPlatformAdmin = isPlatformAdmin;

    public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);

        IsAdmin = isAdmin;
        var source = isAdmin ? "admin" : string.Join('\u001f', permissions.OrderBy(value => value));
        if (string.Equals(_permissionsSource, source, StringComparison.Ordinal))
        {
            return;
        }

        _permissions.Clear();
        foreach (var permission in permissions)
        {
            _permissions.Add(permission);
        }

        _permissionsSource = source;
    }

    public void Clear()
    {
        UserId = null;
        TenantId = null;
        UserName = string.Empty;
        IdTienda = null;
        IsAdmin = false;
        IsPlatformAdmin = false;
        _permissions.Clear();
        _permissionsSource = null;
    }
}
