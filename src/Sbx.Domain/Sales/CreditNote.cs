namespace Sbx.Domain.Sales;

public sealed class CreditNote
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public int IdVenta { get; init; }
    public string Prefijo { get; init; } = string.Empty;
    public long Consecutivo { get; init; }
    public string? Motivo { get; init; }
    public string Estado { get; init; } = "REGISTRADA";
    public string? EstadoDIAN { get; init; } = "PENDIENTE EMITIR";
    public DateTime CreationDate { get; init; }
    public int IdUserAction { get; init; }
    public int? IdAperturaCierreCaja { get; init; }
    public int? IdMetodoPago { get; init; }
    public IReadOnlyList<CreditNoteLine> Lines { get; init; } = Array.Empty<CreditNoteLine>();

    public string Number => $"{Prefijo}{Consecutivo}";

    public decimal Total => decimal.Round(
        Lines.Sum(line => line.Total),
        2,
        MidpointRounding.AwayFromZero);
}
