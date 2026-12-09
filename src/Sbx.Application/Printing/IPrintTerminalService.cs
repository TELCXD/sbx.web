namespace Sbx.Application.Printing;

public interface IPrintTerminalService
{
    Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(CancellationToken cancellationToken);

    Task<PrintTerminalCreated> CreateAsync(
        string code,
        string name,
        int? idTienda,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int id,
        PrintTerminalUpdate update,
        CancellationToken cancellationToken);

    Task<string?> RegenerateKeyAsync(int id, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);

    Task<PrintTerminalIdentity?> FindByCodeAsync(string? code, CancellationToken cancellationToken);

    Task<PrintTerminalAccount?> AuthenticateAsync(string? apiKey, CancellationToken cancellationToken);

    Task TouchAsync(int terminalId, CancellationToken cancellationToken);

    Task<PrintTerminalInfo?> GetAsync(int id, CancellationToken cancellationToken);

    Task<long?> EnqueueTestAsync(int id, CancellationToken cancellationToken);
}
