using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Catalog;

public sealed class CatalogAdminRepository(IDbSession session) : ICatalogAdminRepository
{
    public async Task<IReadOnlyList<CatalogItem>> GetCategoriasAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdCategoria AS Id,
                   ISNULL(Nombre, N'') AS Name
            FROM dbo.T_Categorias
            WHERE TenantId = @TenantId
            ORDER BY Nombre, IdCategoria;
            """;

        var rows = await session.Connection.QueryAsync<CatalogItem>(
            session.Command(sql, null, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<CatalogItem>> GetMarcasAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdMarca AS Id,
                   ISNULL(Nombre, N'') AS Name
            FROM dbo.T_Marcas
            WHERE TenantId = @TenantId
            ORDER BY Nombre, IdMarca;
            """;

        var rows = await session.Connection.QueryAsync<CatalogItem>(
            session.Command(sql, null, cancellationToken));
        return rows.ToList();
    }

    public async Task<int> CreateCategoriaAsync(string name, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Categorias (TenantId, Nombre)
            VALUES (@TenantId, @Name);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new { Name = name }, cancellationToken));
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException(
                "Ya existe una categoría con ese nombre.",
                exception);
        }
    }

    public async Task<bool> UpdateCategoriaAsync(
        int id,
        string name,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Categorias
            SET Nombre = @Name
            WHERE IdCategoria = @Id
              AND TenantId = @TenantId;
            SELECT CAST(@@ROWCOUNT AS INT);
            """;

        try
        {
            var affected = await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new { Id = id, Name = name }, cancellationToken));
            return affected == 1;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException(
                "Ya existe una categoría con ese nombre.",
                exception);
        }
    }

    public async Task<bool> DeleteCategoriaAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.T_Categorias
            WHERE IdCategoria = @Id
              AND TenantId = @TenantId;
            SELECT CAST(@@ROWCOUNT AS INT);
            """;

        var affected = await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { Id = id }, cancellationToken));
        return affected == 1;
    }

    public Task<int> CountCategoriaProductsAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_Productos
            WHERE TenantId = @TenantId
              AND IdCategoria = @Id;
            """;

        return session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { Id = id }, cancellationToken));
    }

    public async Task<int> CreateMarcaAsync(string name, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Marcas (TenantId, Nombre)
            VALUES (@TenantId, @Name);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new { Name = name }, cancellationToken));
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException(
                "Ya existe una marca con ese nombre.",
                exception);
        }
    }

    public async Task<bool> UpdateMarcaAsync(
        int id,
        string name,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Marcas
            SET Nombre = @Name
            WHERE IdMarca = @Id
              AND TenantId = @TenantId;
            SELECT CAST(@@ROWCOUNT AS INT);
            """;

        try
        {
            var affected = await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new { Id = id, Name = name }, cancellationToken));
            return affected == 1;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException(
                "Ya existe una marca con ese nombre.",
                exception);
        }
    }

    public async Task<bool> DeleteMarcaAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.T_Marcas
            WHERE IdMarca = @Id
              AND TenantId = @TenantId;
            SELECT CAST(@@ROWCOUNT AS INT);
            """;

        var affected = await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { Id = id }, cancellationToken));
        return affected == 1;
    }

    public Task<int> CountMarcaProductsAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_Productos
            WHERE TenantId = @TenantId
              AND IdMarca = @Id;
            """;

        return session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { Id = id }, cancellationToken));
    }
}
