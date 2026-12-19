using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.CreditNotes;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.UnitTests;

public class CreateCreditNoteHandlerTests
{
    [Fact]
    public async Task ExecuteAsync_CreatesCreditNoteInventoryAndAnnulsSale()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var session = new FakeSession();
        var handler = CreateHandler(repository, stock, session);

        var result = await handler.ExecuteAsync(
            FullCommand(sale, "Devolución completa"),
            CancellationToken.None);

        Assert.Equal(5, result.IdNotaCredito);
        Assert.Equal("N1", result.Number);
        Assert.Equal(500m, result.Total);
        Assert.True(result.SaleAnnuled);
        Assert.NotNull(repository.Created);
        Assert.Equal(2, repository.Created.Lines.Count);
        Assert.True(repository.Annuled);
        Assert.True(session.Committed);
        Assert.NotNull(stock.LastReceipt);
        Assert.Equal("N1", stock.LastReceipt.NumFactura);
        Assert.Equal(CreateCreditNoteHandler.InventoryEntryType, "Nota crédito");
        Assert.Single(stock.LastReceipt.Lines);
        var line = stock.LastReceipt.Lines[0];
        Assert.Equal(1, line.IdProducto);
        Assert.Equal("LOTE-1", line.Lot);
        Assert.Equal(new DateOnly(2027, 1, 15), line.Expiration);
        Assert.Equal(2m, line.Quantity);
        Assert.Equal(100m, line.Cost);
    }

    [Fact]
    public async Task ExecuteAsync_PartialLine_CreatesOnlySelectedLineAndKeepsSaleFacturada()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var session = new FakeSession();
        var handler = CreateHandler(repository, stock, session);

        var result = await handler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución parcial",
                [new CreateCreditNoteLineCommand(1, 1m)],
                2),
            CancellationToken.None);

        Assert.False(result.SaleAnnuled);
        Assert.Equal(100m, result.Total);
        Assert.NotNull(repository.Created);
        Assert.False(repository.Annuled);
        Assert.Equal(2, repository.Created.IdMetodoPago);
        var noteLine = Assert.Single(repository.Created.Lines);
        Assert.Equal(1, noteLine.IdDetalleVenta);
        Assert.Equal(1m, noteLine.Quantity);
        Assert.Equal(1m, noteLine.BaseQuantity);
        Assert.True(session.Committed);
        Assert.NotNull(stock.LastReceipt);
        var stockLine = Assert.Single(stock.LastReceipt.Lines);
        Assert.Equal(1, stockLine.IdProducto);
        Assert.Equal(1m, stockLine.Quantity);
        Assert.Equal(1m, stockLine.CantidadBase);
        Assert.Equal(1m, stockLine.CantidadPresentacion);
    }

    [Fact]
    public async Task ExecuteAsync_PartialQuantity_ProratesDiscountAndTaxAndCompletesExactlyAcrossNotes()
    {
        var sale = new CreditNoteSaleDto(
            10,
            "FV25",
            new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            "Cliente",
            "Vendedor",
            "FACTURADA",
            285m,
            [
                new CreditNoteSaleLineDto(
                    1,
                    1,
                    "SKU-1",
                    "BAR-1",
                    "Producto",
                    3m,
                    "UND",
                    100m,
                    30m,
                    15m,
                    "IVA",
                    100m,
                    null,
                    true,
                    BaseQuantity: 3m,
                    Lot: "LOTE-1",
                    RemainingQuantity: 3m)
            ],
            "admin",
            2);

        var firstRepository = new FakeCreditNoteRepository(sale);
        var firstHandler = CreateHandler(firstRepository, new FakeStockRepository(), new FakeSession());
        var firstResult = await firstHandler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución parcial",
                [new CreateCreditNoteLineCommand(1, 1m)]),
            CancellationToken.None);

        Assert.False(firstResult.SaleAnnuled);
        Assert.Equal(95m, firstResult.Total);
        var firstLine = Assert.Single(firstRepository.Created!.Lines);
        Assert.Equal(1m, firstLine.Quantity);
        Assert.Equal(1m, firstLine.BaseQuantity);
        Assert.Equal(10m, firstLine.DiscountAmount);
        Assert.Equal(5m, firstLine.TaxAmount);

        var partiallyCreditedSale = sale with
        {
            Lines =
            [
                sale.Lines[0] with
                {
                    CreditedQuantity = 1m,
                    RemainingQuantity = 2m,
                    CreditedBaseQuantity = 1m,
                    CreditedDiscountAmount = 10m,
                    CreditedTaxAmount = 5m
                }
            ]
        };
        var secondRepository = new FakeCreditNoteRepository(partiallyCreditedSale);
        var secondHandler = CreateHandler(secondRepository, new FakeStockRepository(), new FakeSession());
        var secondResult = await secondHandler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución parcial restante",
                [new CreateCreditNoteLineCommand(1, 2m)]),
            CancellationToken.None);

        Assert.True(secondResult.SaleAnnuled);
        Assert.Equal(190m, secondResult.Total);
        var secondLine = Assert.Single(secondRepository.Created!.Lines);
        Assert.Equal(2m, secondLine.Quantity);
        Assert.Equal(2m, secondLine.BaseQuantity);
        Assert.Equal(20m, secondLine.DiscountAmount);
        Assert.Equal(10m, secondLine.TaxAmount);
        Assert.Equal(30m, firstLine.DiscountAmount + secondLine.DiscountAmount);
        Assert.Equal(15m, firstLine.TaxAmount + secondLine.TaxAmount);
    }

    [Fact]
    public async Task ExecuteAsync_AfterPartialCreditOfOneLine_CanCreditRemainingLine()
    {
        var sale = CreateSale();
        var firstCredit = new CreditNoteSaleDto(
            sale.IdVenta,
            sale.Number,
            sale.CreationDate,
            sale.ClientName,
            sale.SellerName,
            sale.Estado,
            sale.Total,
            [
                sale.Lines[0] with
                {
                    CreditedQuantity = 1m,
                    RemainingQuantity = 1m,
                    CreditedBaseQuantity = 1m
                },
                sale.Lines[1] with
                {
                    CreditedQuantity = 3m,
                    RemainingQuantity = 0m,
                    CreditedBaseQuantity = 3m
                }
            ],
            sale.UserActionName);
        var repository = new FakeCreditNoteRepository(firstCredit);
        var handler = CreateHandler(repository, new FakeStockRepository(), new FakeSession());

        var result = await handler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución restante",
                [new CreateCreditNoteLineCommand(1, 1m)]),
            CancellationToken.None);

        Assert.True(result.SaleAnnuled);
        Assert.True(repository.Annuled);
        Assert.Equal(1, Assert.Single(repository.Created!.Lines).IdDetalleVenta);
    }

    [Fact]
    public async Task ExecuteAsync_UsesNoExpirationWhenLineHasNoExpiration()
    {
        var sale = CreateSale(noExpiration: true);
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var handler = CreateHandler(repository, stock, new FakeSession());

        await handler.ExecuteAsync(
            FullCommand(sale, "Devolución"),
            CancellationToken.None);

        Assert.NotNull(stock.LastReceipt);
        Assert.Equal(InventoryDates.NoExpiration, stock.LastReceipt.Lines[0].Expiration);
    }

    [Fact]
    public async Task ExecuteAsync_UsesReturnLotFallbackWhenSaleLineHasNoLot()
    {
        var sale = CreateSale(lot: null);
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var handler = CreateHandler(repository, stock, new FakeSession());

        await handler.ExecuteAsync(
            FullCommand(sale, "Devolución"),
            CancellationToken.None);

        Assert.NotNull(stock.LastReceipt);
        Assert.Equal("DEVOLUCION", stock.LastReceipt.Lines[0].Lot);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsAlreadyAnnuledSale()
    {
        var sale = CreateSale(estado: "ANULADA");
        var repository = new FakeCreditNoteRepository(sale);
        var session = new FakeSession();
        var handler = CreateHandler(repository, new FakeStockRepository(), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                FullCommand(sale, "Devolución"),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsQuantityGreaterThanRemaining()
    {
        var sale = CreateSale();
        var partiallyCreditedSale = sale with
        {
            Lines =
            [
                sale.Lines[0] with
                {
                    CreditedQuantity = 1m,
                    RemainingQuantity = 1m,
                    CreditedBaseQuantity = 1m
                },
                sale.Lines[1]
            ]
        };
        var repository = new FakeCreditNoteRepository(partiallyCreditedSale);
        var session = new FakeSession();
        var handler = CreateHandler(repository, new FakeStockRepository(), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(
                    1,
                    sale.IdVenta,
                    "Devolución",
                    [new CreateCreditNoteLineCommand(1, 2m)]),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsLineThatDoesNotBelongToSale()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var session = new FakeSession();
        var handler = CreateHandler(repository, new FakeStockRepository(), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(
                    1,
                    sale.IdVenta,
                    "Devolución",
                    [new CreateCreditNoteLineCommand(999, 1m)]),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsDuplicateLineSelectionAndEmptySelection()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(repository, new FakeStockRepository(), new FakeSession());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(
                    1,
                    sale.IdVenta,
                    "Devolución",
                    [
                        new CreateCreditNoteLineCommand(1, 1m),
                        new CreateCreditNoteLineCommand(1, 1m)
                    ]),
                CancellationToken.None));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución", []),
                CancellationToken.None));

        Assert.Null(repository.Created);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsBlankMotivo()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(repository, new FakeStockRepository(), new FakeSession());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                FullCommand(sale, "   "),
                CancellationToken.None));

        Assert.Null(repository.Created);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsWithoutCreatePermission()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(
            repository,
            new FakeStockRepository(),
            new FakeSession(),
            new FakeCurrentUser { IsAdmin = false, CanCreate = false });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            handler.ExecuteAsync(
                FullCommand(sale, "Devolución"),
                CancellationToken.None));

        Assert.Null(repository.Created);
    }

    [Fact]
    public async Task ExecuteAsync_NonAdminFiltersByCurrentUser()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(
            repository,
            new FakeStockRepository(),
            new FakeSession(),
            new FakeCurrentUser { IsAdmin = false, UserId = 9, CanCreate = true });

        await handler.ExecuteAsync(
            FullCommand(sale, "Devolución"),
            CancellationToken.None);

        Assert.Equal(9, repository.LastIdUser);
    }

    [Fact]
    public async Task ExecuteAsync_AdminDoesNotFilterByUser()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(repository, new FakeStockRepository(), new FakeSession());

        await handler.ExecuteAsync(
            FullCommand(sale, "Devolución"),
            CancellationToken.None);

        Assert.Null(repository.LastIdUser);
        Assert.True(repository.LastForUpdate);
    }

    [Fact]
    public async Task ExecuteAsync_PackageSale_RestoresComponentsInsteadOfPackage()
    {
        var sale = CreatePackageSale(quantity: 2m);
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var assemblyRepository = CreateAssemblyRepository();
        var handler = CreateHandler(
            repository,
            stock,
            new FakeSession(),
            assemblyRepository: assemblyRepository);

        await handler.ExecuteAsync(
            FullCommand(sale, "Devolución"),
            CancellationToken.None);

        Assert.True(repository.Annuled);
        Assert.NotNull(stock.LastReceipt);
        Assert.Equal(2, stock.LastReceipt.Lines.Count);
        Assert.DoesNotContain(stock.LastReceipt.Lines, line => line.IdProducto == 10);
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 1 && line.Quantity == 4m && line.Lot == "L1");
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 2 && line.Quantity == 6m && line.Lot == "L2");
    }

    [Fact]
    public async Task ExecuteAsync_PartialPackageSale_RestoresProportionalComponents()
    {
        var sale = CreatePackageSale(quantity: 2m);
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var handler = CreateHandler(
            repository,
            stock,
            new FakeSession(),
            assemblyRepository: CreateAssemblyRepository());

        var result = await handler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución parcial",
                [new CreateCreditNoteLineCommand(1, 1m)]),
            CancellationToken.None);

        Assert.False(result.SaleAnnuled);
        Assert.False(repository.Annuled);
        Assert.NotNull(stock.LastReceipt);
        Assert.Equal(2, stock.LastReceipt.Lines.Count);
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 1 && line.Quantity == 2m && line.Lot == "L1");
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 2 && line.Quantity == 3m && line.Lot == "L2");
    }

    [Fact]
    public async Task ExecuteAsync_CashRefundGreaterThanAvailableCash_RejectsAndRollsBack()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale) { IsCashMethod = true };
        var stock = new FakeStockRepository();
        var session = new FakeSession();
        var cashRepository = new FakeCashRepository(
            OpenCashSession(openingAmount: 100m),
            CreateCashTotals(cash: 50m));
        var handler = CreateHandler(repository, stock, session, cashRepository: cashRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(
                    1,
                    sale.IdVenta,
                    "Devolución en efectivo",
                    [
                        new CreateCreditNoteLineCommand(1, 2m),
                        new CreateCreditNoteLineCommand(2, 3m)
                    ],
                    1),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.False(repository.Annuled);
        Assert.Null(stock.LastReceipt);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_CashRefundEqualAvailableCash_AllowsCreditNote()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale) { IsCashMethod = true };
        var cashRepository = new FakeCashRepository(
            OpenCashSession(openingAmount: 100m),
            CreateCashTotals());
        var handler = CreateHandler(
            repository,
            new FakeStockRepository(),
            new FakeSession(),
            cashRepository: cashRepository);

        var result = await handler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución en efectivo",
                [new CreateCreditNoteLineCommand(1, 1m)],
                1),
            CancellationToken.None);

        Assert.Equal(100m, result.Total);
        Assert.NotNull(repository.Created);
    }

    [Fact]
    public async Task ExecuteAsync_NonCashRefundGreaterThanAvailableCash_AllowsCreditNote()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var cashRepository = new FakeCashRepository(
            OpenCashSession(openingAmount: 0m),
            CreateCashTotals(cash: -200m));
        var handler = CreateHandler(
            repository,
            new FakeStockRepository(),
            new FakeSession(),
            cashRepository: cashRepository);

        var result = await handler.ExecuteAsync(
            new CreateCreditNoteCommand(
                1,
                sale.IdVenta,
                "Devolución por transferencia",
                [new CreateCreditNoteLineCommand(1, 1m)],
                2),
            CancellationToken.None);

        Assert.Equal(100m, result.Total);
        Assert.NotNull(repository.Created);
    }

    [Fact]
    public async Task ExecuteAsync_CashRefundWithoutOpenCashSession_RejectsCreditNote()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale) { IsCashMethod = true };
        var session = new FakeSession();
        var cashRepository = new FakeCashRepository(null, CreateCashTotals());
        var handler = CreateHandler(repository, new FakeStockRepository(), session, cashRepository: cashRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(
                    1,
                    sale.IdVenta,
                    "Devolución en efectivo",
                    [new CreateCreditNoteLineCommand(1, 1m)],
                    1),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    private static CashSessionDto OpenCashSession(decimal openingAmount)
        => new(
            10,
            1,
            2,
            new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            openingAmount,
            null,
            null,
            "ABIERTA");

    private static CashTotals CreateCashTotals(
        decimal cash = 0m,
        decimal cashOut = 0m,
        decimal sales = 0m)
        => new(
            Sales: sales,
            Cash: cash,
            Nequi: 0m,
            DaviPlata: 0m,
            BancolombiaQr: 0m,
            Transferencia: 0m,
            TarjetaCredito: 0m,
            TarjetaDebito: 0m,
            CashOut: cashOut);

    private static CreditNoteSaleDto CreatePackageSale(decimal quantity)
        => new(
            10,
            "FV25",
            new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            "Cliente",
            "Vendedor",
            "FACTURADA",
            1000m * quantity,
            [
                new CreditNoteSaleLineDto(
                    1,
                    10,
                    "PKG-1",
                    "ARM-000001",
                    "Ancheta",
                    quantity,
                    "UND",
                    1000m,
                    0m,
                    0m,
                    "IVA",
                    800m,
                    null,
                    true,
                    BaseQuantity: quantity,
                    Lot: "ARM-000001",
                    TipoProducto: "Paquete",
                    RemainingQuantity: quantity)
            ],
            "admin");

    private static FakePackageAssemblyRepository CreateAssemblyRepository()
        => new()
        {
            Assembly = new PackageAssemblyDto(
                1,
                10,
                "ARM-000001",
                "ARM-000001",
                null,
                2m,
                1600m,
                800m,
                "REGISTRADO",
                [
                    new PackageAssemblyComponentDto(
                        1, null, null, 1m, 4m, 2m, 100m, "L1", new DateOnly(2027, 1, 1)),
                    new PackageAssemblyComponentDto(
                        2, null, null, 1m, 6m, 3m, 200m, "L2", new DateOnly(2027, 2, 1))
                ])
        };

    private static CreateCreditNoteCommand FullCommand(
        CreditNoteSaleDto sale,
        string motivo)
    {
        var lines = sale.Lines
            .Select(line =>
            {
                var remaining = line.Quantity - line.CreditedQuantity;
                return new CreateCreditNoteLineCommand(line.IdDetalleVenta, remaining);
            })
            .ToList();
        return new CreateCreditNoteCommand(1, sale.IdVenta, motivo, lines);
    }

    private static CreateCreditNoteHandler CreateHandler(
        FakeCreditNoteRepository repository,
        FakeStockRepository stock,
        FakeSession session,
        FakeCurrentUser? currentUser = null,
        IPackageAssemblyRepository? assemblyRepository = null,
        ICashRepository? cashRepository = null)
        => new(
            session,
            new FakeClock(),
            currentUser ?? new FakeCurrentUser(),
            repository,
            new FakeNumberingRepository(),
            stock,
            assemblyRepository,
            cashRepository);

    private static CreditNoteSaleDto CreateSale(
        string estado = "FACTURADA",
        DateOnly? expiration = null,
        bool noExpiration = false,
        string? lot = "LOTE-1")
        => new(
            10,
            "FV25",
            new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            "Cliente",
            "Vendedor",
            estado,
            500m,
            [
                new CreditNoteSaleLineDto(
                    1,
                    1,
                    "SKU-1",
                    "BAR-1",
                    "Producto inventariable",
                    2m,
                    "UND",
                    100m,
                    0m,
                    0m,
                    "IVA",
                    100m,
                    noExpiration ? null : expiration ?? new DateOnly(2027, 1, 15),
                    true,
                    BaseQuantity: 2m,
                    Lot: lot ?? "",
                    RemainingQuantity: 2m),
                new CreditNoteSaleLineDto(
                    2,
                    2,
                    "SKU-2",
                    "BAR-2",
                    "Producto no inventariable",
                    3m,
                    "UND",
                    100m,
                    0m,
                    0m,
                    "No aplica",
                    0m,
                    null,
                    false,
                    BaseQuantity: 3m,
                    RemainingQuantity: 3m)
            ],
            "admin");

    private sealed class FakeCreditNoteRepository(CreditNoteSaleDto sale) : ICreditNoteRepository
    {
        public CreditNote? Created { get; private set; }
        public bool Annuled { get; private set; }
        public bool IsCashMethod { get; init; }
        public int? LastIdUser { get; private set; }
        public bool LastForUpdate { get; private set; }

        public Task<IReadOnlyList<CreditNoteSaleListItem>> SearchSalesAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            string? term,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CreditNoteSaleDto?> GetSaleAsync(
            int tenantId,
            int idTienda,
            int idVenta,
            int? idUser,
            bool forUpdate,
            CancellationToken cancellationToken)
        {
            LastIdUser = idUser;
            LastForUpdate = forUpdate;
            return Task.FromResult<CreditNoteSaleDto?>(sale);
        }

        public Task<bool> IsCashPaymentMethodAsync(
            int idMetodoPago,
            CancellationToken cancellationToken)
            => Task.FromResult(IsCashMethod);

        public Task<int> CreateAsync(
            CreditNote creditNote,
            CancellationToken cancellationToken)
        {
            Created = creditNote;
            return Task.FromResult(5);
        }

        public Task MarkSaleAnnuledAsync(
            int tenantId,
            int idTienda,
            int idVenta,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Annuled = true;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CreditNoteListItem>> ListAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CreditNoteDetailDto?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idNotaCredito,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeCashRepository(CashSessionDto? open, CashTotals totals) : ICashRepository
    {
        public Task<CashSessionDto?> GetOpenAsync(
            int idTienda,
            int idUser,
            CancellationToken cancellationToken)
            => Task.FromResult(open);

        public Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CloseAsync(
            CloseCashCommand command,
            int sessionId,
            CashTotals totals,
            decimal difference,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CashTotals> GetTotalsAsync(
            int idTienda,
            int sessionId,
            CancellationToken cancellationToken)
            => Task.FromResult(totals);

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

    private sealed class FakePackageAssemblyRepository : IPackageAssemblyRepository
    {
        public PackageAssemblyDto? Assembly { get; init; }

        public Task<int> CreateHeaderAsync(
            int tenantId,
            int idTienda,
            int idProductoPaquete,
            decimal cantidad,
            DateOnly? expiration,
            decimal costoTotal,
            decimal costoUnitario,
            string? comentario,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task UpdateNumberAsync(
            int tenantId,
            int idArmado,
            string numero,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateDetailAsync(
            int tenantId,
            int idArmado,
            int idProducto,
            int? idPresentacion,
            string? presentationName,
            decimal factorPresentacion,
            decimal cantidadBase,
            decimal cantidadPresentacion,
            decimal cantidadPorPaquete,
            decimal costoUnitario,
            string lot,
            DateOnly expiration,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PackageAssemblyDto?> GetByLotAsync(
            int tenantId,
            int idTienda,
            int idProducto,
            string lot,
            CancellationToken cancellationToken)
            => Task.FromResult(Assembly);

        public Task<PackageAssemblyDto?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idArmado,
            CancellationToken cancellationToken)
            => Task.FromResult(Assembly);

        public Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
            int tenantId,
            int idTienda,
            string? term,
            bool includeAnnulled,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> HasSalesForLotAsync(
            int tenantId,
            int idTienda,
            int idProducto,
            string lot,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task MarkAnnulledAsync(
            int tenantId,
            int idArmado,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeNumberingRepository : INumberingRepository
    {
        public Task<DocumentNumber> ReserveAsync(
            int idTienda,
            int idTipoDocumento,
            string prefijo,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<DocumentNumber> ReserveAsync(
            int idTienda,
            int idTipoDocumento,
            CancellationToken cancellationToken)
            => Task.FromResult(new DocumentNumber("N", 1));
    }

    private sealed class FakeStockRepository : IStockRepository
    {
        public StockReceiptHeader? LastReceipt { get; private set; }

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
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(99);

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(2);

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InventoryMovementTypeOption>>([]);

        public Task CreateReceiptAsync(
            StockReceiptHeader header,
            CancellationToken cancellationToken)
        {
            LastReceipt = header;
            return Task.CompletedTask;
        }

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

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId { get; set; } = 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin { get; set; } = true;
        public bool CanCreate { get; set; } = true;

        public bool HasPermission(string menuUrl, string action)
            => IsAdmin || (CanCreate
                && string.Equals(menuUrl, "notacredito", StringComparison.OrdinalIgnoreCase)
                && string.Equals(action, "create", StringComparison.OrdinalIgnoreCase));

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

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 1));
    }

    private sealed class FakeSession : IDbSession
    {
        private bool _active;

        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction => null;
        public bool HasActiveTransaction => _active;
        public int? TenantId => 1;
        public int? IdTienda => 1;
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            _active = true;
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            _active = false;
            Committed = true;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            _active = false;
            RolledBack = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
