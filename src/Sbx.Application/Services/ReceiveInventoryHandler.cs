using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface IReceiveInventoryUseCase
{
    Task ExecuteAsync(StockReceiptHeader header, CancellationToken cancellationToken);
}

public sealed class ReceiveInventoryHandler(
    IDbSession session,
    ICurrentUser currentUser,
    IStockRepository stockRepository,
    IProductPresentationRepository presentationRepository) : IReceiveInventoryUseCase
{
    public async Task ExecuteAsync(StockReceiptHeader header, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(header);
        PermissionGuard.Ensure(currentUser, "inventario", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(header.IdTienda, currentUser.IdTienda);

        if (header.Lines.Count == 0)
        {
            throw new ArgumentException("La entrada debe tener al menos una línea.", nameof(header));
        }

        if (header.Lines.Any(line => line.Quantity <= 0))
        {
            throw new ArgumentException("Las cantidades deben ser mayores que cero.", nameof(header));
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        var userId = currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var tenantId = TenantScope.GetTenantId(currentUser);
        var normalizedLines = new List<StockReceiptLine>(header.Lines.Count);
        foreach (var line in header.Lines)
        {
            var presentation = line.IdPresentacion is int presentationId
                ? await presentationRepository.GetByIdAsync(tenantId, presentationId, cancellationToken)
                : null;

            if (line.IdPresentacion is not null
                && (presentation is null || presentation.IdProducto != line.IdProducto || !presentation.Activo))
            {
                throw new InvalidOperationException(
                    "La presentación seleccionada no pertenece al producto o está inactiva.");
            }

            var factor = presentation?.FactorBase ?? 1m;
            var presentationQuantity = line.Quantity;
            var baseQuantity = decimal.Round(
                presentationQuantity * factor,
                4,
                MidpointRounding.AwayFromZero);
            var baseCost = presentation is null
                ? line.Cost
                : decimal.Round(line.Cost / factor, 4, MidpointRounding.AwayFromZero);

            normalizedLines.Add(line with
            {
                Expiration = line.Expiration == default(DateOnly)
                    ? StockReceiptLine.NoExpiration
                    : line.Expiration,
                Quantity = baseQuantity,
                CantidadBase = baseQuantity,
                CantidadPresentacion = presentationQuantity,
                FactorPresentacion = factor,
                Cost = baseCost,
                PresentationName = presentation?.Nombre ?? line.PresentationName
            });
        }

        var normalized = header with { IdUserAction = userId, Lines = normalizedLines };

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            await stockRepository.CreateReceiptAsync(normalized, cancellationToken);
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
