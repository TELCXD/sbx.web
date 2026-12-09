namespace Sbx.Application.Receipts;

public enum PrintingMode
{
    Server,
    Queue
}

public interface IPrintingSettings
{
    PrintingMode Mode { get; }

    int JobExpirationMinutes { get; }

    int MaxAttempts { get; }
}
