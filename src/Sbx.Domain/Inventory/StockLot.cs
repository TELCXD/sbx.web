namespace Sbx.Domain.Inventory;

public static class InventoryDates
{
    public static readonly DateOnly NoExpiration = new(2099, 12, 31);
}

public sealed record StockLot(
    string Lot,
    DateOnly Expiration,
    decimal Available,
    decimal Cost);

public sealed record StockAllocation(
    string Lot,
    DateOnly Expiration,
    decimal Quantity,
    decimal Cost);
