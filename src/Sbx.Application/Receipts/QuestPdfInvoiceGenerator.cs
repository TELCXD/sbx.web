using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;
using System.Globalization;

namespace Sbx.Application.Receipts;

public sealed class QuestPdfInvoiceGenerator : IInvoicePdfGenerator
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    static QuestPdfInvoiceGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(SaleDetailDto sale, TiendaDetailsDto tienda)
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
                        col.Item().Text("FACTURA DE VENTA").FontSize(16).SemiBold().FontColor(Colors.Blue.Medium);
                        col.Item().Text($"No. {sale.Number}").FontSize(14).SemiBold();
                        col.Item().Text($"Fecha: {sale.CreationDate.ToString("g", Culture)}");
                    });
                });

                page.Content().PaddingVertical(20).Column(col =>
                {
                    col.Item().BorderBottom(1).PaddingBottom(5).Text("DATOS DEL CLIENTE").SemiBold();
                    col.Item().PaddingTop(5).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(sale.ClientName).SemiBold();
                        });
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

                        foreach (var item in sale.Lines)
                        {
                            var total = decimal.Round(item.UnitPrice * item.Quantity - item.DiscountAmount + item.TaxAmount, 2, MidpointRounding.AwayFromZero);
                            
                            table.Cell().Element(CellStyle).Text(string.IsNullOrWhiteSpace(item.PresentationName)
                                ? item.ProductName
                                : $"{item.ProductName} ({item.PresentationName})"
                                  + (string.IsNullOrWhiteSpace(item.NombrePromocion)
                                      ? string.Empty
                                      : $"\n{item.NombrePromocion}"));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.Quantity.ToString("0.###", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.UnitPrice.ToString("C2", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(item.DiscountAmount.ToString("C2", Culture));
                            table.Cell().Element(CellStyle).AlignRight().Text(total.ToString("C2", Culture));

                            static IContainer CellStyle(IContainer container)
                            {
                                return container.PaddingVertical(5).BorderBottom(1).BorderColor(Colors.Grey.Lighten2);
                            }
                        }
                    });

                    col.Item().AlignRight().PaddingTop(10).Column(c =>
                    {
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Total Bruto:").AlignRight();
                            r.ConstantItem(100).Text((sale.Total - sale.Lines.Sum(l => l.TaxAmount) + sale.Lines.Sum(l => l.DiscountAmount)).ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Descuento:").AlignRight();
                            r.ConstantItem(100).Text(sale.Lines.Sum(l => l.DiscountAmount).ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Impuestos:").AlignRight();
                            r.ConstantItem(100).Text(sale.Lines.Sum(l => l.TaxAmount).ToString("C2", Culture)).AlignRight();
                        });
                        c.Item().Row(r =>
                        {
                            r.RelativeItem().PaddingTop(5).Text("TOTAL:").FontSize(12).SemiBold().AlignRight();
                            r.ConstantItem(100).PaddingTop(5).Text(sale.Total.ToString("C2", Culture)).FontSize(12).SemiBold().AlignRight();
                        });
                    });

                    col.Item().PaddingTop(30).Column(c =>
                    {
                        c.Item().BorderBottom(1).PaddingBottom(5).Text("PAGOS").SemiBold();
                        foreach (var payment in sale.Payments)
                        {
                            c.Item().PaddingTop(5).Row(r =>
                            {
                                r.RelativeItem().Text($"{payment.MethodName} {(string.IsNullOrEmpty(payment.BankName) || payment.BankName == "N/A" ? "" : $"({payment.BankName})")}");
                                r.RelativeItem().AlignRight().Text(payment.Amount.ToString("C2", Culture));
                            });
                        }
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
