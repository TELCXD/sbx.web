using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Gastos;

public sealed class GastoRepository(IDbSession session) : IGastoRepository
{
    private const string SelectSql = """
        SELECT
            g.IdGasto AS Id,
            g.IdTienda,
            g.IdCategoriaGasto,
            g.IdSubcategoriaGasto,
            g.IdDetalleGasto,
            g.FechaGasto AS Fecha,
            ISNULL(g.Categoria, N'') AS Category,
            ISNULL(g.Subcategoria, N'') AS Subcategory,
            ISNULL(g.Detalle, N'') AS Detail,
            g.IdProveedor,
            pr.NombreRazonSocial AS SupplierName,
            g.Referencia AS Reference,
            ISNULL(g.ValorGasto, 0) AS Amount,
            ISNULL(g.Estado, N'REGISTRADO') AS State,
            ISNULL(g.IdUserAction, 0) AS IdUser,
            COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''), u.UserName, N'') AS UserName,
            ISNULL(g.CreationDate, SYSUTCDATETIME()) AS CreatedAt,
            g.AnuladoAt AS VoidedAt,
            g.AnuladoBy AS VoidedBy,
            COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(vu.Name, N''), N' ', ISNULL(vu.LastName, N'')))), N''), vu.UserName, N'') AS VoidedByName,
            g.AnulacionMotivo AS VoidReason
        FROM dbo.T_Gastos g
        LEFT JOIN dbo.T_Proveedores pr
          ON pr.IdProveedor = g.IdProveedor
         AND pr.TenantId = g.TenantId
        LEFT JOIN dbo.T_User u
          ON u.IdUser = g.IdUserAction
         AND u.TenantId = g.TenantId
        LEFT JOIN dbo.T_User vu
          ON vu.IdUser = g.AnuladoBy
         AND vu.TenantId = g.TenantId
        """;

    public async Task<IReadOnlyList<GastoDto>> ListAsync(
        int idTienda,
        int? idUser,
        GastoFilter filter,
        CancellationToken cancellationToken)
    {
        var sql = SelectSql + """

            WHERE g.TenantId = @TenantId
              AND g.IdTienda = @idTienda
              AND (@idUser IS NULL OR g.IdUserAction = @idUser)
              AND (@from IS NULL OR g.FechaGasto >= @from)
              AND (@to IS NULL OR g.FechaGasto < DATEADD(day, 1, @to))
              AND (@idCategoriaGasto IS NULL OR g.IdCategoriaGasto = @idCategoriaGasto)
              AND (@idSubcategoriaGasto IS NULL OR g.IdSubcategoriaGasto = @idSubcategoriaGasto)
              AND (@idDetalleGasto IS NULL OR g.IdDetalleGasto = @idDetalleGasto)
              AND (@idProveedor IS NULL OR g.IdProveedor = @idProveedor)
              AND (@state IS NULL OR g.Estado = @state)
              AND (
                    @term IS NULL
                    OR ISNULL(g.Detalle, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(g.Referencia, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY g.FechaGasto DESC, g.IdGasto DESC;
            """;

        var rows = await session.Connection.QueryAsync<GastoDto>(
            session.Command(sql, new
            {
                idTienda,
                idUser,
                from = filter.From,
                to = filter.To,
                idCategoriaGasto = filter.IdCategoriaGasto,
                idSubcategoriaGasto = filter.IdSubcategoriaGasto,
                idDetalleGasto = filter.IdDetalleGasto,
                idProveedor = filter.IdProveedor,
                state = filter.State,
                term = filter.Term
            }, cancellationToken));
        return rows.Take(filter.Take).ToList();
    }

    public async Task<GastoDto?> GetByIdAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        CancellationToken cancellationToken)
    {
        var sql = SelectSql + """

            WHERE g.TenantId = @TenantId
              AND g.IdTienda = @idTienda
              AND g.IdGasto = @gastoId
              AND (@idUser IS NULL OR g.IdUserAction = @idUser);
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<GastoDto>(
            session.Command(sql, new { idTienda, gastoId, idUser }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        int idTienda,
        int idUser,
        GastoWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Gastos
                (TenantId, IdTienda, IdCategoriaGasto, IdSubcategoriaGasto, IdDetalleGasto,
                 FechaGasto, Categoria, Subcategoria, Detalle,
                 ValorGasto, IdProveedor, Referencia, Estado, CreationDate, IdUserAction)
            SELECT
                @TenantId, @idTienda, @IdCategoriaGasto, @IdSubcategoriaGasto, @IdDetalleGasto,
                @Fecha, @Category, @Subcategory, @Detail,
                @Amount, @IdProveedor, @Reference, N'REGISTRADO', @Now, @idUser
            WHERE (
                    @IdProveedor IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_Proveedores pr
                        WHERE pr.TenantId = @TenantId
                          AND pr.IdProveedor = @IdProveedor
                          AND ISNULL(pr.Estado, 0) = 1
                    )
            );

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<int?>(
            session.Command(sql, new
            {
                idTienda,
                idUser,
                request.Fecha,
                request.IdCategoriaGasto,
                request.IdSubcategoriaGasto,
                request.IdDetalleGasto,
                request.Category,
                request.Subcategory,
                request.Detail,
                request.Amount,
                request.IdProveedor,
                request.Reference,
                Now = now
            }, cancellationToken)) ?? 0;
    }

    public async Task<bool> UpdateAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        GastoWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE g
            SET FechaGasto = @Fecha,
                IdCategoriaGasto = @IdCategoriaGasto,
                IdSubcategoriaGasto = @IdSubcategoriaGasto,
                IdDetalleGasto = @IdDetalleGasto,
                Categoria = @Category,
                Subcategoria = @Subcategory,
                Detalle = @Detail,
                ValorGasto = @Amount,
                IdProveedor = @IdProveedor,
                Referencia = @Reference,
                UpdateDate = @Now
            FROM dbo.T_Gastos g
            WHERE g.TenantId = @TenantId
              AND g.IdTienda = @idTienda
              AND g.IdGasto = @gastoId
              AND (@idUser IS NULL OR g.IdUserAction = @idUser)
              AND g.Estado = N'REGISTRADO'
              AND (
                    @IdProveedor IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_Proveedores pr
                        WHERE pr.TenantId = @TenantId
                          AND pr.IdProveedor = @IdProveedor
                          AND ISNULL(pr.Estado, 0) = 1
                    )
              );
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                idTienda,
                gastoId,
                idUser,
                request.Fecha,
                request.IdCategoriaGasto,
                request.IdSubcategoriaGasto,
                request.IdDetalleGasto,
                request.Category,
                request.Subcategory,
                request.Detail,
                request.Amount,
                request.IdProveedor,
                request.Reference,
                Now = now
            }, cancellationToken));
        return affected == 1;
    }

    public async Task<bool> VoidAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        int voidedBy,
        string? reason,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE g
            SET Estado = N'ANULADO',
                AnuladoAt = @Now,
                AnuladoBy = @voidedBy,
                AnulacionMotivo = @reason,
                UpdateDate = @Now
            FROM dbo.T_Gastos g
            WHERE g.TenantId = @TenantId
              AND g.IdTienda = @idTienda
              AND g.IdGasto = @gastoId
              AND (@idUser IS NULL OR g.IdUserAction = @idUser)
              AND g.Estado = N'REGISTRADO';
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idTienda, gastoId, idUser, voidedBy, reason, Now = now }, cancellationToken));
        return affected == 1;
    }

    public async Task<IReadOnlyList<GastoSupplierLookupItem>> SearchSuppliersAsync(
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                p.IdProveedor AS Id,
                ISNULL(p.NumeroDocumento, N'') AS Document,
                ISNULL(p.NombreRazonSocial, N'') AS Name
            FROM dbo.T_Proveedores p
            WHERE p.TenantId = @TenantId
              AND ISNULL(p.Estado, 0) = 1
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(p.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY ISNULL(p.NombreRazonSocial, N''), p.IdProveedor;
            """;

        var rows = await session.Connection.QueryAsync<GastoSupplierLookupItem>(
            session.Command(sql, new { term, take }, cancellationToken));
        return rows.ToList();
    }
}
