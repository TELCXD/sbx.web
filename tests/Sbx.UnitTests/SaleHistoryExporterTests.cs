using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class SaleHistoryExporterTests
{
    [Fact]
    public void SaleHistoryExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlSaleHistoryExporter().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Ventas", names);
        Assert.Contains("Resumen", names);
    }

    [Fact]
    public void SaleHistoryPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfSaleHistoryGenerator().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static SaleHistoryExportModel CreateModel()
    {
        var sales = new List<SaleListItem>
        {
            new(
                1,
                "FV1",
                new DateTime(2026, 12, 5, 10, 0, 0),
                "Cliente A",
                "Vendedor A",
                "Efectivo",
                "FACTURADA",
                100m,
                100m,
                "admin"),
            new(
                2,
                "FV2",
                new DateTime(2026, 12, 5, 11, 0, 0),
                "Cliente B",
                "Vendedor B",
                "Tarjeta",
                "FACTURADA",
                200m,
                150m,
                "cajero1")
        };

        return new SaleHistoryExportModel(
            sales,
            CreateTienda(),
            [new SaleHistoryExportFilter("Búsqueda", "Todas")]);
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
