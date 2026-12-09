using System.Runtime.InteropServices;

namespace Sbx.Printing;

public sealed class WindowsRawThermalPrinter : IThermalPrinter
{
    public Task PrintAsync(string printerName, byte[] data, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        ArgumentNullException.ThrowIfNull(data);
        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException("La impresión térmica raw requiere Windows.");
        }

        if (!OpenPrinter(printerName, out var printer, IntPtr.Zero))
        {
            throw new InvalidOperationException(
                $"No se pudo abrir la impresora '{printerName}'. Código {Marshal.GetLastWin32Error()}.");
        }

        try
        {
            var document = new DocInfoW
            {
                pDocName = "Factura POS",
                pDatatype = "RAW"
            };

            if (StartDocPrinter(printer, 1, ref document) == 0)
            {
                throw new InvalidOperationException(
                    $"No se pudo iniciar el documento en '{printerName}'. Código {Marshal.GetLastWin32Error()}.");
            }

            if (!StartPagePrinter(printer))
            {
                throw new InvalidOperationException(
                    $"No se pudo iniciar la página en '{printerName}'. Código {Marshal.GetLastWin32Error()}.");
            }

            var buffer = Marshal.AllocHGlobal(data.Length);
            try
            {
                Marshal.Copy(data, 0, buffer, data.Length);
                if (!WritePrinter(printer, buffer, data.Length, out var written) || written != data.Length)
                {
                    throw new InvalidOperationException(
                        $"No se pudo escribir en '{printerName}'. Código {Marshal.GetLastWin32Error()}.");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            EndPagePrinter(printer);
            EndDocPrinter(printer);
        }
        finally
        {
            ClosePrinter(printer);
        }

        return Task.CompletedTask;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DocInfoW
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string pDocName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pDatatype;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", EntryPoint = "StartDocPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int StartDocPrinter(IntPtr hPrinter, int level, ref DocInfoW docInfo);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);
}
