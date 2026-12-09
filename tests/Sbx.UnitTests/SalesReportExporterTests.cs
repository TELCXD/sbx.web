using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Reports;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class SalesReportExporterTests
{
    [Fact]
    public void Excel_GeneratesWorkbookWithExpectedSheets()
    {
        var exporter = new ClosedXmlSalesReportExporter();

        var bytes = exporter.Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Resumen", names);
        Assert.Contains("Usuarios", names);
        Assert.Contains("Top productos", names);
        Assert.Contains("Métodos de pago", names);
        Assert.Contains("Vendedores", names);
        Assert.Contains("Tendencia", names);
    }

    [Fact]
    public void Pdf_GeneratesPdf()
    {
        var exporter = new QuestPdfSalesReportGenerator();

        var bytes = exporter.Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Pdf_WithManyRowsAndPeriods_GeneratesPdf()
    {
        var exporter = new QuestPdfSalesReportGenerator();
        var model = CreateModel();
        var groups = Enumerable.Range(1, 25)
            .Select(index => new SalesReportGroupItem(
                index.ToString(),
                $"Usuario con nombre largo número {index}",
                100m + index,
                1,
                2m,
                100m / 25m))
            .ToList();
        var trend = Enumerable.Range(0, 40)
            .Select(index => new SalesReportTrendPoint(
                new DateOnly(2026, 1, 1).AddDays(index),
                50m + index,
                1))
            .ToList();
        var report = model.Report with
        {
            ByUser = groups,
            BySeller = groups,
            ByPaymentMethod = groups.Take(6).ToList(),
            TopProducts = groups.Take(10).ToList(),
            Trend = trend
        };

        var bytes = exporter.Generate(model with { Report = report });

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static SalesReportExportModel CreateModel()
    {
        var report = new SalesReportResult(
            new SalesReportSummary(
                SaleCount: 2,
                Total: 150m,
                Subtotal: 150m,
                Tax: 0m,
                Paid: 100m,
                Balance: 50m,
                AverageTicket: 75m,
                Items: 5m,
                Cost: 50m,
                EstimatedProfit: 100m),
            [
                new SalesReportTrendPoint(new DateOnly(2026, 12, 1), 100m, 1),
                new SalesReportTrendPoint(new DateOnly(2026, 12, 2), 50m, 1)
            ],
            [
                new SalesReportGroupItem("1", "Vendedor A", 100m, 1, 3m, 66.67m),
                new SalesReportGroupItem("2", "Vendedor B", 50m, 1, 2m, 33.33m)
            ],
            [
                new SalesReportGroupItem("1", "Efectivo", 100m, 1, 0m, 66.67m)
            ],
            [
                new SalesReportGroupItem("1", "Producto A", 90m, 1, 3m, 60m),
                new SalesReportGroupItem("2", "Producto B", 60m, 1, 2m, 40m)
            ],
            [
                new SalesReportGroupItem("1", "Usuario A", 100m, 1, 3m, 66.67m),
                new SalesReportGroupItem("2", "Usuario B", 50m, 1, 2m, 33.33m)
            ]);

        var filter = new SalesReportFilter(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 2),
            GroupBy: SalesReportGroupBy.Day);

        var tienda = new TiendaDetailsDto(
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

        return new SalesReportExportModel(
            report,
            filter,
            tienda,
            [
                new SalesReportExportFilter("Desde", "01/12/2026"),
                new SalesReportExportFilter("Hasta", "02/12/2026")
            ]);
    }
}
