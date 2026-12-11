using Sbx.Domain.Inventory;

namespace Sbx.Application.Inventory;

public enum StockMovementType
{
    Entrada,
    Salida
}

public sealed record ProductStockMovement(
    StockMovementType Tipo,
    decimal Cantidad,
    int? IdPresentacion = null,
    string? Lot = null,
    DateOnly? Expiration = null);

public sealed record StockMovementRequest(
    int IdTienda,
    int IdProducto,
    StockMovementType Tipo,
    decimal Cantidad,
    decimal CostoUnitario,
    string? Comentario,
    int? IdTipoEntrada = null,
    int? IdTipoSalida = null,
    int? IdProveedor = null,
    int? IdPresentacion = null,
    string? Lot = null,
    DateOnly? Expiration = null);

public sealed record StockOutputHeader(
    int IdTienda,
    int IdProducto,
    string? Comentario,
    int IdUserAction,
    IReadOnlyList<StockAllocation> Allocations,
    int? IdTipoSalida = null,
    int? IdProveedor = null,
    int? IdPresentacion = null,
    string? PresentationName = null,
    decimal FactorPresentacion = 1m,
    decimal CantidadPresentacion = 0m,
    string? NumFactura = null,
    string? OrdenCompra = null);

public sealed record StockReceiptLine(
    int IdProducto,
    string Lot,
    DateOnly Expiration,
    decimal Quantity,
    decimal Cost,
    decimal Discount,
    decimal Tax,
    int? IdPresentacion = null,
    string? PresentationName = null,
    decimal FactorPresentacion = 1m,
    decimal CantidadBase = 0m,
    decimal CantidadPresentacion = 0m)
{
    public static readonly DateOnly NoExpiration = InventoryDates.NoExpiration;
}

public sealed record StockReceiptHeader(
    int IdTienda,
    int IdTipoEntrada,
    int? IdProveedor,
    string? OrdenCompra,
    string? NumFactura,
    string? Comentario,
    int IdUserAction,
    IReadOnlyList<StockReceiptLine> Lines);

public sealed record SaleOutputLine(
    int IdProducto,
    StockAllocation Allocation,
    int? IdPresentacion = null,
    string? PresentationName = null,
    decimal FactorPresentacion = 1m,
    decimal CantidadPresentacion = 0m);

public sealed record SaleOutputHeader(
    int IdTienda,
    string NumeroVenta,
    int IdUserAction,
    DateTime CreationDate,
    IReadOnlyList<SaleOutputLine> Lines);

public sealed record InventoryMovementListItem(
    StockMovementType Tipo,
    int IdMovimiento,
    DateTime CreationDate,
    int IdProducto,
    string Producto,
    string? CodigoLote,
    DateOnly? FechaVencimiento,
    decimal Cantidad,
    decimal CostoUnitario,
    string? TipoDocumento,
    string? NumFactura,
    string? Comentario,
    string Usuario,
    string SupplierName = "",
    string? PresentationName = null,
    decimal FactorPresentacion = 1m,
    decimal CantidadPresentacion = 0m,
    decimal CantidadBase = 0m,
    string Barcode = "");

public sealed record InventoryMovementTypeOption(
    int Id,
    string Name);

public enum StockSummaryCategory
{
    SinConversion,
    ConConversion,
    Peso
}

public sealed record InventoryStockSummaryItem(
    int IdProducto,
    string? Sku,
    string ProductName,
    string SaleType,
    bool HasConversion,
    string UnitName,
    decimal Stock,
    string? PrincipalPresentationName,
    decimal PrincipalFactor,
    string? Barcode = null)
{
    public StockSummaryCategory Category
        => string.Equals(SaleType, "PESO", StringComparison.OrdinalIgnoreCase)
            ? StockSummaryCategory.Peso
            : HasConversion
                ? StockSummaryCategory.ConConversion
                : StockSummaryCategory.SinConversion;

    public decimal Equivalent
        => PrincipalFactor > 0m
            ? decimal.Round(Stock / PrincipalFactor, 4, MidpointRounding.AwayFromZero)
            : Stock;
}

public sealed record InventoryStockCategoryTotal(
    StockSummaryCategory Category,
    int ProductCount,
    decimal Total);

public sealed record InventoryStockUnitTotal(
    string UnitName,
    decimal Total);

public sealed record InventoryStockSummaryResult(
    IReadOnlyList<InventoryStockSummaryItem> Items,
    IReadOnlyList<InventoryStockCategoryTotal> CategoryTotals,
    IReadOnlyList<InventoryStockUnitTotal> UnitTotals,
    int ProductCount);
