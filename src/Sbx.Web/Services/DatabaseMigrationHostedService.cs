using Sbx.Infrastructure.Data;

namespace Sbx.Web.Services;

public sealed class DatabaseMigrationHostedService(
    MigrationRunner runner,
    DatabaseMigrationState state,
    ILogger<DatabaseMigrationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // No bloquea el arranque del host: la compuerta de disponibilidad
        // mantiene las peticiones dinámicas hasta que las migraciones terminen.
        await Task.Yield();

        try
        {
            await runner.MigrateAsync(stoppingToken);
            state.MarkReady();
            logger.LogInformation("Migraciones de base de datos aplicadas.");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            state.MarkFailed("La inicialización de la base de datos fue cancelada.");
        }
        catch (Exception exception)
        {
            state.MarkFailed(exception.Message);
            logger.LogError(exception, "No se pudieron aplicar las migraciones de base de datos.");
        }
    }
}
