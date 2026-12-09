using System.Globalization;
using ClosedXML.Excel;

namespace Sbx.Application.Reports;

public sealed class ClosedXmlGastoReportExporter : IGastoReportExcelExporter
{
    private const string HeaderColor = "#EEEEEE";
    private const string MoneyFormat = "#,##0.00";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public byte[] Generate(GastoReportExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSummarySheet(workbook, model);
        AddGroupSheet(workbook, "Categorías", "Categoría", model.Result.ByCategory);
        AddGroupSheet(workbook, "Proveedores", "Proveedor", model.Result.BySupplier);
        AddSubcategoryDetailSheet(workbook, model);
        AddMonthSheet(workbook, model);
        AddDetailSheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSummarySheet(XLWorkbook workbook, GastoReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;
        ws.Cell(row, 1).Value = "Reporte de gastos";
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

        AddRow(ws, ref row, "Total gastos", model.Result.Summary.Total, true);
        AddRow(ws, ref row, "Cantidad", model.Result.Summary.Count);
        AddRow(ws, ref row, "Promedio", model.Result.Summary.Average, true);
        AddRow(ws, ref row, "Total anulado", model.Result.Summary.VoidedTotal, true);

        ws.Columns().AdjustToContents();
    }

    private static void AddGroupSheet(
        XLWorkbook workbook,
        string sheetName,
        string label,
        IReadOnlyList<GastoReportGroupItem> items)
    {
        var ws = workbook.Worksheets.Add(sheetName);
        ApplyHeader(ws, 1, [label, "Cantidad", "Total", "Participación %"]);
        var row = 2;
        foreach (var item in items)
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

    private static void AddSubcategoryDetailSheet(XLWorkbook workbook, GastoReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Detalle subcategoría");
        ApplyHeader(ws, 1, ["Categoría", "Subcategoría", "Detalle", "Cantidad", "Total", "Participación %"]);
        var row = 2;
        foreach (var item in model.Result.ByDetail)
        {
            ws.Cell(row, 1).Value = item.Category;
            ws.Cell(row, 2).Value = item.Subcategory;
            ws.Cell(row, 3).Value = item.Detail;
            ws.Cell(row, 4).Value = item.Count;
            ws.Cell(row, 5).Value = (double)item.Total;
            ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 6).Value = (double)item.Participation;
            ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddMonthSheet(XLWorkbook workbook, GastoReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Meses");
        ApplyHeader(ws, 1, ["Mes", "Cantidad", "Total"]);
        var row = 2;
        foreach (var item in model.Result.ByMonth)
        {
            ws.Cell(row, 1).Value = item.Period.ToString("MM/yyyy", Culture);
            ws.Cell(row, 2).Value = item.Count;
            ws.Cell(row, 3).Value = (double)item.Total;
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            row++;
        }

        ws.Columns().AdjustToContents();
    }

    private static void AddDetailSheet(XLWorkbook workbook, GastoReportExportModel model)
    {
        var ws = workbook.Worksheets.Add("Detalle");
        ApplyHeader(
            ws,
            1,
            ["Fecha", "Categoría", "Subcategoría", "Detalle", "Proveedor", "Referencia", "Estado", "Valor", "Usuario"]);
        var row = 2;
        foreach (var item in model.Result.Details)
        {
            ws.Cell(row, 1).Value = item.Fecha;
            ws.Cell(row, 1).Style.DateFormat.Format = "dd/MM/yyyy";
            ws.Cell(row, 2).Value = item.Category;
            ws.Cell(row, 3).Value = item.Subcategory;
            ws.Cell(row, 4).Value = item.Detail;
            ws.Cell(row, 5).Value = item.SupplierName ?? string.Empty;
            ws.Cell(row, 6).Value = item.Reference ?? string.Empty;
            ws.Cell(row, 7).Value = item.State;
            ws.Cell(row, 8).Value = (double)item.Amount;
            ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 9).Value = item.UserName;
            row++;
        }

        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
    }

    private static void AddRow(IXLWorksheet ws, ref int row, string label, decimal value, bool money = false)
    {
        ws.Cell(row, 1).Value = label;
        ws.Cell(row, 2).Value = (double)value;
        if (money)
        {
            ws.Cell(row, 2).Style.NumberFormat.Format = MoneyFormat;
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
