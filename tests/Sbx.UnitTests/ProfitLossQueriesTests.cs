using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;
using Sbx.Application.Reports;
using Sbx.Application.Services;

namespace Sbx.UnitTests;

public class ProfitLossQueriesTests
{
    [Fact]
    public async Task GetAsync_CalculatesNetProfitAndMargins()
    {
        var sales = new SalesReportResult(
            new SalesReportSummary(
                SaleCount: 2,
                Total: 11900m,
                Subtotal: 10000m,
                Tax: 1900m,
                Paid: 11900m,
                Balance: 0m,
                AverageTicket: 5950m,
                Items: 2m,
                Cost: 6000m,
                EstimatedProfit: 4000m),
            [],
            [],
            [],
            [],
            []);
        var expenses = new GastoReportResult(
            new GastoReportSummary(3, 1500m, 500m, 0m),
            [],
            [],
            [],
            [],
            [],
            []);
        var queries = new ProfitLossQueries(
            new FakeSalesReportQueries(sales),
            new FakeGastoReportQueries(expenses),
            new FakeCurrentUser());

        var result = await queries.GetAsync(
            1,
            new ProfitLossFilter(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31)),
            CancellationToken.None);

        Assert.Equal(10000m, result.Summary.NetSales);
        Assert.Equal(4000m, result.Summary.GrossProfit);
        Assert.Equal(1500m, result.Summary.Expenses);
        Assert.Equal(2500m, result.Summary.NetProfit);
        Assert.Equal(40m, result.Summary.GrossMargin);
        Assert.Equal(25m, result.Summary.NetMargin);
    }

    private sealed class FakeSalesReportQueries(SalesReportResult result) : ISalesReportQueries
    {
        public Task<SalesReportResult> GetAsync(
            int idTienda,
            SalesReportFilter filter,
            CancellationToken cancellationToken)
            => Task.FromResult(result);

        public Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SalesReportUserOption>>([]);
    }

    private sealed class FakeGastoReportQueries(GastoReportResult result) : IGastoReportQueries
    {
        public Task<GastoReportResult> GetAsync(
            int idTienda,
            GastoReportFilter filter,
            CancellationToken cancellationToken)
            => Task.FromResult(result);

        public Task<IReadOnlyList<GastoReportLookupOption>> GetCategoriesAsync(
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoReportLookupOption>>([]);

        public Task<IReadOnlyList<GastoReportLookupOption>> GetSubcategoriesAsync(
            int idCategoriaGasto,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoReportLookupOption>>([]);

        public Task<IReadOnlyList<GastoReportSupplierOption>> SearchSuppliersAsync(
            int idTienda,
            string? term,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoReportSupplierOption>>([]);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;
        public void Set(int userId, int tenantId, string userName, int idTienda) { }
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) { }
        public void Clear() { }
    }
}
