using System.Data;
using Dapper;
using Sbx.Application.CreditNotes;

namespace Sbx.IntegrationTests;

public class CreditNoteListItemMappingTests
{
    [Fact]
    public void CreditNoteListItem_MapsColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("IdNotaCredito", typeof(int));
        table.Columns.Add("Number", typeof(string));
        table.Columns.Add("IdVenta", typeof(int));
        table.Columns.Add("SaleNumber", typeof(string));
        table.Columns.Add("CreationDate", typeof(DateTime));
        table.Columns.Add("ClientName", typeof(string));
        table.Columns.Add("Motivo", typeof(string));
        table.Columns.Add("Estado", typeof(string));
        table.Columns.Add("EstadoDIAN", typeof(string));
        table.Columns.Add("UserName", typeof(string));
        table.Columns.Add("Total", typeof(decimal));
        table.Rows.Add(
            10,
            "N8",
            61,
            "FV55",
            new DateTime(2026, 12, 5),
            "Cliente",
            "Motivo",
            "REGISTRADA",
            "PENDIENTE EMITIR",
            "Ruben",
            100m);

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<CreditNoteListItem>();

        Assert.True(reader.Read());
        var item = parser(reader);

        Assert.Equal(10, item.IdNotaCredito);
        Assert.Equal("N8", item.Number);
        Assert.Equal("Ruben", item.UserName);
    }
}
