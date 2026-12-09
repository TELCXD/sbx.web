using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Reports;

public sealed class QuestPdfProfitLossGenerator : IProfitLossPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfProfitLossGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(ProfitLossExportModel model)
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
                    ComposeSalesGroups(col, "Ventas por vendedor", "Vendedor", model.Result.Sales.BySeller);
                    ComposeSalesGroups(
                        col,
                        "Ventas por método de pago",
                        "Método",
                        model.Result.Sales.ByPaymentMethod);
                    ComposeExpenseGroups(col, model.Result.Expenses.ByCategory);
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

    private static void ComposeHeader(IContainer container, ProfitLossExportModel model)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(model.Tienda?.NombreRazonSocial ?? "Ganancias y pérdidas")
                    .FontSize(16)
                    .SemiBold()
                    .FontColor(Colors.Blue.Medium);
                if (!string.IsNullOrWhiteSpace(model.Tienda?.NumeroDocumento))
                {
                    col.Item().Text($"NIT: {model.Tienda!.NumeroDocumento}");
                }
            });

            row.RelativeItem().AlignRight().Column(col =>
            {
                col.Item().Text("GANANCIAS Y PÉRDIDAS")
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

    private static void ComposeSummary(ColumnDescriptor col, ProfitLossSummary summary)
    {
        var color = summary.NetProfit >= 0 ? Colors.Green.Medium : Colors.Red.Medium;
        col.Item().Text(summary.NetProfit >= 0
                ? $"La tienda está ganando {summary.NetProfit.ToString("C2", Culture)}"
                : $"La tienda está perdiendo {Math.Abs(summary.NetProfit).ToString("C2", Culture)}")
            .SemiBold()
            .FontSize(12)
            .FontColor(color);

        col.Item().PaddingTop(8).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Concepto");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Valor");
            });

            Row(table, "Total facturado con IVA", summary.TotalBilled);
            Row(table, "Ventas netas sin IVA", summary.NetSales);
            Row(table, "IVA generado", summary.Tax);
            Row(table, "Costo de ventas", summary.Cost);
            Row(table, "Utilidad bruta", summary.GrossProfit);
            Row(table, "Gastos", summary.Expenses);
            Row(table, "Utilidad neta", summary.NetProfit, true);
            TextRow(table, "Margen bruto", $"{summary.GrossMargin:N2}%");
            TextRow(table, "Margen neto", $"{summary.NetMargin:N2}%");
            TextRow(table, "Cantidad de ventas", summary.SaleCount.ToString("N0", Culture));
        });
    }

    private static void Row(
        TableDescriptor table,
        string label,
        decimal value,
        bool bold = false)
    {
        table.Cell().Element(BodyStyle).Text(label);
        var cell = table.Cell().Element(BodyStyle).AlignRight().Text(value.ToString("C2", Culture));
        if (bold)
        {
            cell.SemiBold();
        }
    }

    private static void TextRow(TableDescriptor table, string label, string value)
    {
        table.Cell().Element(BodyStyle).Text(label);
        table.Cell().Element(BodyStyle).AlignRight().Text(value);
    }

    private static void ComposeSalesGroups(
        ColumnDescriptor col,
        string title,
        string labelHeader,
        IReadOnlyList<SalesReportGroupItem> items)
    {
        col.Item().PaddingTop(12).Text(title).SemiBold().FontSize(11).FontColor(Colors.Blue.Medium);
        if (items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos.").FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2f);
                columns.RelativeColumn(2f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text(labelHeader);
                header.Cell().Element(HeaderStyle).AlignRight().Text("Ventas");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Cantidad");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
            });

            foreach (var item in items)
            {
                table.Cell().Element(BodyStyle).Text(item.Label);
                table.Cell().Element(BodyStyle).AlignRight().Text(item.SaleCount.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Quantity.ToString("N2", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Total.ToString("C2", Culture));
            }
        });
    }

    private static void ComposeExpenseGroups(
        ColumnDescriptor col,
        IReadOnlyList<GastoReportGroupItem> items)
    {
        col.Item().PaddingTop(12).Text("Gastos por categoría").SemiBold().FontSize(11).FontColor(Colors.Blue.Medium);
        if (items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin gastos.").FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2f);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Categoría");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Cantidad");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
                header.Cell().Element(HeaderStyle).AlignRight().Text("%");
            });

            foreach (var item in items)
            {
                table.Cell().Element(BodyStyle).Text(item.Label);
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Count.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Total.ToString("C2", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text($"{item.Participation:N2}%");
            }
        });
    }

    private static IContainer HeaderStyle(IContainer container)
        => container.DefaultTextStyle(x => x.SemiBold())
            .PaddingVertical(3)
            .BorderBottom(1)
            .BorderColor(Colors.Black);

    private static IContainer BodyStyle(IContainer container)
        => container.PaddingVertical(2)
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2);
}
