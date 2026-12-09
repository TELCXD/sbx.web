using Sbx.Application.Abstractions;
using Sbx.Application.Receipts;

namespace Sbx.Application.Printing;

public sealed class PrintQueueService(
    IPrintQueueRepository repository,
    ICurrentUser currentUser,
    IPrintingSettings settings) : IPrintQueueService
{
    public Task<long> EnqueueAsync(
        PrintJobRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tenantId = RequireTenant();
        var payload = Convert.ToBase64String(request.Payload);

        return repository.EnqueueAsync(
            tenantId,
            currentUser.IdTienda,
            request.TerminalId,
            request.DocumentType,
            request.ReferenceId,
            request.Title,
            payload,
            cancellationToken);
    }

    public Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
        PrintTerminalIdentity terminal,
        int max,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        return repository.ClaimAsync(
            terminal.TenantId,
            terminal.IdTienda,
            terminal.Id,
            max <= 0 ? 5 : max,
            settings.JobExpirationMinutes,
            settings.MaxAttempts,
            cancellationToken);
    }

    public Task CompleteAsync(
        PrintTerminalIdentity terminal,
        long jobId,
        bool ok,
        string? error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        return repository.CompleteAsync(
            terminal.TenantId,
            terminal.Id,
            jobId,
            ok,
            error,
            settings.MaxAttempts,
            cancellationToken);
    }

    public Task<PrintJobStatus?> GetStatusAsync(
        long jobId,
        CancellationToken cancellationToken)
        => repository.GetStatusAsync(RequireTenant(), jobId, cancellationToken);

    public Task<int> CountPendingAsync(CancellationToken cancellationToken)
        => repository.CountPendingAsync(RequireTenant(), cancellationToken);

    public Task<int> CountPendingAsync(
        PrintTerminalIdentity terminal,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        return repository.CountPendingAsync(terminal.TenantId, cancellationToken);
    }

    private int RequireTenant()
        => currentUser.TenantId
           ?? throw new InvalidOperationException("No hay una empresa activa para la impresión.");
}
