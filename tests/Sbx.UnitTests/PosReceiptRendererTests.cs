using System.Text;
using Sbx.Application.Receipts;

namespace Sbx.UnitTests;

public class PosReceiptRendererTests
{
    [Fact]
    public void Render_BuildsPosTextAndEscPosBytes()
    {
        var document = new PosReceiptRenderer().Render(CreateData(width: 48, footer: "Gracias"));

        Assert.Contains("Tienda PR", document.Text);
        Assert.Contains("Factura", document.Text);
        Assert.Contains("FV1", document.Text);
        Assert.Contains("Producto", document.Text);
        Assert.Contains("TOTAL", document.Text);
        Assert.Contains("200,00", document.Text);
        Assert.Contains("Gracias", document.Text);
        Assert.Equal("FV1", document.Number);
        Assert.Equal(0x1B, document.EscPosBytes[0]);
        Assert.Equal(0x40, document.EscPosBytes[1]);
        Assert.Equal(0x1D, document.EscPosBytes[^4]);
        Assert.False(ContainsSequence(
            document.EscPosBytes,
            new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }));
    }

    [Fact]
    public void Render_WithOpenCashDrawer_AppendsDrawerKickCommand()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            OpenCashDrawer = true
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Equal(
            new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA },
            document.EscPosBytes[^5..]);
    }

    [Fact]
    public void Render_ShowsReceivedAmountInsteadOfPaid()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            Total = 16000m,
            Paid = 16000m,
            Payments = [new PosReceiptPayment("Efectivo", 16000m, 20000m)]
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Contains("RECIBIDO", document.Text);
        Assert.Contains("20.000,00", document.Text);
        Assert.Contains("CAMBIO", document.Text);
        Assert.Contains("4.000,00", document.Text);
        Assert.DoesNotContain("PAGADO", document.Text);
    }

    [Fact]
    public void Render_WithPaymentMethodOnReceived_ShowsMethodWithoutPaymentsSection()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            ShowPaymentList = false,
            ShowPaymentMethodOnReceived = true,
            Payments = [new PosReceiptPayment("Nequi", 200m, 200m)]
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Contains("RECIBIDO (Nequi)", document.Text);
        Assert.Contains("200,00", document.Text);
        Assert.DoesNotContain("PAGOS", document.Text);
    }

    [Fact]
    public void Render_WithProductCode_PrefixesProductLine()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            Lines =
            [
                new PosReceiptLine(
                    "Producto",
                    2m,
                    100m,
                    0m,
                    0m,
                    200m,
                    ProductCode: "1934")
            ]
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Contains("1934 - Producto", document.Text);
    }

    [Fact]
    public void Render_PrintsCurrentPaymentNumberAndPaymentDates()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            CurrentPaymentNumber = 2,
            ShowPaymentNumbers = true,
            Payments =
            [
                new PosReceiptPayment("Efectivo", 100m, 100m, new DateTime(2026, 12, 15, 10, 30, 0)),
                new PosReceiptPayment("Transferencia", 100m, 100m, new DateTime(2026, 12, 15, 11, 15, 0))
            ]
        };

        var document = new PosReceiptRenderer().Render(data);
        var lines = document.Text.Split(Environment.NewLine);

        Assert.Contains(lines, line => line == "Pago #2");
        Assert.Contains(lines, line => line.Trim() == "Pago #1  15/12/2026 10:30");
        Assert.Contains(lines, line => line.Trim() == "Pago #2  15/12/2026 11:15");
    }

    [Fact]
    public void Render_SaleInvoice_DoesNotShowPaymentNumbers()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            ShowPaymentList = false,
            Payments =
            [
                new PosReceiptPayment("Efectivo", 100m, 100m, new DateTime(2026, 12, 15, 10, 30, 0)),
                new PosReceiptPayment("Transferencia", 100m, 100m, new DateTime(2026, 12, 15, 11, 15, 0))
            ]
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.DoesNotContain("PAGOS", document.Text);
        Assert.DoesNotContain("Pago #", document.Text);
        Assert.DoesNotContain("15/12/2026 10:30", document.Text);
        Assert.DoesNotContain("Efectivo", document.Text);
        Assert.DoesNotContain("Transferencia", document.Text);
    }

    [Fact]
    public void Render_PrintsUserNameBelowSeller()
    {
        var document = new PosReceiptRenderer().Render(
            CreateData(width: 48, footer: "Gracias") with { UserName = "Admin" });

        var sellerIndex = document.Text.IndexOf("Vendedor", StringComparison.Ordinal);
        var userIndex = document.Text.IndexOf("Usuario", StringComparison.Ordinal);
        Assert.True(sellerIndex >= 0);
        Assert.True(userIndex > sellerIndex);
        Assert.Contains("Admin", document.Text);
    }

    [Fact]
    public void Render_RespectsConfiguredWidth()
    {
        var data = CreateData(width: 32, footer: "Gracias") with
        {
            Lines = [new PosReceiptLine("Producto con nombre muy largo para la tirilla", 2, 100m, 0m, 0m, 200m)]
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.All(document.Text.Split(Environment.NewLine), line => Assert.True(line.Length <= 32));
    }

    [Fact]
    public void Render_ConvertsAccentsToAsciiForPrinter()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            StoreName = "Niño Café"
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Contains("Nino Cafe", Encoding.ASCII.GetString(document.EscPosBytes));
    }

    [Fact]
    public void Render_QuotationMode_OmitsPaymentsAndAddsValidity()
    {
        var data = CreateData(width: 48, footer: "Gracias") with
        {
            DocumentLabel = "Cotización",
            SecondaryDateLabel = "Vence",
            SecondaryDate = new DateTime(2026, 12, 15),
            ShowPayments = false,
            Disclaimer = "Documento no válido como factura"
        };

        var document = new PosReceiptRenderer().Render(data);

        Assert.Contains("Cotización", document.Text);
        Assert.Contains("Vence", document.Text);
        Assert.Contains("Documento no válido como factura", document.Text);
        Assert.DoesNotContain("PAGOS", document.Text);
        Assert.DoesNotContain("PAGADO", document.Text);
    }

    private static bool ContainsSequence(byte[] data, byte[] sequence)
        => data.AsSpan().IndexOf(sequence) >= 0;

    private static PosReceiptData CreateData(int width, string footer)
        => new(
            "Tienda PR",
            "123456789",
            "Calle 1",
            "555-1234",
            "FV1",
            new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
            "Juan",
            "Ana",
            [new PosReceiptLine("Producto", 2m, 100m, 0m, 0m, 200m)],
            [new PosReceiptPayment("Efectivo", 200m)],
            200m,
            200m,
            width,
            footer,
            2,
            "Generic");
}
