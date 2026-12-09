using ClosedXML.Excel;

namespace Sbx.Application.Catalog;

public sealed class ClosedXmlProductExporter : IProductExcelExporter
{
    private const string MoneyFormat = "#,##0.00";
    private const string QuantityFormat = "#,##0.####";
    private const string TaxFormat = "0.##\"%\"";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(ProductExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddProductsSheet(workbook, model);
        AddSummarySheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddProductsSheet(XLWorkbook workbook, ProductExportModel model)
    {
        var ws = workbook.Worksheets.Add("Productos");
        var row = 1;

        ws.Cell(row, 1).Value = "Productos";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 16;
        row += 2;

        if (!string.IsNullOrWhiteSpace(model.Tienda?.NombreRazonSocial))
        {
            ws.Cell(row, 1).Value = "Tienda";
            ws.Cell(row, 2).Value = model.Tienda!.NombreRazonSocial!;
            row++;
        }

        foreach (var filter in model.Filters)
        {
            ws.Cell(row, 1).Value = filter.Label;
            ws.Cell(row, 2).Value = filter.Value;
            row++;
        }

        row++;
        var headerRow = row;
        ApplyHeader(
            ws,
            row,
            [
                "IdProducto",
                "SKU",
                "Código de barras",
                "Nombre",
                "Tipo",
                "Venta",
                "Precio",
                "Costo",
                "Impuesto",
                "Inventariable",
                "Stock base",
                "Presentación",
                "Factor",
                "Equivalente",
                "Estado"
            ]);
        row++;

        foreach (var item in model.Products)
        {
            ws.Cell(row, 1).Value = item.Id;
            ws.Cell(row, 2).Value = item.Sku ?? string.Empty;
            ws.Cell(row, 3).Value = item.Barcode ?? string.Empty;
            ws.Cell(row, 4).Value = item.Name;
            ws.Cell(row, 5).Value = item.TipoProducto ?? string.Empty;
            ws.Cell(row, 6).Value = SaleTypeLabel(item.SaleType);

            var priceCell = ws.Cell(row, 7);
            priceCell.Value = (double)item.DisplayPrice;
            priceCell.Style.NumberFormat.Format = MoneyFormat;

            var costCell = ws.Cell(row, 8);
            costCell.Value = (double)item.BaseCost;
            costCell.Style.NumberFormat.Format = MoneyFormat;

            var taxCell = ws.Cell(row, 9);
            taxCell.Value = (double)item.TaxRate;
            taxCell.Style.NumberFormat.Format = TaxFormat;

            ws.Cell(row, 10).Value = item.IsInventoryTracked ? "Sí" : "No";

            var stockCell = ws.Cell(row, 11);
            stockCell.Value = (double)item.Stock;
            stockCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 12).Value = item.PrincipalPresentationName ?? string.Empty;

            var factorCell = ws.Cell(row, 13);
            factorCell.Value = (double)item.PrincipalFactor;
            factorCell.Style.NumberFormat.Format = QuantityFormat;

            var equivalentCell = ws.Cell(row, 14);
            equivalentCell.Value = (double)item.StockPrincipalEquivalent;
            equivalentCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 15).Value = item.Activo ? "Activo" : "Eliminado";
            row++;
        }

        if (model.Products.Count == 0)
        {
            ws.Cell(row, 1).Value = "No se encontraron productos.";
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    private static void AddSummarySheet(XLWorkbook workbook, ProductExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;

        ws.Cell(row, 1).Value = "Resumen de productos";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Indicador", "Valor"]);
        row++;

        AddSummaryRow(ws, ref row, "Total productos", model.Products.Count);
        AddSummaryRow(ws, ref row, "Activos", model.Products.Count(item => item.Activo));
        AddSummaryRow(ws, ref row, "Eliminados", model.Products.Count(item => !item.Activo));
        AddSummaryRow(ws, ref row, "Inventariables", model.Products.Count(item => item.IsInventoryTracked));

        ws.Columns().AdjustToContents();
    }

    private static void AddSummaryRow(IXLWorksheet ws, ref int row, string label, int value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = value;
        row++;
    }

    private static void ApplyHeader(IXLWorksheet ws, int row, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(row, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        }
    }

    private static string SaleTypeLabel(string saleType)
        => string.Equals(saleType, "PESO", StringComparison.OrdinalIgnoreCase)
            ? "Peso"
            : "Unidad";
}
