using System.Data;
using Dapper;
using Sbx.Application.Sales;

namespace Sbx.IntegrationTests;

public class SaleListItemMappingTests
{
    [Fact]
    public void SaleListItem_MapsColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("IdVenta", typeof(int));
        table.Columns.Add("Number", typeof(string));
        table.Columns.Add("CreationDate", typeof(DateTime));
        table.Columns.Add("ClientName", typeof(string));
        table.Columns.Add("SellerName", typeof(string));
        table.Columns.Add("PaymentMethodName", typeof(string));
        table.Columns.Add("Estado", typeof(string));
        table.Columns.Add("Total", typeof(decimal));
        table.Columns.Add("Paid", typeof(decimal));
        table.Columns.Add("UserActionName", typeof(string));
        table.Columns.Add("CreditedTotal", typeof(decimal));
        table.Rows.Add(
            1,
            "FV1",
            new DateTime(2026, 12, 5),
            "Cliente",
            "Vendedor",
            "Efectivo",
            "FACTURADA",
            100m,
            100m,
            "admin",
            25m);

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<SaleListItem>();

        Assert.True(reader.Read());
        var item = parser(reader);

        Assert.Equal(1, item.IdVenta);
        Assert.Equal("FV1", item.Number);
        Assert.Equal("Efectivo", item.PaymentMethodName);
        Assert.Equal("admin", item.UserActionName);
        Assert.Equal(25m, item.CreditedTotal);
    }
}
