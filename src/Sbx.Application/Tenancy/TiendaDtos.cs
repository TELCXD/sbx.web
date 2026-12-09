namespace Sbx.Application.Tenancy;

public sealed record TiendaLookupOption(
    int Id,
    string Name,
    int? ParentId = null);

public sealed record TiendaFormOptions(
    IReadOnlyList<TiendaLookupOption> IdentificationTypes,
    IReadOnlyList<TiendaLookupOption> TipoResponsabilidades,
    IReadOnlyList<TiendaLookupOption> ResponsabilidadesTributarias,
    IReadOnlyList<TiendaLookupOption> TipoContribuyentes,
    IReadOnlyList<TiendaLookupOption> Countries,
    IReadOnlyList<TiendaLookupOption> Departments,
    IReadOnlyList<TiendaLookupOption> Cities,
    IReadOnlyList<TiendaLookupOption> PostalCodes,
    IReadOnlyList<TiendaLookupOption> ActividadesEconomicas);

public sealed record TiendaDetailsDto(
    int IdTienda,
    int? IdIdentificationType,
    string? NumeroDocumento,
    string? NombreRazonSocial,
    int? IdTipoResponsabilidad,
    int? IdResponsabilidadTributaria,
    int? IdTipoContribuyente,
    string? CorreoDistribucion,
    string? Telefono,
    string? Direccion,
    int? IdCountry,
    int? IdDepartament,
    int? IdCity,
    int? IdCodigoPostal,
    int? IdActividadEconomica,
    byte[]? Logo,
    DateTime? UpdateDate);

public sealed record TiendaWriteRequest(
    int? IdIdentificationType,
    string? NumeroDocumento,
    string? NombreRazonSocial,
    int? IdTipoResponsabilidad,
    int? IdResponsabilidadTributaria,
    int? IdTipoContribuyente,
    string? CorreoDistribucion,
    string? Telefono,
    string? Direccion,
    int? IdCountry,
    int? IdDepartament,
    int? IdCity,
    int? IdCodigoPostal,
    int? IdActividadEconomica,
    byte[]? Logo);
