namespace Sbx.Application.Printing;

public sealed record PrintTerminalAccount(
    PrintTerminalIdentity Identity,
    bool Active);

public interface IPrintTerminalRepository
{
    Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(
        int tenantId,
        CancellationToken cancellationToken);

    Task<PrintTerminalInfo?> GetAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        int tenantId,
        string code,
        string name,
        int? idTienda,
        string apiKeyHash,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int tenantId,
        int id,
        PrintTerminalUpdate update,
        CancellationToken cancellationToken);

    Task<bool> UpdateKeyAsync(
        int tenantId,
        int id,
        string apiKeyHash,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken);

    Task<PrintTerminalIdentity?> FindByCodeAsync(
        int tenantId,
        string code,
        CancellationToken cancellationToken);

    Task<PrintTerminalAccount?> FindByKeyHashAsync(
        string apiKeyHash,
        CancellationToken cancellationToken);

    Task TouchAsync(
        int terminalId,
        CancellationToken cancellationToken);
}
