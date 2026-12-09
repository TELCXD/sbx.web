namespace Sbx.Domain.Tenancy;

public sealed class Tienda
{
    public int IdTienda { get; init; }
    public int TenantId { get; init; }
    public int? IdIdentificationType { get; init; }
    public string? NumeroDocumento { get; init; }
    public string? NombreRazonSocial { get; init; }
    public int? IdTipoResponsabilidad { get; init; }
    public int? IdResponsabilidadTributaria { get; init; }
    public int? IdTipoContribuyente { get; init; }
    public string? CorreoDistribucion { get; init; }
    public string? Telefono { get; init; }
    public string? Direccion { get; init; }
    public int? IdCountry { get; init; }
    public int? IdDepartament { get; init; }
    public int? IdCity { get; init; }
    public int? IdCodigoPostal { get; init; }
    public int? IdActividadEconomica { get; init; }
    public byte[]? Logo { get; init; }
    public DateTime? CreationDate { get; init; }
    public DateTime? UpdateDate { get; init; }
    public int? IdUserAction { get; init; }
}
