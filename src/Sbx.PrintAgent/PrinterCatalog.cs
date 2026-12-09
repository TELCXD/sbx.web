using System.Drawing.Printing;

namespace Sbx.PrintAgent;

public static class PrinterCatalog
{
    public static IReadOnlyList<string> GetInstalledPrinters()
    {
        try
        {
            return PrinterSettings.InstalledPrinters
                .Cast<string>()
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception exception)
        {
            AgentLog.Write($"No se pudieron listar las impresoras: {exception.Message}");
            return [];
        }
    }
}
