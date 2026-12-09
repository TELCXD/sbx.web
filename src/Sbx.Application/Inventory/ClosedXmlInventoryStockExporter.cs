using System.Globalization;
using ClosedXML.Excel;

namespace Sbx.Application.Inventory;

public sealed class ClosedXmlInventoryStockExporter : IInventoryStockExcelExporter
{
    private const string QuantityFormat = "#,##0.####";
    private const string HeaderColor = "#EEEEEE";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public byte[] Generate(InventoryStockExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddStockSheet(workbook, model);
        AddTotalsSheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddStockSheet(XLWorkbook workbook, InventoryStockExportModel model)
    {
        var ws = workbook.Worksheets.Add("Stock total");
        var row = 1;

        ws.Cell(row, 1).Value = "Stock total";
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
        string[] headers =
        [
            "Producto",
            "SKU",
            "Código de barras",
            "Categoría",
            "Unidad",
            "Stock base",
            "Presentación",
            "Factor",
            "Equivalente",
            "Existencia total"
        ];
        ApplyHeader(ws, row, headers);
        row++;

        foreach (var item in model.Summary.Items)
        {
            ws.Cell(row, 1).Value = item.ProductName;
            ws.Cell(row, 2).Value = item.Sku ?? string.Empty;
            ws.Cell(row, 3).Value = item.Barcode ?? string.Empty;
            ws.Cell(row, 4).Value = CategoryLabel(item.Category);
            ws.Cell(row, 5).Value = item.UnitName;

            var stockCell = ws.Cell(row, 6);
            stockCell.Value = (double)item.Stock;
            stockCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 7).Value = item.PrincipalPresentationName ?? string.Empty;

            var factorCell = ws.Cell(row, 8);
            factorCell.Value = (double)item.PrincipalFactor;
            factorCell.Style.NumberFormat.Format = QuantityFormat;

            var equivalentCell = ws.Cell(row, 9);
            equivalentCell.Value = (double)item.Equivalent;
            equivalentCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 10).Value = FormatStockTotal(item);
            row++;
        }

        if (model.Summary.Items.Count == 0)
        {
            ws.Cell(row, 1).Value = "Sin datos para los filtros seleccionados.";
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    private static void AddTotalsSheet(XLWorkbook workbook, InventoryStockExportModel model)
    {
        var ws = workbook.Worksheets.Add("Totales");
        var row = 1;

        ws.Cell(row, 1).Value = "Totales por categoría";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Categoría", "Productos", "Total"]);
        row++;
        foreach (var total in model.Summary.CategoryTotals)
        {
            ws.Cell(row, 1).Value = CategoryLabel(total.Category);
            ws.Cell(row, 2).Value = total.ProductCount;
            var totalCell = ws.Cell(row, 3);
            totalCell.Value = (double)total.Total;
            totalCell.Style.NumberFormat.Format = QuantityFormat;
            row++;
        }

        row++;
        ws.Cell(row, 1).Value = "Totales por unidad";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Unidad", "Total"]);
        row++;
        foreach (var total in model.Summary.UnitTotals)
        {
            ws.Cell(row, 1).Value = total.UnitName;
            var totalCell = ws.Cell(row, 2);
            totalCell.Value = (double)total.Total;
            totalCell.Style.NumberFormat.Format = QuantityFormat;
            row++;
        }

        row++;
        ws.Cell(row, 1).Value = "Productos inventariables";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 2).Value = model.Summary.ProductCount;

        ws.Columns().AdjustToContents();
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

    private static string FormatStockTotal(InventoryStockSummaryItem item)
        => item.PrincipalFactor > 1m
           && !string.IsNullOrWhiteSpace(item.PrincipalPresentationName)
            ? $"{FormatQuantity(item.Equivalent)} {item.PrincipalPresentationName} ({FormatQuantity(item.Stock)} base)"
            : $"{FormatQuantity(item.Stock)} {item.UnitName}";

    private static string FormatQuantity(decimal value) => value.ToString("0.####", Culture);

    private static string CategoryLabel(StockSummaryCategory category)
        => category switch
        {
            StockSummaryCategory.SinConversion => "Sin conversión",
            StockSummaryCategory.ConConversion => "Con conversión",
            StockSummaryCategory.Peso => "Peso",
            _ => "-"
        };
}
