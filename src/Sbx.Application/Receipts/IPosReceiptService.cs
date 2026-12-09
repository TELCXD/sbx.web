namespace Sbx.Application.Receipts;

public interface IPosReceiptService
{
    Task<PosReceiptResult> GenerateAndPrintAsync(
        int idVenta,
        string? terminalCode,
        CancellationToken cancellationToken);

    Task<PosReceiptResult> GenerateAndPrintQuotationAsync(
        int idCotizacion,
        string? terminalCode,
        CancellationToken cancellationToken);
}
