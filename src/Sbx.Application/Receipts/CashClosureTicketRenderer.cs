using System.Globalization;
using System.Text;

namespace Sbx.Application.Receipts;

public sealed class CashClosureTicketRenderer : ICashClosureTicketRenderer
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public PosReceiptDocument Render(CashClosureTicketData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var width = Math.Clamp(data.Width, 24, 64);
        var lines = new List<string>();

        void Center(string value) => lines.Add(CenterText(value, width));
        void Separator(char character) => lines.Add(new string(character, width));
        void Pair(string left, string right) => lines.Add(PairText(left, right, width));

        Center(data.StoreName);
        if (!string.IsNullOrWhiteSpace(data.StoreDocument))
        {
            Center(data.StoreDocument);
        }

        if (!string.IsNullOrWhiteSpace(data.StoreAddress))
        {
            Center(data.StoreAddress);
        }

        if (!string.IsNullOrWhiteSpace(data.StorePhone))
        {
            Center($"Tel: {data.StorePhone}");
        }

        Separator('=');
        Pair("CIERRE DE CAJA", $"#{data.SessionId}");
        Pair(
            "Fecha",
            (data.ClosedAt ?? data.OpenedAt).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
        Pair("Usuario", data.UserName);
        Pair("Apertura", data.OpenedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));

        if (data.ClosedAt is { } closedAt)
        {
            Pair("Cierre", closedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
        }

        Separator('-');
        Pair("Monto inicial", Format(data.DeclaredOpeningAmount));
        Pair("Monto final", Format(data.DeclaredClosingAmount));

        Separator('-');
        lines.Add("TOTALES");
        Pair("Ventas", Format(data.Totals.Sales));
        Pair("Efectivo", Format(data.Totals.Cash));
        Pair("Nequi", Format(data.Totals.Nequi));
        Pair("Sistecredito", Format(data.Totals.Sistecredito));
        Pair("DaviPlata", Format(data.Totals.DaviPlata));
        Pair("Bancolombia QR", Format(data.Totals.BancolombiaQr));
        Pair("Transferencia", Format(data.Totals.Transferencia));
        Pair("Tarjeta crédito", Format(data.Totals.TarjetaCredito));
        Pair("Tarjeta débito", Format(data.Totals.TarjetaDebito));
        Pair("Salidas efectivo", Format(data.Totals.CashOut));

        Separator('-');
        Pair("Efectivo esperado", Format(data.ExpectedCash));
        Pair("Diferencia", Format(data.Difference));
        Separator('=');

        if (!string.IsNullOrWhiteSpace(data.Footer))
        {
            Center(data.Footer);
        }

        for (var index = 0; index < Math.Clamp(data.BottomLines, 0, 20); index++)
        {
            lines.Add(string.Empty);
        }

        var text = string.Join(Environment.NewLine, lines) + Environment.NewLine;
        return new PosReceiptDocument(text, BuildEscPos(text), $"CIERRE-{data.SessionId}");
    }

    private static byte[] BuildEscPos(string text)
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[] { 0x1B, 0x40 });
        stream.Write(new byte[] { 0x1B, 0x61, 0x00 });
        stream.Write(Encoding.ASCII.GetBytes(ToPosAscii(text)));
        stream.Write(new byte[] { 0x1D, 0x56, 0x42, 0x01 });
        return stream.ToArray();
    }

    private static string ToPosAscii(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();

        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (character <= 127)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static string Format(decimal value)
        => value.ToString("N2", Culture);

    private static string CenterText(string value, int width)
    {
        var text = Truncate(value, width);
        var remaining = width - text.Length;
        var left = remaining / 2;
        return new string(' ', left) + text + new string(' ', remaining - left);
    }

    private static string PairText(string left, string right, int width)
    {
        var rightText = Truncate(right, Math.Max(1, width / 2));
        var leftText = Truncate(left, width - rightText.Length);
        var spaces = Math.Max(0, width - leftText.Length - rightText.Length);
        return leftText + new string(' ', spaces) + rightText;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (maxLength <= 0)
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
