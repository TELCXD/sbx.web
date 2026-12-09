namespace Sbx.Application.Suppliers;

public sealed record SupplierLookupOption(
    int Id,
    string Name,
    int? ParentId = null);

public sealed record SupplierFormOptions(
    IReadOnlyList<SupplierLookupOption> IdentificationTypes,
    IReadOnlyList<SupplierLookupOption> TipoResponsabilidades,
    IReadOnlyList<SupplierLookupOption> ResponsabilidadesTributarias,
    IReadOnlyList<SupplierLookupOption> TipoContribuyentes,
    IReadOnlyList<SupplierLookupOption> Countries,
    IReadOnlyList<SupplierLookupOption> Departments,
    IReadOnlyList<SupplierLookupOption> Cities);

public sealed record SupplierRecordListItem(
    int IdProveedor,
    string Document,
    string Name,
    string? Email,
    string? Phone,
    string CityName,
    bool Active,
    bool IsDefault,
    DateTime? CreationDate);

public sealed record SupplierDetailsDto(
    int IdProveedor,
    int? IdIdentificationType,
    string Document,
    string Name,
    string? Address,
    string? Phone,
    string? Email,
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

public sealed record SupplierEditorResult(
    int IdProveedor,
    string Document,
    string Name);

public sealed record SupplierWriteRequest(
    int? IdIdentificationType,
    string NumeroDocumento,
    string NombreRazonSocial,
    string? Direccion,
    string? Telefono,
    string? Email,
    bool Estado,
    int? IdTipoResponsabilidad,
    int? IdResponsabilidadTributaria,
    int? IdTipoContribuyente,
    int? IdCountry,
    int? IdDepartament,
    int? IdCity);
