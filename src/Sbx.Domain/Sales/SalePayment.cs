namespace Sbx.Domain.Sales;

public sealed class SalePayment
{
    public int IdMetodoPago { get; init; }
    public int IdBanco { get; init; }
    public decimal Amount { get; init; }
    public decimal Received { get; init; }
    public string? Reference { get; init; }
    public int? IdSeparadoAbono { get; init; }
}
