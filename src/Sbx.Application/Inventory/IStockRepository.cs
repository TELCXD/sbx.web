using Sbx.Application.Inventory;
using Sbx.Domain.Inventory;

namespace Sbx.Application.Inventory;

public interface IStockRepository
{
    Task<IReadOnlyList<StockLot>> GetLotsAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken,
        bool includeNonPositive = false);
    Task<decimal> GetStockAsync(int idTienda, int idProducto, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
        int idTienda,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken);
    Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken);
    Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
        StockMovementType tipo,
        CancellationToken cancellationToken);
    Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken);
    Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken);

    Task CreateOutputAsync(
        StockOutputHeader header,
        bool allowNegativeStock,
        CancellationToken cancellationToken)
        => CreateOutputAsync(header, cancellationToken);
    Task CreateSaleOutputAsync(SaleOutputHeader header, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
        int idTienda,
        int? idUser,
        StockMovementType? tipo,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);
}
