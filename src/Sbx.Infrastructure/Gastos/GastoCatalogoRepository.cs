using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Gastos;

public sealed class GastoCatalogoRepository(IDbSession session) : IGastoCatalogoRepository
{
    public async Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdCategoriaGasto AS Id,
                Nombre,
                Orden,
                Activo
            FROM dbo.T_GastosCategorias
            WHERE @includeInactive = 1 OR Activo = 1
            ORDER BY Orden, Nombre;
            """;

        var rows = await session.Connection.QueryAsync<GastoCategoriaDto>(
            session.Command(sql, new { includeInactive }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
        int idCategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.IdSubcategoriaGasto AS Id,
                s.IdCategoriaGasto,
                c.Nombre AS CategoriaNombre,
                s.Nombre,
                s.Orden,
                s.Activo
            FROM dbo.T_GastosSubcategorias s
            INNER JOIN dbo.T_GastosCategorias c
                ON c.IdCategoriaGasto = s.IdCategoriaGasto
            WHERE s.IdCategoriaGasto = @idCategoriaGasto
              AND (@includeInactive = 1 OR s.Activo = 1)
            ORDER BY s.Orden, s.Nombre;
            """;

        var rows = await session.Connection.QueryAsync<GastoSubcategoriaDto>(
            session.Command(sql, new { idCategoriaGasto, includeInactive }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
        int idSubcategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                d.IdDetalleGasto AS Id,
                d.IdSubcategoriaGasto,
                c.Nombre AS CategoriaNombre,
                s.Nombre AS SubcategoriaNombre,
                d.Nombre,
                d.Orden,
                d.Activo
            FROM dbo.T_GastosDetalles d
            INNER JOIN dbo.T_GastosSubcategorias s
                ON s.IdSubcategoriaGasto = d.IdSubcategoriaGasto
            INNER JOIN dbo.T_GastosCategorias c
                ON c.IdCategoriaGasto = s.IdCategoriaGasto
            WHERE d.IdSubcategoriaGasto = @idSubcategoriaGasto
              AND (@includeInactive = 1 OR d.Activo = 1)
            ORDER BY d.Orden, d.Nombre;
            """;

        var rows = await session.Connection.QueryAsync<GastoDetalleDto>(
            session.Command(sql, new { idSubcategoriaGasto, includeInactive }, cancellationToken));
        return rows.ToList();
    }

    public async Task<GastoCategoriaDto?> GetCategoriaAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdCategoriaGasto AS Id,
                Nombre,
                Orden,
                Activo
            FROM dbo.T_GastosCategorias
            WHERE IdCategoriaGasto = @idCategoriaGasto;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<GastoCategoriaDto>(
            session.Command(sql, new { idCategoriaGasto }, cancellationToken));
    }

    public async Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
        int idSubcategoriaGasto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                s.IdSubcategoriaGasto AS Id,
                s.IdCategoriaGasto,
                c.Nombre AS CategoriaNombre,
                s.Nombre,
                s.Orden,
                s.Activo
            FROM dbo.T_GastosSubcategorias s
            INNER JOIN dbo.T_GastosCategorias c
                ON c.IdCategoriaGasto = s.IdCategoriaGasto
            WHERE s.IdSubcategoriaGasto = @idSubcategoriaGasto;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<GastoSubcategoriaDto>(
            session.Command(sql, new { idSubcategoriaGasto }, cancellationToken));
    }

    public async Task<GastoDetalleDto?> GetDetalleAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                d.IdDetalleGasto AS Id,
                d.IdSubcategoriaGasto,
                c.Nombre AS CategoriaNombre,
                s.Nombre AS SubcategoriaNombre,
                d.Nombre,
                d.Orden,
                d.Activo
            FROM dbo.T_GastosDetalles d
            INNER JOIN dbo.T_GastosSubcategorias s
                ON s.IdSubcategoriaGasto = d.IdSubcategoriaGasto
            INNER JOIN dbo.T_GastosCategorias c
                ON c.IdCategoriaGasto = s.IdCategoriaGasto
            WHERE d.IdDetalleGasto = @idDetalleGasto;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<GastoDetalleDto>(
            session.Command(sql, new { idDetalleGasto }, cancellationToken));
    }

    public async Task<GastoDetallePathDto?> GetDetallePathAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                c.IdCategoriaGasto,
                s.IdSubcategoriaGasto,
                d.IdDetalleGasto,
                c.Nombre AS Categoria,
                s.Nombre AS Subcategoria,
                d.Nombre AS Detalle
            FROM dbo.T_GastosDetalles d
            INNER JOIN dbo.T_GastosSubcategorias s
                ON s.IdSubcategoriaGasto = d.IdSubcategoriaGasto
            INNER JOIN dbo.T_GastosCategorias c
                ON c.IdCategoriaGasto = s.IdCategoriaGasto
            WHERE d.IdDetalleGasto = @idDetalleGasto;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<GastoDetallePathDto>(
            session.Command(sql, new { idDetalleGasto }, cancellationToken));
    }

    public async Task<int> CreateCategoriaAsync(
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_GastosCategorias
                (Nombre, Orden, Activo, CreationDate, IdUserAction)
            VALUES
                (@nombre, @orden, @activo, @Now, @idUser);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { nombre, orden, activo, idUser, Now = now }, cancellationToken));
    }

    public async Task<bool> UpdateCategoriaAsync(
        int idCategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_GastosCategorias
            SET Nombre = @nombre,
                Orden = @orden,
                Activo = @activo,
                UpdateDate = @Now,
                IdUserAction = @idUser
            WHERE IdCategoriaGasto = @idCategoriaGasto;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idCategoriaGasto, nombre, orden, activo, idUser, Now = now }, cancellationToken));
        return affected == 1;
    }

    public async Task<int> CreateSubcategoriaAsync(
        int idCategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_GastosSubcategorias
                (IdCategoriaGasto, Nombre, Orden, Activo, CreationDate, IdUserAction)
            VALUES
                (@idCategoriaGasto, @nombre, @orden, @activo, @Now, @idUser);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { idCategoriaGasto, nombre, orden, activo, idUser, Now = now }, cancellationToken));
    }

    public async Task<bool> UpdateSubcategoriaAsync(
        int idSubcategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_GastosSubcategorias
            SET Nombre = @nombre,
                Orden = @orden,
                Activo = @activo,
                UpdateDate = @Now,
                IdUserAction = @idUser
            WHERE IdSubcategoriaGasto = @idSubcategoriaGasto;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idSubcategoriaGasto, nombre, orden, activo, idUser, Now = now }, cancellationToken));
        return affected == 1;
    }

    public async Task<int> CreateDetalleAsync(
        int idSubcategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_GastosDetalles
                (IdSubcategoriaGasto, Nombre, Orden, Activo, CreationDate, IdUserAction)
            VALUES
                (@idSubcategoriaGasto, @nombre, @orden, @activo, @Now, @idUser);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { idSubcategoriaGasto, nombre, orden, activo, idUser, Now = now }, cancellationToken));
    }

    public async Task<bool> UpdateDetalleAsync(
        int idDetalleGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_GastosDetalles
            SET Nombre = @nombre,
                Orden = @orden,
                Activo = @activo,
                UpdateDate = @Now,
                IdUserAction = @idUser
            WHERE IdDetalleGasto = @idDetalleGasto;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idDetalleGasto, nombre, orden, activo, idUser, Now = now }, cancellationToken));
        return affected == 1;
    }

    public async Task<bool> CategoriaNombreExistsAsync(
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.T_GastosCategorias
                WHERE Nombre = @nombre
                  AND (@excludeId IS NULL OR IdCategoriaGasto <> @excludeId)
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { nombre, excludeId }, cancellationToken));
    }

    public async Task<bool> SubcategoriaNombreExistsAsync(
        int idCategoriaGasto,
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.T_GastosSubcategorias
                WHERE IdCategoriaGasto = @idCategoriaGasto
                  AND Nombre = @nombre
                  AND (@excludeId IS NULL OR IdSubcategoriaGasto <> @excludeId)
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idCategoriaGasto, nombre, excludeId }, cancellationToken));
    }

    public async Task<bool> DetalleNombreExistsAsync(
        int idSubcategoriaGasto,
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.T_GastosDetalles
                WHERE IdSubcategoriaGasto = @idSubcategoriaGasto
                  AND Nombre = @nombre
                  AND (@excludeId IS NULL OR IdDetalleGasto <> @excludeId)
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idSubcategoriaGasto, nombre, excludeId }, cancellationToken));
    }
}
