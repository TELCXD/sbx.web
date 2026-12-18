using Sbx.Application.Cash;
using Sbx.Application.Receipts;

namespace Sbx.UnitTests;

public class CashClosureTicketRendererTests
{
    [Fact]
    public void Render_IncludesClosureDataAndEscPosHeader()
    {
        var totals = new CashTotals(
            Sales: 1000m,
            Cash: 600m,
            Nequi: 100m,
            DaviPlata: 50m,
            BancolombiaQr: 50m,
            Transferencia: 100m,
            TarjetaCredito: 50m,
            TarjetaDebito: 50m,
            CashOut: 20m,
            Sistecredito: 30m);
        var data = new CashClosureTicketData(
            "Tienda PR",
            "123456789",
            "Calle 1",
            "555-1234",
            10,
            "admin",
            new DateTime(2026, 12, 6, 8, 0, 0),
            new DateTime(2026, 12, 6, 18, 0, 0),
            100m,
            680m,
            totals,
            680m,
            0m,
            48,
            "Gracias por su visita",
            0,
            "Impresora");

        var document = new CashClosureTicketRenderer().Render(data);

        Assert.Equal("CIERRE-10", document.Number);
        Assert.Contains("CIERRE DE CAJA", document.Text);
        Assert.Contains("Efectivo esperado", document.Text);
        Assert.Contains("Diferencia", document.Text);
        Assert.Contains("1.000,00", document.Text);
        Assert.Contains("680,00", document.Text);
        Assert.Contains("Sistecredito", document.Text);
        Assert.Contains("30,00", document.Text);
        Assert.Contains("Gracias por su visita", document.Text);
        Assert.True(document.EscPosBytes.Length > 4);
        Assert.Equal(0x1B, document.EscPosBytes[0]);
        Assert.Equal(0x40, document.EscPosBytes[1]);
    }
}
