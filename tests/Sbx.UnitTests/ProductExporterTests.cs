using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Catalog;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class ProductExporterTests
{
    [Fact]
    public void ProductExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlProductExporter().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Productos", names);
        Assert.Contains("Resumen", names);
    }

    [Fact]
    public void ProductPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfProductGenerator().Generate(CreateModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static ProductExportModel CreateModel()
    {
        var products = new List<ProductListItem>
        {
            new(
                1,
                "SKU-1",
                "BAR-1",
                "Producto A",
                "Individual",
                100m,
                50m,
                19m,
                true,
                10m,
                "UNIDAD",
                "Unidad",
                100m,
                1m,
                true),
            new(
                2,
                "SKU-2",
                "BAR-2",
                "Producto B",
                "Individual",
                200m,
                100m,
                19m,
                true,
                100m,
                "UNIDAD",
                "Caja",
                240m,
                20m,
                true),
            new(
                3,
                "SKU-3",
                null,
                "Producto C",
                "Individual",
                50m,
                20m,
                0m,
                false,
                5m,
                "PESO",
                "kilogramo",
                50m,
                1m,
                false)
        };

        return new ProductExportModel(
            products,
            CreateTienda(),
            [new ProductExportFilter("Búsqueda", "Todos")]);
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
