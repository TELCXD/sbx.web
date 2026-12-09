using System.Text;
using Microsoft.AspNetCore.Hosting;
using Sbx.Application.Receipts;

namespace Sbx.Web.Services;

public sealed class InvoiceTxtWriter(IWebHostEnvironment environment) : IInvoiceTxtWriter
{
    public async Task<string> WriteAsync(
        string fileName,
        string content,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(environment.ContentRootPath, "factura");
        Directory.CreateDirectory(directory);

        var invalid = Path.GetInvalidFileNameChars();
        var safeFileName = new string(fileName
            .Select(character => invalid.Contains(character) ? '_' : character)
            .ToArray());
        var path = Path.Combine(directory, safeFileName);

        await File.WriteAllTextAsync(path, content, new UTF8Encoding(false), cancellationToken);
        return path;
    }
}
