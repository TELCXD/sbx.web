using Sbx.Application.Configuration;
using Sbx.Application.Printing;
using Sbx.Application.Quotations;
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
    IPrintTerminalService printTerminals) : IPosReceiptService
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
                .Select(line =>
                {
                    var gross = decimal.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero);
                    var subtotal = decimal.Round(gross - line.DiscountAmount, 2, MidpointRounding.AwayFromZero);
                    var total = decimal.Round(subtotal + line.TaxAmount, 2, MidpointRounding.AwayFromZero);
                    return new PosReceiptLine(
                        string.IsNullOrWhiteSpace(line.PresentationName)
                            ? line.ProductName
                            : $"{line.ProductName} ({line.PresentationName})",
                        line.Quantity,
                        line.UnitPrice,
                        line.DiscountAmount,
                        line.TaxAmount,
                        total,
                        line.NombrePromocion);
                })
                .ToList(),
            venta.Payments
                .Select(payment => new PosReceiptPayment(payment.MethodName, payment.Amount, payment.Received))
                .ToList(),
            venta.Total,
            venta.Paid,
            width,
            footer,
            bottomLines,
            printerName ?? string.Empty,
            OpenCashDrawer: venta.Payments.Any(payment =>
                string.Equals(payment.MethodCode, "EF", StringComparison.OrdinalIgnoreCase)
                && payment.Amount > 0m));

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
                    line.NombrePromocion))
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

    private static string Sanitize(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "FV" : sanitized;
    }
}
