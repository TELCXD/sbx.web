using Microsoft.Extensions.DependencyInjection;
using Sbx.Application.Abstractions;
using Sbx.Application.Printing;

namespace Sbx.Web.Services;

public sealed class PrintStatusWaiter(
    IServiceScopeFactory scopeFactory,
    ICurrentUser currentUser)
{
    public async Task<PrintJobStatus?> WaitAsync(
        long jobId,
        CancellationToken cancellationToken = default)
    {
        var tenantId = currentUser.TenantId;
        if (tenantId is null)
        {
            return null;
        }

        var userId = currentUser.UserId ?? 0;
        var userName = currentUser.UserName;
        var idTienda = currentUser.IdTienda ?? 0;

        for (var attempt = 0; attempt < 8; attempt++)
        {
            await Task.Delay(800, cancellationToken);

            var status = await GetStatusAsync(
                jobId,
                userId,
                tenantId.Value,
                userName,
                idTienda,
                cancellationToken);

            if (status is null)
            {
                return null;
            }

            if (status.State is "Done" or "Failed" or "Expired")
            {
                return status;
            }
        }

        return await GetStatusAsync(
            jobId,
            userId,
            tenantId.Value,
            userName,
            idTienda,
            cancellationToken);
    }

    private async Task<PrintJobStatus?> GetStatusAsync(
        long jobId,
        int userId,
        int tenantId,
        string userName,
        int idTienda,
        CancellationToken cancellationToken)
    {
        // La consulta de estado usa su propia conexión para no compartir la
        // DbSession del circuito con el carrito u otras pantallas.
        await using var scope = scopeFactory.CreateAsyncScope();
        var scopedUser = scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        scopedUser.Set(userId, tenantId, userName, idTienda);

        var queue = scope.ServiceProvider.GetRequiredService<IPrintQueueService>();
        return await queue.GetStatusAsync(jobId, cancellationToken);
    }
}
