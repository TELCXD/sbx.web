namespace Sbx.Domain.Sales;

public sealed class Quotation
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public int? IdCliente { get; init; }
    public int? IdVendedor { get; init; }
    public string Prefijo { get; init; } = string.Empty;
    public long Consecutivo { get; init; }
    public string Estado { get; init; } = "PENDIENTE";
    public int? IdVenta { get; init; }
    public int DiasVencimiento { get; init; }
    public DateTime CreationDate { get; init; }
    public DateTime? FechaVencimiento { get; init; }
    public DateTime? UpdateDate { get; init; }
    public int? IdUserAction { get; init; }
    public IReadOnlyList<QuotationLine> Lines { get; init; } = Array.Empty<QuotationLine>();

    public string Number => $"{Prefijo}{Consecutivo}";

    public decimal Total => decimal.Round(
        Lines.Sum(line => line.Total),
        2,
        MidpointRounding.AwayFromZero);
}
