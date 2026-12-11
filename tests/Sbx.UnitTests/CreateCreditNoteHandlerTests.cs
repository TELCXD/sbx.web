using System.Data;
using Sbx.Application.Abstractions;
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
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución completa"),
            CancellationToken.None);

        Assert.Equal(5, result.IdNotaCredito);
        Assert.Equal("N1", result.Number);
        Assert.Equal(500m, result.Total);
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
    public async Task ExecuteAsync_UsesNoExpirationWhenLineHasNoExpiration()
    {
        var sale = CreateSale(noExpiration: true);
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var handler = CreateHandler(repository, stock, new FakeSession());

        await handler.ExecuteAsync(
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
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
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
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
                new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsExistingCreditNote()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale) { Exists = true };
        var session = new FakeSession();
        var handler = CreateHandler(repository, new FakeStockRepository(), session);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
                CancellationToken.None));

        Assert.Null(repository.Created);
        Assert.True(session.RolledBack);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsBlankMotivo()
    {
        var sale = CreateSale();
        var repository = new FakeCreditNoteRepository(sale);
        var handler = CreateHandler(repository, new FakeStockRepository(), new FakeSession());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new CreateCreditNoteCommand(1, sale.IdVenta, "   "),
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
                new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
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
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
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
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
            CancellationToken.None);

        Assert.Null(repository.LastIdUser);
        Assert.True(repository.LastForUpdate);
    }

    [Fact]
    public async Task ExecuteAsync_PackageSale_RestoresComponentsInsteadOfPackage()
    {
        var sale = new CreditNoteSaleDto(
            10,
            "FV25",
            new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            "Cliente",
            "Vendedor",
            "FACTURADA",
            2000m,
            [
                new CreditNoteSaleLineDto(
                    1,
                    10,
                    "PKG-1",
                    "ARM-000001",
                    "Ancheta",
                    2m,
                    "UND",
                    1000m,
                    0m,
                    0m,
                    "IVA",
                    800m,
                    null,
                    true,
                    BaseQuantity: 2m,
                    Lot: "ARM-000001",
                    TipoProducto: "Paquete")
            ],
            "admin");
        var repository = new FakeCreditNoteRepository(sale);
        var stock = new FakeStockRepository();
        var assemblyRepository = new FakePackageAssemblyRepository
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
        var handler = CreateHandler(
            repository,
            stock,
            new FakeSession(),
            assemblyRepository: assemblyRepository);

        await handler.ExecuteAsync(
            new CreateCreditNoteCommand(1, sale.IdVenta, "Devolución"),
            CancellationToken.None);

        Assert.NotNull(stock.LastReceipt);
        Assert.Equal(2, stock.LastReceipt.Lines.Count);
        Assert.DoesNotContain(stock.LastReceipt.Lines, line => line.IdProducto == 10);
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 1 && line.Quantity == 4m && line.Lot == "L1");
        Assert.Contains(stock.LastReceipt.Lines, line =>
            line.IdProducto == 2 && line.Quantity == 6m && line.Lot == "L2");
    }

    private static CreateCreditNoteHandler CreateHandler(
        FakeCreditNoteRepository repository,
        FakeStockRepository stock,
        FakeSession session,
        FakeCurrentUser? currentUser = null,
        IPackageAssemblyRepository? assemblyRepository = null)
        => new(
            session,
            new FakeClock(),
            currentUser ?? new FakeCurrentUser(),
            repository,
            new FakeNumberingRepository(),
            stock,
            assemblyRepository);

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
                    Lot: lot ?? ""),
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
                    false)
            ],
            "admin");

    private sealed class FakeCreditNoteRepository(CreditNoteSaleDto sale) : ICreditNoteRepository
    {
        public bool Exists { get; init; }
        public CreditNote? Created { get; private set; }
        public bool Annuled { get; private set; }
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

        public Task<bool> ExistsForSaleAsync(
            int tenantId,
            int idTienda,
            int idVenta,
            CancellationToken cancellationToken)
            => Task.FromResult(Exists);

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
