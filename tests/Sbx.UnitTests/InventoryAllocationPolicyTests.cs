using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class InventoryAllocationPolicyTests
{
    [Fact]
    public void Allocate_UsesEarliestExpirationFirst()
    {
        var lots = new[]
        {
            new StockLot("L2", new DateOnly(2026, 12, 31), 10, 20m),
            new StockLot("L1", new DateOnly(2026, 10, 31), 3, 18m)
        };

        var result = InventoryAllocationPolicy.Allocate(lots, 5);

        Assert.Equal(2, result.Count);
        Assert.Equal("L1", result[0].Lot);
        Assert.Equal(3, result[0].Quantity);
        Assert.Equal("L2", result[1].Lot);
        Assert.Equal(2, result[1].Quantity);
    }

    [Fact]
    public void Allocate_UsesNoExpirationLotsFirst()
    {
        var lots = new[]
        {
            new StockLot("V2027", new DateOnly(2027, 11, 29), 10, 18m),
            new StockLot("SIN-B", InventoryDates.NoExpiration, 5, 20m),
            new StockLot("SIN-A", InventoryDates.NoExpiration, 2, 19m)
        };

        var result = InventoryAllocationPolicy.Allocate(lots, 8);

        Assert.Equal(3, result.Count);
        Assert.Equal("SIN-A", result[0].Lot);
        Assert.Equal(InventoryDates.NoExpiration, result[0].Expiration);
        Assert.Equal(2, result[0].Quantity);
        Assert.Equal("SIN-B", result[1].Lot);
        Assert.Equal(5, result[1].Quantity);
        Assert.Equal("V2027", result[2].Lot);
        Assert.Equal(1, result[2].Quantity);
    }

    [Fact]
    public void Allocate_ThrowsWhenStockIsInsufficient()
    {
        var lots = new[] { new StockLot("L1", new DateOnly(2026, 10, 31), 2, 18m) };

        Assert.Throws<InvalidOperationException>(() => InventoryAllocationPolicy.Allocate(lots, 3));
    }

    [Fact]
    public void Allocate_UsesExistingZeroLotForShortageWhenAllowed()
    {
        var lots = new[]
        {
            new StockLot("L1", new DateOnly(2026, 10, 31), 2, 18m),
            new StockLot("L0", new DateOnly(2026, 11, 30), 0, 17m)
        };

        var result = InventoryAllocationPolicy.Allocate(lots, 5, allowShortage: true, shortageCost: 19m);

        Assert.Equal(2, result.Count);
        Assert.Equal("L1", result[0].Lot);
        Assert.Equal(2m, result[0].Quantity);
        Assert.Equal("L0", result[1].Lot);
        Assert.Equal(3m, result[1].Quantity);
        Assert.Equal(17m, result[1].Cost);
    }

    [Fact]
    public void Allocate_UsesNoExpirationFallbackWhenNoLotExists()
    {
        var result = InventoryAllocationPolicy.Allocate([], 4, allowShortage: true, shortageCost: 12m);

        var allocation = Assert.Single(result);
        Assert.Equal("N/A", allocation.Lot);
        Assert.Equal(InventoryDates.NoExpiration, allocation.Expiration);
        Assert.Equal(4m, allocation.Quantity);
        Assert.Equal(12m, allocation.Cost);
    }
}
