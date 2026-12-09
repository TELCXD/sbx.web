using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Inventory;

public sealed class QuestPdfInventoryStockGenerator : IInventoryStockPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfInventoryStockGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(InventoryStockExportModel model)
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
                    ComposeSummary(col, model.Summary);
                    ComposeTable(col, model.Summary.Items);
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

    private static void ComposeHeader(IContainer container, InventoryStockExportModel model)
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
                col.Item().Text("STOCK TOTAL")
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

    private static void ComposeSummary(ColumnDescriptor col, InventoryStockSummaryResult summary)
    {
        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            row.RelativeItem().PaddingRight(8).Column(c =>
                ComposeCategoryTotals(c, summary.CategoryTotals));
            row.RelativeItem().Column(c =>
                ComposeUnitTotals(c, summary.UnitTotals));
        });
    }

    private static void ComposeCategoryTotals(
        ColumnDescriptor col,
        IReadOnlyList<InventoryStockCategoryTotal> totals)
    {
        col.Item().Text("Totales por categoría").SemiBold().FontSize(9);

        col.Item().PaddingTop(2).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Categoría");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Productos");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
            });

            foreach (var total in totals)
            {
                table.Cell().Element(BodyStyle).Text(CategoryLabel(total.Category));
                table.Cell().Element(BodyStyle).AlignRight().Text(total.ProductCount.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(total.Total));
            }
        });
    }

    private static void ComposeUnitTotals(
        ColumnDescriptor col,
        IReadOnlyList<InventoryStockUnitTotal> totals)
    {
        col.Item().Text("Totales por unidad").SemiBold().FontSize(9);

        col.Item().PaddingTop(2).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn();
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Unidad");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
            });

            foreach (var total in totals)
            {
                table.Cell().Element(BodyStyle).Text(total.UnitName);
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(total.Total));
            }
        });
    }

    private static void ComposeTable(ColumnDescriptor col, IReadOnlyList<InventoryStockSummaryItem> items)
    {
        col.Item().PaddingTop(12).Text("Detalle por producto")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos para los filtros seleccionados.")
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
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Producto");
                header.Cell().Element(HeaderStyle).Text("SKU");
                header.Cell().Element(HeaderStyle).Text("Código de barras");
                header.Cell().Element(HeaderStyle).Text("Unidad");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Stock");
                header.Cell().Element(HeaderStyle).Text("Presentación");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Factor");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Equivalente");
            });

            foreach (var item in items)
            {
                table.Cell().Element(BodyStyle).Text(item.ProductName);
                table.Cell().Element(BodyStyle).Text(item.Sku ?? "-");
                table.Cell().Element(BodyStyle).Text(string.IsNullOrWhiteSpace(item.Barcode) ? "-" : item.Barcode);
                table.Cell().Element(BodyStyle).Text(item.UnitName);
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Stock));
                table.Cell().Element(BodyStyle).Text(item.PrincipalPresentationName ?? "-");
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.PrincipalFactor));
                table.Cell().Element(BodyStyle).AlignRight().Text(FormatQuantity(item.Equivalent));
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

    private static string CategoryLabel(StockSummaryCategory category)
        => category switch
        {
            StockSummaryCategory.SinConversion => "Sin conversión",
            StockSummaryCategory.ConConversion => "Con conversión",
            StockSummaryCategory.Peso => "Peso",
            _ => "-"
        };

    private static string FormatQuantity(decimal value) => value.ToString("0.####", Culture);
}
