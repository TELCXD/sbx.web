using System.Data;
using Dapper;
using Sbx.Application.Inventory;

namespace Sbx.IntegrationTests;

public class InventoryStockSummaryMappingTests
{
    [Fact]
    public void InventoryStockSummaryItem_MapsColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("IdProducto", typeof(int));
        table.Columns.Add("Sku", typeof(string));
        table.Columns.Add("ProductName", typeof(string));
        table.Columns.Add("SaleType", typeof(string));
        table.Columns.Add("HasConversion", typeof(bool));
        table.Columns.Add("UnitName", typeof(string));
        table.Columns.Add("Stock", typeof(decimal));
        table.Columns.Add("PrincipalPresentationName", typeof(string));
        table.Columns.Add("PrincipalFactor", typeof(decimal));
        table.Columns.Add("Barcode", typeof(string));
        table.Rows.Add(
            37,
            "SKU-37",
            "Acetaminofen 500gm x20",
            "UNIDAD",
            true,
            "Unidad",
            100m,
            "Caja",
            20m,
            "7701234567890");

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<InventoryStockSummaryItem>();

        Assert.True(reader.Read());
        var item = parser(reader);

        Assert.Equal(37, item.IdProducto);
        Assert.Equal("Acetaminofen 500gm x20", item.ProductName);
        Assert.True(item.HasConversion);
        Assert.Equal(StockSummaryCategory.ConConversion, item.Category);
        Assert.Equal(5m, item.Equivalent);
    }
}
