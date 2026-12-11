using ClosedXML.Excel;

namespace Sbx.Application.Inventory;

public sealed class ClosedXmlKardexExporter : IKardexExcelExporter
{
    private const string QuantityFormat = "#,##0.####";
    private const string MoneyFormat = "#,##0.00";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(KardexExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Kardex");
        var row = 1;

        ws.Cell(row, 1).Value = "Kardex de producto";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 16;
        row += 2;

        if (!string.IsNullOrWhiteSpace(model.Tienda?.NombreRazonSocial))
        {
            ws.Cell(row, 1).Value = "Tienda";
            ws.Cell(row, 2).Value = model.Tienda!.NombreRazonSocial!;
            row++;
        }

        ws.Cell(row, 1).Value = "Producto";
        ws.Cell(row, 2).Value = model.Result.ProductName;
        row++;
        ws.Cell(row, 1).Value = "SKU";
        ws.Cell(row, 2).Value = model.Result.Sku ?? string.Empty;
        row++;
        ws.Cell(row, 1).Value = "Código de barras";
        ws.Cell(row, 2).Value = model.Result.Barcode ?? string.Empty;
        row++;
        ws.Cell(row, 1).Value = "Unidad";
        ws.Cell(row, 2).Value = model.Result.UnitName;
        row++;
        ws.Cell(row, 1).Value = "Stock actual";
        ws.Cell(row, 2).Value = model.Result.CurrentStock;
        row++;
        ws.Cell(row, 1).Value = "Saldo inicial";
        ws.Cell(row, 2).Value = model.Result.OpeningBalance;
        row++;
        ws.Cell(row, 1).Value = "Total entradas";
        ws.Cell(row, 2).Value = model.Result.TotalEntries;
        row++;
        ws.Cell(row, 1).Value = "Total salidas";
        ws.Cell(row, 2).Value = model.Result.TotalOutputs;
        row++;
        ws.Cell(row, 1).Value = "Saldo final";
        ws.Cell(row, 2).Value = model.Result.ClosingBalance;
        row++;
        ws.Cell(row, 1).Value = "Último movimiento";
        ws.Cell(row, 2).Value = model.Result.LastMovementAt?.ToString("dd/MM/yyyy HH:mm") ?? "-";
        row++;

        foreach (var filter in model.Filters)
        {
            ws.Cell(row, 1).Value = filter.Label;
            ws.Cell(row, 2).Value = filter.Value;
            row++;
        }

        if (model.Result.Truncated)
        {
            ws.Cell(row, 1).Value = "Aviso";
            ws.Cell(row, 2).Value = "Se muestran los últimos 5.000 movimientos.";
            row++;
        }

        row++;
        string[] headers =
        [
            "Fecha",
            "Tipo",
            "Documento",
            "Tipo documento",
            "Descripción",
            "Lote",
            "Vencimiento",
            "Entrada",
            "Salida",
            "Saldo",
            "Presentación",
            "Cantidad presentación",
            "Costo unitario",
            "Valor costo",
            "Usuario"
        ];
        ApplyHeader(ws, row, headers);
        row++;

        foreach (var item in model.Result.Items)
        {
            var dateCell = ws.Cell(row, 1);
            dateCell.Value = item.OccurredAt;
            dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

            ws.Cell(row, 2).Value = item.Tipo.ToString();
            ws.Cell(row, 3).Value = item.Documento;
            ws.Cell(row, 4).Value = item.TipoDocumento;
            ws.Cell(row, 5).Value = item.Descripcion;
            ws.Cell(row, 6).Value = item.Lot ?? string.Empty;

            if (item.Expiration is { } expiration)
            {
                var expirationCell = ws.Cell(row, 7);
                expirationCell.Value = expiration.ToDateTime(TimeOnly.MinValue);
                expirationCell.Style.DateFormat.Format = "dd/MM/yyyy";
            }

            SetQuantity(ws.Cell(row, 8), item.Entrada);
            SetQuantity(ws.Cell(row, 9), item.Salida);
            SetQuantity(ws.Cell(row, 10), item.Saldo);
            ws.Cell(row, 11).Value = item.PresentationName ?? string.Empty;
            SetQuantity(ws.Cell(row, 12), item.CantidadPresentacion);
            SetMoney(ws.Cell(row, 13), item.CostoUnitario);
            SetMoney(ws.Cell(row, 14), item.Valor);
            ws.Cell(row, 15).Value = item.Usuario;

            row++;
        }

        ws.Columns().AdjustToContents();
        return Save(workbook);
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void ApplyHeader(IXLWorksheet ws, int row, IReadOnlyList<string> headers)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            var cell = ws.Cell(row, index + 1);
            cell.Value = headers[index];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        }
    }

    private static void SetQuantity(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = QuantityFormat;
    }

    private static void SetMoney(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = MoneyFormat;
    }
}
