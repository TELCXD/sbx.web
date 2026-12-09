using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Gastos;

public interface IGastoService
{
    Task<GastoDto> CreateAsync(
        GastoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoDto> UpdateAsync(
        int gastoId,
        GastoWriteRequest request,
        CancellationToken cancellationToken);

    Task VoidAsync(
        VoidGastoCommand command,
        CancellationToken cancellationToken);

    Task<GastoDto?> GetByIdAsync(
        int idTienda,
        int gastoId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoDto>> ListAsync(
        int idTienda,
        GastoFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoSupplierLookupItem>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken);
}

public sealed class GastoService(
    IGastoRepository repository,
    IGastoCatalogoRepository catalogoRepository,
    IClock clock,
    ICurrentUser currentUser) : IGastoService
{
    private const decimal MaxAmount = 99_999_999.99m;

    public async Task<GastoDto> CreateAsync(
        GastoWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "gastos", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        var normalized = await NormalizeAsync(request, cancellationToken);
        var now = await clock.NowAsync(cancellationToken);
        var id = await repository.CreateAsync(
            request.IdTienda,
            GetUserId(),
            normalized,
            now,
            cancellationToken);

        if (id <= 0)
        {
            throw new InvalidOperationException(
                "No se pudo registrar el gasto. Verifique que el proveedor esté activo.");
        }

        return await repository.GetByIdAsync(request.IdTienda, id, UserFilter, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener el gasto registrado.");
    }

    public async Task<GastoDto> UpdateAsync(
        int gastoId,
        GastoWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "gastos", "update");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        var existing = await repository.GetByIdAsync(
            request.IdTienda,
            gastoId,
            UserFilter,
            cancellationToken)
            ?? throw new InvalidOperationException("El gasto no existe o no tiene acceso a él.");

        if (string.Equals(existing.State, "ANULADO", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("No se puede editar un gasto anulado.");
        }

        var normalized = await NormalizeAsync(request, cancellationToken);
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateAsync(
            request.IdTienda,
            gastoId,
            UserFilter,
            normalized,
            now,
            cancellationToken);

        if (!updated)
        {
            throw new InvalidOperationException(
                "No se pudo actualizar el gasto. Verifique que siga registrado y el proveedor esté activo.");
        }

        return await repository.GetByIdAsync(request.IdTienda, gastoId, UserFilter, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener el gasto actualizado.");
    }

    public async Task VoidAsync(
        VoidGastoCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "gastos", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);

        var existing = await repository.GetByIdAsync(
            command.IdTienda,
            command.GastoId,
            UserFilter,
            cancellationToken)
            ?? throw new InvalidOperationException("El gasto no existe o no tiene acceso a él.");

        if (string.Equals(existing.State, "ANULADO", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El gasto ya está anulado.");
        }

        var reason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
        if (reason is { Length: > 200 })
        {
            throw new ArgumentException("El motivo de anulación no puede superar 200 caracteres.", nameof(command));
        }

        var now = await clock.NowAsync(cancellationToken);
        var voided = await repository.VoidAsync(
            command.IdTienda,
            command.GastoId,
            UserFilter,
            GetUserId(),
            reason,
            now,
            cancellationToken);

        if (!voided)
        {
            throw new InvalidOperationException(
                "No se pudo anular el gasto. Verifique que siga registrado y que tenga acceso a él.");
        }
    }

    public Task<GastoDto?> GetByIdAsync(
        int idTienda,
        int gastoId,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetByIdAsync(idTienda, gastoId, UserFilter, cancellationToken);
    }

    public Task<IReadOnlyList<GastoDto>> ListAsync(
        int idTienda,
        GastoFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "gastos", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var normalized = filter with
        {
            IdCategoriaGasto = filter.IdCategoriaGasto is > 0 ? filter.IdCategoriaGasto : null,
            IdSubcategoriaGasto = filter.IdSubcategoriaGasto is > 0 ? filter.IdSubcategoriaGasto : null,
            IdDetalleGasto = filter.IdDetalleGasto is > 0 ? filter.IdDetalleGasto : null,
            Term = NormalizeOptional(filter.Term),
            State = string.Equals(filter.State, "REGISTRADO", StringComparison.Ordinal)
                    || string.Equals(filter.State, "ANULADO", StringComparison.Ordinal)
                ? filter.State
                : null,
            Take = Math.Clamp(filter.Take, 1, 500)
        };

        return repository.ListAsync(idTienda, UserFilter, normalized, cancellationToken);
    }

    public Task<IReadOnlyList<GastoSupplierLookupItem>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.SearchSuppliersAsync(
            NormalizeOptional(term),
            Math.Clamp(take, 1, 50),
            cancellationToken);
    }

    private async Task<GastoWriteRequest> NormalizeAsync(
        GastoWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (request.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es obligatoria.", nameof(request));
        }

        if (request.IdCategoriaGasto <= 0
            || request.IdSubcategoriaGasto <= 0
            || request.IdDetalleGasto <= 0)
        {
            throw new ArgumentException(
                "Seleccione la categoría, la subcategoría y el detalle del gasto.",
                nameof(request));
        }

        var path = await catalogoRepository.GetDetallePathAsync(
            request.IdDetalleGasto,
            cancellationToken)
            ?? throw new ArgumentException("El detalle seleccionado no existe.", nameof(request));

        if (path.IdCategoriaGasto != request.IdCategoriaGasto
            || path.IdSubcategoriaGasto != request.IdSubcategoriaGasto)
        {
            throw new ArgumentException(
                "La categoría, la subcategoría y el detalle no corresponden a la misma jerarquía.",
                nameof(request));
        }

        if (request.Amount <= 0 || request.Amount > MaxAmount)
        {
            throw new ArgumentException("El valor del gasto debe ser mayor que cero.", nameof(request));
        }

        if (request.Fecha == default)
        {
            throw new ArgumentException("La fecha del gasto es obligatoria.", nameof(request));
        }

        var today = await clock.TodayAsync(cancellationToken);
        if (DateOnly.FromDateTime(request.Fecha) > today)
        {
            throw new ArgumentException("La fecha del gasto no puede ser futura.", nameof(request));
        }

        var reference = NormalizeOptional(request.Reference);
        if (reference is { Length: > 50 })
        {
            throw new ArgumentException("La referencia no puede superar 50 caracteres.", nameof(request));
        }

        if (request.IdProveedor is <= 0)
        {
            throw new ArgumentException("El proveedor seleccionado no es válido.", nameof(request));
        }

        return request with
        {
            Fecha = request.Fecha.Date,
            Category = path.Categoria,
            Subcategory = path.Subcategoria,
            Detail = path.Detalle,
            Reference = reference
        };
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
