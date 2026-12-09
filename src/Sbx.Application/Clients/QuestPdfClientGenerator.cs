using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sbx.Application.Clients;

public sealed class QuestPdfClientGenerator : IClientPdfExporter
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfClientGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(ClientExportModel model)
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
                    ComposeSummary(col, model.Clients);
                    ComposeTable(col, model.Clients);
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

    private static void ComposeHeader(IContainer container, ClientExportModel model)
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
                    col.Item().Text(tienda?.NombreRazonSocial ?? "Clientes")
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
                col.Item().Text("CLIENTES")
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

    private static void ComposeSummary(ColumnDescriptor col, IReadOnlyList<ClientRecordListItem> clients)
    {
        col.Item().Text("Resumen")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        col.Item().PaddingTop(4).Row(row =>
        {
            Kpi(row, "Clientes", clients.Count.ToString("N0", Culture));
            Kpi(row, "Activos", clients.Count(item => item.Active).ToString("N0", Culture));
            Kpi(row, "Inactivos", clients.Count(item => !item.Active).ToString("N0", Culture));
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

    private static void ComposeTable(ColumnDescriptor col, IReadOnlyList<ClientRecordListItem> clients)
    {
        col.Item().PaddingTop(12).Text("Detalle de clientes")
            .SemiBold()
            .FontSize(11)
            .FontColor(Colors.Blue.Medium);

        if (clients.Count == 0)
        {
            col.Item().PaddingTop(2).Text("No se encontraron clientes.")
                .FontColor(Colors.Grey.Darken1);
            return;
        }

        col.Item().PaddingTop(4).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1);
                columns.RelativeColumn(2);
                columns.RelativeColumn(3.5f);
                columns.RelativeColumn(3);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
                columns.RelativeColumn(1.5f);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderStyle).Text("Id");
                header.Cell().Element(HeaderStyle).Text("Documento");
                header.Cell().Element(HeaderStyle).Text("Nombre");
                header.Cell().Element(HeaderStyle).Text("Email");
                header.Cell().Element(HeaderStyle).Text("Teléfono");
                header.Cell().Element(HeaderStyle).Text("Ciudad");
                header.Cell().Element(HeaderStyle).Text("Tipo");
                header.Cell().Element(HeaderStyle).Text("Estado");
            });

            foreach (var item in clients)
            {
                table.Cell().Element(BodyStyle).Text(item.IdCliente.ToString(Culture));
                table.Cell().Element(BodyStyle).Text(item.Document);
                table.Cell().Element(BodyStyle).Text(item.Name);
                table.Cell().Element(BodyStyle).Text(item.Email ?? "-");
                table.Cell().Element(BodyStyle).Text(item.Phone ?? "-");
                table.Cell().Element(BodyStyle).Text(item.CityName);
                table.Cell().Element(BodyStyle).Text(item.TipoClienteName);
                table.Cell().Element(BodyStyle).Text(item.Active ? "Activo" : "Inactivo");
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
}
