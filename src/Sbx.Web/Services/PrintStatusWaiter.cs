using Sbx.Application.Printing;

namespace Sbx.Web.Services;

public sealed class PrintStatusWaiter(IPrintQueueService queue)
{
    public async Task<PrintJobStatus?> WaitAsync(
        long jobId,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            await Task.Delay(800, cancellationToken);

            var status = await queue.GetStatusAsync(jobId, cancellationToken);
            if (status is null)
            {
                return null;
            }

            if (status.State is "Done" or "Failed" or "Expired")
            {
                return status;
            }
        }

        return await queue.GetStatusAsync(jobId, cancellationToken);
    }
}
