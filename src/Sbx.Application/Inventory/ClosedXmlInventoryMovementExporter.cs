using ClosedXML.Excel;

namespace Sbx.Application.Inventory;

public sealed class ClosedXmlInventoryMovementExporter : IInventoryMovementExcelExporter
{
    private const string QuantityFormat = "#,##0.####";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(InventoryMovementExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Movimientos");
        var row = 1;

        ws.Cell(row, 1).Value = "Movimientos de inventario";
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
            "Fecha",
            "Tipo",
            "Documento",
            "Factura",
            "Producto",
            "Código de barras",
            "IdProducto",
            "Lote",
            "Vencimiento",
            "Cantidad presentación",
            "Presentación",
            "Cantidad base",
            "Tipo documento",
            "Proveedor",
            "Comentario",
            "Usuario"
        ];
        ApplyHeader(ws, row, headers);
        row++;

        foreach (var item in model.Movements)
        {
            var dateCell = ws.Cell(row, 1);
            dateCell.Value = item.CreationDate;
            dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

            ws.Cell(row, 2).Value = item.Tipo.ToString();
            ws.Cell(row, 3).Value = item.IdMovimiento;
            ws.Cell(row, 4).Value = item.NumFactura ?? string.Empty;
            ws.Cell(row, 5).Value = item.Producto;
            ws.Cell(row, 6).Value = item.Barcode;
            ws.Cell(row, 7).Value = item.IdProducto;
            ws.Cell(row, 8).Value = item.CodigoLote ?? string.Empty;

            if (item.FechaVencimiento is { } expiration)
            {
                var expirationCell = ws.Cell(row, 9);
                expirationCell.Value = expiration.ToDateTime(TimeOnly.MinValue);
                expirationCell.Style.DateFormat.Format = "dd/MM/yyyy";
            }

            var presentationQuantityCell = ws.Cell(row, 10);
            presentationQuantityCell.Value = (double)item.CantidadPresentacion;
            presentationQuantityCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 11).Value = item.PresentationName ?? string.Empty;

            var baseQuantityCell = ws.Cell(row, 12);
            baseQuantityCell.Value = (double)item.CantidadBase;
            baseQuantityCell.Style.NumberFormat.Format = QuantityFormat;

            ws.Cell(row, 13).Value = item.TipoDocumento ?? string.Empty;
            ws.Cell(row, 14).Value = item.SupplierName;
            ws.Cell(row, 15).Value = item.Comentario ?? string.Empty;
            ws.Cell(row, 16).Value = item.Usuario;
            row++;
        }

        if (model.Movements.Count == 0)
        {
            ws.Cell(row, 1).Value = "Sin datos para los filtros seleccionados.";
        }

        ws.SheetView.FreezeRows(headerRow);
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
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(row, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        }
    }
}
