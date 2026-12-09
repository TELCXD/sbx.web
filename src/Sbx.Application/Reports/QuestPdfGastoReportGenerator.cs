using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Reports;

public sealed class QuestPdfGastoReportGenerator : IGastoReportPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfGastoReportGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(GastoReportExportModel model)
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
                    ComposeGroups(col, "Por categoría", "Categoría", model.Result.ByCategory);
                    ComposeSubcategoryDetails(col, model.Result.ByDetail);
                    ComposeGroups(col, "Por proveedor", "Proveedor", model.Result.BySupplier);
                    ComposeDetails(col, model.Result);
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

    private static void ComposeHeader(IContainer container, GastoReportExportModel model)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(model.Tienda?.NombreRazonSocial ?? "Reporte de gastos")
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
                col.Item().Text("REPORTE DE GASTOS")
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

    private static void ComposeSummary(ColumnDescriptor col, GastoReportSummary summary)
    {
        col.Item().Text("Resumen").SemiBold().FontSize(11).FontColor(Colors.Blue.Medium);
        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Total gastos", summary.Total.ToString("C2", Culture));
            Kpi(row, "Cantidad", summary.Count.ToString("N0", Culture));
            Kpi(row, "Promedio", summary.Average.ToString("C2", Culture));
            Kpi(row, "Anulado", summary.VoidedTotal.ToString("C2", Culture));
        });
    }

    private static void Kpi(RowDescriptor row, string label, string value)
    {
        row.RelativeItem().PaddingRight(6).Border(1).BorderColor(Colors.Grey.Lighten2)
            .Padding(6).Column(col =>
            {
                col.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
                col.Item().Text(value).SemiBold().FontSize(11);
            });
    }

    private static void ComposeGroups(
        ColumnDescriptor col,
        string title,
        string labelHeader,
        IReadOnlyList<GastoReportGroupItem> items)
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
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text(labelHeader);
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

    private static void ComposeSubcategoryDetails(
        ColumnDescriptor col,
        IReadOnlyList<GastoReportDetailItem> items)
    {
        col.Item().PaddingTop(12).Text("Detalle por subcategoría")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos.").FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn(1);
                columns.RelativeColumn(1.7f);
                columns.RelativeColumn(1.2f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Categoría");
                header.Cell().Element(HeaderStyle).Text("Subcategoría");
                header.Cell().Element(HeaderStyle).Text("Detalle");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Cantidad");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
                header.Cell().Element(HeaderStyle).AlignRight().Text("%");
            });

            foreach (var item in items)
            {
                table.Cell().Element(BodyStyle).Text(item.Category);
                table.Cell().Element(BodyStyle).Text(item.Subcategory);
                table.Cell().Element(BodyStyle).Text(item.Detail);
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Count.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Total.ToString("C2", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text($"{item.Participation:N2}%");
            }
        });
    }

    private static void ComposeDetails(ColumnDescriptor col, GastoReportResult result)
    {
        if (result.Details.Count == 0)
        {
            return;
        }

        col.Item().PageBreak();
        col.Item().Text("Detalle de gastos").SemiBold().FontSize(11).FontColor(Colors.Blue.Medium);
        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1.3f);
                columns.RelativeColumn(2);
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.3f);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Fecha");
                header.Cell().Element(HeaderStyle).Text("Categoría");
                header.Cell().Element(HeaderStyle).Text("Detalle");
                header.Cell().Element(HeaderStyle).Text("Proveedor");
                header.Cell().Element(HeaderStyle).Text("Referencia");
                header.Cell().Element(HeaderStyle).Text("Estado");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Valor");
            });

            foreach (var item in result.Details)
            {
                table.Cell().Element(BodyStyle).Text(item.Fecha.ToString("dd/MM/yyyy", Culture));
                table.Cell().Element(BodyStyle).Text(item.Category);
                table.Cell().Element(BodyStyle).Text(item.Detail);
                table.Cell().Element(BodyStyle).Text(item.SupplierName ?? "-");
                table.Cell().Element(BodyStyle).Text(item.Reference ?? "-");
                table.Cell().Element(BodyStyle).Text(item.State);
                table.Cell().Element(BodyStyle).AlignRight().Text(item.Amount.ToString("C2", Culture));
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
