namespace Sbx.Application.Clients;

public interface IClientRepository
{
    Task<IReadOnlyList<ClientRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken);

    Task<ClientDetailsDto?> GetByIdAsync(
        int idCliente,
        CancellationToken cancellationToken);

    Task<ClientFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);

    Task<int> CreateAsync(
        ClientWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idCliente,
        ClientWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int idCliente,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> IsDefaultClientAsync(
        int idCliente,
        CancellationToken cancellationToken);
}
