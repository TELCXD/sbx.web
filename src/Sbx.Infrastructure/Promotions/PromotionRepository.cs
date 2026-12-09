using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Promotions;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Promotions;

public sealed class PromotionRepository(IDbSession session) : IPromotionRepository
{
    public async Task<IReadOnlyList<PromotionListItem>> ListAsync(
        PromotionFilter filter,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                p.IdPromocion,
                ISNULL(p.NombrePromocion, N'') AS Nombre,
                ISNULL(t.Nombre, N'') AS Tipo,
                p.Porcentaje,
                p.Valor,
                p.FechaInicio,
                p.FechaFin,
                ISNULL(p.Activo, 1) AS Activo,
                p.CreationDate,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_PromocionesProductos pp
                    WHERE pp.TenantId = p.TenantId
                      AND pp.IdPromocion = p.IdPromocion
                ) AS TargetCount
            FROM dbo.T_Promociones p
            LEFT JOIN dbo.T_TipoPromocion t
                ON t.IdTipoPromocion = p.IdTipoPromocion
            WHERE p.TenantId = @TenantId
              AND (@Term IS NULL
                   OR @Term = N''
                   OR ISNULL(p.NombrePromocion, N'') LIKE N'%' + @Term + N'%')
              AND (@Active IS NULL OR ISNULL(p.Activo, 1) = @Active)
              AND (@IdTipoPromocion IS NULL OR p.IdTipoPromocion = @IdTipoPromocion)
            ORDER BY ISNULL(p.Activo, 1) DESC, p.CreationDate DESC, p.IdPromocion DESC;
            """;

        var rows = await session.Connection.QueryAsync<PromotionListRow>(
            session.Command(sql, new
            {
                Term = filter.Term,
                Active = filter.Active,
                filter.IdTipoPromocion
            }, cancellationToken));

        return rows.Select(row => new PromotionListItem(
            row.IdPromocion,
            row.Nombre,
            row.Tipo,
            row.Porcentaje,
            row.Valor,
            ToDateOnly(row.FechaInicio),
            ToDateOnly(row.FechaFin),
            row.Activo,
            row.TargetCount,
            row.CreationDate)).ToList();
    }

    public async Task<PromotionDetailsDto?> GetByIdAsync(
        int idPromocion,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                p.IdPromocion,
                ISNULL(p.NombrePromocion, N'') AS Nombre,
                p.IdTipoPromocion,
                ISNULL(t.Nombre, N'') AS Tipo,
                p.Porcentaje,
                p.Valor,
                p.FechaInicio,
                p.FechaFin,
                ISNULL(p.Activo, 1) AS Activo,
                p.CreationDate,
                p.UpdateDate
            FROM dbo.T_Promociones p
            LEFT JOIN dbo.T_TipoPromocion t
                ON t.IdTipoPromocion = p.IdTipoPromocion
            WHERE p.TenantId = @TenantId
              AND p.IdPromocion = @idPromocion;
            """;

        const string targetsSql = """
            SELECT
                pp.IdProducto,
                p.Sku,
                p.CodigoBarras AS Barcode,
                ISNULL(p.Nombre, N'') AS ProductName,
                pp.IdPresentacion,
                pr.Nombre AS PresentationName
            FROM dbo.T_PromocionesProductos pp
            INNER JOIN dbo.T_Productos p
                ON p.TenantId = pp.TenantId
               AND p.IdProducto = pp.IdProducto
            LEFT JOIN dbo.T_ProductoPresentaciones pr
                ON pr.TenantId = pp.TenantId
               AND pr.IdPresentacion = pp.IdPresentacion
            WHERE pp.TenantId = @TenantId
              AND pp.IdPromocion = @idPromocion
            ORDER BY p.Nombre, pr.Nombre;
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<PromotionDetailsRow>(
            session.Command(headerSql, new { idPromocion }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        var targetRows = await session.Connection.QueryAsync<PromotionTargetRow>(
            session.Command(targetsSql, new { idPromocion }, cancellationToken));
        var targets = targetRows
            .Select(row => new PromotionTargetDto(
                row.IdProducto,
                row.Sku,
                row.Barcode,
                row.ProductName,
                row.IdPresentacion,
                row.PresentationName))
            .ToList();

        return new PromotionDetailsDto(
            header.IdPromocion,
            header.Nombre,
            header.IdTipoPromocion,
            header.Tipo,
            header.Porcentaje,
            header.Valor,
            ToDateOnly(header.FechaInicio),
            ToDateOnly(header.FechaFin),
            header.Activo,
            header.CreationDate,
            header.UpdateDate,
            targets);
    }

    public async Task<IReadOnlyList<PromotionTypeOption>> GetTypesAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdTipoPromocion AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_TipoPromocion
            ORDER BY Nombre;
            """;

        var rows = await session.Connection.QueryAsync<PromotionTypeOption>(
            session.Command(sql, null, cancellationToken));
        return rows.ToList();
    }

    public async Task<bool> IsNameInUseAsync(
        string nombre,
        int? excludeIdPromocion,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_Promociones p
                WHERE p.TenantId = @TenantId
                  AND p.NombrePromocion = @nombre
                  AND (@excludeIdPromocion IS NULL OR p.IdPromocion <> @excludeIdPromocion)
            ) THEN 1 ELSE 0 END;
            """;

        var exists = await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { nombre, excludeIdPromocion }, cancellationToken));
        return exists == 1;
    }

    public async Task<int> CreateAsync(
        PromotionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_Promociones
                (TenantId, NombrePromocion, IdTipoPromocion, Porcentaje, Valor,
                 FechaInicio, FechaFin, Activo, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @Nombre, @IdTipoPromocion, @Porcentaje, @Valor,
                 @FechaInicio, @FechaFin, @Activo, @Now, @IdUserAction);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var idPromocion = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                request.Nombre,
                request.IdTipoPromocion,
                request.Porcentaje,
                request.Valor,
                request.FechaInicio,
                request.FechaFin,
                request.Activo,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));

        await InsertTargetsAsync(idPromocion, request.Targets, idUserAction, now, cancellationToken);
        return idPromocion;
    }

    public async Task<bool> UpdateAsync(
        int idPromocion,
        PromotionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            UPDATE dbo.T_Promociones
            SET NombrePromocion = @Nombre,
                IdTipoPromocion = @IdTipoPromocion,
                Porcentaje = @Porcentaje,
                Valor = @Valor,
                FechaInicio = @FechaInicio,
                FechaFin = @FechaFin,
                Activo = @Activo,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdPromocion = @idPromocion;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(headerSql, new
            {
                idPromocion,
                request.Nombre,
                request.IdTipoPromocion,
                request.Porcentaje,
                request.Valor,
                request.FechaInicio,
                request.FechaFin,
                request.Activo,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));

        if (affected == 0)
        {
            return false;
        }

        const string deleteSql = """
            DELETE FROM dbo.T_PromocionesProductos
            WHERE TenantId = @TenantId
              AND IdPromocion = @idPromocion;
            """;
        await session.Connection.ExecuteAsync(
            session.Command(deleteSql, new { idPromocion }, cancellationToken));

        await InsertTargetsAsync(idPromocion, request.Targets, idUserAction, now, cancellationToken);
        return true;
    }

    public async Task<bool> SetActiveAsync(
        int idPromocion,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Promociones
            SET Activo = @active,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdPromocion = @idPromocion;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idPromocion, active, now, idUserAction }, cancellationToken));
        return affected == 1;
    }

    public async Task<bool> SoftDeleteAsync(
        int idPromocion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
        => await SetActiveAsync(idPromocion, false, idUserAction, now, cancellationToken);

    public async Task<IReadOnlyList<PromotionPricingRule>> GetActiveForPricingAsync(
        IReadOnlyList<int> productIds,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return [];
        }

        const string sql = """
            SELECT
                p.IdPromocion,
                ISNULL(p.NombrePromocion, N'') AS Nombre,
                ISNULL(t.Nombre, N'') AS Tipo,
                p.Porcentaje,
                p.Valor,
                pp.IdProducto,
                pp.IdPresentacion,
                p.FechaFin
            FROM dbo.T_Promociones p
            INNER JOIN dbo.T_TipoPromocion t
                ON t.IdTipoPromocion = p.IdTipoPromocion
            INNER JOIN dbo.T_PromocionesProductos pp
                ON pp.TenantId = p.TenantId
               AND pp.IdPromocion = p.IdPromocion
            INNER JOIN dbo.T_Productos prod
                ON prod.TenantId = pp.TenantId
               AND prod.IdProducto = pp.IdProducto
               AND prod.Activo = 1
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
              AND (p.FechaInicio IS NULL OR p.FechaInicio <= @Today)
              AND (p.FechaFin IS NULL OR p.FechaFin >= @Today)
              AND pp.IdProducto IN @productIds;
            """;

        var rows = await session.Connection.QueryAsync<PromotionPricingRow>(
            session.Command(sql, new { productIds, Today = today }, cancellationToken));
        return rows
            .Select(row => new PromotionPricingRule(
                row.IdPromocion,
                row.Nombre,
                row.Tipo,
                row.Porcentaje,
                row.Valor,
                row.IdProducto,
                row.IdPresentacion,
                ToDateOnly(row.FechaFin)))
            .ToList();
    }

    private async Task InsertTargetsAsync(
        int idPromocion,
        IReadOnlyList<PromotionTargetInput> targets,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_PromocionesProductos
                (TenantId, IdPromocion, IdProducto, IdPresentacion, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @idPromocion, @IdProducto, @IdPresentacion, @now, @idUserAction);
            """;

        foreach (var target in targets)
        {
            await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    idPromocion,
                    target.IdProducto,
                    target.IdPresentacion,
                    now,
                    idUserAction
                }, cancellationToken));
        }
    }

    private static DateOnly? ToDateOnly(DateTime? value)
        => value is null ? null : DateOnly.FromDateTime(value.Value);

    private sealed class PromotionListRow
    {
        public int IdPromocion { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public decimal? Porcentaje { get; set; }
        public decimal? Valor { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public bool Activo { get; set; }
        public int TargetCount { get; set; }
        public DateTime? CreationDate { get; set; }
    }

    private sealed class PromotionDetailsRow
    {
        public int IdPromocion { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int IdTipoPromocion { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public decimal? Porcentaje { get; set; }
        public decimal? Valor { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public bool Activo { get; set; }
        public DateTime? CreationDate { get; set; }
        public DateTime? UpdateDate { get; set; }
    }

    private sealed class PromotionTargetRow
    {
        public int IdProducto { get; set; }
        public string? Sku { get; set; }
        public string? Barcode { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int? IdPresentacion { get; set; }
        public string? PresentationName { get; set; }
    }

    private sealed class PromotionPricingRow
    {
        public int IdPromocion { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public decimal? Porcentaje { get; set; }
        public decimal? Valor { get; set; }
        public int IdProducto { get; set; }
        public int? IdPresentacion { get; set; }
        public DateTime? FechaFin { get; set; }
    }
}
