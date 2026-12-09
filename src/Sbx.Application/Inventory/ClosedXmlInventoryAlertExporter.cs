using ClosedXML.Excel;

namespace Sbx.Application.Inventory;

public sealed class ClosedXmlInventoryAlertExporter : IInventoryAlertExcelExporter
{
    private const string QuantityFormat = "#,##0.####";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(InventoryAlertExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSummarySheet(workbook, model);
        AddStockSheet(workbook, model.Result.StockAlerts);
        AddExpirationsSheet(workbook, model.Result.ExpirationAlerts);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, InventoryAlertExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;

        ws.Cell(row, 1).Value = "Alertas de inventario";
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
        ApplyHeader(ws, row, ["Alerta", "Cantidad"]);
        row++;

        var summary = model.Result.Summary;
        AddSummaryRow(ws, ref row, "Sin stock", summary.OutOfStock);
        AddSummaryRow(ws, ref row, "Bajo mínimo", summary.LowStock);
        AddSummaryRow(ws, ref row, "Sobre máximo", summary.OverStock);
        AddSummaryRow(ws, ref row, "Por vencer", summary.ExpiringSoon);
        AddSummaryRow(ws, ref row, "Vencidos", summary.Expired);

        ws.Columns().AdjustToContents();
    }

    private static void AddStockSheet(
        XLWorkbook workbook,
        IReadOnlyList<StockAlertItem> alerts)
    {
        var ws = workbook.Worksheets.Add("Stock");
        var row = 1;

        ws.Cell(row, 1).Value = "Alertas de stock";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Producto", "SKU", "Código de barras", "Stock", "Mínimo", "Máximo", "Estado"]);
        row++;

        foreach (var item in alerts)
        {
            ws.Cell(row, 1).Value = item.Name;
            ws.Cell(row, 2).Value = item.Sku ?? string.Empty;
            ws.Cell(row, 3).Value = item.Barcode;

            var stockCell = ws.Cell(row, 4);
            stockCell.Value = (double)item.Stock;
            stockCell.Style.NumberFormat.Format = QuantityFormat;

            var minCell = ws.Cell(row, 5);
            minCell.Value = (double)item.StockMinimo;
            minCell.Style.NumberFormat.Format = QuantityFormat;

            var maxCell = ws.Cell(row, 6);
            maxCell.Value = (double)item.StockMaximo;
            maxCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 7).Value = StatusLabel(item.Status);
            row++;
        }

        if (alerts.Count == 0)
        {
            ws.Cell(row, 1).Value = "Sin alertas de stock.";
        }

        ws.SheetView.FreezeRows(3);
        ws.Columns().AdjustToContents();
    }

    private static void AddExpirationsSheet(
        XLWorkbook workbook,
        IReadOnlyList<ExpirationAlertItem> alerts)
    {
        var ws = workbook.Worksheets.Add("Vencimientos");
        var row = 1;

        ws.Cell(row, 1).Value = "Alertas de vencimiento";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Producto", "SKU", "Código de barras", "Lote", "Vencimiento", "Días restantes", "Cantidad", "Estado"]);
        row++;

        foreach (var item in alerts)
        {
            ws.Cell(row, 1).Value = item.Name;
            ws.Cell(row, 2).Value = item.Sku ?? string.Empty;
            ws.Cell(row, 3).Value = item.Barcode;
            ws.Cell(row, 4).Value = item.Lot;

            var expirationCell = ws.Cell(row, 5);
            expirationCell.Value = item.Expiration.ToDateTime(TimeOnly.MinValue);
            expirationCell.Style.DateFormat.Format = "dd/MM/yyyy";

            ws.Cell(row, 6).Value = item.DaysRemaining;

            var quantityCell = ws.Cell(row, 7);
            quantityCell.Value = (double)item.Quantity;
            quantityCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 8).Value = StatusLabel(item.Status);
            row++;
        }

        if (alerts.Count == 0)
        {
            ws.Cell(row, 1).Value = "Sin alertas de vencimiento.";
        }

        ws.SheetView.FreezeRows(3);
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

    private static string StatusLabel(string status)
        => status switch
        {
            InventoryAlertStatuses.OutOfStock => "Sin stock",
            InventoryAlertStatuses.LowStock => "Bajo mínimo",
            InventoryAlertStatuses.OverStock => "Sobre máximo",
            InventoryAlertStatuses.ExpiringSoon => "Por vencer",
            InventoryAlertStatuses.Expired => "Vencido",
            _ => status
        };
}
