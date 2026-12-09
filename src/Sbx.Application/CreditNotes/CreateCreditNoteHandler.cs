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
    IStockRepository stockRepository) : ICreateCreditNoteUseCase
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
        int idTienda,
        CreditNoteSaleDto sale,
        DocumentNumber number,
        string motivo,
        int userId,
        CancellationToken cancellationToken)
    {
        var trackedLines = sale.Lines.Where(line => line.IsInventoryTracked).ToList();
        if (trackedLines.Count == 0)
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
            trackedLines.Select(line => new StockReceiptLine(
                line.IdProducto,
                GetReturnLot(line.Lot),
                line.Expiration ?? InventoryDates.NoExpiration,
                line.BaseQuantity > 0 ? line.BaseQuantity : line.Quantity,
                line.Cost,
                0m,
                0m,
                line.IdPresentacion,
                string.IsNullOrWhiteSpace(line.PresentationName) ? null : line.PresentationName,
                line.FactorBase > 0 ? line.FactorBase : 1m,
                line.BaseQuantity > 0 ? line.BaseQuantity : line.Quantity,
                line.Quantity)).ToList());

        await stockRepository.CreateReceiptAsync(receipt, cancellationToken);
    }

    private static string GetReturnLot(string? lot)
        => string.IsNullOrWhiteSpace(lot)
           || string.Equals(lot, "N/A", StringComparison.OrdinalIgnoreCase)
            ? ReturnLot
            : lot.Trim();

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
