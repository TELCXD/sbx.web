using ClosedXML.Excel;

namespace Sbx.Application.Sales;

public sealed class ClosedXmlSaleHistoryDetailExporter : ISaleHistoryDetailExcelExporter
{
    private const string MoneyFormat = "#,##0.00";
    private const string QuantityFormat = "#,##0.####";
    private const string HeaderColor = "#EEEEEE";

    public byte[] Generate(SaleHistoryDetailExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var workbook = new XLWorkbook();
        AddSalesSheet(workbook, model);
        AddProductsSheet(workbook, model);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddSalesSheet(XLWorkbook workbook, SaleHistoryDetailExportModel model)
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
            ["Factura", "Fecha", "Cliente", "Vendedor", "Usuario", "Método", "Total", "Estado"]);
        row++;

        foreach (var item in model.Sales)
        {
            ws.Cell(row, 1).Value = item.Number;

            var dateCell = ws.Cell(row, 2);
            dateCell.Value = item.CreationDate;
            dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

            ws.Cell(row, 3).Value = item.ClientName;
            ws.Cell(row, 4).Value = item.SellerName;
            ws.Cell(row, 5).Value = item.UserActionName;
            ws.Cell(row, 6).Value = item.PaymentMethodName;

            var totalCell = ws.Cell(row, 7);
            totalCell.Value = (double)item.Total;
            totalCell.Style.NumberFormat.Format = MoneyFormat;

            ws.Cell(row, 8).Value = item.Estado;
            row++;
        }

        if (model.Sales.Count == 0)
        {
            ws.Cell(row, 1).Value = "No se encontraron ventas registradas.";
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
    }

    private static void AddProductsSheet(XLWorkbook workbook, SaleHistoryDetailExportModel model)
    {
        var ws = workbook.Worksheets.Add("Productos por factura");
        var row = 1;

        ws.Cell(row, 1).Value = "Productos por factura";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 16;
        row += 2;

        var headerRow = row;
        ApplyHeader(
            ws,
            row,
            [
                "Factura",
                "Fecha",
                "Cliente",
                "Producto",
                "SKU",
                "Código de barras",
                "Presentación",
                "Cantidad",
                "Precio",
                "Descuento",
                "Impuesto",
                "Total línea",
                "Lote",
                "Vencimiento",
                "Promoción"
            ]);
        row++;

        foreach (var sale in model.Sales)
        {
            foreach (var line in sale.Lines)
            {
                ws.Cell(row, 1).Value = sale.Number;

                var dateCell = ws.Cell(row, 2);
                dateCell.Value = sale.CreationDate;
                dateCell.Style.DateFormat.Format = "dd/MM/yyyy HH:mm";

                ws.Cell(row, 3).Value = sale.ClientName;
                ws.Cell(row, 4).Value = line.ProductName;
                ws.Cell(row, 5).Value = line.Sku;
                ws.Cell(row, 6).Value = line.Barcode;
                ws.Cell(row, 7).Value = line.PresentationName;

                var quantityCell = ws.Cell(row, 8);
                quantityCell.Value = (double)line.Quantity;
                quantityCell.Style.NumberFormat.Format = QuantityFormat;

                var priceCell = ws.Cell(row, 9);
                priceCell.Value = (double)line.UnitPrice;
                priceCell.Style.NumberFormat.Format = MoneyFormat;

                var discountCell = ws.Cell(row, 10);
                discountCell.Value = (double)line.DiscountAmount;
                discountCell.Style.NumberFormat.Format = MoneyFormat;

                var taxCell = ws.Cell(row, 11);
                taxCell.Value = (double)line.TaxAmount;
                taxCell.Style.NumberFormat.Format = MoneyFormat;

                var lineTotal = decimal.Round(
                    line.UnitPrice * line.Quantity - line.DiscountAmount + line.TaxAmount,
                    2,
                    MidpointRounding.AwayFromZero);
                var totalCell = ws.Cell(row, 12);
                totalCell.Value = (double)lineTotal;
                totalCell.Style.NumberFormat.Format = MoneyFormat;

                ws.Cell(row, 13).Value = line.Lot;

                if (line.Expiration is { } expiration)
                {
                    var expirationCell = ws.Cell(row, 14);
                    expirationCell.Value = expiration.ToDateTime(TimeOnly.MinValue);
                    expirationCell.Style.DateFormat.Format = "dd/MM/yyyy";
                }

                ws.Cell(row, 15).Value = line.NombrePromocion;
                row++;
            }
        }

        if (model.Sales.Sum(sale => sale.Lines.Count) == 0)
        {
            ws.Cell(row, 1).Value = "No se encontraron productos para las facturas seleccionadas.";
        }

        ws.SheetView.FreezeRows(headerRow);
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
}
