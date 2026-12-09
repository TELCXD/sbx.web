using Sbx.Printing;

namespace Sbx.PrintAgent;

public sealed class RawPrintService
{
    private readonly WindowsRawThermalPrinter _printer = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task PrintAsync(string printerName, byte[] data, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await _printer.PrintAsync(printerName, data, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
