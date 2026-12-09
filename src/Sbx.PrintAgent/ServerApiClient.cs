using System.Net.Http.Json;
using System.Text.Json;

namespace Sbx.PrintAgent;

public sealed record AgentJob(long Id, string? Tipo, string? Titulo, string? Payload);

public sealed record AgentPing(bool Ok, DateTimeOffset? ServerTimeUtc, string? Terminal, int Pending, string? Error);

public sealed class ServerApiException(string message, int? statusCode = null) : Exception(message)
{
    public int? StatusCode { get; } = statusCode;
}

public sealed class ServerApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public async Task<AgentPing> PingAsync(AgentSettings settings, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, settings, "ping");
        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw Failure(response, body);
        }

        var ping = JsonSerializer.Deserialize<AgentPing>(body, JsonOptions);
        return ping ?? new AgentPing(true, null, settings.TerminalCode, 0, null);
    }

    public async Task<IReadOnlyList<AgentJob>> ClaimAsync(
        AgentSettings settings,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, settings, "claim");
        request.Content = JsonContent.Create(new { });

        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw Failure(response, body);
        }

        var payload = JsonSerializer.Deserialize<ClaimResponse>(body, JsonOptions);
        return payload?.Jobs ?? [];
    }

    public async Task ReportAsync(
        AgentSettings settings,
        long jobId,
        bool ok,
        string? error,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, settings, $"jobs/{jobId}/result");
        request.Content = JsonContent.Create(new { ok, error });

        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw Failure(response, body);
        }
    }

    public void Dispose() => _http.Dispose();

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        AgentSettings settings,
        string relativePath)
    {
        var baseUrl = (settings.ServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (baseUrl.Length == 0)
        {
            throw new ServerApiException("No hay servidor configurado en el agente.");
        }

        var request = new HttpRequestMessage(
            method,
            $"{baseUrl}/api/print/agent/{relativePath}");
        request.Headers.TryAddWithoutValidation("X-Sbx-Key", settings.ApiKey);
        request.Headers.TryAddWithoutValidation("X-Sbx-Terminal", settings.TerminalCode);
        return request;
    }

    private static ServerApiException Failure(HttpResponseMessage response, string body)
    {
        string? message = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String)
            {
                message = error.GetString();
            }
        }
        catch (JsonException)
        {
            // Cuerpo no JSON: se usa el mensaje genérico.
        }

        message = string.IsNullOrWhiteSpace(message)
            ? $"El servidor respondió {(int)response.StatusCode} {response.ReasonPhrase}."
            : message;

        return new ServerApiException(message, (int)response.StatusCode);
    }

    private sealed record ClaimResponse(List<AgentJob>? Jobs);
}
