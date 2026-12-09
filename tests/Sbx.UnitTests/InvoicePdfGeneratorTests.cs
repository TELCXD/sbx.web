using System.Text;
using Sbx.Application.Receipts;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class InvoicePdfGeneratorTests
{
    [Fact]
    public void Generate_WithStoreLogo_ReturnsPdf()
    {
        var sale = new SaleDetailDto(
            10,
            "FV1",
            new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
            "Consumidor final",
            "Ana",
            "Efectivo",
            "FACTURADA",
            200m,
            200m,
            [new SaleDetailLineDto(1, "SKU", "", "Producto", 2m, 100m, 10m, 0m, 0m, "No aplica", null, "N/A")],
            [new SaleDetailPaymentDto(1, "Efectivo", 1, "N/A", 200m, 200m, null)],
            "admin");

        var tienda = new TiendaDetailsDto(
            1,
            null,
            "123456789",
            "Tienda PR",
            null,
            null,
            null,
            null,
            "555-1234",
            "Calle 1",
            null,
            null,
            null,
            null,
            null,
            Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="),
            null);

        var pdf = new QuestPdfInvoiceGenerator().Generate(sale, tienda);

        Assert.True(pdf.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
