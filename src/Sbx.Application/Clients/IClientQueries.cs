namespace Sbx.Application.Clients;

public interface IClientQueries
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
}
