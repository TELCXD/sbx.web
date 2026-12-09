using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;
using Sbx.Domain.Inventory;

namespace Sbx.Application.Services;

public interface IInventoryMovementUseCase
{
    Task ExecuteAsync(StockMovementRequest request, CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(StockMovementRequest request, CancellationToken cancellationToken);
}

public sealed class InventoryMovementHandler(
    IDbSession session,
    ICurrentUser currentUser,
    IStockRepository stockRepository,
    IProductPresentationRepository presentationRepository) : IInventoryMovementUseCase
{
    public async Task ExecuteAsync(
        StockMovementRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);
        EnsureContext(request.IdTienda);
        PermissionGuard.Ensure(currentUser, "inventario", "create");

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            await ExecuteCoreAsync(request, cancellationToken);
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ExecuteInTransactionAsync(
        StockMovementRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);
        EnsureContext(request.IdTienda);
        await ExecuteCoreAsync(request, cancellationToken);
    }

    private async Task ExecuteCoreAsync(
        StockMovementRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var presentation = request.IdPresentacion is int presentationId
            ? await presentationRepository.GetByIdAsync(
                TenantScope.GetTenantId(currentUser),
                presentationId,
                cancellationToken)
            : null;

        if (request.IdPresentacion is not null
            && (presentation is null || presentation.IdProducto != request.IdProducto || !presentation.Activo))
        {
            throw new InvalidOperationException(
                "La presentación seleccionada no pertenece al producto o está inactiva.");
        }

        var factor = presentation?.FactorBase ?? 1m;
        var baseQuantity = decimal.Round(
            request.Cantidad * factor,
            4,
            MidpointRounding.AwayFromZero);

        if (request.Tipo == StockMovementType.Entrada)
        {
            var idTipoEntrada = request.IdTipoEntrada
                ?? await stockRepository.GetEntryTypeIdAsync("Ajuste positivo", cancellationToken);
            var lot = string.IsNullOrWhiteSpace(request.Lot)
                ? "SIN-LOTE"
                : request.Lot.Trim();
            var line = new StockReceiptLine(
                request.IdProducto,
                lot,
                request.Expiration ?? StockReceiptLine.NoExpiration,
                baseQuantity,
                presentation is null
                    ? request.CostoUnitario
                    : decimal.Round(request.CostoUnitario / factor, 4, MidpointRounding.AwayFromZero),
                0,
                0,
                request.IdPresentacion,
                presentation?.Nombre,
                factor,
                baseQuantity,
                request.Cantidad);
            var header = new StockReceiptHeader(
                request.IdTienda,
                idTipoEntrada,
                request.IdProveedor,
                null,
                null,
                request.Comentario,
                userId,
                [line]);
            await stockRepository.CreateReceiptAsync(header, cancellationToken);
            return;
        }

        var lots = await stockRepository.GetLotsAsync(
            request.IdTienda,
            request.IdProducto,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Lot))
        {
            var requestedLot = request.Lot.Trim();
            lots = lots
                .Where(lot => string.Equals(lot.Lot, requestedLot, StringComparison.OrdinalIgnoreCase)
                    && (request.Expiration is null || lot.Expiration == request.Expiration.Value))
                .ToList();

            if (lots.Count == 0)
            {
                throw new InvalidOperationException(
                    "El lote seleccionado no existe o no tiene stock.");
            }
        }

        var allocations = InventoryAllocationPolicy.Allocate(lots, baseQuantity);
        var output = new StockOutputHeader(
            request.IdTienda,
            request.IdProducto,
            request.Comentario,
            userId,
            allocations,
            request.IdTipoSalida,
            request.IdProveedor,
            request.IdPresentacion,
            presentation?.Nombre,
            factor,
            request.Cantidad);
        await stockRepository.CreateOutputAsync(output, cancellationToken);
    }

    private void EnsureContext(int idTienda)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
    }

    private static void Validate(StockMovementRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es inválida.", nameof(request));
        }

        if (request.IdProducto <= 0)
        {
            throw new ArgumentException("El producto es inválido.", nameof(request));
        }

        if (request.Cantidad <= 0)
        {
            throw new ArgumentException("La cantidad debe ser mayor que cero.", nameof(request));
        }

        if (request.CostoUnitario < 0)
        {
            throw new ArgumentException("El costo unitario es inválido.", nameof(request));
        }

        if (request.Lot?.Trim().Length > 40)
        {
            throw new ArgumentException("El lote no puede superar 40 caracteres.", nameof(request));
        }

        if (!Enum.IsDefined(request.Tipo))
        {
            throw new ArgumentException("El tipo de movimiento es inválido.", nameof(request));
        }
    }
}
