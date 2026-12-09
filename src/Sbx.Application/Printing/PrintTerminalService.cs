using Sbx.Application.Abstractions;
using Sbx.Application.Receipts;

namespace Sbx.Application.Printing;

public sealed class PrintTerminalService(
    IPrintTerminalRepository terminals,
    IPrintQueueService queue,
    IPrintingSettings settings,
    ICurrentUser currentUser) : IPrintTerminalService
{
    public Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(CancellationToken cancellationToken)
        => terminals.ListAsync(RequireTenant(), cancellationToken);

    public async Task<PrintTerminalCreated> CreateAsync(
        string code,
        string name,
        int? idTienda,
        CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var normalizedCode = NormalizeCode(code);
        if (normalizedCode.Length == 0)
        {
            throw new InvalidOperationException("El código de la caja es obligatorio.");
        }

        if (await terminals.FindByCodeAsync(tenantId, normalizedCode, cancellationToken) is not null)
        {
            throw new InvalidOperationException($"Ya existe una caja con el código '{normalizedCode}'.");
        }

        var apiKey = PrintTerminalKey.Generate();
        var id = await terminals.CreateAsync(
            tenantId,
            normalizedCode,
            name?.Trim() ?? normalizedCode,
            idTienda,
            PrintTerminalKey.Hash(apiKey),
            cancellationToken);

        var info = await terminals.GetAsync(tenantId, id, cancellationToken)
                   ?? new PrintTerminalInfo(id, normalizedCode, name ?? normalizedCode, idTienda, true, null, 0);

        return new PrintTerminalCreated(info, apiKey);
    }

    public Task<bool> UpdateAsync(
        int id,
        PrintTerminalUpdate update,
        CancellationToken cancellationToken)
        => terminals.UpdateAsync(RequireTenant(), id, update, cancellationToken);

    public async Task<string?> RegenerateKeyAsync(int id, CancellationToken cancellationToken)
    {
        var apiKey = PrintTerminalKey.Generate();
        var updated = await terminals.UpdateKeyAsync(
            RequireTenant(),
            id,
            PrintTerminalKey.Hash(apiKey),
            cancellationToken);

        return updated ? apiKey : null;
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
        => terminals.DeleteAsync(RequireTenant(), id, cancellationToken);

    public Task<PrintTerminalIdentity?> FindByCodeAsync(
        string? code,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(code);
        if (normalizedCode.Length == 0)
        {
            return Task.FromResult<PrintTerminalIdentity?>(null);
        }

        return terminals.FindByCodeAsync(RequireTenant(), normalizedCode, cancellationToken);
    }

    public Task<PrintTerminalAccount?> AuthenticateAsync(
        string? apiKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Task.FromResult<PrintTerminalAccount?>(null);
        }

        string hash;
        try
        {
            hash = PrintTerminalKey.Hash(apiKey);
        }
        catch (ArgumentException)
        {
            return Task.FromResult<PrintTerminalAccount?>(null);
        }

        return terminals.FindByKeyHashAsync(hash, cancellationToken);
    }

    public Task TouchAsync(int terminalId, CancellationToken cancellationToken)
        => terminals.TouchAsync(terminalId, cancellationToken);

    public Task<PrintTerminalInfo?> GetAsync(int id, CancellationToken cancellationToken)
        => terminals.GetAsync(RequireTenant(), id, cancellationToken);

    public async Task<long?> EnqueueTestAsync(int id, CancellationToken cancellationToken)
    {
        if (settings.Mode != PrintingMode.Queue)
        {
            throw new InvalidOperationException(
                "La impresión está configurada en modo Servidor. Cambie Printing:Mode a Queue.");
        }

        var terminal = await terminals.GetAsync(RequireTenant(), id, cancellationToken);
        if (terminal is null)
        {
            return null;
        }

        return await queue.EnqueueAsync(
            new PrintJobRequest(
                "Test",
                null,
                $"Prueba de impresión ({terminal.Code})",
                PrintTestPayload.Create(),
                terminal.Id),
            cancellationToken);
    }

    private int RequireTenant()
        => currentUser.TenantId
           ?? throw new InvalidOperationException("No hay una empresa activa para la impresión.");

    private static string NormalizeCode(string? code)
        => string.IsNullOrWhiteSpace(code)
            ? string.Empty
            : code.Trim().ToUpperInvariant();
}
