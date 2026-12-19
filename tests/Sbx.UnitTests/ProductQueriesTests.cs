using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Promotions;
using Sbx.Application.Services;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class ProductQueriesTests
{
    [Fact]
    public async Task SearchAsync_ReturnsStockForCurrentStoreAndKeepsTaxRate()
    {
        var products = new[]
        {
            new Product { Id = 1, Name = "Producto 1", BasePrice = 10m, TaxRate = 19m },
            new Product { Id = 2, Name = "Producto 2", BasePrice = 20m, TaxRate = 0m }
        };
        var productRepository = new FakeProductRepository(products);
        var stockRepository = new FakeStockRepository(new Dictionary<int, decimal> { [1] = 12.5m });
        var queries = new ProductQueries(productRepository, new FakeProductPresentationRepository(), new FakePromotionPricingService(), stockRepository, new FakeCurrentUser());

        var result = await queries.SearchAsync(null, 100, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal(12.5m, result[0].Stock);
        Assert.Equal(0m, result[1].Stock);
        Assert.Equal(19m, result[0].TaxRate);
        Assert.Equal(7, stockRepository.LastIdTienda);
        Assert.Equal(new[] { 1, 2 }, stockRepository.LastIds);
    }

    [Fact]
    public async Task SearchAsync_IncludesPrincipalPresentationAndStockEquivalent()
    {
        var products = new[]
        {
            new Product { Id = 1, Name = "Winny etp1", BasePrice = 1200m, TaxRate = 0m }
        };
        var productRepository = new FakeProductRepository(products);
        var stockRepository = new FakeStockRepository(new Dictionary<int, decimal> { [1] = 250m });
        var principal = new ProductPresentationDto(
            2,
            1,
            null,
            null,
            "Winny etp1",
            50m,
            45000m,
            null,
            false,
            false,
            true,
            0);
        var presentationRepository = new FakeProductPresentationRepository(
            new Dictionary<int, ProductPresentationDto> { [1] = principal });
        var queries = new ProductQueries(
            productRepository,
            presentationRepository,
            new FakePromotionPricingService(),
            stockRepository,
            new FakeCurrentUser());

        var result = await queries.SearchAsync(null, 100, CancellationToken.None);

        var item = Assert.Single(result);
        Assert.Equal("Winny etp1", item.PrincipalPresentationName);
        Assert.Equal(45000m, item.PrincipalPrice);
        Assert.Equal(50m, item.PrincipalFactor);
        Assert.Equal(45000m, item.DisplayPrice);
        Assert.Equal(5m, item.StockPrincipalEquivalent);
    }

    [Fact]
    public async Task SearchAsync_WithIncludeInactive_PassesFlagAndMapsStatus()
    {
        var deletedAt = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var products = new[]
        {
            new Product
            {
                Id = 3,
                Name = "Eliminado",
                BasePrice = 5m,
                TaxRate = 0m,
                Activo = false,
                DeletedAt = deletedAt
            }
        };
        var productRepository = new FakeProductRepository(products);
        var stockRepository = new FakeStockRepository(new Dictionary<int, decimal>());
        var queries = new ProductQueries(
            productRepository,
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            stockRepository,
            new FakeCurrentUser());

        var result = await queries.SearchAsync(
            null,
            100,
            CancellationToken.None,
            includeInactive: true);

        Assert.True(productRepository.LastIncludeInactive);
        var item = Assert.Single(result);
        Assert.False(item.Activo);
        Assert.Equal(deletedAt, item.DeletedAt);
    }

    [Fact]
    public async Task GetFavoriteProductsAsync_LimitsToFourteenAndKeepsRanking()
    {
        var products = Enumerable.Range(1, 20)
            .Select(id => new Product { Id = id, Name = $"Producto {id}", BasePrice = id, TaxRate = 0m })
            .ToArray();
        var productRepository = new FakeProductRepository(products);
        var stockRepository = new FakeStockRepository(new Dictionary<int, decimal> { [2] = 4m });
        var queries = new ProductQueries(productRepository, new FakeProductPresentationRepository(), new FakePromotionPricingService(), stockRepository, new FakeCurrentUser());

        var result = await queries.GetFavoriteProductsAsync(50, CancellationToken.None);

        Assert.Equal(14, result.Count);
        Assert.Equal(Enumerable.Range(1, 14), result.Select(product => product.Id));
        Assert.Equal(4m, result[1].Stock);
    }

    [Fact]
    public async Task FindByBarcodeAsync_PrefersProductBarcode()
    {
        var product = new Product
        {
            Id = 1,
            Name = "Producto",
            Barcode = "7701234567890",
            BasePrice = 1000m
        };
        var principal = Presentation(2, 1, "Unidad", "7701234567890", isPrincipal: true);
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(presentations: [principal]),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal> { [1] = 8m }),
            new FakeCurrentUser());

        var match = await queries.FindByBarcodeAsync(" 7701234567890 ", CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1, match.Product.Id);
        Assert.Equal(2, match.Presentation?.Id);
        Assert.Equal("7701234567890", match.Barcode);
        Assert.False(match.IsAmbiguous);
        Assert.Equal(8m, match.Product.Stock);
    }

    [Fact]
    public async Task FindByBarcodeAsync_FindsPresentationBarcode()
    {
        var product = new Product
        {
            Id = 1,
            Name = "Producto",
            BasePrice = 1000m
        };
        var box = Presentation(3, 1, "Caja x10", "BOX-10", isPrincipal: true);
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(presentations: [box]),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal> { [1] = 20m }),
            new FakeCurrentUser());

        var match = await queries.FindByBarcodeAsync("BOX-10", CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1, match.Product.Id);
        Assert.Equal(3, match.Presentation?.Id);
        Assert.Equal("Caja x10", match.Presentation?.Nombre);
    }

    [Fact]
    public async Task FindByBarcodeAsync_ReturnsNullWhenCodeDoesNotExist()
    {
        var queries = new ProductQueries(
            new FakeProductRepository([]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByBarcodeAsync("NO-EXISTE", CancellationToken.None);

        Assert.Null(match);
    }

    [Fact]
    public async Task FindByBarcodeAsync_MarksAmbiguousWhenMultipleProductsShareCode()
    {
        var first = new Product { Id = 1, Name = "Uno", BasePrice = 100m };
        var second = new Product { Id = 2, Name = "Dos", BasePrice = 200m };
        var firstPresentation = Presentation(11, 1, "Caja", "DUP-1", isPrincipal: true);
        var secondPresentation = Presentation(22, 2, "Caja", "DUP-1", isPrincipal: true);
        var queries = new ProductQueries(
            new FakeProductRepository([first, second]),
            new FakeProductPresentationRepository(presentations: [firstPresentation, secondPresentation]),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByBarcodeAsync("DUP-1", CancellationToken.None);

        Assert.NotNull(match);
        Assert.True(match.IsAmbiguous);
        Assert.Equal(1, match.Product.Id);
    }

    [Fact]
    public async Task FindByScanAsync_PrefersBarcodeOverSkuAndId()
    {
        var barcodeProduct = new Product
        {
            Id = 1,
            Name = "Por código",
            Barcode = "1934",
            BasePrice = 100m
        };
        var skuProduct = new Product
        {
            Id = 2,
            Name = "Por SKU",
            Sku = "1934",
            BasePrice = 200m
        };
        var idProduct = new Product
        {
            Id = 1934,
            Name = "Por ID",
            Sku = "OTRO",
            BasePrice = 300m
        };
        var presentation = Presentation(11, 1, "Unidad", "BC-1", isPrincipal: true);
        var queries = new ProductQueries(
            new FakeProductRepository([barcodeProduct, skuProduct, idProduct]),
            new FakeProductPresentationRepository(presentations: [presentation]),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal> { [1] = 5m }),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync("1934", ProductScanField.All, CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1, match.Product.Id);
        Assert.Equal(ProductScanSource.Barcode, match.Source);
        Assert.Equal("1934", match.Barcode);
        Assert.Equal(11, match.Presentation?.Id);
    }

    [Fact]
    public async Task FindByScanAsync_FallsBackToExactSkuWhenBarcodeNotFound()
    {
        var product = new Product
        {
            Id = 2,
            Name = "Producto SKU",
            Sku = "SKU-22",
            BasePrice = 200m
        };
        var presentation = Presentation(22, 2, "Unidad", "BC-22", isPrincipal: true);
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(presentations: [presentation]),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal> { [2] = 3m }),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync(" sku-22 ", ProductScanField.All, CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(2, match.Product.Id);
        Assert.Equal(ProductScanSource.Sku, match.Source);
        Assert.Equal(22, match.Presentation?.Id);
        Assert.Equal("BC-22", match.Barcode);
    }

    [Fact]
    public async Task FindByScanAsync_PrefersSkuOverId()
    {
        var skuProduct = new Product
        {
            Id = 5,
            Name = "Por SKU",
            Sku = "1934",
            BasePrice = 100m
        };
        var idProduct = new Product
        {
            Id = 1934,
            Name = "Por ID",
            Sku = "OTRO",
            BasePrice = 200m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([skuProduct, idProduct]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync("1934", ProductScanField.All, CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(5, match.Product.Id);
        Assert.Equal(ProductScanSource.Sku, match.Source);
    }

    [Fact]
    public async Task FindByScanAsync_FallsBackToExactIdWhenSkuNotFound()
    {
        var product = new Product
        {
            Id = 1934,
            Name = "Por ID",
            Sku = "OTRO",
            BasePrice = 200m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync("1934", ProductScanField.All, CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1934, match.Product.Id);
        Assert.Equal(ProductScanSource.Id, match.Source);
    }

    [Fact]
    public async Task FindByScanAsync_DoesNotMatchPartialSku()
    {
        var product = new Product
        {
            Id = 5,
            Name = "Producto",
            Sku = "19345",
            BasePrice = 100m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync("1934", ProductScanField.All, CancellationToken.None);

        Assert.Null(match);
    }

    [Fact]
    public async Task FindByScanAsync_IgnoresInactiveProducts()
    {
        var product = new Product
        {
            Id = 1934,
            Name = "Eliminado",
            Sku = "1934",
            BasePrice = 100m,
            Activo = false
        };
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync("1934", ProductScanField.All, CancellationToken.None);

        Assert.Null(match);
    }

    [Fact]
    public async Task FindByScanAsync_BarcodeOnlyDoesNotFallBackToSkuOrId()
    {
        var product = new Product
        {
            Id = 1934,
            Name = "Producto",
            Sku = "1934",
            BasePrice = 100m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync(
            "1934",
            ProductScanField.Barcode,
            CancellationToken.None);

        Assert.Null(match);
    }

    [Fact]
    public async Task FindByScanAsync_SkuOnlyIgnoresBarcodeAndId()
    {
        var barcodeProduct = new Product
        {
            Id = 1,
            Name = "Por código",
            Barcode = "1934",
            BasePrice = 100m
        };
        var skuProduct = new Product
        {
            Id = 2,
            Name = "Por SKU",
            Sku = "SKU-2",
            BasePrice = 200m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([barcodeProduct, skuProduct]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var byBarcodeText = await queries.FindByScanAsync(
            "1934",
            ProductScanField.Sku,
            CancellationToken.None);
        var bySku = await queries.FindByScanAsync(
            "SKU-2",
            ProductScanField.Sku,
            CancellationToken.None);

        Assert.Null(byBarcodeText);
        Assert.NotNull(bySku);
        Assert.Equal(2, bySku.Product.Id);
        Assert.Equal(ProductScanSource.Sku, bySku.Source);
    }

    [Fact]
    public async Task FindByScanAsync_IdOnlyIgnoresBarcodeAndSku()
    {
        var skuProduct = new Product
        {
            Id = 2,
            Name = "Por SKU",
            Sku = "1934",
            BasePrice = 100m
        };
        var idProduct = new Product
        {
            Id = 1934,
            Name = "Por ID",
            Sku = "OTRO",
            BasePrice = 200m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([skuProduct, idProduct]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var bySkuText = await queries.FindByScanAsync(
            "1934",
            ProductScanField.Id,
            CancellationToken.None);
        var byNonNumeric = await queries.FindByScanAsync(
            "OTRO",
            ProductScanField.Id,
            CancellationToken.None);

        Assert.NotNull(bySkuText);
        Assert.Equal(1934, bySkuText.Product.Id);
        Assert.Equal(ProductScanSource.Id, bySkuText.Source);
        Assert.Null(byNonNumeric);
    }

    [Fact]
    public async Task FindByScanAsync_ExplicitIdOverridesSelectedScanField()
    {
        var barcodeProduct = new Product
        {
            Id = 1,
            Name = "Por código",
            Barcode = "1934",
            Sku = "1934",
            BasePrice = 100m
        };
        var idProduct = new Product
        {
            Id = 1934,
            Name = "Por ID",
            Sku = "OTRO",
            BasePrice = 200m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([barcodeProduct, idProduct]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync(
            " #1934 ",
            ProductScanField.Barcode,
            CancellationToken.None);

        Assert.NotNull(match);
        Assert.Equal(1934, match.Product.Id);
        Assert.Equal(ProductScanSource.Id, match.Source);
    }

    [Theory]
    [InlineData("#ABC")]
    [InlineData("#0")]
    [InlineData("#999")]
    public async Task FindByScanAsync_InvalidOrMissingExplicitId_ReturnsNull(string code)
    {
        var product = new Product
        {
            Id = 1934,
            Name = "Producto",
            Sku = "#ABC",
            Barcode = "#0",
            BasePrice = 100m
        };
        var queries = new ProductQueries(
            new FakeProductRepository([product]),
            new FakeProductPresentationRepository(),
            new FakePromotionPricingService(),
            new FakeStockRepository(new Dictionary<int, decimal>()),
            new FakeCurrentUser());

        var match = await queries.FindByScanAsync(
            code,
            ProductScanField.All,
            CancellationToken.None);

        Assert.Null(match);
    }

    private static ProductPresentationDto Presentation(
        int id,
        int idProducto,
        string name,
        string? barcode,
        bool isPrincipal)
        => new(
            id,
            idProducto,
            null,
            null,
            name,
            1m,
            1000m,
            barcode,
            false,
            false,
            true,
            0,
            null,
            null,
            null,
            null,
            null,
            isPrincipal);

    private sealed class FakePromotionPricingService : IPromotionPricingService
    {
        public Task<IReadOnlyDictionary<int, PromotionPriceResult>> ResolveForProductAsync(
            int idProducto,
            IReadOnlyList<ProductPresentationDto> presentations,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, PromotionPriceResult>>(
                presentations.ToDictionary(
                    presentation => presentation.Id,
                    presentation => PromotionPriceResult.None(presentation.PrecioVenta)));

        public Task<PromotionPriceResult> ResolveAsync(
            int idProducto,
            int? idPresentacion,
            decimal basePrice,
            CancellationToken cancellationToken)
            => Task.FromResult(PromotionPriceResult.None(basePrice));
    }

    private sealed class FakeProductRepository(IReadOnlyList<Product> products) : IProductRepository
    {
        public bool LastIncludeInactive { get; private set; }

        public Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
            => Task.FromResult(products.FirstOrDefault(product =>
                product.Activo
                && string.Equals(product.Barcode, barcode, StringComparison.OrdinalIgnoreCase)));

        public Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken)
            => Task.FromResult(products.FirstOrDefault(product =>
                product.Activo
                && string.Equals(product.Sku, sku, StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<Product>> SearchAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
        {
            LastIncludeInactive = includeInactive;
            return Task.FromResult<IReadOnlyList<Product>>(products.Take(take).ToList());
        }

        public Task<IReadOnlyList<Product>> GetTopSellingAsync(
            int idTienda,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>(products.Take(take).ToList());

        public Task<IReadOnlyList<Product>> GetByIdsAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>(
                products.Where(product => product.Activo && ids.Contains(product.Id)).ToList());

        public Task<int> CreateAsync(
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(0);

        public Task<bool> UpdateAsync(
            int id,
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<bool> SoftDeleteAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<bool> RestoreAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<PricingData> GetPricingDataAsync(
            int idProducto,
            int? idCliente,
            CancellationToken cancellationToken)
            => Task.FromResult(new PricingData(null, null, null, null, null, null));

        public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => Task.FromResult(new ProductFormOptions([], [], [], []));
    }

    private sealed class FakeStockRepository(IReadOnlyDictionary<int, decimal> stocks) : IStockRepository
    {
        public int? LastIdTienda { get; private set; }
        public IReadOnlyList<int>? LastIds { get; private set; }

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => Task.FromResult<IReadOnlyList<StockLot>>([]);

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(0m);

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
        {
            LastIdTienda = idTienda;
            LastIds = ids;
            return Task.FromResult<IReadOnlyDictionary<int, decimal>>(
                ids.Where(stocks.ContainsKey).ToDictionary(id => id, id => stocks[id]));
        }

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(0);

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(2);

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InventoryMovementTypeOption>>([]);

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task CreateSaleOutputAsync(SaleOutputHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
            int idTienda,
            int? idUser,
            StockMovementType? tipo,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InventoryMovementListItem>>([]);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda) => throw new NotSupportedException();
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }

    private sealed class FakeProductPresentationRepository(
        IReadOnlyDictionary<int, ProductPresentationDto>? principals = null,
        IReadOnlyList<ProductPresentationDto>? presentations = null)
        : IProductPresentationRepository
    {
        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>(
                (presentations ?? [])
                    .Where(item => item.IdProducto == idProducto)
                    .ToList());

        public Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, ProductPresentationDto>>(
                principals ?? new Dictionary<int, ProductPresentationDto>());

        public Task<ProductPresentationDto?> GetByIdAsync(
            int tenantId,
            int idPresentacion,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(null);

        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>(
                (presentations ?? [])
                    .Where(item => string.Equals(item.CodigoBarras, barcode, StringComparison.OrdinalIgnoreCase))
                    .ToList());

        public Task<int> CreateAsync(
            int tenantId,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int tenantId,
            int idPresentacion,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task EnsureBaseAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<ProductPresentationDto?> GetBaseAsync(
            int tenantId,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(null);

        public Task UpdateBaseAsync(
            int tenantId,
            int idProducto,
            string nombre,
            decimal precioVenta,
            string? codigoBarras,
            bool permiteCantidadDecimal,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<bool> UpdatePriceAsync(
            int tenantId,
            int idPresentacion,
            decimal precioVenta,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task UpdateBaseMetadataAsync(
            int tenantId,
            int idProducto,
            string? codigoInterno,
            decimal? precioPromocional,
            DateTime? promocionInicio,
            DateTime? promocionFin,
            bool esPrincipal,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task ClearPrincipalExceptAsync(
            int tenantId,
            int idProducto,
            int? idPresentacion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task SetPrincipalAsync(
            int tenantId,
            int idPresentacion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task EnsurePrincipalAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task DeactivateNonBaseAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;
    }
}
