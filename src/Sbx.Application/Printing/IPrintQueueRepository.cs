namespace Sbx.Application.Printing;

public interface IPrintQueueRepository
{
    Task<long> EnqueueAsync(
        int tenantId,
        int? idTienda,
        int? idTerminal,
        string documentType,
        int? referenceId,
        string? title,
        string payload,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
        int tenantId,
        int? idTienda,
        int terminalId,
        int max,
        int expirationMinutes,
        int maxAttempts,
        CancellationToken cancellationToken);

    Task CompleteAsync(
        int tenantId,
        int terminalId,
        long jobId,
        bool ok,
        string? error,
        int maxAttempts,
        CancellationToken cancellationToken);

    Task<PrintJobStatus?> GetStatusAsync(
        int tenantId,
        long jobId,
        CancellationToken cancellationToken);

    Task<int> CountPendingAsync(
        int tenantId,
        CancellationToken cancellationToken);
}
