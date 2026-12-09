using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class InventoryExporterTests
{
    [Fact]
    public void StockExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlInventoryStockExporter().Generate(CreateStockModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Stock total", names);
        Assert.Contains("Totales", names);
    }

    [Fact]
    public void StockPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfInventoryStockGenerator().Generate(CreateStockModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void MovementExcel_GeneratesWorkbookWithExpectedSheet()
    {
        var bytes = new ClosedXmlInventoryMovementExporter().Generate(CreateMovementModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Movimientos", names);
    }

    [Fact]
    public void MovementPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfInventoryMovementGenerator().Generate(CreateMovementModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static InventoryStockExportModel CreateStockModel()
    {
        var items = new List<InventoryStockSummaryItem>
        {
            new(1, "SKU-1", "Producto A", "UNIDAD", false, "Unidad", 10m, "Unidad", 1m),
            new(2, "SKU-2", "Producto B", "UNIDAD", true, "Unidad", 100m, "Caja", 20m),
            new(3, "SKU-3", "Producto C", "PESO", false, "kilogramo", 5m, "kilogramo", 1m)
        };
        var summary = new InventoryStockSummaryResult(
            items,
            [
                new InventoryStockCategoryTotal(StockSummaryCategory.SinConversion, 1, 10m),
                new InventoryStockCategoryTotal(StockSummaryCategory.ConConversion, 1, 100m),
                new InventoryStockCategoryTotal(StockSummaryCategory.Peso, 1, 5m)
            ],
            [
                new InventoryStockUnitTotal("Unidad", 110m),
                new InventoryStockUnitTotal("kilogramo", 5m)
            ],
            items.Count);

        return new InventoryStockExportModel(
            summary,
            CreateTienda(),
            [new InventoryExportFilter("Producto", "Todos")]);
    }

    private static InventoryMovementExportModel CreateMovementModel()
    {
        var movements = new List<InventoryMovementListItem>
        {
            new(
                StockMovementType.Entrada,
                1,
                new DateTime(2026, 12, 5, 10, 30, 0),
                1,
                "Producto A",
                "LOTE-1",
                new DateOnly(2027, 1, 1),
                2m,
                100m,
                "Compra",
                "FV1",
                "Comentario",
                "admin",
                "Proveedor",
                "Caja",
                12m,
                2m,
                24m),
            new(
                StockMovementType.Salida,
                2,
                new DateTime(2026, 12, 5, 11, 0, 0),
                2,
                "Producto B",
                null,
                null,
                1m,
                0m,
                "Venta",
                "FV2",
                null,
                "cajero1")
        };

        return new InventoryMovementExportModel(
            movements,
            CreateTienda(),
            [new InventoryExportFilter("Tipo", "Todos")]);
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
