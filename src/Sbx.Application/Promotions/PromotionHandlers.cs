using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Promotions;

public interface ICreatePromotionUseCase
{
    Task<int> ExecuteAsync(
        PromotionWriteRequest request,
        CancellationToken cancellationToken);
}

public interface IUpdatePromotionUseCase
{
    Task ExecuteAsync(
        int idPromocion,
        PromotionWriteRequest request,
        CancellationToken cancellationToken);
}

public interface ISetPromotionActiveUseCase
{
    Task ExecuteAsync(
        int idPromocion,
        bool active,
        CancellationToken cancellationToken);
}

public interface IDeletePromotionUseCase
{
    Task ExecuteAsync(
        int idPromocion,
        CancellationToken cancellationToken);
}

public sealed class CreatePromotionHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IPromotionRepository repository,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository) : ICreatePromotionUseCase
{
    public async Task<int> ExecuteAsync(
        PromotionWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "promociones", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        var normalized = await PromotionValidator.NormalizeAsync(
            request,
            repository,
            productRepository,
            presentationRepository,
            tenantId,
            cancellationToken);

        if (await repository.IsNameInUseAsync(normalized.Nombre, null, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe una promoción con ese nombre.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var id = await repository.CreateAsync(normalized, userId, now, cancellationToken);
            await session.CommitAsync(cancellationToken);
            return id;
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

public sealed class UpdatePromotionHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IPromotionRepository repository,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository) : IUpdatePromotionUseCase
{
    public async Task ExecuteAsync(
        int idPromocion,
        PromotionWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "promociones", "update");
        if (idPromocion <= 0)
        {
            throw new ArgumentException(
                "El id de la promoción debe ser mayor que cero.",
                nameof(idPromocion));
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        _ = await repository.GetByIdAsync(idPromocion, cancellationToken)
            ?? throw new InvalidOperationException("La promoción no existe.");

        var normalized = await PromotionValidator.NormalizeAsync(
            request,
            repository,
            productRepository,
            presentationRepository,
            tenantId,
            cancellationToken);

        if (await repository.IsNameInUseAsync(normalized.Nombre, idPromocion, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe una promoción con ese nombre.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var updated = await repository.UpdateAsync(
                idPromocion,
                normalized,
                userId,
                now,
                cancellationToken);
            if (!updated)
            {
                throw new InvalidOperationException("La promoción no existe.");
            }

            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

public sealed class SetPromotionActiveHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPromotionRepository repository) : ISetPromotionActiveUseCase
{
    public async Task ExecuteAsync(
        int idPromocion,
        bool active,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "promociones", "update");
        _ = TenantScope.GetTenantId(currentUser);
        if (idPromocion <= 0)
        {
            throw new ArgumentException(
                "El id de la promoción debe ser mayor que cero.",
                nameof(idPromocion));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.SetActiveAsync(
            idPromocion,
            active,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("La promoción no existe.");
        }
    }
}

public sealed class DeletePromotionHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPromotionRepository repository) : IDeletePromotionUseCase
{
    public async Task ExecuteAsync(
        int idPromocion,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "promociones", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        if (idPromocion <= 0)
        {
            throw new ArgumentException(
                "El id de la promoción debe ser mayor que cero.",
                nameof(idPromocion));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var deleted = await repository.SoftDeleteAsync(
            idPromocion,
            userId,
            now,
            cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("La promoción no existe.");
        }
    }
}

internal static class PromotionValidator
{
    public static async Task<PromotionWriteRequest> NormalizeAsync(
        PromotionWriteRequest request,
        IPromotionRepository repository,
        IProductRepository productRepository,
        IProductPresentationRepository presentationRepository,
        int tenantId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = request.Nombre?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw new ArgumentException("El nombre de la promoción es obligatorio.", nameof(request));
        }

        if (name.Length > 100)
        {
            throw new ArgumentException(
                "El nombre de la promoción no puede superar 100 caracteres.",
                nameof(request));
        }

        var types = await repository.GetTypesAsync(cancellationToken);
        var type = types.FirstOrDefault(item => item.Id == request.IdTipoPromocion)
            ?? throw new ArgumentException("El tipo de promoción no es válido.", nameof(request));

        decimal? percentage = null;
        decimal? value = null;

        if (string.Equals(type.Name, PromotionTypeNames.Percentage, StringComparison.OrdinalIgnoreCase))
        {
            if (request.Porcentaje is not decimal requestedPercentage
                || requestedPercentage <= 0m
                || requestedPercentage > 100m)
            {
                throw new ArgumentException(
                    "El porcentaje debe ser mayor que 0 y menor o igual a 100.",
                    nameof(request));
            }

            percentage = decimal.Round(requestedPercentage, 2, MidpointRounding.AwayFromZero);
        }
        else if (string.Equals(type.Name, PromotionTypeNames.FixedValue, StringComparison.OrdinalIgnoreCase))
        {
            if (request.Valor is not decimal requestedValue || requestedValue <= 0m)
            {
                throw new ArgumentException(
                    "El valor fijo debe ser mayor que cero.",
                    nameof(request));
            }

            value = decimal.Round(requestedValue, 4, MidpointRounding.AwayFromZero);
        }
        else
        {
            throw new ArgumentException("El tipo de promoción no es válido.", nameof(request));
        }

        if (request.FechaInicio is DateOnly start
            && request.FechaFin is DateOnly end
            && end < start)
        {
            throw new ArgumentException(
                "La fecha final no puede ser menor que la fecha inicial.",
                nameof(request));
        }

        var targets = request.Targets ?? [];
        if (targets.Count == 0)
        {
            throw new ArgumentException(
                "La promoción debe tener al menos un producto o presentación.",
                nameof(request));
        }

        var distinctTargets = targets
            .GroupBy(target => (target.IdProducto, target.IdPresentacion))
            .Select(group => group.First())
            .ToList();

        if (distinctTargets.Count != targets.Count)
        {
            throw new ArgumentException(
                "Hay productos o presentaciones repetidos en la promoción.",
                nameof(request));
        }

        if (distinctTargets.Any(target => target.IdProducto <= 0))
        {
            throw new ArgumentException(
                "Hay un producto inválido en la promoción.",
                nameof(request));
        }

        var productIds = distinctTargets
            .Select(target => target.IdProducto)
            .Distinct()
            .ToArray();
        var products = await productRepository.GetByIdsAsync(productIds, cancellationToken);
        if (products.Count != productIds.Length)
        {
            throw new ArgumentException(
                "Hay productos inactivos o inexistentes en la promoción.",
                nameof(request));
        }

        foreach (var target in distinctTargets.Where(target => target.IdPresentacion is not null))
        {
            var presentation = await presentationRepository.GetByIdAsync(
                tenantId,
                target.IdPresentacion!.Value,
                cancellationToken);

            if (presentation is null
                || presentation.IdProducto != target.IdProducto
                || !presentation.Activo)
            {
                throw new ArgumentException(
                    "La presentación seleccionada no pertenece al producto o está inactiva.",
                    nameof(request));
            }
        }

        return new PromotionWriteRequest(
            name,
            request.IdTipoPromocion,
            percentage,
            value,
            request.FechaInicio,
            request.FechaFin,
            request.Activo,
            distinctTargets);
    }
}
