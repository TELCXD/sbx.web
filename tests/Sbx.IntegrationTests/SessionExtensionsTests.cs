using System.Data;
using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Infrastructure.Data;

namespace Sbx.IntegrationTests;

public class SessionExtensionsTests
{
    [Fact]
    public void Command_AddsTenantIdParameterForAuthenticatedSession()
    {
        var session = new FakeDbSession { TenantId = 2, IdTienda = 3 };
        const string sql = "SELECT IdProducto FROM dbo.T_Productos WHERE TenantId = @TenantId";

        var command = SessionExtensions.Command(session, sql, null, CancellationToken.None);

        var parameters = Assert.IsType<DynamicParameters>(command.Parameters);
        Assert.Contains("TenantId", parameters.ParameterNames);
        Assert.Contains("__sbxTenantId", parameters.ParameterNames);
        Assert.Contains("__sbxIdTienda", parameters.ParameterNames);
        Assert.Contains("SET CONTEXT_INFO", command.CommandText);
        Assert.Contains(sql, command.CommandText);
    }

    [Fact]
    public void Command_DoesNotOverrideExplicitTenantId()
    {
        var session = new FakeDbSession { TenantId = 2, IdTienda = 3 };
        const string sql = "SELECT IdProducto FROM dbo.T_Productos WHERE TenantId = @TenantId";

        var command = SessionExtensions.Command(session, sql, new { TenantId = 9 }, CancellationToken.None);

        var parameters = Assert.IsType<DynamicParameters>(command.Parameters);
        Assert.DoesNotContain("TenantId", parameters.ParameterNames);
        Assert.Equal(9, parameters.Get<int>("__sbxTenantId"));
        Assert.Contains("SET CONTEXT_INFO", command.CommandText);
    }

    [Fact]
    public void Command_DoesNotOverrideExplicitLowercaseTenantId()
    {
        var session = new FakeDbSession { TenantId = 2, IdTienda = 3 };
        const string sql = "SELECT IdProducto FROM dbo.T_Productos WHERE TenantId = @tenantId";

        var command = SessionExtensions.Command(session, sql, new { tenantId = 9 }, CancellationToken.None);

        var parameters = Assert.IsType<DynamicParameters>(command.Parameters);
        Assert.DoesNotContain("TenantId", parameters.ParameterNames);
        Assert.Equal(9, parameters.Get<int>("__sbxTenantId"));
        Assert.Contains("SET CONTEXT_INFO", command.CommandText);
    }

    [Fact]
    public void Command_UsesExplicitTenantIdForContextEvenWithoutSessionTenant()
    {
        var session = new FakeDbSession();
        const string sql = "SELECT ISNULL(Activo, 0) FROM dbo.T_Tenant WHERE TenantId = @tenantId";

        var command = SessionExtensions.Command(session, sql, new { tenantId = 1 }, CancellationToken.None);

        var parameters = Assert.IsType<DynamicParameters>(command.Parameters);
        Assert.DoesNotContain("TenantId", parameters.ParameterNames);
        Assert.Equal(1, parameters.Get<int>("__sbxTenantId"));
        Assert.Contains("SET CONTEXT_INFO", command.CommandText);
    }

    [Fact]
    public void Command_AddsTenantIdParameterWhenTenantIsMissing()
    {
        var session = new FakeDbSession();
        const string sql = "SELECT IdProducto FROM dbo.T_Productos WHERE TenantId = @TenantId";

        var command = SessionExtensions.Command(session, sql, null, CancellationToken.None);

        var parameters = Assert.IsType<DynamicParameters>(command.Parameters);
        Assert.Contains("TenantId", parameters.ParameterNames);
        Assert.DoesNotContain("__sbxTenantId", parameters.ParameterNames);
        Assert.DoesNotContain("SET CONTEXT_INFO", command.CommandText);
    }

    private sealed class FakeDbSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction => null;
        public bool HasActiveTransaction => false;
        public int? TenantId { get; init; }
        public int? IdTienda { get; init; }

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task BeginTransactionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
