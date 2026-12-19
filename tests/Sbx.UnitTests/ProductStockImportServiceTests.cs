using ClosedXML.Excel;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class ProductStockImportServiceTests
{
    [Fact]
    public async Task ValidateAsync_StocksSheet_CalculatesDifferencesAndActions()
    {
        var service = CreateService(
            products:
            [
                Product(1, "3", "Producto 3", stock: 1m),
                Product(2, "4", "Producto 4", stock: 5m),
                Product(3, "5", "Producto 5", stock: 2m)
            ],
            stocks: new Dictionary<int, decimal> { [1] = 1m, [2] = 5m, [3] = 2m });

        using var buffer = BuildWorkbook("Stocks", ["SKU", "Stock"], ["3", 4m], ["4", 0m], ["5", 2m]);
        var preview = await service.ValidateAsync(buffer, 1, CancellationToken.None);

        Assert.False(preview.HasErrors);
        Assert.Equal(3, preview.ProductCount);
        Assert.Equal(1, preview.PositiveCount);
        Assert.Equal(1, preview.NegativeCount);
        Assert.Equal(1, preview.UnchangedCount);
        var first = preview.Rows.Single(row => row.Sku == "3");
        Assert.Equal(3m, first.Difference);
        Assert.Equal(ProductStockImportAction.PositiveAdjustment, first.Action);
        var second = preview.Rows.Single(row => row.Sku == "4");
        Assert.Equal(-5m, second.Difference);
        Assert.Equal(ProductStockImportAction.NegativeAdjustment, second.Action);
    }

    [Fact]
    public async Task ValidateAsync_ProductTemplateSheet_UsesStockInicial()
    {
        var service = CreateService(
            products: [Product(1, "3", "Producto 3", stock: 1m)],
            stocks: new Dictionary<int, decimal> { [1] = 1m });

        using var buffer = BuildWorkbook(
            "Productos",
            ["SKU", "Nombre", "Stock inicial"],
            ["3", "Producto 3", 4m]);
        var preview = await service.ValidateAsync(buffer, 1, CancellationToken.None);

        Assert.False(preview.HasErrors);
        var row = Assert.Single(preview.Rows);
        Assert.Equal(4m, row.TargetStock);
        Assert.Equal(3m, row.Difference);
    }

    [Fact]
    public async Task ValidateAsync_ReportsInvalidRows()
    {
        var service = CreateService(
            products:
            [
                Product(1, "3", "Producto 3", stock: 1m),
                Product(2, "4", "Producto 4", stock: 5m),
                Product(3, "5", "Producto 5", stock: 2m, tracked: false),
                Product(4, "6", "Producto 6", stock: 0m, active: false)
            ],
            stocks: new Dictionary<int, decimal> { [1] = 1m, [2] = 5m, [3] = 2m, [4] = 0m });

        using var buffer = BuildWorkbook(
            "Stocks",
            ["SKU", "Stock"],
            ["999", 1m],
            ["3", 2m],
            ["3", 3m],
            ["4", -1m],
            ["5", 1m],
            ["6", 1m]);
        var preview = await service.ValidateAsync(buffer, 1, CancellationToken.None);

        Assert.True(preview.HasErrors);
        Assert.Equal(5, preview.Errors.Count);
        Assert.Contains(preview.Errors, error => error.Message.Contains("no existe"));
        Assert.Contains(preview.Errors, error => error.Message.Contains("repetido"));
        Assert.Contains(preview.Errors, error => error.Message.Contains("negativo"));
        Assert.Contains(preview.Errors, error => error.Message.Contains("no es inventariable"));
        Assert.Contains(preview.Errors, error => error.Message.Contains("eliminado"));
        Assert.Single(preview.Rows);
    }

    [Fact]
    public async Task ImportAsync_AppliesOnlyDifferencesAndIsIdempotent()
    {
        var stocks = new Dictionary<int, decimal> { [1] = 1m, [2] = 5m, [3] = 2m };
        var movement = new FakeInventoryMovement(stocks);
        var service = CreateService(
            products:
            [
                Product(1, "3", "Producto 3", stock: 1m),
                Product(2, "4", "Producto 4", stock: 5m),
                Product(3, "5", "Producto 5", stock: 2m)
            ],
            stocks: stocks,
            inventoryMovement: movement);
        var preview = new ProductStockImportPreview(
            [
                new ProductStockImportRow(2, 1, "3", "Producto 3", 100m, 1m, 4m, 3m),
                new ProductStockImportRow(3, 2, "4", "Producto 4", 200m, 5m, 0m, -5m),
                new ProductStockImportRow(4, 3, "5", "Producto 5", 300m, 2m, 2m, 0m)
            ],
            []);

        var result = await service.ImportAsync(preview, 1, CancellationToken.None);

        Assert.Equal(2, result.Updated);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(0, result.Failed);
        Assert.Equal(2, movement.Requests.Count);
        var entry = movement.Requests.Single(request => request.Tipo == StockMovementType.Entrada);
        Assert.Equal(1, entry.IdProducto);
        Assert.Equal(3m, entry.Cantidad);
        Assert.Equal("SIN-LOTE", entry.Lot);
        var exit = movement.Requests.Single(request => request.Tipo == StockMovementType.Salida);
        Assert.Equal(2, exit.IdProducto);
        Assert.Equal(5m, exit.Cantidad);
        Assert.Equal(4m, stocks[1]);
        Assert.Equal(0m, stocks[2]);
        Assert.Equal(2m, stocks[3]);

        var again = await service.ImportAsync(preview, 1, CancellationToken.None);

        Assert.Equal(0, again.Updated);
        Assert.Equal(3, again.Unchanged);
        Assert.Equal(0, again.Failed);
        Assert.Equal(2, movement.Requests.Count);
    }

    [Fact]
    public async Task ImportAsync_RecordsErrorWhenMovementFails()
    {
        var stocks = new Dictionary<int, decimal> { [1] = 1m };
        var movement = new FakeInventoryMovement(stocks) { FailProductId = 1 };
        var service = CreateService(
            products: [Product(1, "3", "Producto 3", stock: 1m)],
            stocks: stocks,
            inventoryMovement: movement);
        var preview = new ProductStockImportPreview(
            [new ProductStockImportRow(2, 1, "3", "Producto 3", 100m, 1m, 4m, 3m)],
            []);

        var result = await service.ImportAsync(preview, 1, CancellationToken.None);

        Assert.Equal(0, result.Updated);
        Assert.Equal(1, result.Failed);
        Assert.Contains("falló", result.Lines[0].Error, StringComparison.OrdinalIgnoreCase);
    }

    private static ProductStockImportService CreateService(
        IReadOnlyList<ProductListItem> products,
        Dictionary<int, decimal> stocks,
        FakeInventoryMovement? inventoryMovement = null)
        => new(
            new FakeProductQueries(products),
            new FakeStockRepository(stocks),
            inventoryMovement ?? new FakeInventoryMovement(stocks),
            new FakeCurrentUser());

    private static ProductListItem Product(
        int id,
        string sku,
        string name,
        decimal stock,
        bool tracked = true,
        bool active = true)
        => new(
            id,
            sku,
            null,
            name,
            ProductTypes.Individual,
            1000m,
            100m,
            0m,
            tracked,
            stock,
            Activo: active);

    private static MemoryStream BuildWorkbook(
        string sheetName,
        string[] headers,
        params object[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
        }

        for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            for (var column = 0; column < rows[rowIndex].Length; column++)
            {
                sheet.Cell(rowIndex + 2, column + 1).Value = rows[rowIndex][column] switch
                {
                    decimal value => value,
                    int value => value,
                    string value => value,
                    _ => rows[rowIndex][column]?.ToString() ?? string.Empty
                };
            }
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda)
        {
        }

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
        {
        }

        public void Clear()
        {
        }
    }

    private sealed class FakeProductQueries(IReadOnlyList<ProductListItem> products) : IProductQueries
    {
        public Task<IReadOnlyList<ProductListItem>> SearchAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
            => Task.FromResult<IReadOnlyList<ProductListItem>>(
                products.Where(product => includeInactive || product.Activo).ToList());

        public Task<ProductSearchPage> SearchPageAsync(
            string? term,
            int skip,
            int take,
            string? sortBy,
            bool descending,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductListItem>> SearchByNameSkuIdAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductListItem>> GetByIdsAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductBarcodeMatchDto?> FindByBarcodeAsync(
            string barcode,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductBarcodeMatchDto?> FindByScanAsync(
            string code,
            ProductScanField fields,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductListItem>> GetFavoriteProductsAsync(
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductDetailsDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductListItem?> GetByIdIncludingInactiveAsync(
            int id,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductPresentationDto>> GetPresentationsAsync(
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<decimal> GetCurrentStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductLotDto>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductPackageComponentDto>> GetPackageComponentsAsync(
            int idProducto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeStockRepository(Dictionary<int, decimal> stocks) : IStockRepository
    {
        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => throw new NotSupportedException();

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(stocks.TryGetValue(idProducto, out var quantity) ? quantity : 0m);

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateSaleOutputAsync(SaleOutputHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
            int idTienda,
            int? idUser,
            StockMovementType? tipo,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeInventoryMovement(Dictionary<int, decimal> stocks) : IInventoryMovementUseCase
    {
        public List<StockMovementRequest> Requests { get; } = [];

        public int? FailProductId { get; init; }

        public Task ExecuteAsync(StockMovementRequest request, CancellationToken cancellationToken)
        {
            if (FailProductId == request.IdProducto)
            {
                throw new InvalidOperationException("El movimiento falló.");
            }

            Requests.Add(request);
            var current = stocks.TryGetValue(request.IdProducto, out var quantity) ? quantity : 0m;
            stocks[request.IdProducto] = request.Tipo == StockMovementType.Entrada
                ? current + request.Cantidad
                : current - request.Cantidad;
            return Task.CompletedTask;
        }

        public Task ExecuteInTransactionAsync(
            StockMovementRequest request,
            CancellationToken cancellationToken)
            => ExecuteAsync(request, cancellationToken);
    }
}
