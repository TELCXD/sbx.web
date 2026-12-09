namespace Sbx.Domain.Sales;

public sealed class Sale
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public int? IdCliente { get; init; }
    public int IdVendedor { get; init; }
    public int IdMetodoPago { get; init; }
    public string Prefijo { get; init; } = string.Empty;
    public long Consecutivo { get; init; }
    public string Estado { get; init; } = "FACTURADA";
    public int? IdAperturaCierreCaja { get; init; }
    public DateTime CreationDate { get; init; }
    public IReadOnlyList<SaleLine> Lines { get; init; } = Array.Empty<SaleLine>();
    public IReadOnlyList<SalePayment> Payments { get; init; } = Array.Empty<SalePayment>();

    public decimal Total => decimal.Round(Lines.Sum(line => line.Total), 2, MidpointRounding.AwayFromZero);
    public decimal Paid => decimal.Round(Payments.Sum(payment => payment.Amount), 2, MidpointRounding.AwayFromZero);
    public decimal Balance => decimal.Round(Total - Paid, 2, MidpointRounding.AwayFromZero);
}
