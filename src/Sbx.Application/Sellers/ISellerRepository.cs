namespace Sbx.Application.Sellers;

public interface ISellerRepository
{
    Task<IReadOnlyList<SellerRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken);

    Task<SellerDetailsDto?> GetByIdAsync(
        int idVendedor,
        CancellationToken cancellationToken);

    Task<SellerFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);

    Task<int> CreateAsync(
        SellerWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idVendedor,
        SellerWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int idVendedor,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> IsDocumentInUseAsync(
        int? excludeId,
        string document,
        CancellationToken cancellationToken);
}
