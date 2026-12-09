using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Inventory;

public sealed class QuestPdfInventoryMovementGenerator : IInventoryMovementPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfInventoryMovementGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(InventoryMovementExportModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Lato"));

                page.Header().Element(header => ComposeHeader(header, model));

                page.Content().PaddingVertical(8).Column(col =>
                {
                    ComposeSummary(col, model.Movements);
                    ComposeTable(col, model.Movements);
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

    private static void ComposeHeader(IContainer container, InventoryMovementExportModel model)
    {
        var tienda = model.Tienda;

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
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Inventario")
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
                col.Item().Text("MOVIMIENTOS DE INVENTARIO")
                    .FontSize(14)
                    .SemiBold()
                    .FontColor(Colors.Blue.Medium);
                col.Item().Text($"Generado: {DateTime.Now.ToString("g", Culture)}");

                foreach (var filter in model.Filters)
                {
                    col.Item().Text($"{filter.Label}: {filter.Value}");
                }
            });
        });
    }

    private static void ComposeSummary(ColumnDescriptor col, IReadOnlyList<InventoryMovementListItem> movements)
    {
        var entries = movements.Count(item => item.Tipo == StockMovementType.Entrada);
        var exits = movements.Count(item => item.Tipo == StockMovementType.Salida);

        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Movimientos", movements.Count.ToString("N0", Culture));
            Kpi(row, "Entradas", entries.ToString("N0", Culture));
            Kpi(row, "Salidas", exits.ToString("N0", Culture));
        });
    }

    private static void Kpi(RowDescriptor row, string label, string value)
    {
        row.RelativeItem()
            .PaddingRight(6)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .Column(col =>
            {
                col.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
                col.Item().Text(value).SemiBold().FontSize(11);
            });
    }

    private static void ComposeTable(ColumnDescriptor col, IReadOnlyList<InventoryMovementListItem> movements)
    {
        col.Item().PaddingTop(12).Text("Detalle de movimientos")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (movements.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos para los filtros seleccionados.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn(1);
                columns.RelativeColumn(1);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(4);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Fecha");
                header.Cell().Element(HeaderStyle).Text("Tipo");
                header.Cell().Element(HeaderStyle).Text("Documento");
                header.Cell().Element(HeaderStyle).Text("Factura");
                header.Cell().Element(HeaderStyle).Text("Producto");
                header.Cell().Element(HeaderStyle).Text("Código de barras");
                header.Cell().Element(HeaderStyle).Text("Lote");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Cantidad");
                header.Cell().Element(HeaderStyle).Text("Usuario");
            });

            foreach (var item in movements)
            {
                table.Cell().Element(BodyStyle).Text(item.CreationDate.ToString("g", Culture));
                table.Cell().Element(BodyStyle).Text(item.Tipo.ToString());
                table.Cell().Element(BodyStyle).Text(item.IdMovimiento.ToString(Culture));
                table.Cell().Element(BodyStyle).Text(item.NumFactura ?? "-");
                table.Cell().Element(BodyStyle).Text(item.Producto);
                table.Cell().Element(BodyStyle).Text(string.IsNullOrWhiteSpace(item.Barcode) ? "-" : item.Barcode);
                table.Cell().Element(BodyStyle).Text(item.CodigoLote ?? "-");
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item));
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

    private static string FormatQuantity(InventoryMovementListItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.PresentationName))
        {
            return $"{Format(item.CantidadPresentacion)} {item.PresentationName} "
                   + $"({Format(item.CantidadBase)} base)";
        }

        return Format(item.CantidadBase);
    }

    private static string Format(decimal value) => value.ToString("0.####", Culture);
}
