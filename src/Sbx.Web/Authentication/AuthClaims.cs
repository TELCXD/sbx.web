using System.Security.Claims;
using Sbx.Application.Auth;

namespace Sbx.Web.Authentication;

public static class AuthClaims
{
    public static ClaimsPrincipal CreatePrincipal(LoginResult result)
    {
        var claims = new List<Claim>
        {
            new(SbxClaims.UserId, result.UserId.ToString()),
            new(SbxClaims.TenantId, result.TenantId.ToString()),
            new(SbxClaims.IdTienda, result.IdTienda.ToString()),
            new(ClaimTypes.Name, result.UserName),
            new("name", result.DisplayName)
        };

        if (result.IdRole is int role)
        {
            claims.Add(new Claim(ClaimTypes.Role, role.ToString()));
        }

        if (result.IsAdmin)
        {
            claims.Add(new Claim(SbxClaims.IsAdmin, "1"));
        }
        else
        {
            foreach (var permission in result.Permissions)
            {
                if (string.IsNullOrWhiteSpace(permission.MenuUrl))
                {
                    continue;
                }

                foreach (var action in permission.Actions)
                {
                    claims.Add(new Claim(SbxClaims.MenuPermission(permission.MenuUrl, action), "1"));
                }
            }
        }

        if (result.IsPlatformAdmin)
        {
            claims.Add(new Claim(SbxClaims.IsPlatformAdmin, "1"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "SbxCookie"));
    }
}
