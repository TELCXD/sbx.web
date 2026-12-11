using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Inventory;

public sealed class QuestPdfKardexGenerator : IKardexPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfKardexGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(KardexExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(8).FontFamily("Lato"));

                page.Header().Element(header => ComposeHeader(header, model));

                page.Content().PaddingVertical(8).Column(col =>
                {
                    ComposeSummary(col, model.Result);
                    ComposeTable(col, model.Result);
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        });

        return document.GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, KardexExportModel model)
    {
        var tienda = model.Tienda;
        var result = model.Result;

        container.Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                if (tienda?.Logo is { Length: > 0 })
                {
                    col.Item().Height(45).Image(tienda.Logo).FitHeight();
                }
                else
                {
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Kardex")
                        .FontSize(16)
                        .SemiBold()
                        .FontColor(Colors.Blue.Medium);
                }

                if (!string.IsNullOrWhiteSpace(tienda?.NombreRazonSocial))
                {
                    col.Item().Text(tienda!.NombreRazonSocial!).SemiBold();
                }

                if (!string.IsNullOrWhiteSpace(tienda?.NumeroDocumento))
                {
                    col.Item().Text($"NIT: {tienda!.NumeroDocumento}");
                }
            });

            row.RelativeItem().AlignRight().Column(col =>
            {
                col.Item().Text("KARDEX DE PRODUCTO")
                    .FontSize(14)
                    .SemiBold()
                    .FontColor(Colors.Blue.Medium);
                col.Item().Text($"Generado: {DateTime.Now.ToString("g", Culture)}");
                col.Item().Text($"Producto: {result.ProductName}").SemiBold();

                if (!string.IsNullOrWhiteSpace(result.Sku))
                {
                    col.Item().Text($"SKU: {result.Sku}");
                }

                foreach (var filter in model.Filters)
                {
                    col.Item().Text($"{filter.Label}: {filter.Value}");
                }
            });
        });
    }

    private static void ComposeSummary(ColumnDescriptor col, InventoryKardexResult result)
    {
        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Stock actual", $"{Format(result.CurrentStock)} {result.UnitName}");
            Kpi(row, "Saldo inicial", Format(result.OpeningBalance));
            Kpi(row, "Entradas", Format(result.TotalEntries));
            Kpi(row, "Salidas", Format(result.TotalOutputs));
            Kpi(row, "Saldo final", Format(result.ClosingBalance));
            Kpi(row, "Últ. movimiento", result.LastMovementAt?.ToString("dd/MM/yyyy HH:mm", Culture) ?? "-");
        });

        if (result.Truncated)
        {
            col.Item().PaddingTop(4).Text(
                "Aviso: se muestran los últimos 5.000 movimientos. Los totales corresponden a todo el período.")
                .FontColor(Colors.Orange.Darken2);
        }
    }

    private static void Kpi(RowDescriptor row, string label, string value)
    {
        row.RelativeItem()
            .PaddingRight(4)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(5)
            .Column(col =>
            {
                col.Item().Text(label).FontSize(7).FontColor(Colors.Grey.Darken1);
                col.Item().Text(value).SemiBold().FontSize(9);
            });
    }

    private static void ComposeTable(ColumnDescriptor col, InventoryKardexResult result)
    {
        col.Item().PaddingTop(10).Text("Detalle de movimientos")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (result.Items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin movimientos para los filtros seleccionados.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(0.8f);
                columns.RelativeColumn(1.3f);
                columns.RelativeColumn(1.8f);
                columns.RelativeColumn(3.2f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.3f);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Fecha");
                header.Cell().Element(HeaderStyle).Text("Tipo");
                header.Cell().Element(HeaderStyle).Text("Documento");
                header.Cell().Element(HeaderStyle).Text("Tipo doc.");
                header.Cell().Element(HeaderStyle).Text("Descripción");
                header.Cell().Element(HeaderStyle).Text("Lote");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Entrada");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Salida");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Saldo");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Costo");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Valor costo");
                header.Cell().Element(HeaderStyle).Text("Usuario");
            });

            foreach (var item in result.Items)
            {
                table.Cell().Element(BodyStyle).Text(item.OccurredAt.ToString("g", Culture));
                table.Cell().Element(BodyStyle).Text(item.Tipo.ToString());
                table.Cell().Element(BodyStyle).Text(item.Documento);
                table.Cell().Element(BodyStyle).Text(item.TipoDocumento);
                table.Cell().Element(BodyStyle).Text(item.Descripcion);
                table.Cell().Element(BodyStyle).Text(item.Lot ?? "-");
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Entrada, item));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Salida, item));
                table.Cell().Element(BodyStyle).AlignRight().Text(Format(item.Saldo));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatMoney(item.CostoUnitario));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatMoney(item.Valor));
                table.Cell().Element(BodyStyle).Text(item.Usuario);
            }
        });
    }

    private static IContainer HeaderStyle(IContainer container)
        => container
            .DefaultTextStyle(x => x.SemiBold())
            .PaddingVertical(3)
            .BorderBottom(1)
            .BorderColor(Colors.Black);

    private static IContainer BodyStyle(IContainer container)
        => container
            .PaddingVertical(2)
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2);

    private static string FormatQuantity(decimal quantity, InventoryKardexItem item)
    {
        if (quantity <= 0m)
        {
            return "-";
        }

        return !string.IsNullOrWhiteSpace(item.PresentationName)
            ? $"{Format(item.CantidadPresentacion)} {item.PresentationName}"
            : Format(quantity);
    }

    private static string Format(decimal value) => value.ToString("0.####", Culture);

    private static string FormatMoney(decimal value) => value.ToString("N2", Culture);
}
