using ClosedXML.Excel;

namespace Sbx.Application.Sales;

public sealed class ClosedXmlSaleHistoryExporter : ISaleHistoryExcelExporter
{
    private const string MoneyFormat = "#,##0.00";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(SaleHistoryExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSalesSheet(workbook, model);
        AddSummarySheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSalesSheet(XLWorkbook workbook, SaleHistoryExportModel model)
    {
        var ws = workbook.Worksheets.Add("Ventas");
        var row = 1;

        ws.Cell(row, 1).Value = "Ventas registradas";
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
                "Fecha",
                "Número",
                "Cliente",
                "Vendedor",
                "Usuario",
                "Método",
                "Total",
                "Pagado",
                "Estado"
            ]);
        row++;

        foreach (var item in model.Sales)
        {
            var dateCell = ws.Cell(row, 1);
            dateCell.Value = item.CreationDate;
            dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

            ws.Cell(row, 2).Value = item.Number;
            ws.Cell(row, 3).Value = item.ClientName;
            ws.Cell(row, 4).Value = item.SellerName;
            ws.Cell(row, 5).Value = item.UserActionName;
            ws.Cell(row, 6).Value = item.PaymentMethodName;

            var totalCell = ws.Cell(row, 7);
            totalCell.Value = (double)item.Total;
            totalCell.Style.NumberFormat.Format = MoneyFormat;

            var paidCell = ws.Cell(row, 8);
            paidCell.Value = (double)item.Paid;
            paidCell.Style.NumberFormat.Format = MoneyFormat;

            ws.Cell(row, 9).Value = item.Estado;
            row++;
        }

        if (model.Sales.Count == 0)
        {
            ws.Cell(row, 1).Value = "No se encontraron ventas registradas.";
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    private static void AddSummarySheet(XLWorkbook workbook, SaleHistoryExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;

        ws.Cell(row, 1).Value = "Resumen de ventas";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Indicador", "Valor"]);
        row++;

        var total = model.Sales.Sum(item => item.Total);
        var paid = model.Sales.Sum(item => item.Paid);

        AddSummaryRow(ws, ref row, "Ventas", model.Sales.Count.ToString(), null);
        AddSummaryRow(ws, ref row, "Total vendido", total, MoneyFormat);
        AddSummaryRow(ws, ref row, "Pagado", paid, MoneyFormat);
        AddSummaryRow(ws, ref row, "Saldo", total - paid, MoneyFormat);

        ws.Columns().AdjustToContents();
    }

    private static void AddSummaryRow(
        IXLWorksheet ws,
        ref int row,
        string label,
        decimal value,
        string? format)
    {
        ws.Cell(row, 1).Value = label;
        var cell = ws.Cell(row, 2);
        cell.Value = (double)value;
        if (format is not null)
        {
            cell.Style.NumberFormat.Format = format;
        }

        row++;
    }

    private static void AddSummaryRow(
        IXLWorksheet ws,
        ref int row,
        string label,
        string value,
        string? format)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = value;
        if (format is not null)
        {
            ws.Cell(row, 2).Style.NumberFormat.Format = format;
        }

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
}
