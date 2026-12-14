using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Sbx.Application.Platform;
using Sbx.IntegrationTests.Fixtures;

namespace Sbx.IntegrationTests.Platform;

/// <summary>
/// Regresión del restablecimiento de empresa: reproduce el ciclo de referencias
/// cotización → venta → venta suspendida que rompía el borrado y comprueba que el
/// reset elimina los datos de negocio conservando los valores por defecto.
/// </summary>
[Collection(SbxWebCollection.Name)]
public sealed class TenantResetTests
{
    private readonly SbxWebAppFactory factory;

    public TenantResetTests(SbxWebAppFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task ResetDataAsync_DeletesBusinessDataAndKeepsDefaults()
    {
        // Arrange: tenant con venta, cotización convertida y venta suspendida enlazadas.
        var seed = await SeedTenantAsync();

        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ITenantAdminRepository>();

            // Act
            await repository.ResetDataAsync(
                seed.TenantId,
                seed.AdminUserId,
                DateTime.UtcNow,
                CancellationToken.None);

            // Assert: se borró el ciclo completo y los datos de negocio.
            await using var connection = new SqlConnection(SbxWebAppFactory.ConnectionString);
            await connection.OpenAsync();

            Assert.Equal(0, await CountAsync(connection, "dbo.T_Ventas", seed.TenantId));
            Assert.Equal(0, await CountAsync(connection, "dbo.T_Cotizacion", seed.TenantId));
            Assert.Equal(0, await CountAsync(connection, "dbo.T_Ventas_Suspendidas", seed.TenantId));
            Assert.Equal(0, await CountAsync(connection, "dbo.T_AperturaCierreCaja", seed.TenantId));
            Assert.Equal(0, await CountAsync(connection, "dbo.T_Productos", seed.TenantId));
            Assert.Equal(0, await CountAsync(connection, "dbo.T_ProductoPresentaciones", seed.TenantId));

            // Assert: se conservan los valores por defecto y el administrador.
            Assert.Equal(1, await CountAsync(
                connection,
                "dbo.T_Cliente",
                seed.TenantId,
                "NumeroDocumento = N'222222222222'"));
            Assert.Equal(1, await CountAsync(
                connection,
                "dbo.T_Vendedor",
                seed.TenantId,
                "NumeroDocumento = N'333'"));
            Assert.Equal(1, await CountAsync(connection, "dbo.T_Tenant", seed.TenantId));
            Assert.Equal(1, await CountAsync(connection, "dbo.T_User", seed.TenantId));
            Assert.Equal(2, await CountAsync(connection, "dbo.T_Role", seed.TenantId));
        }
        finally
        {
            await CleanupAsync(seed.TenantId);
        }
    }

    private static async Task<Seed> SeedTenantAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];

        await using var connection = new SqlConnection(SbxWebAppFactory.ConnectionString);
        await connection.OpenAsync();

        var tenantId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Tenant (Nombre, Activo, CreationDate)
            VALUES (@nombre, 1, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@nombre", $"QA Reset {suffix}"));

        var idTienda = await ScalarAsync(
            connection,
            "SELECT ISNULL(MAX(IdTienda), 0) + 1 FROM dbo.T_Tienda");

        await ExecuteAsync(connection, """
            INSERT INTO dbo.T_Tienda (IdTienda, TenantId, NombreRazonSocial, CreationDate)
            VALUES (@idTienda, @tenantId, @nombre, SYSUTCDATETIME());
            """,
            ("@idTienda", idTienda),
            ("@tenantId", tenantId),
            ("@nombre", $"QA Tienda {suffix}"));

        var adminRoleId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Role (TenantId, NameRole, IdProfile, Active, CreationDate)
            VALUES (@tenantId, N'Administrador', 1, 1, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId));

        var cashierRoleId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Role (TenantId, NameRole, IdProfile, Active, CreationDate)
            VALUES (@tenantId, N'Cajero', 2, 1, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId));

        var adminUserId = await InsertAsync(connection, """
            INSERT INTO dbo.T_User
                (TenantId, IdTienda, Name, LastName, Email, IdRole, UserName, CreationDate, Active, IsPlatformAdmin)
            VALUES
                (@tenantId, @idTienda, N'QA', N'Admin', @email, @roleId, @userName, SYSUTCDATETIME(), 1, 0);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda),
            ("@email", $"qa.reset.{suffix}@sbx.local"),
            ("@roleId", adminRoleId),
            ("@userName", $"qa.reset.{suffix}"));

        await ExecuteAsync(connection, """
            INSERT INTO dbo.T_User
                (TenantId, IdTienda, Name, LastName, Email, IdRole, UserName, CreationDate, Active, IsPlatformAdmin)
            VALUES
                (@tenantId, @idTienda, N'QA', N'Cajero', @email, @roleId, @userName, SYSUTCDATETIME(), 1, 0);
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda),
            ("@email", $"qa.cashier.{suffix}@sbx.local"),
            ("@roleId", cashierRoleId),
            ("@userName", $"qa.cashier.{suffix}"));

        await ExecuteAsync(connection, """
            INSERT INTO dbo.T_Cliente (TenantId, NumeroDocumento, NombreRazonSocial, Estado, CreationDate)
            VALUES
                (@tenantId, N'222222222222', N'Consumidor final', 1, SYSUTCDATETIME()),
                (@tenantId, @documento, N'QA Cliente', 1, SYSUTCDATETIME());
            """,
            ("@tenantId", tenantId),
            ("@documento", $"900{suffix}"));

        var vendedorId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Vendedor (TenantId, NumeroDocumento, Nombre, Estado, CreationDate)
            VALUES
                (@tenantId, N'333', N'Usuario Pos', 1, SYSUTCDATETIME()),
                (@tenantId, @documento, N'QA Vendedor', 1, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@documento", $"444{suffix}"));

        var cajaId = await InsertAsync(connection, """
            INSERT INTO dbo.T_AperturaCierreCaja
                (TenantId, IdTienda, FechaHoraApertura, MontoInicialDeclarado, Estado)
            VALUES
                (@tenantId, @idTienda, SYSUTCDATETIME(), 0, N'ABIERTA');
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda));

        var productoId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Productos
                (TenantId, Nombre, EsInventariable, TipoProducto, Activo, TipoVenta, CreationDate)
            VALUES
                (@tenantId, @nombre, 1, N'Individual', 1, N'UNIDAD', SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@nombre", $"QA Producto Reset {suffix}"));

        await ExecuteAsync(connection, """
            INSERT INTO dbo.T_ProductoPresentaciones
                (TenantId, IdProducto, Nombre, FactorBase, PrecioVenta, EsBase, EsPrincipal, Activo, Orden, CreationDate)
            VALUES
                (@tenantId, @productoId, N'Unidad', 1, 10000, 1, 1, 1, 0, SYSUTCDATETIME());
            """,
            ("@tenantId", tenantId),
            ("@productoId", productoId));

        var clienteId = await ScalarAsync(
            connection,
            "SELECT TOP (1) IdCliente FROM dbo.T_Cliente WHERE TenantId = @tenantId AND NumeroDocumento <> N'222222222222'",
            ("@tenantId", tenantId));

        var ventaId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Ventas
                (TenantId, IdTienda, IdCliente, IdVendedor, IdAperturaCierreCaja, CreationDate)
            VALUES
                (@tenantId, @idTienda, @clienteId, @vendedorId, @cajaId, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda),
            ("@clienteId", clienteId),
            ("@vendedorId", vendedorId),
            ("@cajaId", cajaId));

        var cotizacionId = await InsertAsync(connection, """
            INSERT INTO dbo.T_Cotizacion
                (TenantId, IdTienda, IdCliente, IdVendedor, IdVenta, Estado, CreationDate)
            VALUES
                (@tenantId, @idTienda, @clienteId, @vendedorId, @ventaId, N'CONVERTIDA', SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda),
            ("@clienteId", clienteId),
            ("@vendedorId", vendedorId),
            ("@ventaId", ventaId));

        await ExecuteAsync(connection, """
            INSERT INTO dbo.T_Ventas_Suspendidas
                (TenantId, IdTienda, IdCliente, IdVendedor, IdCotizacion, IdVenta, Estado, CreationDate)
            VALUES
                (@tenantId, @idTienda, @clienteId, @vendedorId, @cotizacionId, @ventaId, N'SUSPENDIDA', SYSUTCDATETIME());
            """,
            ("@tenantId", tenantId),
            ("@idTienda", idTienda),
            ("@clienteId", clienteId),
            ("@vendedorId", vendedorId),
            ("@cotizacionId", cotizacionId),
            ("@ventaId", ventaId));

        return new Seed(tenantId, idTienda, adminUserId);
    }

    private static async Task CleanupAsync(int tenantId)
    {
        await using var connection = new SqlConnection(SbxWebAppFactory.ConnectionString);
        await connection.OpenAsync();

        const string sql = """
            DELETE FROM dbo.T_Vendedor WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_Cliente WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_Parametros WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_User WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_Role WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_Tienda WHERE TenantId = @tenantId;
            DELETE FROM dbo.T_Tenant WHERE TenantId = @tenantId;
            """;

        await ExecuteAsync(connection, sql, ("@tenantId", tenantId));
    }

    private static async Task<int> CountAsync(
        SqlConnection connection,
        string table,
        int tenantId,
        string? filter = null)
    {
        var sql = $"SELECT COUNT(*) FROM {table} WHERE TenantId = @tenantId"
                  + (filter is null ? ";" : $" AND {filter};");
        return await ScalarAsync(connection, sql, ("@tenantId", tenantId));
    }

    private static async Task<int> ScalarAsync(
        SqlConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        await using var command = CreateCommand(connection, sql, parameters);
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull
            ? 0
            : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static async Task<int> InsertAsync(
        SqlConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
        => await ScalarAsync(connection, sql, parameters);

    private static async Task ExecuteAsync(
        SqlConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        await using var command = CreateCommand(connection, sql, parameters);
        await command.ExecuteNonQueryAsync();
    }

    private static SqlCommand CreateCommand(
        SqlConnection connection,
        string sql,
        (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }

    private sealed record Seed(int TenantId, int IdTienda, int AdminUserId);
}
