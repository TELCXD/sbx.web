namespace Sbx.Application.Promotions;

public interface IPromotionRepository
{
    Task<IReadOnlyList<PromotionListItem>> ListAsync(
        PromotionFilter filter,
        CancellationToken cancellationToken);

    Task<PromotionDetailsDto?> GetByIdAsync(
        int idPromocion,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PromotionTypeOption>> GetTypesAsync(
        CancellationToken cancellationToken);

    Task<bool> IsNameInUseAsync(
        string nombre,
        int? excludeIdPromocion,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        PromotionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idPromocion,
        PromotionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int idPromocion,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> SoftDeleteAsync(
        int idPromocion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PromotionPricingRule>> GetActiveForPricingAsync(
        IReadOnlyList<int> productIds,
        DateOnly today,
        CancellationToken cancellationToken);
}
