namespace Sbx.Application.Configuration;

public sealed record LookupOption(int Id, string Name);

public sealed record ConfigurationFormOptions(
    IReadOnlyList<LookupOption> Roles,
    IReadOnlyList<LookupOption> Profiles,
    IReadOnlyList<LookupOption> Tiendas,
    IReadOnlyList<LookupOption> TiposDocumento,
    int? DefaultRoleId = null,
    int? DefaultProfileId = null,
    int? DefaultStoreId = null);

public sealed record RangoNumeracionItem(
    int Id,
    int IdTienda,
    string TiendaNombre,
    int IdTipoDocumento,
    string TipoDocumentoNombre,
    string Prefijo,
    long NumeroDesde,
    long NumeroHasta,
    long Consecutivo,
    string NumeroResolucion,
    string ClaveTecnica,
    DateTime? FechaExpedicion,
    DateTime? FechaVencimiento,
    bool Vencido,
    bool Active,
    bool EnUso,
    bool DocElectronico);

public sealed record RangoNumeracionWriteRequest(
    int IdTienda,
    int IdTipoDocumento,
    string Prefijo,
    long NumeroDesde,
    long NumeroHasta,
    string NumeroResolucion,
    string ClaveTecnica,
    DateTime? FechaExpedicion,
    DateTime? FechaVencimiento,
    bool Vencido,
    bool Active,
    bool EnUso,
    bool DocElectronico);

public sealed record PaymentMethodSettingItem(
    int IdMetodoPago,
    string Code,
    string Name,
    bool AllowsChange,
    bool RequiresReference,
    bool Active);

public sealed record ParametroItem(int Id, string Nombre, string Value);

public sealed record ParametroWriteRequest(string Nombre, string Value);

public sealed record UsuarioItem(
    int Id,
    string UserName,
    string FirstName,
    string LastName,
    string? Email,
    int? IdRole,
    string? RoleName,
    int IdTienda,
    string? TiendaNombre,
    bool Active)
{
    public string FullName => string.Join(' ', new[] { FirstName, LastName }
        .Where(part => !string.IsNullOrWhiteSpace(part)));
}

public sealed record UsuarioWriteRequest(
    int IdTienda,
    string UserName,
    string? Password,
    string FirstName,
    string LastName,
    string? Email,
    int? IdRole,
    bool Active);

public sealed record MenuPermissionItem(
    int MenuId,
    string MenuName,
    string MenuUrl,
    bool CanRead,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete);

public sealed record MenuPermissionWrite(
    int MenuId,
    bool CanRead,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete);

public sealed record PermissionWriteRequest(
    int IdUser,
    IReadOnlyList<MenuPermissionWrite> Permissions);

public sealed record RoleItem(
    int Id,
    string Name,
    int IdProfile,
    string ProfileName,
    bool IsAdministrator,
    bool Active,
    int UserCount);

public sealed record RoleWriteRequest(
    string Name,
    int IdProfile,
    bool Active);

public sealed record RolePermissionWriteRequest(
    int IdRole,
    IReadOnlyList<MenuPermissionWrite> Permissions);
