namespace Sbx.Application.Clients;

public sealed record ClientLookupOption(
    int Id,
    string Name,
    int? ParentId = null);

public sealed record ClientFormOptions(
    IReadOnlyList<ClientLookupOption> IdentificationTypes,
    IReadOnlyList<ClientLookupOption> TipoClientes,
    IReadOnlyList<ClientLookupOption> TipoResponsabilidades,
    IReadOnlyList<ClientLookupOption> ResponsabilidadesTributarias,
    IReadOnlyList<ClientLookupOption> TipoContribuyentes,
    IReadOnlyList<ClientLookupOption> Countries,
    IReadOnlyList<ClientLookupOption> Departments,
    IReadOnlyList<ClientLookupOption> Cities);

public sealed record ClientRecordListItem(
    int IdCliente,
    string Document,
    string Name,
    string? Email,
    string? Phone,
    string CityName,
    string TipoClienteName,
    bool Active,
    bool IsDefault,
    DateTime? CreationDate);

public sealed record ClientDetailsDto(
    int IdCliente,
    int? IdIdentificationType,
    string Document,
    string Name,
    string? Address,
    string? Phone,
    string? Email,
    int? IdTipoCliente,
    bool Active,
    int? IdTipoResponsabilidad,
    int? IdResponsabilidadTributaria,
    int? IdTipoContribuyente,
    int? IdCountry,
    int? IdDepartament,
    int? IdCity,
    DateTime? CreationDate,
    DateTime? UpdateDate,
    bool IsDefault);

public sealed record ClientEditorResult(
    int IdCliente,
    string Document,
    string Name);

public sealed record ClientWriteRequest(
    int? IdIdentificationType,
    string NumeroDocumento,
    string NombreRazonSocial,
    string? Direccion,
    string? Telefono,
    string? Email,
    int? IdTipoCliente,
    bool Estado,
    int? IdTipoResponsabilidad,
    int? IdResponsabilidadTributaria,
    int? IdTipoContribuyente,
    int? IdCountry,
    int? IdDepartament,
    int? IdCity);
