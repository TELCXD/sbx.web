namespace Sbx.PrintAgent;

public enum AgentState
{
    NotConfigured,
    Offline,
    Online
}

public sealed record AgentStatus(
    AgentState State,
    string? Message,
    DateTimeOffset? LastSuccess);

public sealed class PrintJobPoller : IDisposable
{
    private readonly AgentSettings _settings;
    private readonly ServerApiClient _client;
    private readonly RawPrintService _printer;
    private CancellationTokenSource? _cancellation;
    private Task? _loop;
    private bool _disposed;

    public PrintJobPoller(
        AgentSettings settings,
        ServerApiClient client,
        RawPrintService printer)
    {
        _settings = settings;
        _client = client;
        _printer = printer;
    }

    public AgentStatus Status { get; private set; } = new(AgentState.NotConfigured, null, null);

    public event Action<AgentStatus>? StatusChanged;

    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        _loop = Task.Run(() => LoopAsync(_cancellation.Token));
    }

    public void Stop()
    {
        var cancellation = _cancellation;
        if (cancellation is null)
        {
            return;
        }

        _cancellation = null;
        try
        {
            cancellation.Cancel();
            _loop?.Wait(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception)
        {
            AgentLog.Write($"Error deteniendo el poller: {exception.Message}");
        }
        finally
        {
            cancellation.Dispose();
            _loop = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private async Task LoopAsync(CancellationToken cancellationToken)
    {
        var failures = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!_settings.IsConfigured)
            {
                SetStatus(new AgentStatus(
                    AgentState.NotConfigured,
                    "Configure servidor, código de caja, clave e impresora.",
                    Status.LastSuccess));

                if (!await DelayAsync(TimeSpan.FromSeconds(5), cancellationToken))
                {
                    return;
                }

                continue;
            }

            try
            {
                var jobs = await _client.ClaimAsync(_settings, cancellationToken);
                foreach (var job in jobs)
                {
                    await ProcessAsync(job, cancellationToken);
                }

                failures = 0;
                SetStatus(new AgentStatus(
                    AgentState.Online,
                    jobs.Count == 0 ? null : $"{jobs.Count} trabajo(s) procesados.",
                    DateTimeOffset.Now));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                failures++;
                AgentLog.Write($"Error consultando la cola: {exception.Message}");
                SetStatus(new AgentStatus(AgentState.Offline, exception.Message, Status.LastSuccess));
            }

            var delay = failures == 0
                ? TimeSpan.FromSeconds(Math.Clamp(_settings.PollSeconds, 1, 30))
                : TimeSpan.FromSeconds(Math.Min(30, 2 * failures));

            if (!await DelayAsync(delay, cancellationToken))
            {
                return;
            }
        }
    }

    private async Task ProcessAsync(AgentJob job, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(job.Payload))
        {
            await SafeReportAsync(job.Id, false, "El trabajo no tiene contenido.", cancellationToken);
            return;
        }

        byte[] data;
        try
        {
            data = Convert.FromBase64String(job.Payload);
        }
        catch (FormatException)
        {
            await SafeReportAsync(job.Id, false, "El contenido del trabajo no es válido.", cancellationToken);
            return;
        }

        try
        {
            await _printer.PrintAsync(_settings.PrinterName, data, cancellationToken);
            AgentLog.Write($"Trabajo {job.Id} ({job.Tipo}) impreso en '{_settings.PrinterName}'.");
            await SafeReportAsync(job.Id, true, null, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            AgentLog.Write($"Error imprimiendo el trabajo {job.Id}: {exception.Message}");
            await SafeReportAsync(job.Id, false, exception.Message, cancellationToken);
        }
    }

    private async Task SafeReportAsync(
        long jobId,
        bool ok,
        string? error,
        CancellationToken cancellationToken)
    {
        try
        {
            await _client.ReportAsync(_settings, jobId, ok, error, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            AgentLog.Write($"No se pudo reportar el trabajo {jobId}: {exception.Message}");
        }
    }

    private void SetStatus(AgentStatus status)
    {
        if (Status.State == status.State && Status.Message == status.Message)
        {
            return;
        }

        Status = status;
        try
        {
            StatusChanged?.Invoke(status);
        }
        catch
        {
            // Un suscriptor no debe tumbar el poller.
        }
    }

    private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(delay, cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
