namespace Sbx.Application.Auth;

public sealed record LoginRequest(string UserName, string Password);

public sealed record LoginResult(
    int UserId,
    string UserName,
    string DisplayName,
    int TenantId,
    int IdTienda,
    int? IdRole,
    bool IsAdmin,
    IReadOnlyList<PermissionDto> Permissions,
    bool IsPlatformAdmin = false);

public sealed record PermissionDto(
    int MenuId,
    string MenuName,
    string MenuUrl,
    IReadOnlyList<string> Actions);

public static class SbxClaims
{
    public const string UserId = "sbx:userId";
    public const string TenantId = "sbx:tenantId";
    public const string IdTienda = "sbx:idTienda";
    public const string IsAdmin = "sbx:isAdmin";
    public const string IsPlatformAdmin = "sbx:platformAdmin";
    public const string PermissionPrefix = "sbx:perm:";

    public static string MenuPermission(string menuUrl, string action)
        => $"{PermissionPrefix}{MenuPermissionKey(menuUrl, action)}";

    public static string MenuPermissionKey(string menuUrl, string action)
        => $"{NormalizeMenu(menuUrl)}:{action}";

    public static string NormalizeMenu(string menuUrl)
        => menuUrl.Trim().Trim('/').ToLowerInvariant();
}
