using Sbx.Application.Abstractions;
using Sbx.Application.Reports;
using Sbx.Application.Services;

namespace Sbx.UnitTests;

public class SalesReportQueriesTests
{
    [Fact]
    public async Task GetAsync_FillsMissingPeriodsAndCalculatesParticipation()
    {
        var repository = new FakeSalesReportRepository
        {
            Result = new SalesReportResult(
                new SalesReportSummary(
                    SaleCount: 2,
                    Total: 150m,
                    Subtotal: 150m,
                    Tax: 0m,
                    Paid: 100m,
                    Balance: 50m,
                    AverageTicket: 75m,
                    Items: 5m,
                    Cost: 50m,
                    EstimatedProfit: 100m),
                [
                    new SalesReportTrendPoint(new DateOnly(2026, 12, 2), 100m, 1)
                ],
                [
                    new SalesReportGroupItem("1", "Vendedor A", 100m, 1, 3m, 0m),
                    new SalesReportGroupItem("2", "Vendedor B", 50m, 1, 2m, 0m)
                ],
                [
                    new SalesReportGroupItem("1", "Efectivo", 100m, 1, 0m, 0m)
                ],
                [
                    new SalesReportGroupItem("1", "Producto A", 90m, 1, 3m, 0m),
                    new SalesReportGroupItem("2", "Producto B", 60m, 1, 2m, 0m)
                ],
                [
                    new SalesReportGroupItem("1", "Usuario A", 100m, 1, 3m, 0m),
                    new SalesReportGroupItem("2", "Usuario B", 50m, 1, 2m, 0m)
                ])
        };
        var service = new SalesReportQueries(repository, new FakeCurrentUser());

        var result = await service.GetAsync(
            1,
            new SalesReportFilter(
                new DateTime(2026, 12, 1),
                new DateTime(2026, 12, 3),
                GroupBy: SalesReportGroupBy.Day),
            CancellationToken.None);

        Assert.Equal(3, result.Trend.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), result.Trend[0].Period);
        Assert.Equal(0m, result.Trend[0].Total);
        Assert.Equal(100m, result.Trend[1].Total);
        Assert.Equal(0m, result.Trend[2].Total);

        Assert.Equal(66.67m, result.BySeller[0].Participation);
        Assert.Equal(33.33m, result.BySeller[1].Participation);
        Assert.Equal(60m, result.TopProducts[0].Participation);
        Assert.Equal(40m, result.TopProducts[1].Participation);
        Assert.Equal(66.67m, result.ByUser[0].Participation);
        Assert.Equal(33.33m, result.ByUser[1].Participation);

        Assert.Equal(50m, result.Summary.Balance);
        Assert.Equal(75m, result.Summary.AverageTicket);
        Assert.Equal(100m, result.Summary.EstimatedProfit);
        Assert.Equal(1, repository.LastTenantId);
        Assert.Equal(1, repository.LastIdTienda);
        Assert.Null(repository.LastIdUser);
    }

    [Fact]
    public async Task GetAsync_NonAdmin_AppliesUserFilterAndNormalizesAllStates()
    {
        var repository = new FakeSalesReportRepository
        {
            Result = EmptyResult()
        };
        var service = new SalesReportQueries(
            repository,
            new FakeCurrentUser { IsAdmin = false, UserId = 7 });

        await service.GetAsync(
            1,
            new SalesReportFilter(
                new DateTime(2026, 12, 1),
                new DateTime(2026, 12, 3),
                Estado: "TODAS"),
            CancellationToken.None);

        Assert.Equal(7, repository.LastIdUser);
        Assert.Null(repository.LastFilter?.Estado);
    }

    [Fact]
    public async Task GetAsync_Admin_AppliesSelectedUserFilter()
    {
        var repository = new FakeSalesReportRepository
        {
            Result = EmptyResult()
        };
        var service = new SalesReportQueries(repository, new FakeCurrentUser());

        await service.GetAsync(
            1,
            new SalesReportFilter(
                new DateTime(2026, 12, 1),
                new DateTime(2026, 12, 3),
                IdUsuario: 5),
            CancellationToken.None);

        Assert.Equal(5, repository.LastIdUser);
    }

    [Fact]
    public async Task GetAsync_WithInvalidRange_Throws()
    {
        var service = new SalesReportQueries(
            new FakeSalesReportRepository { Result = EmptyResult() },
            new FakeCurrentUser());

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(
            1,
            new SalesReportFilter(
                new DateTime(2026, 12, 5),
                new DateTime(2026, 12, 1)),
            CancellationToken.None));
    }

    private static SalesReportResult EmptyResult()
        => new(
            new SalesReportSummary(0, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m),
            [],
            [],
            [],
            [],
            []);

    private sealed class FakeSalesReportRepository : ISalesReportRepository
    {
        public SalesReportResult Result { get; set; } = EmptyResult();
        public int? LastTenantId { get; private set; }
        public int? LastIdTienda { get; private set; }
        public int? LastIdUser { get; private set; }
        public SalesReportFilter? LastFilter { get; private set; }

        public Task<SalesReportResult> GetAsync(
            int tenantId,
            int idTienda,
            int? idUser,
            SalesReportFilter filter,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastIdTienda = idTienda;
            LastIdUser = idUser;
            LastFilter = filter;
            return Task.FromResult(Result);
        }

        public Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
            int tenantId,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SalesReportUserOption>>([]);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId { get; init; } = 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin { get; init; } = true;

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
}
