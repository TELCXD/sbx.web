using ClosedXML.Excel;

namespace Sbx.Application.Clients;

public sealed class ClosedXmlClientExporter : IClientExcelExporter
{
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(ClientExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddClientsSheet(workbook, model);
        AddSummarySheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddClientsSheet(XLWorkbook workbook, ClientExportModel model)
    {
        var ws = workbook.Worksheets.Add("Clientes");
        var row = 1;

        ws.Cell(row, 1).Value = "Clientes";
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
                "Id",
                "Documento",
                "Nombre",
                "Email",
                "Teléfono",
                "Ciudad",
                "Tipo",
                "Estado",
                "Predeterminado",
                "Fecha de creación"
            ]);
        row++;

        foreach (var item in model.Clients)
        {
            ws.Cell(row, 1).Value = item.IdCliente;
            ws.Cell(row, 2).Value = item.Document;
            ws.Cell(row, 3).Value = item.Name;
            ws.Cell(row, 4).Value = item.Email ?? string.Empty;
            ws.Cell(row, 5).Value = item.Phone ?? string.Empty;
            ws.Cell(row, 6).Value = item.CityName;
            ws.Cell(row, 7).Value = item.TipoClienteName;
            ws.Cell(row, 8).Value = item.Active ? "Activo" : "Inactivo";
            ws.Cell(row, 9).Value = item.IsDefault ? "Sí" : "No";

            if (item.CreationDate is { } creationDate)
            {
                var dateCell = ws.Cell(row, 10);
                dateCell.Value = creationDate;
                dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            }

            row++;
        }

        if (model.Clients.Count == 0)
        {
            ws.Cell(row, 1).Value = "No se encontraron clientes.";
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    private static void AddSummarySheet(XLWorkbook workbook, ClientExportModel model)
    {
        var ws = workbook.Worksheets.Add("Resumen");
        var row = 1;

        ws.Cell(row, 1).Value = "Resumen de clientes";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row += 2;

        ApplyHeader(ws, row, ["Indicador", "Valor"]);
        row++;

        AddSummaryRow(ws, ref row, "Total clientes", model.Clients.Count);
        AddSummaryRow(ws, ref row, "Activos", model.Clients.Count(item => item.Active));
        AddSummaryRow(ws, ref row, "Inactivos", model.Clients.Count(item => !item.Active));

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
}
