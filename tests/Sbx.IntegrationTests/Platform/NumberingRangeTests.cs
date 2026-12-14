using Dapper;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Configuration;
using Sbx.Infrastructure.Data;
using Sbx.Infrastructure.Integrations;
using Sbx.IntegrationTests.Fixtures;
using Sbx.Web.Authentication;

namespace Sbx.IntegrationTests.Platform;

[Collection(SbxWebCollection.Name)]
public sealed class NumberingRangeTests(SbxWebAppFactory factory)
{
    [Fact]
    public async Task Reserve_RespectsDesdeAndNumeroHasta()
    {
        _ = factory.Services;
        var prefix = NewPrefix();
        var cancellationToken = CancellationToken.None;
        await using var session = CreateSession();
        var ranges = new RangoNumeracionRepository(session);
        var id = await ranges.CreateAsync(
            CreateRequest(prefix, 300, 302),
            1,
            DateTime.UtcNow,
            cancellationToken);

        try
        {
            var numbering = new NumberingRepository(session);

            Assert.Equal(300, (await numbering.ReserveAsync(2, 21, prefix, cancellationToken)).Consecutivo);
            Assert.Equal(301, (await numbering.ReserveAsync(2, 21, prefix, cancellationToken)).Consecutivo);
            Assert.Equal(302, (await numbering.ReserveAsync(2, 21, prefix, cancellationToken)).Consecutivo);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => numbering.ReserveAsync(2, 21, prefix, cancellationToken));
        }
        finally
        {
            await DeleteAsync(session, id);
        }
    }

    [Fact]
    public async Task Update_WithHigherDesde_ResetsConsecutive()
    {
        _ = factory.Services;
        var prefix = NewPrefix();
        var cancellationToken = CancellationToken.None;
        await using var session = CreateSession();
        var ranges = new RangoNumeracionRepository(session);
        var id = await ranges.CreateAsync(
            CreateRequest(prefix, 1, 1500),
            1,
            DateTime.UtcNow,
            cancellationToken);

        try
        {
            await ranges.UpdateAsync(
                id,
                CreateRequest(prefix, 300, 1500),
                1,
                DateTime.UtcNow,
                cancellationToken);

            var number = await new NumberingRepository(session)
                .ReserveAsync(2, 21, prefix, cancellationToken);

            Assert.Equal(300, number.Consecutivo);
        }
        finally
        {
            await DeleteAsync(session, id);
        }
    }

    private static DbSession CreateSession()
    {
        var user = new CurrentUser();
        user.Set(1, 900, "test", 2);
        return new DbSession(SbxWebAppFactory.ConnectionString, user);
    }

    private static RangoNumeracionWriteRequest CreateRequest(
        string prefix,
        long numberFrom,
        long numberTo)
        => new(
            2,
            21,
            prefix,
            numberFrom,
            numberTo,
            string.Empty,
            string.Empty,
            null,
            null,
            false,
            true,
            true,
            false);

    private static async Task DeleteAsync(DbSession session, int id)
    {
        await session.Connection.ExecuteAsync(
            session.Command(
                "DELETE FROM dbo.T_RangoNumeracion WHERE Id_RangoNumeracion = @id;",
                new { id },
                CancellationToken.None));
    }

    private static string NewPrefix()
        => "TNR" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
}
