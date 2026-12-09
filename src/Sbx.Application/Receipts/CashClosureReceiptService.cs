using Sbx.Application.Configuration;
using Sbx.Application.Printing;
using Sbx.Application.Services;
using Sbx.Printing;

namespace Sbx.Application.Receipts;

public sealed class CashClosureReceiptService(
    IParametroRepository parametroRepository,
    ITiendaQueries tiendaQueries,
    ICashSessionService cashSessionService,
    ICashClosureTicketRenderer renderer,
    IInvoiceTxtWriter txtWriter,
    IThermalPrinter printer,
    IPrintingSettings printingSettings,
    IPrintQueueService printQueue,
    IPrintTerminalService printTerminals) : ICashClosureReceiptService
{
    public async Task<PosReceiptResult> GenerateAndPrintAsync(
        int sessionId,
        string? terminalCode,
        CancellationToken cancellationToken)
    {
        string? printerName;
        string? parameterError;
        int? terminalId = null;

        if (printingSettings.Mode == PrintingMode.Queue)
        {
            printerName = null;
            parameterError = null;
            if (!string.IsNullOrWhiteSpace(terminalCode))
            {
                try
                {
                    var terminal = await printTerminals.FindByCodeAsync(terminalCode, cancellationToken);
                    terminalId = terminal?.Id;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // El cierre no debe fallar porque no se pueda resolver la caja.
                    _ = exception;
                }
            }
        }
        else
        {
            (printerName, parameterError) = await ReadPrinterAsync(cancellationToken);
        }

        PosReceiptDocument? document = null;
        string? buildError = null;
        try
        {
            document = await BuildDocumentAsync(sessionId, printerName, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            buildError = exception.Message;
        }

        var fileName = $"CIERRE-{sessionId}-{DateTime.Now:yyyyMMddHHmmss}.txt";
        return await PublishAsync(
            document,
            fileName,
            sessionId,
            terminalId,
            printerName,
            parameterError,
            buildError,
            cancellationToken);
    }

    private async Task<PosReceiptDocument> BuildDocumentAsync(
        int sessionId,
        string? printerName,
        CancellationToken cancellationToken)
    {
        var tienda = await tiendaQueries.GetCurrentAsync(cancellationToken)
                     ?? throw new InvalidOperationException("No hay tienda activa para generar el ticket de cierre.");
        var session = await cashSessionService.GetByIdAsync(tienda.IdTienda, sessionId, cancellationToken)
                      ?? throw new InvalidOperationException($"No se encontró la sesión de caja {sessionId}.");

        if (session.ClosedAt is null)
        {
            throw new InvalidOperationException("La caja aún no está cerrada.");
        }

        var (width, footer, bottomLines) = await ReadFormatAsync(cancellationToken);
        var expectedCash = session.DeclaredOpeningAmount + session.Totals.Cash - session.Totals.CashOut;
        var data = new CashClosureTicketData(
            tienda.NombreRazonSocial ?? string.Empty,
            tienda.NumeroDocumento,
            tienda.Direccion,
            tienda.Telefono,
            session.Id,
            session.UserName,
            session.OpenedAt,
            session.ClosedAt,
            session.DeclaredOpeningAmount,
            session.DeclaredClosingAmount ?? 0m,
            session.Totals,
            expectedCash,
            session.Difference ?? 0m,
            width,
            footer,
            bottomLines,
            printerName ?? string.Empty);

        return renderer.Render(data);
    }

    private async Task<(string? PrinterName, string? ParameterError)> ReadPrinterAsync(
        CancellationToken cancellationToken)
    {
        string? printerName = null;
        string? parameterError = null;
        try
        {
            printerName = (await parametroRepository.GetValueAsync(
                PosReceiptService.PrinterParameter,
                cancellationToken))?.Trim();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            parameterError = exception.Message;
        }

        return (printerName, parameterError);
    }

    private async Task<(int Width, string Footer, int BottomLines)> ReadFormatAsync(
        CancellationToken cancellationToken)
    {
        var widthValue = await ReadParameterAsync(
            PosReceiptService.WidthParameter,
            cancellationToken);
        var widthMm = int.TryParse(widthValue, out var parsedWidth) ? parsedWidth : 80;
        var width = widthMm >= 80 ? 48 : 32;
        var footer = await ReadParameterAsync(
            PosReceiptService.FooterParameter,
            cancellationToken) ?? string.Empty;
        var bottomValue = await ReadParameterAsync(
            PosReceiptService.BottomLinesParameter,
            cancellationToken);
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

    private async Task<PosReceiptResult> PublishAsync(
        PosReceiptDocument? document,
        string fileName,
        int sessionId,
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
                            "CashClosure",
                            sessionId,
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
                printError = $"No hay impresora configurada en el parámetro {PosReceiptService.PrinterParameter}.";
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
}
