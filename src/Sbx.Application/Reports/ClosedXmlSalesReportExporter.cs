using ClosedXML.Excel;

namespace Sbx.Application.Reports;

public sealed class ClosedXmlSalesReportExporter : ISalesReportExcelExporter
{
    private const string MoneyFormat = "#,##0.00";
    private const string QuantityFormat = "#,##0.####";
    private const string PercentFormat = "0.00\"%\"";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(SalesReportExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSummarySheet(workbook, model);
        AddRankingSheet(
            workbook,
            "Usuarios",
            "Usuario",
            model.Report.ByUser,
            showTicket: true,
            showQuantity: false);
        AddRankingSheet(
            workbook,
            "Top productos",
            "Producto",
            model.Report.TopProducts,
            showTicket: false,
            showQuantity: true);
        AddRankingSheet(
            workbook,
            "Métodos de pago",
            "Método de pago",
            model.Report.ByPaymentMethod,
            showTicket: false,
            showQuantity: false);
        AddRankingSheet(
            workbook,
            "Vendedores",
            "Vendedor",
            model.Report.BySeller,
            showTicket: true,
            showQuantity: false);
        AddTrendSheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, SalesReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;

        ws.Cell(row, 1).Value = "Reporte de ventas";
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
        ws.Cell(row, 1).Value = "Indicador";
        ws.Cell(row, 2).Value = "Valor";
        ws.Range(row, 1, row, 2).Style.Font.Bold = true;
        ws.Range(row, 1, row, 2).Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        row++;

        var summary = model.Report.Summary;
        AddKpiRow(ws, ref row, "Total vendido", (double)summary.Total, MoneyFormat);
        AddKpiRow(ws, ref row, "Ventas", summary.SaleCount, "N0");
        AddKpiRow(ws, ref row, "Ticket promedio", (double)summary.AverageTicket, MoneyFormat);
        AddKpiRow(ws, ref row, "Utilidad estimada", (double)summary.EstimatedProfit, MoneyFormat);
        AddKpiRow(ws, ref row, "Subtotal", (double)summary.Subtotal, MoneyFormat);
        AddKpiRow(ws, ref row, "Impuestos", (double)summary.Tax, MoneyFormat);
        AddKpiRow(ws, ref row, "Pagado", (double)summary.Paid, MoneyFormat);
        AddKpiRow(ws, ref row, "Saldo", (double)summary.Balance, MoneyFormat);
        AddKpiRow(ws, ref row, "Ítems", (double)summary.Items, QuantityFormat);

        ws.Columns().AdjustToContents();
    }

    private static void AddKpiRow(IXLWorksheet ws, ref int row, string label, double value, string format)
    {
        ws.Cell(row, 1).Value = label;
        var cell = ws.Cell(row, 2);
        cell.Value = value;
        cell.Style.NumberFormat.Format = format;
        row++;
    }

    private static void AddRankingSheet(
        XLWorkbook workbook,
        string sheetName,
        string labelHeader,
        IReadOnlyList<SalesReportGroupItem> items,
        bool showTicket,
        bool showQuantity)
    {
        var ws = workbook.Worksheets.Add(sheetName);

        var headers = new List<string> { labelHeader, "Ventas", "Total" };
        if (showQuantity)
        {
            headers.Add("Unidades");
        }

        if (showTicket)
        {
            headers.Add("Ticket promedio");
        }

        headers.Add("Participación");
        ApplyHeader(ws, headers);

        if (items.Count == 0)
        {
            ws.Cell(2, 1).Value = "Sin datos para el período seleccionado.";
            ws.Columns().AdjustToContents();
            return;
        }

        var row = 2;
        foreach (var item in items)
        {
            var col = 1;
            ws.Cell(row, col++).Value = item.Label;
            ws.Cell(row, col++).Value = item.SaleCount;

            var totalCell = ws.Cell(row, col++);
            totalCell.Value = (double)item.Total;
            totalCell.Style.NumberFormat.Format = MoneyFormat;

            if (showQuantity)
            {
                var quantityCell = ws.Cell(row, col++);
                quantityCell.Value = (double)item.Quantity;
                quantityCell.Style.NumberFormat.Format = QuantityFormat;
            }

            if (showTicket)
            {
                var average = item.SaleCount > 0
                    ? decimal.Round(item.Total / item.SaleCount, 2, MidpointRounding.AwayFromZero)
                    : 0m;
                var ticketCell = ws.Cell(row, col++);
                ticketCell.Value = (double)average;
                ticketCell.Style.NumberFormat.Format = MoneyFormat;
            }

            var participationCell = ws.Cell(row, col);
            participationCell.Value = (double)item.Participation;
            participationCell.Style.NumberFormat.Format = PercentFormat;

            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void AddTrendSheet(XLWorkbook workbook, SalesReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Tendencia");
        ApplyHeader(ws, ["Período", "Total", "Ventas"]);

        var row = 2;
        foreach (var point in model.Report.Trend)
        {
            var periodCell = ws.Cell(row, 1);
            periodCell.Value = point.Period.ToDateTime(TimeOnly.MinValue);
            periodCell.Style.DateFormat.Format = model.Filter.GroupBy == SalesReportGroupBy.Month
                ? "MM/yyyy"
                : "dd/MM/yyyy";

            var totalCell = ws.Cell(row, 2);
            totalCell.Value = (double)point.Total;
            totalCell.Style.NumberFormat.Format = MoneyFormat;

            ws.Cell(row, 3).Value = point.SaleCount;
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void ApplyHeader(IXLWorksheet ws, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        }
    }
}
