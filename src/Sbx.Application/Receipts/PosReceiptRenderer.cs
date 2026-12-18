using System.Globalization;
using System.Text;

namespace Sbx.Application.Receipts;

public sealed class PosReceiptRenderer : IPosReceiptRenderer
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public PosReceiptDocument Render(PosReceiptData data)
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
        Pair(data.DocumentLabel, data.Number);
        Pair("Fecha", data.CreationDate.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));

        if (data.SecondaryDate is { } secondaryDate)
        {
            Pair(
                data.SecondaryDateLabel ?? "Vence",
                secondaryDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
        }

        if (data.CurrentPaymentNumber is int currentPaymentNumber)
        {
            lines.Add($"Pago #{currentPaymentNumber}");
        }

        if (!string.IsNullOrWhiteSpace(data.ClientName))
        {
            Pair("Cliente", data.ClientName);
        }

        if (!string.IsNullOrWhiteSpace(data.SellerName))
        {
            Pair("Vendedor", data.SellerName);
        }

        if (!string.IsNullOrWhiteSpace(data.UserName))
        {
            Pair("Usuario", data.UserName);
        }

        Separator('-');

        foreach (var line in data.Lines)
        {
            var productTitle = string.IsNullOrWhiteSpace(line.ProductCode)
                ? line.ProductName
                : $"{line.ProductCode.Trim()} - {line.ProductName}";
            lines.Add(Truncate(productTitle, width));
            if (!string.IsNullOrWhiteSpace(line.PromotionName))
            {
                lines.Add(Truncate($"  Promo: {line.PromotionName}", width));
            }

            Pair($"  {Format(line.Quantity)} x {Format(line.UnitPrice)}", Format(line.Total));

            if (line.DiscountAmount != 0)
            {
                Pair("  Descuento", $"-{Format(line.DiscountAmount)}");
            }

            if (line.TaxAmount != 0)
            {
                Pair("  Impuesto", Format(line.TaxAmount));
            }
        }

        Separator('-');
        Pair("TOTAL", Format(data.Total));
        if (data.ShowPayments)
        {
            var received = 0m;
            if (data.ShowPaymentMethodOnReceived && data.Payments.Count > 0)
            {
                foreach (var payment in data.Payments)
                {
                    var paymentReceived = payment.Received > 0m
                        ? payment.Received
                        : payment.Amount;
                    received += paymentReceived;
                    var label = string.IsNullOrWhiteSpace(payment.MethodName)
                        ? "RECIBIDO"
                        : $"RECIBIDO ({payment.MethodName})";
                    Pair(label, Format(paymentReceived));
                }
            }
            else
            {
                received = data.Payments.Sum(payment => payment.Received);
                if (received <= 0m)
                {
                    received = data.Paid;
                }

                Pair("RECIBIDO", Format(received));
            }

            var change = received - data.Total;
            if (change > 0m)
            {
                Pair("CAMBIO", Format(change));
            }

            if (data.PendingBalance is decimal pendingBalance)
            {
                Pair("SALDO", Format(pendingBalance));
            }

            if (data.ShowPaymentList)
            {
                Separator('-');
                lines.Add("PAGOS");

                for (var index = 0; index < data.Payments.Count; index++)
                {
                    var payment = data.Payments[index];
                    if (data.ShowPaymentNumbers)
                    {
                        var paymentLabel = $"Pago #{index + 1}";
                        if (payment.CreatedAt is DateTime paymentDate)
                        {
                            paymentLabel += $"  {paymentDate.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}";
                        }

                        lines.Add(paymentLabel);
                    }

                    Pair(payment.MethodName, Format(payment.Amount));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(data.Disclaimer))
        {
            Separator('-');
            Center(data.Disclaimer);
        }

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
        return new PosReceiptDocument(text, BuildEscPos(text, data.OpenCashDrawer), data.Number);
    }

    private static byte[] BuildEscPos(string text, bool openCashDrawer)
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[] { 0x1B, 0x40 });
        stream.Write(new byte[] { 0x1B, 0x61, 0x00 });
        stream.Write(Encoding.ASCII.GetBytes(ToPosAscii(text)));
        stream.Write(new byte[] { 0x1D, 0x56, 0x42, 0x01 });
        if (openCashDrawer)
        {
            // ESC p m t1 t2: pulso al pin 2 del cajón monedero (50 ms on, 500 ms off).
            stream.Write(new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA });
        }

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
