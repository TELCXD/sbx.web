using Sbx.Application.Abstractions;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.Application.CreditNotes;

public interface ICreateCreditNoteUseCase
{
    Task<CreateCreditNoteResult> ExecuteAsync(
        CreateCreditNoteCommand command,
        CancellationToken cancellationToken);
}

public sealed class CreateCreditNoteHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    ICreditNoteRepository repository,
    INumberingRepository numberingRepository,
    IStockRepository stockRepository,
    IPackageAssemblyRepository? packageAssemblyRepository = null) : ICreateCreditNoteUseCase
{
    public const int CreditNoteDocumentType = 22;
    public const string InventoryEntryType = "Nota crédito";
    public const string ReturnLot = "DEVOLUCION";

    public async Task<CreateCreditNoteResult> ExecuteAsync(
        CreateCreditNoteCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "notacredito", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var motivo = command.Motivo?.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("El motivo de la nota crédito es obligatorio.", nameof(command));
        }

        if (motivo.Length > 255)
        {
            throw new ArgumentException("El motivo no puede superar 255 caracteres.", nameof(command));
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var sale = await repository.GetSaleAsync(
                tenantId,
                command.IdTienda,
                command.IdVenta,
                UserFilter,
                forUpdate: true,
                cancellationToken)
                ?? throw new InvalidOperationException("La venta no existe o no está disponible.");

            if (!string.Equals(sale.Estado, "FACTURADA", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Solo se pueden anular ventas en estado FACTURADA.");
            }

            if (sale.Lines.Count == 0)
            {
                throw new InvalidOperationException("La venta no tiene líneas para anular.");
            }

            if (await repository.ExistsForSaleAsync(tenantId, command.IdTienda, command.IdVenta, cancellationToken))
            {
                throw new InvalidOperationException("La venta ya tiene una nota crédito registrada.");
            }

            var number = await numberingRepository.ReserveAsync(
                command.IdTienda,
                CreditNoteDocumentType,
                cancellationToken);
            var now = await clock.NowAsync(cancellationToken);

            var creditNote = new CreditNote
            {
                TenantId = tenantId,
                IdTienda = command.IdTienda,
                IdVenta = command.IdVenta,
                Prefijo = number.Prefijo,
                Consecutivo = number.Consecutivo,
                Motivo = motivo,
                Estado = "REGISTRADA",
                EstadoDIAN = "PENDIENTE EMITIR",
                CreationDate = now,
                IdUserAction = userId,
                Lines = sale.Lines.Select(line => new CreditNoteLine
                {
                    IdDetalleVenta = line.IdDetalleVenta,
                    IdProducto = line.IdProducto,
                    Sku = line.Sku,
                    Barcode = line.Barcode,
                    ProductName = line.ProductName,
                    Quantity = line.Quantity,
                    BaseQuantity = line.BaseQuantity,
                    IdPresentacion = line.IdPresentacion,
                    PresentationName = line.PresentationName,
                    FactorBase = line.FactorBase,
                    UnitOfMeasure = line.UnitOfMeasure,
                    UnitPrice = line.UnitPrice,
                    DiscountAmount = line.DiscountAmount,
                    TaxName = line.TaxName,
                    TaxAmount = line.TaxAmount,
                    Expiration = line.Expiration,
                    Cost = line.Cost,
                    IdPromocion = line.IdPromocion,
                    NombrePromocion = line.NombrePromocion,
                    TipoPromocion = line.TipoPromocion,
                    ValorPromocion = line.ValorPromocion,
                    FinPromocion = line.FinPromocion
                }).ToList()
            };

            var idNotaCredito = await repository.CreateAsync(creditNote, cancellationToken);
            await RegisterInventoryEntryAsync(
                tenantId,
                command.IdTienda,
                sale,
                number,
                motivo,
                userId,
                cancellationToken);
            await repository.MarkSaleAnnuledAsync(
                tenantId,
                command.IdTienda,
                command.IdVenta,
                userId,
                now,
                cancellationToken);
            await session.CommitAsync(cancellationToken);

            return new CreateCreditNoteResult(idNotaCredito, number.ToString(), creditNote.Total);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task RegisterInventoryEntryAsync(
        int tenantId,
        int idTienda,
        CreditNoteSaleDto sale,
        DocumentNumber number,
        string motivo,
        int userId,
        CancellationToken cancellationToken)
    {
        var receiptLines = new List<StockReceiptLine>();

        foreach (var line in sale.Lines.Where(line => line.IsInventoryTracked))
        {
            if (string.Equals(line.TipoProducto, "Paquete", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(line.Lot)
                && packageAssemblyRepository is not null)
            {
                var assembly = await packageAssemblyRepository.GetByLotAsync(
                    tenantId,
                    idTienda,
                    line.IdProducto,
                    line.Lot,
                    cancellationToken);
                if (assembly is not null
                    && string.Equals(assembly.Estado, "REGISTRADO", StringComparison.OrdinalIgnoreCase))
                {
                    AddPackageComponentReturns(
                        assembly,
                        line.BaseQuantity > 0m ? line.BaseQuantity : line.Quantity,
                        receiptLines);
                    continue;
                }
            }

            var quantity = line.BaseQuantity > 0m ? line.BaseQuantity : line.Quantity;
            receiptLines.Add(new StockReceiptLine(
                line.IdProducto,
                GetReturnLot(line.Lot),
                line.Expiration ?? InventoryDates.NoExpiration,
                quantity,
                line.Cost,
                0m,
                0m,
                line.IdPresentacion,
                string.IsNullOrWhiteSpace(line.PresentationName) ? null : line.PresentationName,
                line.FactorBase > 0m ? line.FactorBase : 1m,
                quantity,
                line.Quantity));
        }

        if (receiptLines.Count == 0)
        {
            return;
        }

        var idTipoEntrada = await stockRepository.GetEntryTypeIdAsync(
            InventoryEntryType,
            cancellationToken);
        var receipt = new StockReceiptHeader(
            idTienda,
            idTipoEntrada,
            null,
            null,
            number.ToString(),
            $"Nota crédito {number} - venta {sale.Number} - {motivo}",
            userId,
            receiptLines);

        await stockRepository.CreateReceiptAsync(receipt, cancellationToken);
    }

    private static void AddPackageComponentReturns(
        PackageAssemblyDto assembly,
        decimal returnedPackages,
        ICollection<StockReceiptLine> receiptLines)
    {
        var remaining = assembly.Components
            .GroupBy(component => (component.IdProducto, component.IdPresentacion))
            .ToDictionary(
                group => group.Key,
                group => group.First().CantidadPorPaquete * returnedPackages);

        foreach (var component in assembly.Components)
        {
            var key = (component.IdProducto, component.IdPresentacion);
            if (!remaining.TryGetValue(key, out var needed) || needed <= 0m)
            {
                continue;
            }

            var take = Math.Min(component.CantidadBase, needed);
            if (take <= 0m)
            {
                continue;
            }

            var factor = component.FactorPresentacion > 0m
                ? component.FactorPresentacion
                : 1m;
            receiptLines.Add(new StockReceiptLine(
                component.IdProducto,
                string.IsNullOrWhiteSpace(component.Lot) ? ReturnLot : component.Lot.Trim(),
                component.Expiration,
                take,
                component.CostoUnitario,
                0m,
                0m,
                component.IdPresentacion,
                string.IsNullOrWhiteSpace(component.PresentationName)
                    ? null
                    : component.PresentationName,
                factor,
                take,
                decimal.Round(take / factor, 4, MidpointRounding.AwayFromZero)));
            remaining[key] = needed - take;
        }

        if (remaining.Values.Any(value => value > 0.0001m))
        {
            throw new InvalidOperationException(
                "El armado del paquete no tiene detalle suficiente para restaurar los componentes.");
        }
    }

    private static string GetReturnLot(string? lot)
        => string.IsNullOrWhiteSpace(lot)
           || string.Equals(lot, "N/A", StringComparison.OrdinalIgnoreCase)
            ? ReturnLot
            : lot.Trim();

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
