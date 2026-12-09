using Sbx.Application.Receipts;

namespace Sbx.Web.Services;

public sealed class PrintingSettings : IPrintingSettings
{
    public PrintingSettings(IConfiguration configuration)
    {
        var section = configuration.GetSection("Printing");
        Mode = string.Equals(section["Mode"], "Queue", StringComparison.OrdinalIgnoreCase)
            ? PrintingMode.Queue
            : PrintingMode.Server;
        JobExpirationMinutes = ReadPositive(section["JobExpirationMinutes"], 15);
        MaxAttempts = ReadPositive(section["MaxAttempts"], 3);
    }

    public PrintingMode Mode { get; }

    public int JobExpirationMinutes { get; }

    public int MaxAttempts { get; }

    private static int ReadPositive(string? value, int fallback)
        => int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;
}
