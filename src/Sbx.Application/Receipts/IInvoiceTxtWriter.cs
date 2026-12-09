namespace Sbx.Application.Receipts;

public interface IInvoiceTxtWriter
{
    Task<string> WriteAsync(string fileName, string content, CancellationToken cancellationToken);
}
