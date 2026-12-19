using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Catalog;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Application.Promotions;
using Sbx.Application.Quotations;
using Sbx.Application.Receipts;
using Sbx.Application.Sales;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.UnitTests;

public class CreateSaleHandlerTests
{
    private const int OpenCashSessionId = 7;

    [Fact]
    public async Task ExecuteAsync_WithValidationDisabled_AllowsShortageAndPassesFlag()
    {
        var stockRepository = new FakeStockRepository([
            new StockLot("L1", new DateOnly(2026, 10, 31), 1m, 10m)
        ]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(false),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var result = await handler.ExecuteAsync(ValidCommand(2m), CancellationToken.None);

        Assert.True(stockRepository.LastIncludeNonPositive);
        Assert.True(saleRepository.LastAllowNegativeStock);
        Assert.Contains(
            saleRepository.LastDecrements!,
            item => item.Allocation.Lot == "N/A" && item.Allocation.Quantity == 1m);
        Assert.NotNull(stockRepository.LastSaleOutput);
        Assert.Equal("FV1", stockRepository.LastSaleOutput!.NumeroVenta);
        Assert.Equal(2, stockRepository.LastSaleOutput.Lines.Count);
        Assert.Equal(200m, result.Total);
        Assert.NotNull(result.Receipt);
        Assert.Equal(OpenCashSessionId, saleRepository.LastSale?.IdAperturaCierreCaja);
    }

    [Fact]
    public async Task ExecuteAsync_WithPresentation_DeductsBaseQuantityUsingFactor()
    {
        var stockRepository = new FakeStockRepository([
            new StockLot("L1", new DateOnly(2026, 10, 31), 250m, 10m)
        ]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var command = new CreateSaleCommand(
            1,
            4,
            1,
            1,
            [new SaleItemInput(1, 1m, 45000m, IdPresentacion: 2, Barcode: "BOX-2")],
            [new SalePaymentInput(1, 1, 45000m, 45000m, null)]);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal(45000m, result.Total);
        Assert.Contains(
            saleRepository.LastDecrements!,
            item => item.Allocation.Quantity == 50m);
        var line = Assert.Single(saleRepository.LastSale!.Lines);
        Assert.Equal(1m, line.Quantity);
        Assert.Equal(50m, line.BaseQuantity);
        Assert.Equal(2, line.IdPresentacion);
        Assert.Equal("Winny etp1", line.PresentationName);
        Assert.Equal(50m, line.FactorBase);
        Assert.Equal("BOX-2", line.Barcode);
    }

    [Fact]
    public async Task ExecuteAsync_WeightProduct_AllowsDecimalQuantityEvenIfPresentationFlagIsFalse()
    {
        var stockRepository = new FakeStockRepository([
            new StockLot("L1", new DateOnly(2026, 10, 31), 250m, 10m)
        ]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(saleType: "PESO"),
            new FakeProductPresentationRepository(allowsDecimal: false),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var command = new CreateSaleCommand(
            1,
            4,
            1,
            1,
            [new SaleItemInput(1, 0.5m, 45000m, IdPresentacion: 2)],
            [new SalePaymentInput(1, 1, 22500m, 22500m, null)]);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal(22500m, result.Total);
        var line = Assert.Single(saleRepository.LastSale!.Lines);
        Assert.Equal(0.5m, line.Quantity);
        Assert.Equal(25m, line.BaseQuantity);
        Assert.Contains(
            saleRepository.LastDecrements!,
            item => item.Allocation.Quantity == 25m);
    }

    [Fact]
    public async Task ExecuteAsync_UnitProduct_RejectsDecimalQuantityWhenPresentationFlagIsFalse()
    {
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(saleType: "UNIDAD"),
            new FakeProductPresentationRepository(allowsDecimal: false),
            new FakeStockRepository([new StockLot("L1", new DateOnly(2026, 10, 31), 250m, 10m)]),
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            new FakeSaleRepository(),
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var command = new CreateSaleCommand(
            1,
            4,
            1,
            1,
            [new SaleItemInput(1, 0.5m, 45000m, IdPresentacion: 2)],
            [new SalePaymentInput(1, 1, 22500m, 22500m, null)]);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(command, CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_WithValidationEnabled_KeepsStockGuard()
    {
        var stockRepository = new FakeStockRepository([
            new StockLot("L1", new DateOnly(2026, 10, 31), 1m, 10m)
        ]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(ValidCommand(2m), CancellationToken.None));

        Assert.False(stockRepository.LastIncludeNonPositive);
        Assert.False(saleRepository.CreateCalled);
        Assert.Null(stockRepository.LastSaleOutput);
    }

    [Fact]
    public async Task ExecuteAsync_WithSpecificLot_AllocatesOnlyThatLot()
    {
        var lot1 = new StockLot("L1", new DateOnly(2026, 10, 31), 5m, 10m);
        var lot2 = new StockLot("L2", new DateOnly(2026, 12, 31), 5m, 10m);
        var stockRepository = new FakeStockRepository([lot1, lot2]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var command = ValidCommand(2m) with
        {
            Items =
            [
                new SaleItemInput(
                    1,
                    2m,
                    100m,
                    Lot: "L2",
                    Expiration: new DateOnly(2026, 12, 31))
            ]
        };

        await handler.ExecuteAsync(command, CancellationToken.None);

        var decrement = Assert.Single(saleRepository.LastDecrements!);
        Assert.Equal("L2", decrement.Allocation.Lot);
        Assert.Equal(2m, decrement.Allocation.Quantity);
    }

    [Fact]
    public async Task ExecuteAsync_WithInsufficientSpecificLot_Throws()
    {
        var lot1 = new StockLot("L1", new DateOnly(2026, 10, 31), 5m, 10m);
        var lot2 = new StockLot("L2", new DateOnly(2026, 12, 31), 50m, 10m);
        var stockRepository = new FakeStockRepository([lot1, lot2]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var command = ValidCommand(6m) with
        {
            Items = [new SaleItemInput(1, 6m, 100m, Lot: "L1")]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(command, CancellationToken.None));

        Assert.False(saleRepository.CreateCalled);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutTrackedProducts_DoesNotCreateSaleOutput()
    {
        var stockRepository = new FakeStockRepository([]);
        var saleRepository = new FakeSaleRepository();
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(isInventoryTracked: false),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var result = await handler.ExecuteAsync(ValidCommand(2m), CancellationToken.None);

        Assert.True(saleRepository.CreateCalled);
        Assert.Empty(saleRepository.LastDecrements!);
        Assert.Null(stockRepository.LastSaleOutput);
        Assert.Equal(200m, result.Total);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutOpenCashSession_ThrowsAndDoesNotCreateSale()
    {
        var saleRepository = new FakeSaleRepository();
        var stockRepository = new FakeStockRepository([]);
        var handler = new CreateSaleHandler(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(isInventoryTracked: false),
            new FakeProductPresentationRepository(),
            stockRepository,
            new FakeSaleStockPolicy(true),
            new FakeNumberingRepository(),
            saleRepository,
            new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Closed(),
            new FakePosReceiptService(),
            new FakeQuotationRepository(),
            new FakePromotionPricingService());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(ValidCommand(1m), CancellationToken.None));

        Assert.Equal("No hay una caja abierta para el usuario.", exception.Message);
        Assert.False(saleRepository.CreateCalled);
        Assert.Null(stockRepository.LastSaleOutput);
    }

    [Fact]
    public async Task ExecuteAsync_WithQuotation_MarksQuotationAsConverted()
    {
        var quotation = new Quotation
        {
            Id = 10,
            TenantId = 1,
            IdTienda = 1,
            Estado = "PENDIENTE",
            FechaVencimiento = new DateTime(2026, 12, 31),
            CreationDate = new DateTime(2026, 12, 1)
        };
        var quotationRepository = new FakeQuotationRepository { Quote = quotation };
        var saleRepository = new FakeSaleRepository();
        var handler = CreateHandler(saleRepository, quotationRepository);

        var result = await handler.ExecuteAsync(
            ValidCommand(2m) with { IdCotizacion = 10 },
            CancellationToken.None);

        Assert.True(saleRepository.CreateCalled);
        Assert.True(quotationRepository.MarkConvertedCalled);
        Assert.Equal(result.IdVenta, quotationRepository.LastIdVenta);
    }

    [Fact]
    public async Task ExecuteAsync_WithExpiredQuotation_RejectsConversion()
    {
        var quotation = new Quotation
        {
            Id = 10,
            TenantId = 1,
            IdTienda = 1,
            Estado = "PENDIENTE",
            FechaVencimiento = new DateTime(2020, 1, 1),
            CreationDate = new DateTime(2020, 1, 1)
        };
        var quotationRepository = new FakeQuotationRepository { Quote = quotation };
        var saleRepository = new FakeSaleRepository();
        var handler = CreateHandler(saleRepository, quotationRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                ValidCommand(2m) with { IdCotizacion = 10 },
                CancellationToken.None));

        Assert.False(saleRepository.CreateCalled);
        Assert.False(quotationRepository.MarkConvertedCalled);
    }

    [Fact]
    public async Task ExecuteAsync_WithSuspendedSale_MarksItInvoiced()
    {
        var saleRepository = new FakeSaleRepository();
        var suspendedRepository = new FakeSuspendedSaleRepository();
        var handler = CreateHandler(saleRepository, new FakeQuotationRepository(), suspendedRepository);

        var result = await handler.ExecuteAsync(
            ValidCommand(2m) with { IdVentaSuspendida = 99 },
            CancellationToken.None);

        Assert.True(suspendedRepository.MarkCalled);
        Assert.Equal(99, suspendedRepository.LastIdVentaSuspendida);
        Assert.Equal(result.IdVenta, suspendedRepository.LastIdVenta);
    }

    [Fact]
    public async Task ExecuteAsync_WhenSuspendedSaleCannotBeMarked_Throws()
    {
        var saleRepository = new FakeSaleRepository();
        var suspendedRepository = new FakeSuspendedSaleRepository { MarkResult = false };
        var handler = CreateHandler(saleRepository, new FakeQuotationRepository(), suspendedRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                ValidCommand(2m) with { IdVentaSuspendida = 99 },
                CancellationToken.None));

        Assert.True(suspendedRepository.MarkCalled);
    }

    private static CreateSaleHandler CreateHandler(
        FakeSaleRepository saleRepository,
        FakeQuotationRepository quotationRepository,
        FakeSuspendedSaleRepository? suspendedSaleRepository = null)
        => new(
            new FakeDbSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository(),
            new FakeProductPresentationRepository(),
            new FakeStockRepository([
                new StockLot("L1", new DateOnly(2026, 10, 31), 10m, 10m)
            ]),
            new FakeSaleStockPolicy(false),
            new FakeNumberingRepository(),
            saleRepository,
            suspendedSaleRepository ?? new FakeSuspendedSaleRepository(),
            new FakeOutboxRepository(),
            FakeCashRepository.Open(),
            new FakePosReceiptService(),
            quotationRepository,
            new FakePromotionPricingService());

    private static CreateSaleCommand ValidCommand(decimal quantity)
        => new(
            1,
            4,
            1,
            1,
            [new SaleItemInput(1, quantity, 100m)],
            [new SalePaymentInput(1, 1, quantity * 100m, quantity * 100m, null)]);

    private sealed class FakeDbSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction { get; private set; }
        public bool HasActiveTransaction => Transaction is not null;
        public int? TenantId => 1;
        public int? IdTienda => 1;

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            Transaction = new FakeTransaction();
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class FakeTransaction : IDbTransaction
        {
            public IDbConnection? Connection => null;
            public IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
            public void Commit()
            {
            }

            public void Rollback()
            {
            }

            public void Dispose()
            {
            }
        }
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 11, 30));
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

    private sealed class FakeSaleStockPolicy(bool validate) : ISaleStockPolicy
    {
        public Task<bool> ShouldValidateStockAsync(CancellationToken cancellationToken)
            => Task.FromResult(validate);
    }

    private sealed class FakeProductRepository(
        bool isInventoryTracked = true,
        string saleType = "UNIDAD") : IProductRepository
    {
        public Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
            => Task.FromResult<Product?>(null);

        public Task<IReadOnlyList<Product>> SearchAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Product>> GetTopSellingAsync(int idTienda, int take, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>([
                new Product
                {
                    Id = 1,
                    TenantId = 1,
                    Name = "Producto",
                    BaseCost = 10m,
                    BasePrice = 100m,
                    IsInventoryTracked = isInventoryTracked,
                    SaleType = saleType,
                    TaxRate = 0m
                }
            ]);

        public Task<int> CreateAsync(
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int id,
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> SoftDeleteAsync(int id, int idUserAction, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> RestoreAsync(int id, int idUserAction, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PricingData> GetPricingDataAsync(int idProducto, int? idCliente, CancellationToken cancellationToken)
            => Task.FromResult(new PricingData(null, null, null, null, null, null));

        public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeStockRepository(IReadOnlyList<StockLot> lots) : IStockRepository
    {
        public bool? LastIncludeNonPositive { get; private set; }
        public SaleOutputHeader? LastSaleOutput { get; private set; }

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
        {
            LastIncludeNonPositive = includeNonPositive;
            return Task.FromResult(lots);
        }

        public Task<decimal> GetStockAsync(int idTienda, int idProducto, CancellationToken cancellationToken)
            => throw new NotSupportedException();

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
        {
            LastSaleOutput = header;
            return Task.CompletedTask;
        }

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

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public bool CreateCalled { get; private set; }
        public Sale? LastSale { get; private set; }
        public bool? LastAllowNegativeStock { get; private set; }
        public IReadOnlyList<(int IdProducto, StockAllocation Allocation)>? LastDecrements { get; private set; }

        public Task<IReadOnlyList<SellerListItem>> GetSellersAsync(int tenantId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ClientListItem?> GetDefaultClientAsync(int tenantId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
            int tenantId,
            string term,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            Sale sale,
            IReadOnlyList<(int IdProducto, StockAllocation Allocation)> decrements,
            int idUserAction,
            bool allowNegativeStock,
            CancellationToken cancellationToken)
        {
            CreateCalled = true;
            LastSale = sale;
            LastAllowNegativeStock = allowNegativeStock;
            LastDecrements = decrements;
            return Task.FromResult(10);
        }

        public Task<IReadOnlyList<SaleListItem>> ListAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<SaleDetailDto?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idVenta,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
            int tenantId,
            int idTienda,
            IReadOnlyList<int> ids,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakePosReceiptService : IPosReceiptService
    {
        public Task<PosReceiptResult> GenerateAndPrintAsync(
            int idVenta,
            string? terminalCode,
            CancellationToken cancellationToken)
            => Task.FromResult(new PosReceiptResult(true, "factura/FV1-10.txt", null, true, null, "Generic"));

        public Task<PosReceiptResult> GenerateAndPrintQuotationAsync(
            int idCotizacion,
            string? terminalCode,
            CancellationToken cancellationToken)
            => Task.FromResult(new PosReceiptResult(true, $"factura/COT1-{idCotizacion}.txt", null, true, null, "Generic"));

        public Task<PosReceiptResult> GenerateAndPrintSeparadoAsync(
            int idSeparado,
            int? idAbono,
            string? terminalCode,
            CancellationToken cancellationToken)
            => Task.FromResult(new PosReceiptResult(true, $"factura/SEP-{idSeparado}.txt", null, true, null, "Generic"));
    }

    private sealed class FakeNumberingRepository : INumberingRepository
    {
        public Task<DocumentNumber> ReserveAsync(
            int idTienda,
            int idTipoDocumento,
            string prefijo,
            CancellationToken cancellationToken)
            => Task.FromResult(new DocumentNumber("FV", 1));

        public Task<DocumentNumber> ReserveAsync(
            int idTienda,
            int idTipoDocumento,
            CancellationToken cancellationToken)
            => Task.FromResult(new DocumentNumber("N", 1));
    }

    private sealed class FakeOutboxRepository : IInvoiceOutboxRepository
    {
        public Task EnqueueAsync(InvoiceOutboxMessage message, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class FakeCashRepository(CashSessionDto? session) : ICashRepository
    {
        private readonly CashSessionDto? _session = session;

        public static FakeCashRepository Open()
            => new(new CashSessionDto(
                OpenCashSessionId,
                1,
                1,
                new DateTime(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc),
                0m,
                null,
                null,
                "ABIERTA"));

        public static FakeCashRepository Closed() => new(null);

        public Task<CashSessionDto?> GetOpenAsync(int idTienda, int idUser, CancellationToken cancellationToken)
            => Task.FromResult(_session);

        public Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CloseAsync(
            CloseCashCommand command,
            int sessionId,
            CashTotals totals,
            decimal difference,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CashTotals> GetTotalsAsync(int idTienda, int sessionId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<CashSessionListItem>> ListAsync(
            int idTienda,
            int? idUser,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CashSessionDetailDto?> GetByIdAsync(
            int idTienda,
            int sessionId,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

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

    private sealed class FakeQuotationRepository : IQuotationRepository
    {
        public Quotation? Quote { get; init; }
        public bool MarkConvertedResult { get; init; } = true;
        public bool MarkConvertedCalled { get; private set; }
        public int? LastIdVenta { get; private set; }

        public Task<Quotation?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idCotizacion,
            int? idUser,
            bool forUpdate,
            CancellationToken cancellationToken)
            => Task.FromResult(Quote);

        public Task<bool> MarkConvertedAsync(
            int tenantId,
            int idTienda,
            int idCotizacion,
            int idVenta,
            int? idUser,
            DateTime now,
            CancellationToken cancellationToken)
        {
            MarkConvertedCalled = true;
            LastIdVenta = idVenta;
            return Task.FromResult(MarkConvertedResult);
        }

        public Task<IReadOnlyList<QuotationListItem>> ListAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<QuotationDetailDto?> GetDetailAsync(
            int tenantId,
            int idTienda,
            int idCotizacion,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<QuotationSaleDto?> GetForSaleAsync(
            int tenantId,
            int idTienda,
            int idCotizacion,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(Quotation quotation, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(Quotation quotation, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> CancelAsync(
            int tenantId,
            int idTienda,
            int idCotizacion,
            int? idUser,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeSuspendedSaleRepository : ISuspendedSaleRepository
    {
        public bool MarkResult { get; set; } = true;
        public bool MarkCalled { get; private set; }
        public int LastIdVentaSuspendida { get; private set; }
        public int LastIdVenta { get; private set; }

        public Task<bool> MarkInvoicedAsync(
            int idTienda,
            int idVentaSuspendida,
            int idVenta,
            int? idUser,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            MarkCalled = true;
            LastIdVentaSuspendida = idVentaSuspendida;
            LastIdVenta = idVenta;
            return Task.FromResult(MarkResult);
        }

        public Task<int> CreateAsync(
            int idTienda,
            int idUser,
            SuspendedSaleWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            int idUserAction,
            SuspendedSaleWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<SuspendedSaleDto?> GetByIdAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
            int idTienda,
            int? idUser,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CountAsync(
            int idTienda,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> CancelAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeProductPresentationRepository(bool allowsDecimal = true)
        : IProductPresentationRepository
    {
        public Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, ProductPresentationDto>>(
                new Dictionary<int, ProductPresentationDto>());

        public Task<ProductPresentationDto?> GetByIdAsync(
            int tenantId,
            int idPresentacion,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(
                idPresentacion == 2
                    ? new ProductPresentationDto(
                        2,
                        1,
                        null,
                        null,
                        "Winny etp1",
                        50m,
                        45000m,
                        null,
                        allowsDecimal,
                        false,
                        true,
                        0)
                    : null);

        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>([]);

        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>([]);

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
