namespace Sbx.Domain.Inventory;

public static class InventoryAllocationPolicy
{
    public static IReadOnlyList<StockAllocation> Allocate(
        IEnumerable<StockLot> lots,
        decimal quantity,
        bool allowShortage = false,
        decimal shortageCost = 0m)
    {
        ArgumentNullException.ThrowIfNull(lots);

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "La cantidad debe ser mayor que cero.");
        }

        var allLots = lots as IReadOnlyList<StockLot> ?? lots.ToList();
        var remaining = quantity;
        var allocations = new List<StockAllocation>();

        foreach (var lot in allLots
                     .Where(lot => lot.Available > 0)
                     .OrderBy(lot => lot.Expiration == InventoryDates.NoExpiration ? 0 : 1)
                     .ThenBy(lot => lot.Expiration)
                     .ThenBy(lot => lot.Lot, StringComparer.OrdinalIgnoreCase))
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(lot.Available, remaining);
            allocations.Add(new StockAllocation(lot.Lot, lot.Expiration, take, lot.Cost));
            remaining -= take;
        }

        if (remaining > 0)
        {
            if (!allowShortage)
            {
                throw new InvalidOperationException("Stock insuficiente para la cantidad solicitada.");
            }

            var shortageLot = allLots
                                  .Where(lot => lot.Available <= 0 && lot.Lot != "N/A")
                                  .OrderBy(lot => lot.Expiration)
                                  .ThenBy(lot => lot.Lot, StringComparer.OrdinalIgnoreCase)
                                  .FirstOrDefault()
                              ?? allLots.FirstOrDefault(lot => lot.Available <= 0)
                              ?? new StockLot("N/A", InventoryDates.NoExpiration, 0m, shortageCost);

            allocations.Add(new StockAllocation(
                shortageLot.Lot,
                shortageLot.Expiration,
                remaining,
                shortageLot.Cost));
        }

        return allocations;
    }
}
