namespace Sbx.Application.Printing;

public interface IPrintQueueService
{
    Task<long> EnqueueAsync(PrintJobRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
        PrintTerminalIdentity terminal,
        int max,
        CancellationToken cancellationToken);

    Task CompleteAsync(
        PrintTerminalIdentity terminal,
        long jobId,
        bool ok,
        string? error,
        CancellationToken cancellationToken);

    Task<PrintJobStatus?> GetStatusAsync(long jobId, CancellationToken cancellationToken);

    Task<int> CountPendingAsync(CancellationToken cancellationToken);

    Task<int> CountPendingAsync(
        PrintTerminalIdentity terminal,
        CancellationToken cancellationToken);
}
