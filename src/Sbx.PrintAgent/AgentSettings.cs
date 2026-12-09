namespace Sbx.PrintAgent;

public sealed class AgentSettings
{
    public const int DefaultPollSeconds = 2;

    public string ServerUrl { get; set; } = "http://sbx.runasp.net";

    public string TerminalCode { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string PrinterName { get; set; } = string.Empty;

    public int PollSeconds { get; set; } = DefaultPollSeconds;

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(ServerUrl)
           && !string.IsNullOrWhiteSpace(TerminalCode)
           && !string.IsNullOrWhiteSpace(ApiKey)
           && !string.IsNullOrWhiteSpace(PrinterName);
}
