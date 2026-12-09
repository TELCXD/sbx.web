namespace Sbx.Application.Platform;

public sealed record TenantAdminListItem(
    int TenantId,
    string Nombre,
    bool Activo,
    string? CorreoContacto,
    string? Telefono,
    string? Plan,
    int StoreCount,
    int UserCount,
    DateTime? CreationDate,
    DateTime? BloqueadoAt);

public sealed record TenantAdminDetailsDto(
    int TenantId,
    string Nombre,
    bool Activo,
    string? CorreoContacto,
    string? Telefono,
    string? Plan,
    string? Notas,
    int StoreCount,
    int UserCount,
    DateTime? CreationDate,
    DateTime? BloqueadoAt);

public sealed record TenantAdminRecordDto(
    int TenantId,
    string Nombre,
    bool Activo,
    string? CorreoContacto,
    string? Telefono,
    string? Plan,
    string? Notas,
    DateTime? CreationDate,
    DateTime? UpdateDate,
    DateTime? BloqueadoAt,
    string? BloqueadoPorNombre,
    string? CreadoPorNombre,
    IReadOnlyList<TenantAdminStoreDto> Stores,
    IReadOnlyList<TenantAdminUserDto> Users);

public sealed record TenantAdminStoreDto(
    int IdTienda,
    string NombreRazonSocial,
    string? NumeroDocumento,
    string? Telefono,
    string? CorreoDistribucion,
    string? Direccion);

public sealed record TenantAdminUserDto(
    int IdUser,
    string UserName,
    string NombreCompleto,
    string? Email,
    string? RoleName,
    bool Active);

public sealed record TenantProvisionRequest(
    string Nombre,
    string? CorreoContacto,
    string? Telefono,
    string? Plan,
    string? Notas,
    string StoreName,
    string? StoreDocument,
    string? StorePhone,
    string? StoreEmail,
    string? StoreAddress,
    string AdminUserName,
    string AdminEmail,
    string AdminFirstName,
    string AdminLastName,
    string AdminPassword);

public sealed record TenantUpdateRequest(
    string Nombre,
    string? CorreoContacto,
    string? Telefono,
    string? Plan,
    string? Notas);
