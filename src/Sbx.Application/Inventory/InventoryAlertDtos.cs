namespace Sbx.Application.Inventory;

public enum InventoryAlertType
{
    All,
    OutOfStock,
    LowStock,
    OverStock,
    ExpiringSoon,
    Expired
}

public static class InventoryAlertStatuses
{
    public const string OutOfStock = "SIN_STOCK";
    public const string LowStock = "BAJO_MINIMO";
    public const string OverStock = "SOBRE_MAXIMO";
    public const string ExpiringSoon = "POR_VENCER";
    public const string Expired = "VENCIDO";
}

public sealed record InventoryAlertFilter(
    InventoryAlertType Type = InventoryAlertType.All,
    int DaysToExpire = 30,
    string? Term = null,
    int? IdProducto = null);

public sealed record InventoryAlertSummary(
    int OutOfStock,
    int LowStock,
    int OverStock,
    int ExpiringSoon,
    int Expired);

public sealed record StockAlertItem(
    int IdProducto,
    string? Sku,
    string Name,
    decimal Stock,
    decimal StockMinimo,
    decimal StockMaximo,
    string Status,
    string Barcode = "");

public sealed record ExpirationAlertItem(
    int IdProducto,
    string? Sku,
    string Name,
    string Lot,
    DateOnly Expiration,
    int DaysRemaining,
    decimal Quantity,
    string Status,
    string Barcode = "");

public sealed record InventoryAlertSnapshot(
    IReadOnlyList<StockAlertItem> StockAlerts,
    IReadOnlyList<ExpirationAlertItem> ExpirationAlerts);

public sealed record InventoryAlertResult(
    InventoryAlertSummary Summary,
    IReadOnlyList<StockAlertItem> StockAlerts,
    IReadOnlyList<ExpirationAlertItem> ExpirationAlerts);
