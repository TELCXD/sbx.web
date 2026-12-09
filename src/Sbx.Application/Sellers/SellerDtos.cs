namespace Sbx.Application.Sellers;

public sealed record SellerLookupOption(
    int Id,
    string Name);

public sealed record SellerFormOptions(
    IReadOnlyList<SellerLookupOption> IdentificationTypes);

public sealed record SellerRecordListItem(
    int IdVendedor,
    string Document,
    string Name,
    string? Phone,
    string? Email,
    bool Active,
    DateTime? CreationDate);

public sealed record SellerDetailsDto(
    int IdVendedor,
    int? IdIdentificationType,
    string Document,
    string Name,
    string? Surname,
    string? Address,
    string? Phone,
    string? Email,
    bool Active,
    DateTime? CreationDate,
    DateTime? UpdateDate);

public sealed record SellerWriteRequest(
    int? IdIdentificationType,
    string NumeroDocumento,
    string Nombre,
    string? Apellido,
    string? Direccion,
    string? Telefono,
    string? Email,
    bool Estado);
