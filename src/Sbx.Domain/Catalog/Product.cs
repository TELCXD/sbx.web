namespace Sbx.Domain.Catalog;

public sealed class Product
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public string? Sku { get; init; }
    public string? Barcode { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal BaseCost { get; init; }
    public decimal BasePrice { get; init; }
    public decimal StockMinimo { get; init; }
    public decimal StockMaximo { get; init; }
    public bool IsInventoryTracked { get; init; }
    public decimal TaxRate { get; init; }
    public int? IdCategory { get; init; }
    public int? IdBrand { get; init; }
    public int? IdUnit { get; init; }
    public int? IdTribute { get; init; }
    public string? TipoProducto { get; init; }
    public string SaleType { get; init; } = "UNIDAD";
    public DateTime? CreationDate { get; init; }
    public DateTime? UpdateDate { get; init; }
    public int? IdUserAction { get; init; }
    public bool Activo { get; init; } = true;
    public DateTime? DeletedAt { get; init; }
}
