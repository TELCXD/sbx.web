using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Sbx.Application.Quotations;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Receipts;

public sealed class QuestPdfQuotationGenerator : IQuotationPdfGenerator
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfQuotationGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(QuotationDetailDto quotation, TiendaDetailsDto tienda)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Lato"));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        if (tienda.Logo is { Length: > 0 })
                        {
                            col.Item().Height(60).Image(tienda.Logo).FitHeight();
                        }
                        else
                        {
                            col.Item().Text(tienda.NombreRazonSocial).FontSize(20).SemiBold().FontColor(Colors.Blue.Medium);
                        }

                        col.Item().Text(tienda.NombreRazonSocial).SemiBold();
                        col.Item().Text($"NIT: {tienda.NumeroDocumento}");
                        col.Item().Text(tienda.Direccion);
                        col.Item().Text($"{tienda.Telefono} | {tienda.CorreoDistribucion}");
                    });

                    row.RelativeItem().AlignRight().Column(col =>
                    {
                        col.Item().Text("COTIZACIÓN").FontSize(16).SemiBold().FontColor(Colors.Blue.Medium);
                        col.Item().Text($"No. {quotation.Number}").FontSize(14).SemiBold();
                        col.Item().Text($"Fecha: {quotation.CreationDate.ToString("g", Culture)}");
                        col.Item().Text($"Vence: {(quotation.FechaVencimiento?.ToString("g", Culture) ?? "-")}");
                    });
                });

                page.Content().PaddingVertical(20).Column(col =>
                {
                    col.Item().BorderBottom(1).PaddingBottom(5).Text("DATOS DEL CLIENTE").SemiBold();
                    col.Item().PaddingTop(5).Column(c =>
                    {
                        c.Item().Text(quotation.ClientName).SemiBold();
                        c.Item().Text($"Vendedor: {quotation.SellerName}");
                    });

                    col.Item().PaddingTop(20).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(4);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(CellStyle).Text("Producto");
                            header.Cell().Element(CellStyle).AlignRight().Text("Cant.");
                            header.Cell().Element(CellStyle).AlignRight().Text("Precio");
                            header.Cell().Element(CellStyle).AlignRight().Text("Desc.");
                            header.Cell().Element(CellStyle).AlignRight().Text("Total");

                            static IContainer CellStyle(IContainer container)
                            {
                                return container.DefaultTextStyle(x => x.SemiBold()).PaddingVertical(5).BorderBottom(1).BorderColor(Colors.Black);
                            }
                        });

                        foreach (var item in quotation.Lines)
                        {
                            table.Cell().Element(CellStyle).Text(string.IsNullOrWhiteSpace(item.PresentationName)
                                ? item.ProductName
                                : $"{item.ProductName} ({item.PresentationName})"
                                  + (string.IsNullOrWhiteSpace(item.NombrePromocion)
                                      ? string.Empty
                                      : $"\n{item.NombrePromocion}"));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.Quantity.ToString("0.###", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.UnitPrice.ToString("C2", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.DiscountAmount.ToString("C2", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.Total.ToString("C2", Culture));

                            static IContainer CellStyle(IContainer container)
                            {
                                return container.PaddingVertical(5).BorderBottom(1).BorderColor(Colors.Grey.Lighten2);
                            }
                        }
                    });

                    var gross = quotation.Lines.Sum(line => line.UnitPrice * line.Quantity);
                    var discount = quotation.Lines.Sum(line => line.DiscountAmount);
                    var tax = quotation.Lines.Sum(line => line.TaxAmount);

                    col.Item().AlignRight().PaddingTop(10).Column(c =>
                    {
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Total Bruto:").AlignRight();
                            r.ConstantItem(100).Text(gross.ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Descuento:").AlignRight();
                            r.ConstantItem(100).Text(discount.ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Impuestos:").AlignRight();
                            r.ConstantItem(100).Text(tax.ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().PaddingTop(5).Text("TOTAL:").FontSize(12).SemiBold().AlignRight();
                            r.ConstantItem(100).PaddingTop(5).Text(quotation.Total.ToString("C2", Culture)).FontSize(12).SemiBold().AlignRight();
                        });
                    });

                    col.Item().PaddingTop(30).Column(c =>
                    {
                        c.Item().BorderBottom(1).PaddingBottom(5).Text("VALIDEZ").SemiBold();
                        c.Item().PaddingTop(5).Row(r =>
                        {
                            r.RelativeItem().Text("Estado");
                            r.RelativeItem().AlignRight().Text(quotation.Estado);
                        });
                        c.Item().PaddingTop(5).Row(r =>
                        {
                            r.RelativeItem().Text("Válida hasta");
                            r.RelativeItem().AlignRight().Text(quotation.FechaVencimiento?.ToString("d", Culture) ?? "-");
                        });
                        c.Item().PaddingTop(20)
                            .Text("Documento no válido como factura. Cotización sujeta a disponibilidad y cambios.")
                            .Italic()
                            .FontColor(Colors.Grey.Darken1);
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Página ");
                    x.CurrentPageNumber();
                    x.Span(" de ");
                    x.TotalPages();
                });
            });
        });

        return document.GeneratePdf();
    }
}
