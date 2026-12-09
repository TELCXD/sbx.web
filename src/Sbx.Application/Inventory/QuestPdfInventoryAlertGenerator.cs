using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Inventory;

public sealed class QuestPdfInventoryAlertGenerator : IInventoryAlertPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfInventoryAlertGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(InventoryAlertExportModel model)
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
                    ComposeSummary(col, model.Result.Summary);
                    ComposeStockAlerts(col, model.Result.StockAlerts);
                    ComposeExpirationAlerts(col, model.Result.ExpirationAlerts);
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

    private static void ComposeHeader(IContainer container, InventoryAlertExportModel model)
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
                col.Item().Text("ALERTAS DE INVENTARIO")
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

    private static void ComposeSummary(ColumnDescriptor col, InventoryAlertSummary summary)
    {
        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Sin stock", summary.OutOfStock);
            Kpi(row, "Bajo mínimo", summary.LowStock);
            Kpi(row, "Sobre máximo", summary.OverStock);
            Kpi(row, "Por vencer", summary.ExpiringSoon);
            Kpi(row, "Vencidos", summary.Expired);
        });
    }

    private static void Kpi(RowDescriptor row, string label, int value)
    {
        row.RelativeItem()
            .PaddingRight(6)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .Column(col =>
            {
                col.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
                col.Item().Text(value.ToString("N0", Culture)).SemiBold().FontSize(11);
            });
    }

    private static void ComposeStockAlerts(ColumnDescriptor col, IReadOnlyList<StockAlertItem> alerts)
    {
        col.Item().PaddingTop(12).Text("Alertas de stock")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (alerts.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin alertas de stock.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Producto");
                header.Cell().Element(HeaderStyle).Text("SKU");
                header.Cell().Element(HeaderStyle).Text("Código de barras");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Stock");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Mínimo");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Máximo");
                header.Cell().Element(HeaderStyle).Text("Estado");
            });

            foreach (var item in alerts)
            {
                table.Cell().Element(BodyStyle).Text(item.Name);
                table.Cell().Element(BodyStyle).Text(item.Sku ?? "-");
                table.Cell().Element(BodyStyle).Text(string.IsNullOrWhiteSpace(item.Barcode) ? "-" : item.Barcode);
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Stock));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.StockMinimo));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.StockMaximo));
                table.Cell().Element(BodyStyle).Text(StatusLabel(item.Status));
            }
        });
    }

    private static void ComposeExpirationAlerts(
        ColumnDescriptor col,
        IReadOnlyList<ExpirationAlertItem> alerts)
    {
        col.Item().PaddingTop(12).Text("Alertas de vencimiento")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (alerts.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin alertas de vencimiento.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Producto");
                header.Cell().Element(HeaderStyle).Text("SKU");
                header.Cell().Element(HeaderStyle).Text("Código de barras");
                header.Cell().Element(HeaderStyle).Text("Lote");
                header.Cell().Element(HeaderStyle).Text("Vencimiento");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Días");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Cantidad");
                header.Cell().Element(HeaderStyle).Text("Estado");
            });

            foreach (var item in alerts)
            {
                table.Cell().Element(BodyStyle).Text(item.Name);
                table.Cell().Element(BodyStyle).Text(item.Sku ?? "-");
                table.Cell().Element(BodyStyle).Text(string.IsNullOrWhiteSpace(item.Barcode) ? "-" : item.Barcode);
                table.Cell().Element(BodyStyle).Text(item.Lot);
                table.Cell().Element(BodyStyle).Text(item.Expiration.ToString("dd/MM/yyyy", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(item.DaysRemaining.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Quantity));
                table.Cell().Element(BodyStyle).Text(StatusLabel(item.Status));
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

    private static string FormatQuantity(decimal value) => value.ToString("0.####", Culture);

    private static string StatusLabel(string status)
        => status switch
        {
            InventoryAlertStatuses.OutOfStock => "Sin stock",
            InventoryAlertStatuses.LowStock => "Bajo mínimo",
            InventoryAlertStatuses.OverStock => "Sobre máximo",
            InventoryAlertStatuses.ExpiringSoon => "Por vencer",
            InventoryAlertStatuses.Expired => "Vencido",
            _ => status
        };
}
