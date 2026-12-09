using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Sbx.Application.Abstractions;
using Sbx.Application.Auth;

namespace Sbx.Web.Components;

public abstract class SbxPageBase : ComponentBase
{
    [Inject]
    protected AuthenticationStateProvider AuthenticationState { get; set; } = default!;

    [Inject]
    protected ICurrentUser CurrentUser { get; set; } = default!;

    protected int IdTienda => CurrentUser.IdTienda
        ?? throw new InvalidOperationException("No hay tienda activa para el usuario.");

    protected int IdUser => CurrentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    protected override async Task OnInitializedAsync()
    {
        var state = await AuthenticationState.GetAuthenticationStateAsync();
        var id = state.User.FindFirst(SbxClaims.UserId)?.Value;
        var tenant = state.User.FindFirst(SbxClaims.TenantId)?.Value;
        var store = state.User.FindFirst(SbxClaims.IdTienda)?.Value;

        if (int.TryParse(id, out var userId)
            && int.TryParse(tenant, out var tenantId)
            && int.TryParse(store, out var idTienda))
        {
            CurrentUser.Set(userId, tenantId, state.User.Identity?.Name ?? string.Empty, idTienda);
            CurrentUser.SetAuthorization(
                string.Equals(state.User.FindFirst(SbxClaims.IsAdmin)?.Value, "1", StringComparison.Ordinal),
                state.User.FindAll(claim => claim.Type.StartsWith(SbxClaims.PermissionPrefix, StringComparison.Ordinal))
                    .Select(claim => claim.Type[SbxClaims.PermissionPrefix.Length..]));

            if (CurrentUser is IPlatformAdminContext platformContext)
            {
                platformContext.SetPlatformAdmin(
                    string.Equals(
                        state.User.FindFirst(SbxClaims.IsPlatformAdmin)?.Value,
                        "1",
                        StringComparison.Ordinal));
            }
        }
        else
        {
            CurrentUser.Clear();
        }
    }
}
