namespace Sbx.Domain.Configuration;

public sealed class RangoNumeracion
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public int IdTipoDocumento { get; init; }
    public string Prefijo { get; init; } = string.Empty;
    public long NumeroDesde { get; init; }
    public long NumeroHasta { get; init; }
    public long Consecutivo { get; init; }
    public string NumeroResolucion { get; init; } = string.Empty;
    public string ClaveTecnica { get; init; } = string.Empty;
    public DateTime? FechaExpedicion { get; init; }
    public DateTime? FechaVencimiento { get; init; }
    public bool Vencido { get; init; }
    public bool Active { get; init; }
    public bool EnUso { get; init; }
    public bool DocElectronico { get; init; }
}
