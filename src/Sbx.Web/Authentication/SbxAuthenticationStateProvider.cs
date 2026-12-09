using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Sbx.Application.Abstractions;
using Sbx.Application.Auth;

namespace Sbx.Web.Authentication;

public sealed class SbxAuthenticationStateProvider : ServerAuthenticationStateProvider
{
    private readonly ICurrentUser _currentUser;

    public SbxAuthenticationStateProvider(IHttpContextAccessor accessor, ICurrentUser currentUser)
    {
        _currentUser = currentUser;
        var principal = accessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        Notify(principal);
    }

    public void Notify(ClaimsPrincipal principal)
    {
        SetAuthenticationState(Task.FromResult(new AuthenticationState(principal)));
        HydrateCurrentUser(principal);
    }

    public void NotifySignedOut()
        => Notify(new ClaimsPrincipal(new ClaimsIdentity()));

    private void HydrateCurrentUser(ClaimsPrincipal principal)
    {
        var id = principal.FindFirst(SbxClaims.UserId)?.Value;
        var tenant = principal.FindFirst(SbxClaims.TenantId)?.Value;
        var name = principal.Identity?.Name ?? string.Empty;
        var store = principal.FindFirst(SbxClaims.IdTienda)?.Value;

        if (int.TryParse(id, out var userId)
            && int.TryParse(tenant, out var tenantId)
            && int.TryParse(store, out var idTienda))
        {
            _currentUser.Set(userId, tenantId, name, idTienda);
            if (_currentUser is IPlatformAdminContext platformContext)
            {
                platformContext.SetPlatformAdmin(
                    string.Equals(
                        principal.FindFirst(SbxClaims.IsPlatformAdmin)?.Value,
                        "1",
                        StringComparison.Ordinal));
            }

            _currentUser.SetAuthorization(
                string.Equals(principal.FindFirst(SbxClaims.IsAdmin)?.Value, "1", StringComparison.Ordinal),
                principal.FindAll(claim => claim.Type.StartsWith(SbxClaims.PermissionPrefix, StringComparison.Ordinal))
                    .Select(claim => claim.Type[SbxClaims.PermissionPrefix.Length..]));
        }
        else
        {
            _currentUser.Clear();
        }
    }
}
