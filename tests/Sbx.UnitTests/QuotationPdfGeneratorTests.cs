using System.Text;
using Sbx.Application.Quotations;
using Sbx.Application.Receipts;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class QuotationPdfGeneratorTests
{
    [Fact]
    public void Generate_ReturnsPdf()
    {
        var quotation = new QuotationDetailDto(
            1,
            "COT1",
            1,
            1,
            "Consumidor final",
            1,
            "Ana",
            "PENDIENTE",
            null,
            null,
            15,
            new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc),
            "Admin",
            200m,
            [new QuotationDetailLineDto(1, 1, "SKU", "", "Producto", 2m, "UND", 100m, 10m, 0m, "No aplica", 0m, 200m)]);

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
            null,
            null);

        var pdf = new QuestPdfQuotationGenerator().Generate(quotation, tienda);

        Assert.True(pdf.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
