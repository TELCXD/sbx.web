namespace Sbx.Web.Services;

public sealed class DatabaseMigrationState
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsReady { get; private set; }

    public string? Error { get; private set; }

    public void MarkReady()
    {
        IsReady = true;
        _ready.TrySetResult();
    }

    public void MarkFailed(string error)
    {
        Error = error;
        _ready.TrySetResult();
    }

    public async Task<bool> WaitForReadyAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (IsReady)
        {
            return true;
        }

        if (Error is not null)
        {
            return false;
        }

        var completed = await Task.WhenAny(_ready.Task, Task.Delay(timeout, cancellationToken));
        return completed == _ready.Task && IsReady;
    }
}
