namespace Sbx.Application.Receipts;

public interface ICashClosureReceiptService
{
    Task<PosReceiptResult> GenerateAndPrintAsync(
        int sessionId,
        string? terminalCode,
        CancellationToken cancellationToken);
}
