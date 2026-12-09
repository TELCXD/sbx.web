namespace Sbx.Application.Promotions;

public interface IPromotionQueries
{
    Task<IReadOnlyList<PromotionListItem>> ListAsync(
        PromotionFilter filter,
        CancellationToken cancellationToken);

    Task<PromotionDetailsDto?> GetByIdAsync(
        int idPromocion,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PromotionTypeOption>> GetTypesAsync(
        CancellationToken cancellationToken);
}

public sealed class PromotionQueries(IPromotionRepository repository) : IPromotionQueries
{
    public Task<IReadOnlyList<PromotionListItem>> ListAsync(
        PromotionFilter filter,
        CancellationToken cancellationToken)
        => repository.ListAsync(filter, cancellationToken);

    public Task<PromotionDetailsDto?> GetByIdAsync(
        int idPromocion,
        CancellationToken cancellationToken)
        => repository.GetByIdAsync(idPromocion, cancellationToken);

    public Task<IReadOnlyList<PromotionTypeOption>> GetTypesAsync(
        CancellationToken cancellationToken)
        => repository.GetTypesAsync(cancellationToken);
}
