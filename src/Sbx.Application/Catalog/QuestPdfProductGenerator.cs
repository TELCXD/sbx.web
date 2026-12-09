using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Catalog;

public sealed class QuestPdfProductGenerator : IProductPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfProductGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(ProductExportModel model)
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
                    ComposeSummary(col, model.Products);
                    ComposeTable(col, model.Products);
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

    private static void ComposeHeader(IContainer container, ProductExportModel model)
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
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Productos")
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
                col.Item().Text("PRODUCTOS")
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

    private static void ComposeSummary(ColumnDescriptor col, IReadOnlyList<ProductListItem> products)
    {
        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Productos", products.Count.ToString("N0", Culture));
            Kpi(row, "Activos", products.Count(item => item.Activo).ToString("N0", Culture));
            Kpi(row, "Inventariables", products.Count(item => item.IsInventoryTracked).ToString("N0", Culture));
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

    private static void ComposeTable(ColumnDescriptor col, IReadOnlyList<ProductListItem> products)
    {
        col.Item().PaddingTop(12).Text("Detalle de productos")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (products.Count == 0)
        {
            col.Item().PaddingTop(2).Text("No se encontraron productos.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
                columns.RelativeColumn(4);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Id");
                header.Cell().Element(HeaderStyle).Text("SKU");
                header.Cell().Element(HeaderStyle).Text("Código de barras");
                header.Cell().Element(HeaderStyle).Text("Nombre");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Precio");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Stock");
                header.Cell().Element(HeaderStyle).Text("Inventariable");
                header.Cell().Element(HeaderStyle).Text("Estado");
            });

            foreach (var item in products)
            {
                table.Cell().Element(BodyStyle).Text(item.Id.ToString(Culture));
                table.Cell().Element(BodyStyle).Text(item.Sku ?? "-");
                table.Cell().Element(BodyStyle).Text(string.IsNullOrWhiteSpace(item.Barcode) ? "-" : item.Barcode);
                table.Cell().Element(BodyStyle).Text(item.Name);
                table.Cell().Element(BodyStyle).AlignRight().Text(Money(item.DisplayPrice));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Stock));
                table.Cell().Element(BodyStyle).Text(item.IsInventoryTracked ? "Sí" : "No");
                table.Cell().Element(BodyStyle).Text(item.Activo ? "Activo" : "Eliminado");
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

    private static string FormatQuantity(decimal value) => value.ToString("0.####", Culture);
}
