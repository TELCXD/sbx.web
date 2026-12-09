namespace Sbx.Domain.Sales;

public sealed class CreditNoteLine
{
    public int IdDetalleVenta { get; init; }
    public int IdProducto { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string Barcode { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal BaseQuantity { get; init; }
    public int? IdPresentacion { get; init; }
    public string PresentationName { get; init; } = string.Empty;
    public decimal FactorBase { get; init; } = 1m;
    public string UnitOfMeasure { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public decimal DiscountAmount { get; init; }
    public string TaxName { get; init; } = string.Empty;
    public decimal TaxAmount { get; init; }
    public DateOnly? Expiration { get; init; }
    public decimal Cost { get; init; }
    public int? IdPromocion { get; init; }
    public string NombrePromocion { get; init; } = string.Empty;
    public string TipoPromocion { get; init; } = string.Empty;
    public decimal? ValorPromocion { get; init; }
    public DateOnly? FinPromocion { get; init; }

    public decimal Total => decimal.Round(
        UnitPrice * Quantity - DiscountAmount + TaxAmount,
        2,
        MidpointRounding.AwayFromZero);
}
