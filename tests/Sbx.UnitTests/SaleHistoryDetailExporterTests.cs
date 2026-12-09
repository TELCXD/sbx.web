using ClosedXML.Excel;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class SaleHistoryDetailExporterTests
{
    [Fact]
    public void SaleHistoryDetailExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlSaleHistoryDetailExporter().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Ventas", names);
        Assert.Contains("Productos por factura", names);
    }

    private static SaleHistoryDetailExportModel CreateModel()
    {
        var sale = new SaleHistoryDetailDto(
            1,
            "FV1",
            new DateTime(2026, 12, 5, 10, 0, 0),
            "Cliente A",
            "Vendedor A",
            "admin",
            "Efectivo",
            "FACTURADA",
            200m,
            [
                new SaleDetailLineDto(
                    1,
                    "SKU-1",
                    "BAR-1",
                    "Producto A",
                    2m,
                    100m,
                    50m,
                    0m,
                    0m,
                    "IVA",
                    new DateOnly(2027, 1, 1),
                    "LOTE-1"),
                new SaleDetailLineDto(
                    2,
                    "SKU-2",
                    "BAR-2",
                    "Producto B",
                    1m,
                    50m,
                    25m,
                    5m,
                    5m,
                    "IVA",
                    null,
                    "N/A")
            ]);

        return new SaleHistoryDetailExportModel(
            [sale],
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
