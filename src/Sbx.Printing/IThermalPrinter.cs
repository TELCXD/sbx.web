namespace Sbx.Printing;

public interface IThermalPrinter
{
    Task PrintAsync(string printerName, byte[] data, CancellationToken cancellationToken);
}
