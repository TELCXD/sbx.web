using System.Globalization;
using Sbx.Application.Configuration;
using Sbx.Application.Printing;
using Sbx.Application.Quotations;
using Sbx.Application.Separados;
using Sbx.Application.Services;
using Sbx.Printing;

namespace Sbx.Application.Receipts;

public sealed class PosReceiptService(
    IParametroRepository parametroRepository,
    ISaleQueries saleQueries,
    IQuotationQueries quotationQueries,
    ITiendaQueries tiendaQueries,
    IPosReceiptRenderer renderer,
    IInvoiceTxtWriter txtWriter,
    IThermalPrinter printer,
    IPrintingSettings printingSettings,
    IPrintQueueService printQueue,
    IPrintTerminalService printTerminals,
    ISeparadoRepository separadoRepository) : IPosReceiptService
{
    public const string PrinterParameter = "Impresora";
    public const string WidthParameter = "Ancho tirilla";
    public const string FooterParameter = "Mensaje final tirilla";
    public const string BottomLinesParameter = "lineas abajo de la tirilla";

    public async Task<PosReceiptResult> GenerateAndPrintAsync(
        int idVenta,
        string? terminalCode,
        CancellationToken cancellationToken)
    {
        var (printerName, parameterError, terminalId) =
            await PrepareAsync(terminalCode, cancellationToken);

        PosReceiptDocument? document;
        string? buildError = null;
        try
        {
            document = await BuildDocumentAsync(idVenta, printerName, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            document = null;
            buildError = exception.Message;
        }

        var fileName = $"{Sanitize(document?.Number ?? "FV")}-{idVenta}.txt";
        return await PublishAsync(
            document,
            fileName,
            "Receipt",
            idVenta,
            terminalId,
            printerName,
            parameterError,
            buildError,
            cancellationToken);
    }

    public async Task<PosReceiptResult> GenerateAndPrintQuotationAsync(
        int idCotizacion,
        string? terminalCode,
        CancellationToken cancellationToken)
    {
        var (printerName, parameterError, terminalId) =
            await PrepareAsync(terminalCode, cancellationToken);

        PosReceiptDocument? document;
        string? buildError = null;
        try
        {
            document = await BuildQuotationDocumentAsync(idCotizacion, printerName, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            document = null;
            buildError = exception.Message;
        }

        var fileName = $"{Sanitize(document?.Number ?? "COT")}-{idCotizacion}.txt";
        return await PublishAsync(
            document,
            fileName,
            "Quotation",
            idCotizacion,
            terminalId,
            printerName,
            parameterError,
            buildError,
            cancellationToken);
    }

    public async Task<PosReceiptResult> GenerateAndPrintSeparadoAsync(
        int idSeparado,
        int? idAbono,
        string? terminalCode,
        CancellationToken cancellationToken)
    {
        var (printerName, parameterError, terminalId) =
            await PrepareAsync(terminalCode, cancellationToken);

        PosReceiptDocument? document;
        string? buildError = null;
        try
        {
            document = await BuildSeparadoDocumentAsync(
                idSeparado,
                idAbono,
                printerName,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            document = null;
            buildError = exception.Message;
        }

        var fileName = $"{Sanitize(document?.Number ?? "SEP")}-{idSeparado}.txt";
        return await PublishAsync(
            document,
            fileName,
            "Separado",
            idSeparado,
            terminalId,
            printerName,
            parameterError,
            buildError,
            cancellationToken);
    }

    private async Task<(string? PrinterName, string? ParameterError, int? TerminalId)> PrepareAsync(
        string? terminalCode,
        CancellationToken cancellationToken)
    {
        if (printingSettings.Mode != PrintingMode.Queue)
        {
            var (printerName, parameterError) = await ReadPrinterAsync(cancellationToken);
            return (printerName, parameterError, null);
        }

        int? terminalId = null;
        if (!string.IsNullOrWhiteSpace(terminalCode))
        {
            try
            {
                var terminal = await printTerminals.FindByCodeAsync(terminalCode, cancellationToken);
                terminalId = terminal?.Id;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // La venta no debe fallar porque no se pueda resolver la caja.
                _ = exception;
            }
        }

        return (null, null, terminalId);
    }


    private async Task<(string? PrinterName, string? ParameterError)> ReadPrinterAsync(
        CancellationToken cancellationToken)
    {
        string? printerName = null;
        string? parameterError = null;
        try
        {
            printerName = (await parametroRepository.GetValueAsync(PrinterParameter, cancellationToken))?.Trim();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            parameterError = exception.Message;
        }

        return (printerName, parameterError);
    }

    private async Task<PosReceiptResult> PublishAsync(
        PosReceiptDocument? document,
        string fileName,
        string documentType,
        int referenceId,
        int? terminalId,
        string? printerName,
        string? parameterError,
        string? buildError,
        CancellationToken cancellationToken)
    {
        string? txtPath = null;
        var txtError = buildError;
        var printError = parameterError;
        var printed = false;
        var queued = false;
        long? printJobId = null;

        if (document is not null)
        {
            try
            {
                txtPath = await txtWriter.WriteAsync(fileName, document.Text, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                txtError = exception.Message;
            }

            if (printingSettings.Mode == PrintingMode.Queue)
            {
                try
                {
                    printJobId = await printQueue.EnqueueAsync(
                        new PrintJobRequest(
                            documentType,
                            referenceId,
                            document.Number,
                            document.EscPosBytes,
                            terminalId),
                        cancellationToken);
                    queued = true;
                    printError = null;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    printError = exception.Message;
                }
            }
            else if (!string.IsNullOrWhiteSpace(parameterError))
            {
                printError = parameterError;
            }
            else if (string.IsNullOrWhiteSpace(printerName))
            {
                printError = $"No hay impresora configurada en el parámetro {PrinterParameter}.";
            }
            else
            {
                try
                {
                    await printer.PrintAsync(printerName, document.EscPosBytes, cancellationToken);
                    printed = true;
                    printError = null;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    printError = exception.Message;
                }
            }
        }

        return new PosReceiptResult(
            txtPath is not null,
            txtPath,
            txtError,
            printed,
            printError,
            printerName,
            printJobId,
            queued);
    }

    private async Task<PosReceiptDocument> BuildDocumentAsync(
        int idVenta,
        string? printerName,
        CancellationToken cancellationToken)
    {
        var tienda = await tiendaQueries.GetCurrentAsync(cancellationToken)
                     ?? throw new InvalidOperationException("No hay tienda activa para generar la factura.");
        var venta = await saleQueries.GetByIdAsync(tienda.IdTienda, idVenta, cancellationToken)
                    ?? throw new InvalidOperationException($"No se encontró la venta {idVenta}.");

        var (width, footer, bottomLines) = await ReadFormatAsync(cancellationToken);
        var receiptPayments = venta.Payments
            .Select(payment => new PosReceiptPayment(
                payment.MethodName,
                payment.Amount,
                payment.Received,
                payment.CreatedAt))
            .ToList();
        if (receiptPayments.Count == 0
            && !string.IsNullOrWhiteSpace(venta.PaymentMethodName))
        {
            receiptPayments.Add(new PosReceiptPayment(
                venta.PaymentMethodName,
                venta.Paid > 0m ? venta.Paid : venta.Total));
        }

        var data = new PosReceiptData(
            tienda.NombreRazonSocial ?? string.Empty,
            tienda.NumeroDocumento,
            tienda.Direccion,
            tienda.Telefono,
            venta.Number,
            venta.CreationDate,
            string.IsNullOrWhiteSpace(venta.ClientName) ? null : venta.ClientName,
            string.IsNullOrWhiteSpace(venta.SellerName) ? null : venta.SellerName,
            venta.Lines
                .GroupBy(line => new
                {
                    line.IdProducto,
                    line.PresentationName,
                    line.UnitPrice,
                    line.TaxName,
                    line.IdPromocion,
                    line.NombrePromocion
                })
                .Select(group =>
                {
                    var first = group.First();
                    var quantity = group.Sum(line => line.Quantity);
                    var discount = decimal.Round(
                        group.Sum(line => line.DiscountAmount),
                        2,
                        MidpointRounding.AwayFromZero);
                    var tax = decimal.Round(
                        group.Sum(line => line.TaxAmount),
                        2,
                        MidpointRounding.AwayFromZero);
                    var gross = decimal.Round(
                        first.UnitPrice * quantity,
                        2,
                        MidpointRounding.AwayFromZero);
                    var total = decimal.Round(
                        gross - discount + tax,
                        2,
                        MidpointRounding.AwayFromZero);
                    return new PosReceiptLine(
                        first.ProductName,
                        quantity,
                        first.UnitPrice,
                        discount,
                        tax,
                        total,
                        first.NombrePromocion,
                        ResolveProductCode(first.IdProducto, first.Sku));
                })
                .ToList(),
            receiptPayments,
            venta.Total,
            venta.Paid,
            width,
            footer,
            bottomLines,
            printerName ?? string.Empty,
            OpenCashDrawer: venta.Payments.Any(payment =>
                string.Equals(payment.MethodCode, "EF", StringComparison.OrdinalIgnoreCase)
                && payment.Amount > 0m),
            UserName: string.IsNullOrWhiteSpace(venta.UserActionName) ? null : venta.UserActionName,
            ShowPaymentList: false,
            ShowPaymentMethodOnReceived: true);

        return renderer.Render(data);
    }

    private async Task<PosReceiptDocument> BuildSeparadoDocumentAsync(
        int idSeparado,
        int? idAbono,
        string? printerName,
        CancellationToken cancellationToken)
    {
        var tienda = await tiendaQueries.GetCurrentAsync(cancellationToken)
                     ?? throw new InvalidOperationException("No hay tienda activa para generar el separado.");
        var separado = await separadoRepository.GetByIdAsync(tienda.IdTienda, idSeparado, cancellationToken)
                       ?? throw new InvalidOperationException($"No se encontró el separado {idSeparado}.");
        var (width, footer, bottomLines) = await ReadFormatAsync(cancellationToken);
        var abono = idAbono is int abonoId
            ? separado.Abonos.FirstOrDefault(item => item.IdAbono == abonoId)
            : null;
        var currentAbono = abono
            ?? separado.Abonos.LastOrDefault(item => item.Amount > 0m)
            ?? separado.Abonos.LastOrDefault();
        var openCashDrawer = abono is not null
            && string.Equals(abono.MethodCode, "EF", StringComparison.OrdinalIgnoreCase)
            && abono.Amount > 0m;
        int? currentPaymentNumber = null;
        if (currentAbono is not null)
        {
            var currentIndex = separado.Abonos
                .ToList()
                .FindIndex(item => item.IdAbono == currentAbono.IdAbono);
            if (currentIndex >= 0)
            {
                currentPaymentNumber = currentIndex + 1;
            }
        }
        var data = new PosReceiptData(
            tienda.NombreRazonSocial ?? string.Empty,
            tienda.NumeroDocumento,
            tienda.Direccion,
            tienda.Telefono,
            separado.Numero,
            currentAbono?.CreatedAt ?? separado.CreatedAt,
            string.IsNullOrWhiteSpace(separado.ClientName) ? null : separado.ClientName,
            string.IsNullOrWhiteSpace(separado.SellerName) ? null : separado.SellerName,
            separado.Lines
                .Select(line => new PosReceiptLine(
                    line.ProductName,
                    line.Quantity,
                    line.UnitPrice,
                    line.DiscountAmount,
                    line.TaxAmount,
                    decimal.Round(
                        line.UnitPrice * line.Quantity - line.DiscountAmount + line.TaxAmount,
                        2,
                        MidpointRounding.AwayFromZero),
                    line.NombrePromocion,
                    ResolveProductCode(line.IdProducto, line.Sku)))
                .ToList(),
            separado.Abonos
                .Select(item => new PosReceiptPayment(
                    item.MethodName,
                    item.Amount,
                    item.Received,
                    item.CreatedAt))
                .ToList(),
            separado.Total,
            separado.Abonado,
            width,
            footer,
            bottomLines,
            printerName ?? string.Empty,
            DocumentLabel: "Separado",
            SecondaryDateLabel: "Vence",
            SecondaryDate: separado.FechaVencimiento?.ToDateTime(TimeOnly.MinValue),
            ShowPayments: true,
            OpenCashDrawer: openCashDrawer,
            PendingBalance: separado.Saldo,
            UserName: string.IsNullOrWhiteSpace(separado.UserName) ? null : separado.UserName,
            CurrentPaymentNumber: currentPaymentNumber,
            ShowPaymentNumbers: true);

        return renderer.Render(data);
    }

    private async Task<PosReceiptDocument> BuildQuotationDocumentAsync(
        int idCotizacion,
        string? printerName,
        CancellationToken cancellationToken)
    {
        var tienda = await tiendaQueries.GetCurrentAsync(cancellationToken)
                     ?? throw new InvalidOperationException("No hay tienda activa para generar la cotización.");
        var quotation = await quotationQueries.GetByIdAsync(tienda.IdTienda, idCotizacion, cancellationToken)
                        ?? throw new InvalidOperationException($"No se encontró la cotización {idCotizacion}.");

        var (width, footer, bottomLines) = await ReadFormatAsync(cancellationToken);
        var data = new PosReceiptData(
            tienda.NombreRazonSocial ?? string.Empty,
            tienda.NumeroDocumento,
            tienda.Direccion,
            tienda.Telefono,
            quotation.Number,
            quotation.CreationDate,
            NormalizeName(quotation.ClientName),
            NormalizeName(quotation.SellerName),
            quotation.Lines
                .Select(line => new PosReceiptLine(
                    string.IsNullOrWhiteSpace(line.PresentationName)
                        ? line.ProductName
                        : $"{line.ProductName} ({line.PresentationName})",
                    line.Quantity,
                    line.UnitPrice,
                    line.DiscountAmount,
                    line.TaxAmount,
                    line.Total,
                    line.NombrePromocion,
                    ResolveProductCode(line.IdProducto, line.Sku)))
                .ToList(),
            [],
            quotation.Total,
            0m,
            width,
            footer,
            bottomLines,
            printerName ?? string.Empty,
            DocumentLabel: "Cotización",
            SecondaryDateLabel: "Vence",
            SecondaryDate: quotation.FechaVencimiento,
            ShowPayments: false,
            Disclaimer: "Documento no válido como factura");

        return renderer.Render(data);
    }

    private async Task<(int Width, string Footer, int BottomLines)> ReadFormatAsync(
        CancellationToken cancellationToken)
    {
        var widthValue = await ReadParameterAsync(WidthParameter, cancellationToken);
        var widthMm = int.TryParse(widthValue, out var parsedWidth) ? parsedWidth : 80;
        var width = widthMm >= 80 ? 48 : 32;
        var footer = await ReadParameterAsync(FooterParameter, cancellationToken) ?? string.Empty;
        var bottomValue = await ReadParameterAsync(BottomLinesParameter, cancellationToken);
        var bottomLines = int.TryParse(bottomValue, out var parsedBottomLines) ? parsedBottomLines : 0;
        return (width, footer, bottomLines);
    }

    private async Task<string?> ReadParameterAsync(
        string name,
        CancellationToken cancellationToken)
    {
        try
        {
            return await parametroRepository.GetValueAsync(name, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }

    private static string? NormalizeName(string? value)
        => string.IsNullOrWhiteSpace(value) || value == "-" ? null : value;

    private static string ResolveProductCode(int idProducto, string? sku)
        => string.IsNullOrWhiteSpace(sku)
            ? idProducto.ToString(CultureInfo.InvariantCulture)
            : sku.Trim();

    private static string Sanitize(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "FV" : sanitized;
    }
}
