using Sbx.Application.Tenancy;

namespace Sbx.Application.Inventory;

public sealed record InventoryKardexItem(
    StockMovementType Tipo,
    int IdMovimiento,
    DateTime OccurredAt,
    string Documento,
    string TipoDocumento,
    string Descripcion,
    string? Lot,
    DateOnly? Expiration,
    decimal CantidadBase,
    decimal CantidadPresentacion,
    string? PresentationName,
    decimal FactorPresentacion,
    decimal CostoUnitario,
    string Usuario,
    string? Proveedor,
    decimal Entrada,
    decimal Salida,
    decimal Saldo)
{
    public decimal Valor => decimal.Round(
        CantidadBase * CostoUnitario,
        2,
        MidpointRounding.AwayFromZero);
}

public sealed record InventoryKardexResult(
    int IdProducto,
    string ProductName,
    string? Sku,
    string? Barcode,
    string UnitName,
    bool IsInventoryTracked,
    bool Activo,
    decimal CurrentStock,
    decimal OpeningBalance,
    decimal TotalEntries,
    decimal TotalOutputs,
    decimal ClosingBalance,
    DateTime? LastMovementAt,
    bool Truncated,
    IReadOnlyList<InventoryKardexItem> Items)
{
    public decimal Difference => decimal.Round(
        CurrentStock - ClosingBalance,
        4,
        MidpointRounding.AwayFromZero);
}

public sealed record KardexExportModel(
    InventoryKardexResult Result,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<InventoryExportFilter> Filters);
