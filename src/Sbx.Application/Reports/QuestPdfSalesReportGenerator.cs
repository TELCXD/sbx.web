using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Reports;

public sealed class QuestPdfSalesReportGenerator : ISalesReportPdfExporter
{
    private const float ChartHeight = 90f;

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfSalesReportGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(SalesReportExportModel model)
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
                    ComposeSummary(col, model.Report);
                    ComposeRanking(col, "Ventas por usuario", "Usuario", model.Report.ByUser, showTicket: true);
                    ComposeRanking(col, "Top productos", "Producto", model.Report.TopProducts, showQuantity: true);
                    ComposeRanking(col, "Métodos de pago", "Método de pago", model.Report.ByPaymentMethod);
                    ComposeRanking(col, "Ventas por vendedor", "Vendedor", model.Report.BySeller, showTicket: true);
                    ComposeTrend(col, model.Report, model.Filter.GroupBy);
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

    private static void ComposeHeader(IContainer container, SalesReportExportModel model)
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
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Reporte de ventas")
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

                if (!string.IsNullOrWhiteSpace(tienda?.Direccion))
                {
                    col.Item().Text(tienda!.Direccion!);
                }
            });

            row.RelativeItem().AlignRight().Column(col =>
            {
                col.Item().Text("REPORTE DE VENTAS")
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

    private static void ComposeSummary(ColumnDescriptor col, SalesReportResult report)
    {
        var summary = report.Summary;

        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Total vendido", Money(summary.Total));
            Kpi(row, "Ventas", summary.SaleCount.ToString("N0", Culture));
            Kpi(row, "Ticket promedio", Money(summary.AverageTicket));
            Kpi(row, "Utilidad estimada", Money(summary.EstimatedProfit));
        });

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Subtotal", Money(summary.Subtotal));
            Kpi(row, "Impuestos", Money(summary.Tax));
            Kpi(row, "Pagado", Money(summary.Paid));
            Kpi(row, "Saldo", Money(summary.Balance));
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

    private static void ComposeRanking(
        ColumnDescriptor col,
        string title,
        string labelHeader,
        IReadOnlyList<SalesReportGroupItem> items,
        bool showTicket = false,
        bool showQuantity = false)
    {
        col.Item().PaddingTop(14).Text(title)
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (items.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos para el período seleccionado.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn();
                columns.RelativeColumn();

                if (showQuantity)
                {
                    columns.RelativeColumn();
                }

                if (showTicket)
                {
                    columns.RelativeColumn();
                }

                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text(labelHeader);
                header.Cell().Element(HeaderStyle).AlignRight().Text("Ventas");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");

                if (showQuantity)
                {
                    header.Cell().Element(HeaderStyle).AlignRight().Text("Unidades");
                }

                if (showTicket)
                {
                    header.Cell().Element(HeaderStyle).AlignRight().Text("Ticket prom.");
                }

                header.Cell().Element(HeaderStyle).AlignRight().Text("Participación");
            });

            foreach (var item in items)
            {
                table.Cell().Element(BodyStyle).Text(item.Label);
                table.Cell().Element(BodyStyle).AlignRight().Text(item.SaleCount.ToString("N0", Culture));
                table.Cell().Element(BodyStyle).AlignRight().Text(Money(item.Total));

                if (showQuantity)
                {
                    table.Cell().Element(BodyStyle).AlignRight()
                        .Text(item.Quantity.ToString("0.####", Culture));
                }

                if (showTicket)
                {
                    var average = item.SaleCount > 0
                        ? decimal.Round(item.Total / item.SaleCount, 2, MidpointRounding.AwayFromZero)
                        : 0m;
                    table.Cell().Element(BodyStyle).AlignRight().Text(Money(average));
                }

                table.Cell().Element(BodyStyle).Row(row =>
                {
                    row.ConstantItem(34).AlignRight().AlignMiddle()
                        .Text(Percent(item.Participation)).FontSize(8);

                    var value = (float)Math.Clamp(item.Participation, 0m, 100m);

                    row.RelativeItem().PaddingLeft(4).AlignMiddle().Height(6).Row(bar =>
                    {
                        if (value > 0)
                        {
                            bar.RelativeItem(value).Height(6).Background(Colors.Blue.Medium);
                        }

                        if (value < 100)
                        {
                            bar.RelativeItem(100 - value).Height(6).Background(Colors.Grey.Lighten3);
                        }
                    });
                });
            }
        });
    }

    private static void ComposeTrend(
        ColumnDescriptor col,
        SalesReportResult report,
        SalesReportGroupBy groupBy)
    {
        col.Item().PaddingTop(14).Text("Tendencia de ventas")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (report.Trend.Count == 0)
        {
            col.Item().PaddingTop(2).Text("Sin datos para el período seleccionado.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        if (report.Trend.Count <= 31)
        {
            var max = report.Trend.Max(point => point.Total);
            if (max <= 0)
            {
                max = 1;
            }

            col.Item().PaddingTop(6).Row(row =>
            {
                foreach (var point in report.Trend)
                {
                    var ratio = (float)(point.Total / max);
                    var barHeight = Math.Max(ratio * ChartHeight, 0.5f);
                    var spacer = Math.Max(ChartHeight - barHeight, 0.1f);

                    row.RelativeItem().PaddingHorizontal(0.5f).Column(column =>
                    {
                        column.Item().Height(spacer);
                        column.Item().Height(barHeight).Background(Colors.Blue.Medium);
                        column.Item().Height(18).AlignCenter()
                            .Text(FormatPeriod(point.Period, groupBy)).FontSize(6);
                    });
                }
            });
        }
        else
        {
            col.Item().PaddingTop(2)
                .Text("Gráfica omitida por la cantidad de períodos; consulte la tabla.")
                .FontSize(8)
                .FontColor(Colors.Grey.Darken1);
        }

        col.Item().PaddingTop(6).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Período");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Total");
                header.Cell().Element(HeaderStyle).AlignRight().Text("Ventas");
            });

            foreach (var point in report.Trend)
            {
                table.Cell().Element(BodyStyle).Text(FormatPeriod(point.Period, groupBy));
                table.Cell().Element(BodyStyle).AlignRight().Text(Money(point.Total));
                table.Cell().Element(BodyStyle).AlignRight()
                    .Text(point.SaleCount.ToString("N0", Culture));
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

    private static string FormatPeriod(DateOnly period, SalesReportGroupBy groupBy)
        => groupBy switch
        {
            SalesReportGroupBy.Month => period.ToString("MMM yy", Culture),
            SalesReportGroupBy.Week => period.ToString("dd/MM", Culture),
            _ => period.ToString("dd/MM", Culture)
        };

    private static string Money(decimal value) => value.ToString("N2", Culture);

    private static string Percent(decimal value) => $"{value.ToString("N2", Culture)}%";
}
