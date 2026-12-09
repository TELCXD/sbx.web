using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Sales;

public sealed class QuestPdfSaleHistoryGenerator : ISaleHistoryPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfSaleHistoryGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(SaleHistoryExportModel model)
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
                    ComposeSummary(col, model.Sales);
                    ComposeTable(col, model.Sales);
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

    private static void ComposeHeader(IContainer container, SaleHistoryExportModel model)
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
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Ventas")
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
                col.Item().Text("VENTAS REGISTRADAS")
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

    private static void ComposeSummary(ColumnDescriptor col, IReadOnlyList<SaleListItem> sales)
    {
        var total = sales.Sum(item => item.Total);
        var paid = sales.Sum(item => item.Paid);

        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Ventas", sales.Count.ToString("N0", Culture));
            Kpi(row, "Total vendido", Money(total));
            Kpi(row, "Pagado", Money(paid));
            Kpi(row, "Saldo", Money(total - paid));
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

    private static void ComposeTable(ColumnDescriptor col, IReadOnlyList<SaleListItem> sales)
    {
        col.Item().PaddingTop(12).Text("Detalle de ventas")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (sales.Count == 0)
        {
            col.Item().PaddingTop(2).Text("No se encontraron ventas registradas.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(3);
                columns.RelativeColumn(2.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Fecha");
                header.Cell().Element(HeaderStyle).Text("Número");
                header.Cell().Element(HeaderStyle).Text("Cliente");
                header.Cell().Element(HeaderStyle).Text("Vendedor");
                header.Cell().Element(HeaderStyle).Text("Usuario");
                header.Cell().Element(HeaderStyle).Text("Método");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Pagado");
                header.Cell().Element(HeaderStyle).Text("Estado");
            });

            foreach (var item in sales)
            {
                table.Cell().Element(BodyStyle).Text(item.CreationDate.ToString("g", Culture));
                table.Cell().Element(BodyStyle).Text(item.Number);
                table.Cell().Element(BodyStyle).Text(item.ClientName);
                table.Cell().Element(BodyStyle).Text(item.SellerName);
                table.Cell().Element(BodyStyle).Text(item.UserActionName);
                table.Cell().Element(BodyStyle).Text(item.PaymentMethodName);
                table.Cell().Element(BodyStyle).AlignRight().Text(Money(item.Total));
                table.Cell().Element(BodyStyle).AlignRight().Text(Money(item.Paid));
                table.Cell().Element(BodyStyle).Text(item.Estado);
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

    private static string Money(decimal value) => value.ToString("N2", Culture);
}
