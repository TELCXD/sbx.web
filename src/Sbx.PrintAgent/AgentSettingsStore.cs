using System.Text.Json;

namespace Sbx.PrintAgent;

public sealed class AgentSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public AgentSettingsStore()
    {
        DirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SbxPrintAgent");
        FilePath = Path.Combine(DirectoryPath, "settings.json");
    }

    public string DirectoryPath { get; }

    public string FilePath { get; }

    public AgentSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AgentSettings();
            }

            var json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AgentSettings>(json, JsonOptions);
            if (settings is null)
            {
                return new AgentSettings();
            }

            settings.ServerUrl = settings.ServerUrl?.Trim().TrimEnd('/') ?? string.Empty;
            settings.TerminalCode = settings.TerminalCode?.Trim().ToUpperInvariant() ?? string.Empty;
            settings.ApiKey = settings.ApiKey?.Trim() ?? string.Empty;
            settings.PrinterName = settings.PrinterName?.Trim() ?? string.Empty;
            settings.PollSeconds = settings.PollSeconds < 1 ? AgentSettings.DefaultPollSeconds : settings.PollSeconds;
            return settings;
        }
        catch (Exception exception)
        {
            AgentLog.Write($"No se pudo cargar la configuración: {exception.Message}");
            return new AgentSettings();
        }
    }

    public void Save(AgentSettings settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        settings.ServerUrl = settings.ServerUrl?.Trim().TrimEnd('/') ?? string.Empty;
        settings.TerminalCode = settings.TerminalCode?.Trim().ToUpperInvariant() ?? string.Empty;
        settings.ApiKey = settings.ApiKey?.Trim() ?? string.Empty;
        settings.PrinterName = settings.PrinterName?.Trim() ?? string.Empty;
        settings.PollSeconds = settings.PollSeconds < 1 ? AgentSettings.DefaultPollSeconds : settings.PollSeconds;

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(FilePath, json);
    }
}
