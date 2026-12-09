using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Sales;

public interface ISuspendedSaleService
{
    Task<int> SuspendAsync(
        int? idVentaSuspendida,
        SuspendedSaleWriteRequest request,
        CancellationToken cancellationToken);

    Task<SuspendedSaleDto> RecoverAsync(
        int idTienda,
        int idVentaSuspendida,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
        int idTienda,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountAsync(
        int idTienda,
        CancellationToken cancellationToken);

    Task CancelAsync(
        int idTienda,
        int idVentaSuspendida,
        CancellationToken cancellationToken);
}

public sealed class SuspendedSaleService(
    IDbSession session,
    ISuspendedSaleRepository repository,
    IClock clock,
    ICurrentUser currentUser) : ISuspendedSaleService
{
    public async Task<int> SuspendAsync(
        int? idVentaSuspendida,
        SuspendedSaleWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "ventas", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        var normalized = Normalize(request);
        var now = await clock.NowAsync(cancellationToken);
        var userId = GetUserId();

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            int id;
            if (idVentaSuspendida is int existingId)
            {
                var existing = await repository.GetByIdAsync(
                    request.IdTienda,
                    existingId,
                    UserFilter,
                    cancellationToken)
                    ?? throw new InvalidOperationException(
                        "La venta suspendida no existe o no tiene acceso a ella.");

                if (!string.Equals(existing.State, "SUSPENDIDA", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("La venta suspendida ya no está disponible.");
                }

                var updated = await repository.UpdateAsync(
                    request.IdTienda,
                    existingId,
                    UserFilter,
                    userId,
                    normalized,
                    now,
                    cancellationToken);

                if (!updated)
                {
                    throw new InvalidOperationException("No se pudo actualizar la venta suspendida.");
                }

                id = existingId;
            }
            else
            {
                id = await repository.CreateAsync(
                    request.IdTienda,
                    userId,
                    normalized,
                    now,
                    cancellationToken);
            }

            await session.CommitAsync(cancellationToken);
            return id;
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<SuspendedSaleDto> RecoverAsync(
        int idTienda,
        int idVentaSuspendida,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        return RecoverCoreAsync(idTienda, idVentaSuspendida, cancellationToken);
    }

    public Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
        int idTienda,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.ListAsync(
            idTienda,
            UserFilter,
            Math.Clamp(take, 1, 200),
            cancellationToken);
    }

    public Task<int> CountAsync(
        int idTienda,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.CountAsync(idTienda, UserFilter, cancellationToken);
    }

    public async Task CancelAsync(
        int idTienda,
        int idVentaSuspendida,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var existing = await repository.GetByIdAsync(
            idTienda,
            idVentaSuspendida,
            UserFilter,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "La venta suspendida no existe o no tiene acceso a ella.");

        if (!string.Equals(existing.State, "SUSPENDIDA", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La venta suspendida ya no está disponible.");
        }

        var now = await clock.NowAsync(cancellationToken);
        var canceled = await repository.CancelAsync(
            idTienda,
            idVentaSuspendida,
            UserFilter,
            GetUserId(),
            now,
            cancellationToken);

        if (!canceled)
        {
            throw new InvalidOperationException("No se pudo anular la venta suspendida.");
        }
    }

    private async Task<SuspendedSaleDto> RecoverCoreAsync(
        int idTienda,
        int idVentaSuspendida,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetByIdAsync(
            idTienda,
            idVentaSuspendida,
            UserFilter,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "La venta suspendida no existe o no tiene acceso a ella.");

        if (!string.Equals(existing.State, "SUSPENDIDA", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La venta suspendida ya no está disponible.");
        }

        return existing;
    }

    private static SuspendedSaleWriteRequest Normalize(SuspendedSaleWriteRequest request)
    {
        if (request.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es obligatoria.", nameof(request));
        }

        if (request.IdCliente is null or <= 0)
        {
            throw new ArgumentException("Seleccione el cliente antes de suspender la venta.", nameof(request));
        }

        if (request.IdVendedor is null or <= 0)
        {
            throw new ArgumentException("Seleccione el vendedor antes de suspender la venta.", nameof(request));
        }

        if (request.Lines.Count == 0)
        {
            throw new ArgumentException("La venta suspendida debe tener al menos un item.", nameof(request));
        }

        var lines = new List<SuspendedSaleLineInput>(request.Lines.Count);
        foreach (var line in request.Lines)
        {
            if (line.IdProducto <= 0)
            {
                throw new ArgumentException("Hay un producto inválido en la venta suspendida.", nameof(request));
            }

            if (line.Quantity <= 0)
            {
                throw new ArgumentException("Las cantidades deben ser mayores que cero.", nameof(request));
            }

            if (line.UnitPrice < 0 || line.DiscountAmount < 0 || line.TaxAmount < 0)
            {
                throw new ArgumentException("Los valores de la venta suspendida no son válidos.", nameof(request));
            }

            lines.Add(line with
            {
                Sku = NormalizeOptional(line.Sku),
                Barcode = NormalizeOptional(line.Barcode),
                ProductName = string.IsNullOrWhiteSpace(line.ProductName)
                    ? "Producto"
                    : line.ProductName.Trim(),
                UnitOfMeasure = NormalizeOptional(line.UnitOfMeasure),
                Lot = NormalizeOptional(line.Lot),
                Expiration = string.IsNullOrWhiteSpace(line.Lot) ? null : line.Expiration,
                TaxName = string.IsNullOrWhiteSpace(line.TaxName)
                    ? "No aplica"
                    : line.TaxName.Trim(),
                Cost = line.Cost < 0 ? 0m : line.Cost,
                FactorBase = line.FactorBase <= 0 ? 1m : line.FactorBase,
                BaseQuantity = line.BaseQuantity > 0
                    ? line.BaseQuantity
                    : line.Quantity * (line.FactorBase <= 0 ? 1m : line.FactorBase)
            });
        }

        return request with
        {
            IdMetodoPago = request.IdMetodoPago is > 0 ? request.IdMetodoPago : null,
            IdCotizacion = request.IdCotizacion is > 0 ? request.IdCotizacion : null,
            Lines = lines
        };
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
