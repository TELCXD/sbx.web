using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Promotions;

namespace Sbx.UnitTests;

public class PromotionPricingServiceTests
{
    [Fact]
    public async Task ResolveAsync_AppliesPercentagePromotion()
    {
        var service = CreateService(
            new PromotionPricingRule(
                1,
                "10%",
                PromotionTypeNames.Percentage,
                10m,
                null,
                1,
                null,
                new DateOnly(2026, 12, 31)));

        var result = await service.ResolveAsync(1, 2, 100m, CancellationToken.None);

        Assert.True(result.HasPromotion);
        Assert.Equal(90m, result.FinalPrice);
        Assert.Equal("10%", result.NombrePromocion);
        Assert.Equal(PromotionTypeNames.Percentage, result.Tipo);
        Assert.Equal(10m, result.Porcentaje);
        Assert.Equal(new DateOnly(2026, 12, 31), result.FechaFin);
    }

    [Fact]
    public async Task ResolveAsync_AppliesFixedValuePromotion()
    {
        var service = CreateService(
            new PromotionPricingRule(1, "Menos 15", PromotionTypeNames.FixedValue, null, 15m, 1, null));

        var result = await service.ResolveAsync(1, null, 100m, CancellationToken.None);

        Assert.Equal(85m, result.FinalPrice);
        Assert.Equal(15m, result.DiscountAmount);
        Assert.Equal(PromotionTypeNames.FixedValue, result.Tipo);
        Assert.Equal(15m, result.Valor);
    }

    [Fact]
    public async Task ResolveAsync_UsesBestPromotion()
    {
        var service = CreateService(
            new PromotionPricingRule(1, "10%", PromotionTypeNames.Percentage, 10m, null, 1, null),
            new PromotionPricingRule(2, "30 fijo", PromotionTypeNames.FixedValue, null, 30m, 1, null));

        var result = await service.ResolveAsync(1, null, 100m, CancellationToken.None);

        Assert.Equal(2, result.IdPromocion);
        Assert.Equal(70m, result.FinalPrice);
    }

    [Fact]
    public async Task ResolveAsync_IgnoresPromotionForAnotherPresentation()
    {
        var service = CreateService(
            new PromotionPricingRule(1, "Caja", PromotionTypeNames.Percentage, 10m, null, 1, 5));

        var result = await service.ResolveAsync(1, 6, 100m, CancellationToken.None);

        Assert.False(result.HasPromotion);
        Assert.Equal(100m, result.FinalPrice);
    }

    [Fact]
    public async Task ResolveForProductAsync_ReturnsResultPerPresentation()
    {
        var service = CreateService(
            new PromotionPricingRule(1, "10%", PromotionTypeNames.Percentage, 10m, null, 1, null),
            new PromotionPricingRule(2, "Caja 20%", PromotionTypeNames.Percentage, 20m, null, 1, 5));
        var presentations = new[]
        {
            Presentation(2, "Unidad", 100m),
            Presentation(5, "Caja", 1000m)
        };

        var result = await service.ResolveForProductAsync(1, presentations, CancellationToken.None);

        Assert.Equal(90m, result[2].FinalPrice);
        Assert.Equal(800m, result[5].FinalPrice);
        Assert.Equal(2, result[5].IdPromocion);
    }

    private static PromotionPricingService CreateService(params PromotionPricingRule[] rules)
        => new(new FakePromotionRepository(rules), new FakeClock());

    private static ProductPresentationDto Presentation(int id, string name, decimal price)
        => new(
            id,
            1,
            null,
            null,
            name,
            1m,
            price,
            null,
            false,
            false,
            true,
            0);

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 6));
    }

    private sealed class FakePromotionRepository(
        IReadOnlyList<PromotionPricingRule> rules) : IPromotionRepository
    {
        public Task<IReadOnlyList<PromotionPricingRule>> GetActiveForPricingAsync(
            IReadOnlyList<int> productIds,
            DateOnly today,
            CancellationToken cancellationToken)
            => Task.FromResult(rules);

        public Task<IReadOnlyList<PromotionListItem>> ListAsync(
            PromotionFilter filter,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PromotionDetailsDto?> GetByIdAsync(
            int idPromocion,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<PromotionTypeOption>> GetTypesAsync(
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> IsNameInUseAsync(
            string nombre,
            int? excludeIdPromocion,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            PromotionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int idPromocion,
            PromotionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> SetActiveAsync(
            int idPromocion,
            bool active,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> SoftDeleteAsync(
            int idPromocion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
