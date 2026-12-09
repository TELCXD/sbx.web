using System.Globalization;
using ClosedXML.Excel;

namespace Sbx.Application.Reports;

public sealed class ClosedXmlProfitLossExporter : IProfitLossExcelExporter
{
    private const string HeaderColor = "#EEEEEE";
    private const string MoneyFormat = "#,##0.00";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public byte[] Generate(ProfitLossExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSummarySheet(workbook, model);
        AddSalesGroupsSheet(workbook, "Ventas por vendedor", "Vendedor", model.Result.Sales.BySeller);
        AddSalesGroupsSheet(workbook, "Ventas por método", "Método", model.Result.Sales.ByPaymentMethod);
        AddExpenseGroupsSheet(workbook, model);
        AddExpenseMonthsSheet(workbook, model);
        AddTrendSheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, ProfitLossExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;
        ws.Cell(row, 1).Value = "Ganancias y pérdidas";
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
        ApplyHeader(ws, row, ["Concepto", "Valor"]);
        row++;
        var summary = model.Result.Summary;
        AddMoneyRow(ws, ref row, "Total facturado", summary.TotalBilled);
        AddMoneyRow(ws, ref row, "Ventas netas sin IVA", summary.NetSales);
        AddMoneyRow(ws, ref row, "IVA generado", summary.Tax);
        AddMoneyRow(ws, ref row, "Costo de ventas", summary.Cost);
        AddMoneyRow(ws, ref row, "Utilidad bruta", summary.GrossProfit);
        AddMoneyRow(ws, ref row, "Gastos", summary.Expenses);
        AddMoneyRow(ws, ref row, "Utilidad neta", summary.NetProfit);
        AddPercentRow(ws, ref row, "Margen bruto", summary.GrossMargin);
        AddPercentRow(ws, ref row, "Margen neto", summary.NetMargin);
        AddRow(ws, ref row, "Cantidad de ventas", summary.SaleCount.ToString("N0", Culture));

        ws.Columns().AdjustToContents();
    }

    private static void AddSalesGroupsSheet(
        XLWorkbook workbook,
        string sheetName,
        string label,
        IReadOnlyList<SalesReportGroupItem> items)
    {
        var ws = workbook.Worksheets.Add(sheetName);
        ApplyHeader(ws, 1, [label, "Ventas", "Cantidad", "Total"]);
        var row = 2;
        foreach (var item in items)
        {
            ws.Cell(row, 1).Value = item.Label;
            ws.Cell(row, 2).Value = item.SaleCount;
            ws.Cell(row, 3).Value = (double)item.Quantity;
            ws.Cell(row, 3).Style.NumberFormat.Format = "#,##0.####";
            ws.Cell(row, 4).Value = (double)item.Total;
            ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddExpenseGroupsSheet(XLWorkbook workbook, ProfitLossExportModel model)
    {
        var ws = workbook.Worksheets.Add("Gastos por categoría");
        ApplyHeader(ws, 1, ["Categoría", "Cantidad", "Total", "Participación %"]);
        var row = 2;
        foreach (var item in model.Result.Expenses.ByCategory)
        {
            ws.Cell(row, 1).Value = item.Label;
            ws.Cell(row, 2).Value = item.Count;
            ws.Cell(row, 3).Value = (double)item.Total;
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 4).Value = (double)item.Participation;
            ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddExpenseMonthsSheet(XLWorkbook workbook, ProfitLossExportModel model)
    {
        var ws = workbook.Worksheets.Add("Gastos por mes");
        ApplyHeader(ws, 1, ["Mes", "Cantidad", "Total"]);
        var row = 2;
        foreach (var item in model.Result.Expenses.ByMonth)
        {
            ws.Cell(row, 1).Value = item.Period.ToString("MM/yyyy", Culture);
            ws.Cell(row, 2).Value = item.Count;
            ws.Cell(row, 3).Value = (double)item.Total;
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddTrendSheet(XLWorkbook workbook, ProfitLossExportModel model)
    {
        var ws = workbook.Worksheets.Add("Tendencia ventas");
        ApplyHeader(ws, 1, ["Período", "Ventas", "Cantidad"]);
        var row = 2;
        foreach (var item in model.Result.Sales.Trend)
        {
            ws.Cell(row, 1).Value = item.Period.ToString("MM/yyyy", Culture);
            ws.Cell(row, 2).Value = (double)item.Total;
            ws.Cell(row, 2).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 3).Value = item.SaleCount;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddMoneyRow(IXLWorksheet ws, ref int row, string label, decimal value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = (double)value;
        ws.Cell(row, 2).Style.NumberFormat.Format = MoneyFormat;
        row++;
    }

    private static void AddPercentRow(IXLWorksheet ws, ref int row, string label, decimal value)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = (double)value;
        ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00";
        row++;
    }

    private static void AddRow(IXLWorksheet ws, ref int row, string label, string value)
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
}
