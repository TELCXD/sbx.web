using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class InventoryAlertExporterTests
{
    [Fact]
    public void AlertExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlInventoryAlertExporter().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Resumen", names);
        Assert.Contains("Stock", names);
        Assert.Contains("Vencimientos", names);
    }

    [Fact]
    public void AlertPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfInventoryAlertGenerator().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static InventoryAlertExportModel CreateModel()
    {
        var result = new InventoryAlertResult(
            new InventoryAlertSummary(
                OutOfStock: 1,
                LowStock: 1,
                OverStock: 0,
                ExpiringSoon: 1,
                Expired: 0),
            [
                new StockAlertItem(
                    1,
                    "SKU-1",
                    "Producto A",
                    0m,
                    5m,
                    100m,
                    InventoryAlertStatuses.OutOfStock),
                new StockAlertItem(
                    2,
                    "SKU-2",
                    "Producto B",
                    3m,
                    5m,
                    100m,
                    InventoryAlertStatuses.LowStock)
            ],
            [
                new ExpirationAlertItem(
                    1,
                    "SKU-1",
                    "Producto A",
                    "LOTE-1",
                    new DateOnly(2026, 12, 20),
                    14,
                    5m,
                    InventoryAlertStatuses.ExpiringSoon)
            ]);

        return new InventoryAlertExportModel(
            result,
            CreateTienda(),
            [new InventoryExportFilter("Tipo de alerta", "Todas")]);
    }

    private static TiendaDetailsDto CreateTienda()
        => new(
            1,
            null,
            "123456789",
            "Tienda PR",
            null,
            null,
            null,
            null,
            "555-1234",
            "Calle 1",
            null,
            null,
            null,
            null,
            null,
            null,
            null);
}
