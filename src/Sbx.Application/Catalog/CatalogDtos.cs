using Sbx.Application.Inventory;

namespace Sbx.Application.Catalog;

public static class ProductTypes
{
    public const string Individual = "Individual";
    public const string Grupo = "Grupo";
    public const string Paquete = "Paquete";

    public static readonly string[] All = [Individual, Grupo, Paquete];
}

public sealed record ProductLookupOption(
    int Id,
    string Name);

public sealed record ProductUnitOption(
    int Id,
    string Name,
    bool IsWeight);

public sealed record ProductFormOptions(
    IReadOnlyList<ProductLookupOption> Categories,
    IReadOnlyList<ProductLookupOption> Brands,
    IReadOnlyList<ProductUnitOption> Units,
    IReadOnlyList<ProductLookupOption> Tributes);

public sealed record ProductListItem(
    int Id,
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    decimal BasePrice,
    decimal BaseCost,
    decimal TaxRate,
    bool IsInventoryTracked,
    decimal Stock,
    string SaleType = "UNIDAD",
    string? PrincipalPresentationName = null,
    decimal? PrincipalPrice = null,
    decimal PrincipalFactor = 1m,
    bool Activo = true,
    DateTime? DeletedAt = null)
{
    public decimal DisplayPrice => PrincipalPrice ?? BasePrice;

    public decimal StockPrincipalEquivalent
        => PrincipalFactor > 0m ? Stock / PrincipalFactor : Stock;
}

public sealed record ProductSearchPage(
    IReadOnlyList<ProductListItem> Items,
    int TotalCount);

public enum ProductScanSource
{
    Barcode,
    Sku,
    Id
}

[Flags]
public enum ProductScanField
{
    None = 0,
    Barcode = 1,
    Sku = 2,
    Id = 4,
    All = Barcode | Sku | Id
}

public sealed record ProductBarcodeMatchDto(
    ProductListItem Product,
    ProductPresentationDto? Presentation,
    string Barcode,
    bool IsAmbiguous = false,
    ProductScanSource Source = ProductScanSource.Barcode);

public sealed record ProductDetailsDto(
    int Id,
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    decimal BaseCost,
    decimal BasePrice,
    decimal TaxRate,
    bool IsInventoryTracked,
    int? IdCategory,
    int? IdBrand,
    int? IdUnit,
    int? IdTribute,
    DateTime? CreationDate,
    DateTime? UpdateDate,
    int? IdUserAction,
    bool Activo,
    DateTime? DeletedAt,
    string SaleType = "UNIDAD",
    decimal StockMinimo = 0m,
    decimal StockMaximo = 0m);

public record ProductWriteRequest(
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    decimal BaseCost,
    decimal BasePrice,
    decimal TaxRate,
    bool IsInventoryTracked,
    int? IdCategory,
    int? IdBrand,
    int? IdUnit,
    int? IdTribute,
    string SaleType = "UNIDAD",
    decimal StockMinimo = 0m,
    decimal StockMaximo = 0m);

public sealed record ProductLotDto(
    string Lot,
    DateOnly Expiration,
    decimal Quantity,
    decimal Cost);

public sealed record ProductEditorResult(
    ProductWriteRequest Product,
    ProductStockMovement? Movement,
    IReadOnlyList<ProductPresentationNodeDraft>? Presentations = null,
    ProductInitialStockDraft? InitialStock = null,
    decimal? PrincipalPrice = null,
    IReadOnlyList<ProductPackageComponentDraft>? PackageComponents = null);

public sealed record ProductPresentationNodeDraft(
    string Key,
    string? ParentKey,
    int? Id,
    string Name,
    decimal? QuantityInParent,
    decimal Price,
    string? Barcode,
    bool AllowsDecimal,
    bool EsBase,
    bool EsPrincipal,
    int Order = 0,
    string? InternalCode = null,
    decimal? PromotionalPrice = null,
    DateTime? PromotionStart = null,
    DateTime? PromotionEnd = null);

public sealed record ProductInitialStockDraft(
    int PresentationIndex,
    decimal Quantity,
    string? Lot,
    DateOnly? Expiration);

public sealed record CreateProductRequest(
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    decimal BaseCost,
    decimal BasePrice,
    decimal TaxRate,
    bool IsInventoryTracked,
    int? IdCategory,
    int? IdBrand,
    int? IdUnit,
    int? IdTribute,
    string SaleType = "UNIDAD",
    decimal StockMinimo = 0m,
    decimal StockMaximo = 0m)
    : ProductWriteRequest(
        Sku,
        Barcode,
        Name,
        TipoProducto,
        BaseCost,
        BasePrice,
        TaxRate,
        IsInventoryTracked,
        IdCategory,
        IdBrand,
        IdUnit,
        IdTribute,
        SaleType,
        StockMinimo,
        StockMaximo);

public sealed record UpdateProductRequest(
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    decimal BaseCost,
    decimal BasePrice,
    decimal TaxRate,
    bool IsInventoryTracked,
    int? IdCategory,
    int? IdBrand,
    int? IdUnit,
    int? IdTribute,
    string SaleType = "UNIDAD",
    decimal StockMinimo = 0m,
    decimal StockMaximo = 0m)
    : ProductWriteRequest(
        Sku,
        Barcode,
        Name,
        TipoProducto,
        BaseCost,
        BasePrice,
        TaxRate,
        IsInventoryTracked,
        IdCategory,
        IdBrand,
        IdUnit,
        IdTribute,
        SaleType,
        StockMinimo,
        StockMaximo);

public sealed record PricingData(
    decimal? CustomerPrice,
    decimal? ListPrice,
    DateOnly? ListStartDate,
    DateOnly? ListEndDate,
    decimal? PromotionPercent,
    DateOnly? PromotionEndDate);
