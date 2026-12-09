using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Sbx.Web.Services;

public sealed class CajaSelection(ProtectedLocalStorage storage)
{
    private const string StorageKey = "sbx.printTerminal";
    private bool _loaded;

    public string? Code { get; private set; }

    public event Action? TerminalsChanged;

    public void NotifyTerminalsChanged() => TerminalsChanged?.Invoke();

    public async Task EnsureLoadedAsync()
    {
        if (_loaded)
        {
            return;
        }

        try
        {
            var result = await storage.GetAsync<string>(StorageKey);
            Code = Normalize(result.Success ? result.Value : null);
            _loaded = true;
        }
        catch (InvalidOperationException)
        {
            // Todavía no hay circuito interactivo (prerender). Se reintenta después.
        }
        catch (Exception)
        {
            _loaded = true;
        }
    }

    public async Task SetAsync(string? code)
    {
        Code = Normalize(code);
        _loaded = true;

        try
        {
            if (Code is null)
            {
                await storage.DeleteAsync(StorageKey);
            }
            else
            {
                await storage.SetAsync(StorageKey, Code);
            }
        }
        catch (Exception)
        {
            // La selección queda solo en memoria para esta sesión.
        }
    }

    private static string? Normalize(string? code)
        => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
}
