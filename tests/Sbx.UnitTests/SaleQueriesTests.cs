using Sbx.Application.Abstractions;
using Sbx.Application.Sales;
using Sbx.Application.Services;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.UnitTests;

public class SaleQueriesTests
{
    [Fact]
    public async Task GetSellersAsync_UsesCurrentTenant()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.GetSellersAsync(CancellationToken.None);

        Assert.Equal(2, repository.LastTenantId);
        Assert.Equal(3, Assert.Single(result).IdVendedor);
    }

    [Fact]
    public async Task GetDefaultClientAsync_UsesCurrentTenant()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.GetDefaultClientAsync(CancellationToken.None);

        Assert.Equal(2, repository.LastTenantId);
        Assert.NotNull(result);
        Assert.Equal(1, result.IdCliente);
    }

    [Fact]
    public async Task SearchClientsAsync_TrimsTermAndClampsTake()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.SearchClientsAsync("  Juan  ", 999, CancellationToken.None);

        Assert.Equal(2, repository.LastTenantId);
        Assert.Equal("Juan", repository.LastTerm);
        Assert.Equal(500, repository.LastTake);
        Assert.Equal(4, Assert.Single(result).IdCliente);
    }

    [Fact]
    public async Task GetPaymentMethodsAsync_ReturnsRepositoryMethods()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.GetPaymentMethodsAsync(CancellationToken.None);

        var method = Assert.Single(result);
        Assert.Equal("EF", method.Code);
        Assert.True(method.AllowsChange);
    }

    [Fact]
    public async Task GetBanksAsync_ReturnsRepositoryBanks()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.GetBanksAsync(CancellationToken.None);

        var bank = Assert.Single(result);
        Assert.Equal(1, bank.IdBanco);
        Assert.Equal("N/A", bank.Name);
    }

    [Fact]
    public async Task ListAsync_UsesTenantNormalizesFiltersAndClampsTake()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());
        var from = new DateTime(2026, 11, 1, 15, 30, 0);
        var to = new DateTime(2026, 11, 29, 8, 0, 0);

        var result = await queries.ListAsync(7, "  SKU-1  ", from, to, 999, CancellationToken.None);

        Assert.Equal(2, repository.LastTenantId);
        Assert.Equal(7, repository.LastIdTienda);
        Assert.Equal("SKU-1", repository.LastTerm);
        Assert.Equal(from.Date, repository.LastFrom);
        Assert.Equal(to.Date, repository.LastTo);
        Assert.Equal(200, repository.LastTake);
        Assert.Null(repository.LastIdUser);
        Assert.Single(result);
    }

    [Fact]
    public async Task ListAsync_NonAdminFiltersByCurrentUser()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser(isAdmin: false, ventasRegistradas: true));

        await queries.ListAsync(7, null, null, null, 10, CancellationToken.None);

        Assert.Equal(2, repository.LastIdUser);
    }

    [Fact]
    public async Task ListAsync_WithoutVentasRegistradasPermission_ThrowsUnauthorized()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            queries.ListAsync(7, null, null, null, 10, CancellationToken.None));
    }

    [Fact]
    public async Task GetDetailsByIdsAsync_WithoutVentasRegistradasPermission_ThrowsUnauthorized()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            queries.GetDetailsByIdsAsync(7, [10], CancellationToken.None));
    }

    [Fact]
    public async Task GetByIdAsync_UsesTenantAndStore()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser());

        var result = await queries.GetByIdAsync(7, 10, CancellationToken.None);

        Assert.Equal(2, repository.LastTenantId);
        Assert.Equal(7, repository.LastIdTienda);
        Assert.Equal(10, repository.LastIdVenta);
        Assert.Null(repository.LastIdUser);
        Assert.NotNull(result);
        Assert.Equal(10, result.IdVenta);
    }

    [Fact]
    public async Task GetByIdAsync_NonAdminFiltersByCurrentUser()
    {
        var repository = new FakeSaleRepository();
        var queries = new SaleQueries(repository, new FakeCurrentUser(isAdmin: false));

        await queries.GetByIdAsync(7, 10, CancellationToken.None);

        Assert.Equal(2, repository.LastIdUser);
    }

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public int? LastTenantId { get; private set; }
        public int? LastIdTienda { get; private set; }
        public int? LastIdVenta { get; private set; }
        public int? LastIdUser { get; private set; }
        public string? LastTerm { get; private set; }
        public DateTime? LastFrom { get; private set; }
        public DateTime? LastTo { get; private set; }
        public int LastTake { get; private set; }

        public Task<IReadOnlyList<SellerListItem>> GetSellersAsync(
            int tenantId,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            return Task.FromResult<IReadOnlyList<SellerListItem>>([new SellerListItem(3, "Vendedor")]);
        }

        public Task<ClientListItem?> GetDefaultClientAsync(
            int tenantId,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            return Task.FromResult<ClientListItem?>(new ClientListItem(1, "222", "Consumidor final"));
        }

        public Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
            int tenantId,
            string term,
            int take,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastTerm = term;
            LastTake = take;
            return Task.FromResult<IReadOnlyList<ClientListItem>>([new ClientListItem(4, "999", "Juan")]);
        }

        public Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PaymentMethodListItem>>(
                [new PaymentMethodListItem(1, "EF", "Efectivo", true)]);

        public Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<BankListItem>>([new BankListItem(1, "N/A")]);

        public Task<int> CreateAsync(
            Sale sale,
            IReadOnlyList<(int IdProducto, StockAllocation Allocation)> decrements,
            int idUserAction,
            bool allowNegativeStock,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<SaleListItem>> ListAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastIdTienda = idTienda;
            LastIdUser = idUser;
            LastTerm = term;
            LastFrom = from;
            LastTo = to;
            LastTake = take;
            return Task.FromResult<IReadOnlyList<SaleListItem>>([
                new SaleListItem(10, "POS-1", DateTime.UtcNow, "Cliente", "Vendedor", "Efectivo", "FACTURADA", 100m, 100m, "admin")
            ]);
        }

        public Task<SaleDetailDto?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idVenta,
            int? idUser,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastIdTienda = idTienda;
            LastIdVenta = idVenta;
            LastIdUser = idUser;
            return Task.FromResult<SaleDetailDto?>(new SaleDetailDto(
                idVenta, "POS-1", DateTime.UtcNow, "Cliente", "Vendedor", "Efectivo", "FACTURADA", 100m, 100m,
                [new SaleDetailLineDto(1, "SKU", "BAR", "Prod", 1m, 100m, 50m, 0m, 0m, "IVA", null, "N/A")],
                [new SaleDetailPaymentDto(1, "Efectivo", 1, "N/A", 100m, 100m, null)],
                "admin"));
        }

        public Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
            int tenantId,
            int idTienda,
            IReadOnlyList<int> ids,
            int? idUser,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SaleHistoryDetailDto>>([]);
    }

    private sealed class FakeCurrentUser(bool isAdmin = true, bool ventasRegistradas = false) : ICurrentUser
    {
        public int? UserId => 2;
        public int? TenantId => 2;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action)
            => isAdmin
               || (ventasRegistradas
                   && string.Equals(menuUrl, "ventas-registradas", StringComparison.OrdinalIgnoreCase)
                   && string.Equals(action, "read", StringComparison.OrdinalIgnoreCase));

        public void Set(int userId, int tenantId, string userName, int idTienda)
            => throw new NotSupportedException();

        public void SetAuthorization(bool admin, IEnumerable<string> permissions)
            => throw new NotSupportedException();

        public void Clear() => throw new NotSupportedException();
    }
}
