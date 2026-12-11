using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Catalog;

public sealed class ProductPresentationRepository(IDbSession session) : IProductPresentationRepository
{
    public async Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
        int tenantId,
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                p.IdPresentacion AS Id,
                p.IdProducto,
                p.IdPresentacionPadre,
                parent.Nombre AS ParentName,
                p.Nombre,
                p.FactorBase,
                p.PrecioVenta,
                p.CodigoBarras,
                p.PermiteCantidadDecimal,
                p.EsBase,
                p.Activo,
                p.Orden,
                p.CantidadEnPadre,
                p.CodigoInterno,
                p.PrecioPromocional,
                p.PromocionInicio,
                p.PromocionFin,
                p.EsPrincipal,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionPrice,
                CAST(NULL AS NVARCHAR(100)) AS PromotionName,
                CAST(NULL AS INT) AS IdPromotion,
                CAST(NULL AS NVARCHAR(50)) AS PromotionType,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionValue,
                CAST(NULL AS DATE) AS PromotionEndDate
            FROM dbo.T_ProductoPresentaciones p
            LEFT JOIN dbo.T_ProductoPresentaciones parent
                ON parent.IdPresentacion = p.IdPresentacionPadre
               AND parent.TenantId = p.TenantId
            WHERE p.TenantId = @TenantId
              AND p.IdProducto = @idProducto
              AND (@includeInactive = 1 OR p.Activo = 1)
            ORDER BY p.EsPrincipal DESC, p.EsBase DESC, p.Orden, p.Nombre;
            """;

        var rows = await session.Connection.QueryAsync<ProductPresentationDto>(
            session.Command(sql, new { tenantId, idProducto, includeInactive }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
        int tenantId,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<int, ProductPresentationDto>();
        }

        const string sql = """
            ;WITH ranked AS (
                SELECT
                    p.IdPresentacion AS Id,
                    p.IdProducto,
                    p.IdPresentacionPadre,
                    p.Nombre,
                    p.FactorBase,
                    p.PrecioVenta,
                    p.CodigoBarras,
                    p.PermiteCantidadDecimal,
                    p.EsBase,
                    p.Activo,
                    p.Orden,
                    p.CantidadEnPadre,
                    p.CodigoInterno,
                    p.PrecioPromocional,
                    p.PromocionInicio,
                    p.PromocionFin,
                    p.EsPrincipal,
                    ROW_NUMBER() OVER (
                        PARTITION BY p.IdProducto
                        ORDER BY p.EsPrincipal DESC, p.FactorBase DESC, p.EsBase DESC, p.Orden DESC, p.IdPresentacion DESC) AS RowNumber
                FROM dbo.T_ProductoPresentaciones p
                WHERE p.TenantId = @TenantId
                  AND p.IdProducto IN @ids
                  AND p.Activo = 1
            )
            SELECT
                ranked.Id,
                ranked.IdProducto,
                ranked.IdPresentacionPadre,
                parent.Nombre AS ParentName,
                ranked.Nombre,
                ranked.FactorBase,
                ranked.PrecioVenta,
                ranked.CodigoBarras,
                ranked.PermiteCantidadDecimal,
                ranked.EsBase,
                ranked.Activo,
                ranked.Orden,
                ranked.CantidadEnPadre,
                ranked.CodigoInterno,
                ranked.PrecioPromocional,
                ranked.PromocionInicio,
                ranked.PromocionFin,
                ranked.EsPrincipal,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionPrice,
                CAST(NULL AS NVARCHAR(100)) AS PromotionName,
                CAST(NULL AS INT) AS IdPromotion,
                CAST(NULL AS NVARCHAR(50)) AS PromotionType,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionValue,
                CAST(NULL AS DATE) AS PromotionEndDate
            FROM ranked
            LEFT JOIN dbo.T_ProductoPresentaciones parent
                ON parent.IdPresentacion = ranked.IdPresentacionPadre
               AND parent.TenantId = @TenantId
            WHERE ranked.RowNumber = 1;
            """;

        var rows = await session.Connection.QueryAsync<ProductPresentationDto>(
            session.Command(sql, new { tenantId, ids }, cancellationToken));
        return rows.ToDictionary(row => row.IdProducto);
    }

    public async Task<ProductPresentationDto?> GetByIdAsync(
        int tenantId,
        int idPresentacion,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                p.IdPresentacion AS Id,
                p.IdProducto,
                p.IdPresentacionPadre,
                parent.Nombre AS ParentName,
                p.Nombre,
                p.FactorBase,
                p.PrecioVenta,
                p.CodigoBarras,
                p.PermiteCantidadDecimal,
                p.EsBase,
                p.Activo,
                p.Orden,
                p.CantidadEnPadre,
                p.CodigoInterno,
                p.PrecioPromocional,
                p.PromocionInicio,
                p.PromocionFin,
                p.EsPrincipal,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionPrice,
                CAST(NULL AS NVARCHAR(100)) AS PromotionName,
                CAST(NULL AS INT) AS IdPromotion,
                CAST(NULL AS NVARCHAR(50)) AS PromotionType,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionValue,
                CAST(NULL AS DATE) AS PromotionEndDate
            FROM dbo.T_ProductoPresentaciones p
            LEFT JOIN dbo.T_ProductoPresentaciones parent
                ON parent.IdPresentacion = p.IdPresentacionPadre
               AND parent.TenantId = p.TenantId
            WHERE p.TenantId = @TenantId
              AND p.IdPresentacion = @idPresentacion;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<ProductPresentationDto>(
            session.Command(sql, new { tenantId, idPresentacion }, cancellationToken));
    }

    public async Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
        int tenantId,
        string barcode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return [];
        }

        const string sql = """
            SELECT
                p.IdPresentacion AS Id,
                p.IdProducto,
                p.IdPresentacionPadre,
                parent.Nombre AS ParentName,
                p.Nombre,
                p.FactorBase,
                p.PrecioVenta,
                p.CodigoBarras,
                p.PermiteCantidadDecimal,
                p.EsBase,
                p.Activo,
                p.Orden,
                p.CantidadEnPadre,
                p.CodigoInterno,
                p.PrecioPromocional,
                p.PromocionInicio,
                p.PromocionFin,
                p.EsPrincipal,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionPrice,
                CAST(NULL AS NVARCHAR(100)) AS PromotionName,
                CAST(NULL AS INT) AS IdPromotion,
                CAST(NULL AS NVARCHAR(50)) AS PromotionType,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionValue,
                CAST(NULL AS DATE) AS PromotionEndDate
            FROM dbo.T_ProductoPresentaciones p
            INNER JOIN dbo.T_Productos prod
                ON prod.TenantId = p.TenantId
               AND prod.IdProducto = p.IdProducto
               AND prod.Activo = 1
            LEFT JOIN dbo.T_ProductoPresentaciones parent
                ON parent.IdPresentacion = p.IdPresentacionPadre
               AND parent.TenantId = p.TenantId
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
              AND p.CodigoBarras = @barcode
            ORDER BY p.EsPrincipal DESC, p.EsBase DESC, p.FactorBase ASC, p.Orden, p.IdPresentacion;
            """;

        var rows = await session.Connection.QueryAsync<ProductPresentationDto>(
            session.Command(sql, new { tenantId, barcode = barcode.Trim() }, cancellationToken));
        return rows.ToList();
    }

    public async Task<int> CreateAsync(
        int tenantId,
        ProductPresentationWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_ProductoPresentaciones
                (TenantId, IdProducto, IdPresentacionPadre, Nombre, CantidadEnPadre,
                 FactorBase, PrecioVenta, CodigoBarras, PermiteCantidadDecimal, EsBase,
                 Activo, Orden, CodigoInterno, PrecioPromocional, PromocionInicio,
                 PromocionFin, EsPrincipal, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdProducto, @IdPresentacionPadre, @Nombre, @CantidadEnPadre,
                 @FactorBase, @PrecioVenta, @CodigoBarras, @PermiteCantidadDecimal, 0,
                 @Activo, @Orden, @CodigoInterno, @PrecioPromocional, @PromocionInicio,
                 @PromocionFin, @EsPrincipal, @Now, @IdUserAction);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new
            {
                tenantId,
                request.IdProducto,
                request.IdPresentacionPadre,
                Nombre = request.Nombre.Trim(),
                request.CantidadEnPadre,
                request.FactorBase,
                request.PrecioVenta,
                CodigoBarras = string.IsNullOrWhiteSpace(request.CodigoBarras)
                    ? null
                    : request.CodigoBarras.Trim(),
                request.PermiteCantidadDecimal,
                request.Activo,
                request.Orden,
                CodigoInterno = string.IsNullOrWhiteSpace(request.CodigoInterno)
                    ? null
                    : request.CodigoInterno.Trim(),
                request.PrecioPromocional,
                request.PromocionInicio,
                request.PromocionFin,
                request.EsPrincipal,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));
    }

    public async Task<bool> UpdateAsync(
        int tenantId,
        int idPresentacion,
        ProductPresentationWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET IdPresentacionPadre = @IdPresentacionPadre,
                Nombre = @Nombre,
                CantidadEnPadre = @CantidadEnPadre,
                FactorBase = @FactorBase,
                PrecioVenta = @PrecioVenta,
                CodigoBarras = @CodigoBarras,
                PermiteCantidadDecimal = @PermiteCantidadDecimal,
                Activo = @Activo,
                Orden = @Orden,
                CodigoInterno = @CodigoInterno,
                PrecioPromocional = @PrecioPromocional,
                PromocionInicio = @PromocionInicio,
                PromocionFin = @PromocionFin,
                EsPrincipal = @EsPrincipal,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdPresentacion = @idPresentacion;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idPresentacion,
                request.IdPresentacionPadre,
                Nombre = request.Nombre.Trim(),
                request.CantidadEnPadre,
                request.FactorBase,
                request.PrecioVenta,
                CodigoBarras = string.IsNullOrWhiteSpace(request.CodigoBarras)
                    ? null
                    : request.CodigoBarras.Trim(),
                request.PermiteCantidadDecimal,
                request.Activo,
                request.Orden,
                CodigoInterno = string.IsNullOrWhiteSpace(request.CodigoInterno)
                    ? null
                    : request.CodigoInterno.Trim(),
                request.PrecioPromocional,
                request.PromocionInicio,
                request.PromocionFin,
                request.EsPrincipal,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));
        return affected == 1;
    }

    public async Task EnsureBaseAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @Nombre NVARCHAR(50) = COALESCE(
                (SELECT TOP (1) u.Nombre
                 FROM dbo.T_Productos p
                 LEFT JOIN dbo.T_UnidadMedida u ON u.IdUnidadMedida = p.IdUnidadMedida
                 WHERE p.TenantId = @TenantId AND p.IdProducto = @idProducto),
                N'Unidad');

            DECLARE @Precio DECIMAL(10,2) = ISNULL(
                (SELECT PrecioBase FROM dbo.T_Productos
                 WHERE TenantId = @TenantId AND IdProducto = @idProducto), 0);
            DECLARE @Barcode NVARCHAR(50) =
                (SELECT CodigoBarras FROM dbo.T_Productos
                 WHERE TenantId = @TenantId AND IdProducto = @idProducto);
            DECLARE @PermiteDecimal BIT = CASE WHEN EXISTS (
                SELECT 1 FROM dbo.T_Productos
                WHERE TenantId = @TenantId AND IdProducto = @idProducto AND TipoVenta = N'PESO'
            ) THEN 1 ELSE 0 END;

            IF EXISTS (
                SELECT 1 FROM dbo.T_ProductoPresentaciones
                WHERE TenantId = @TenantId AND IdProducto = @idProducto AND EsBase = 1
            )
            BEGIN
                UPDATE dbo.T_ProductoPresentaciones
                SET Nombre = @Nombre,
                    FactorBase = 1,
                    PrecioVenta = @Precio,
                    CodigoBarras = @Barcode,
                    PermiteCantidadDecimal = @PermiteDecimal,
                    Activo = 1,
                    UpdateDate = @Now,
                    IdUserAction = @IdUserAction
                WHERE TenantId = @TenantId AND IdProducto = @idProducto AND EsBase = 1;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.T_ProductoPresentaciones
                    (TenantId, IdProducto, IdPresentacionPadre, Nombre, CantidadEnPadre,
                     FactorBase, PrecioVenta, CodigoBarras, PermiteCantidadDecimal, EsBase,
                     Activo, Orden, CreationDate, IdUserAction)
                VALUES
                    (@TenantId, @idProducto, NULL, @Nombre, NULL,
                     1, @Precio, @Barcode, @PermiteDecimal, 1,
                     1, 0, @Now, @IdUserAction);
            END;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                idUserAction,
                Now = now
            }, cancellationToken));
    }

    public async Task<ProductPresentationDto?> GetBaseAsync(
        int tenantId,
        int idProducto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                p.IdPresentacion AS Id,
                p.IdProducto,
                p.IdPresentacionPadre,
                parent.Nombre AS ParentName,
                p.Nombre,
                p.FactorBase,
                p.PrecioVenta,
                p.CodigoBarras,
                p.PermiteCantidadDecimal,
                p.EsBase,
                p.Activo,
                p.Orden,
                p.CantidadEnPadre,
                p.CodigoInterno,
                p.PrecioPromocional,
                p.PromocionInicio,
                p.PromocionFin,
                p.EsPrincipal,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionPrice,
                CAST(NULL AS NVARCHAR(100)) AS PromotionName,
                CAST(NULL AS INT) AS IdPromotion,
                CAST(NULL AS NVARCHAR(50)) AS PromotionType,
                CAST(NULL AS DECIMAL(18,4)) AS PromotionValue,
                CAST(NULL AS DATE) AS PromotionEndDate
            FROM dbo.T_ProductoPresentaciones p
            LEFT JOIN dbo.T_ProductoPresentaciones parent
                ON parent.IdPresentacion = p.IdPresentacionPadre
               AND parent.TenantId = p.TenantId
            WHERE p.TenantId = @TenantId
              AND p.IdProducto = @idProducto
              AND p.EsBase = 1;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<ProductPresentationDto>(
            session.Command(sql, new { tenantId, idProducto }, cancellationToken));
    }

    public async Task UpdateBaseAsync(
        int tenantId,
        int idProducto,
        string nombre,
        decimal precioVenta,
        string? codigoBarras,
        bool permiteCantidadDecimal,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET Nombre = @nombre,
                PrecioVenta = @precioVenta,
                CodigoBarras = @codigoBarras,
                PermiteCantidadDecimal = @permiteCantidadDecimal,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdProducto = @idProducto
              AND EsBase = 1;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                nombre,
                precioVenta,
                codigoBarras,
                permiteCantidadDecimal,
                idUserAction,
                now
            }, cancellationToken));
    }

    public async Task<bool> UpdatePriceAsync(
        int tenantId,
        int idPresentacion,
        decimal precioVenta,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET PrecioVenta = @precioVenta,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdPresentacion = @idPresentacion;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idPresentacion,
                precioVenta,
                idUserAction,
                now
            }, cancellationToken));
        return affected == 1;
    }

    public async Task UpdateBaseMetadataAsync(
        int tenantId,
        int idProducto,
        string? codigoInterno,
        decimal? precioPromocional,
        DateTime? promocionInicio,
        DateTime? promocionFin,
        bool esPrincipal,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET CodigoInterno = @codigoInterno,
                PrecioPromocional = @precioPromocional,
                PromocionInicio = @promocionInicio,
                PromocionFin = @promocionFin,
                EsPrincipal = CASE WHEN @esPrincipal = 1 THEN 1 ELSE EsPrincipal END,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdProducto = @idProducto
              AND EsBase = 1;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                codigoInterno = string.IsNullOrWhiteSpace(codigoInterno)
                    ? null
                    : codigoInterno.Trim(),
                precioPromocional,
                promocionInicio,
                promocionFin,
                esPrincipal,
                idUserAction,
                now
            }, cancellationToken));
    }

    public async Task ClearPrincipalExceptAsync(
        int tenantId,
        int idProducto,
        int? idPresentacion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET EsPrincipal = 0,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdProducto = @idProducto
              AND EsPrincipal = 1
              AND (@idPresentacion IS NULL OR IdPresentacion <> @idPresentacion);
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                idPresentacion,
                idUserAction,
                now
            }, cancellationToken));
    }

    public async Task SetPrincipalAsync(
        int tenantId,
        int idPresentacion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET EsPrincipal = 1,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdPresentacion = @idPresentacion;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idPresentacion,
                idUserAction,
                now
            }, cancellationToken));
    }

    public async Task DeactivateNonBaseAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ProductoPresentaciones
            SET Activo = 0,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdProducto = @idProducto
              AND EsBase = 0
              AND Activo = 1;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));
    }

    public async Task EnsurePrincipalAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.T_ProductoPresentaciones
                WHERE TenantId = @TenantId
                  AND IdProducto = @idProducto
                  AND EsPrincipal = 1
            )
            BEGIN
                ;WITH pick AS
                (
                    SELECT TOP (1) IdPresentacion
                    FROM dbo.T_ProductoPresentaciones
                    WHERE TenantId = @TenantId
                      AND IdProducto = @idProducto
                    ORDER BY CASE WHEN Activo = 1 THEN 0 ELSE 1 END,
                             FactorBase DESC, EsBase DESC, Orden DESC, IdPresentacion DESC
                )
                UPDATE p
                SET EsPrincipal = 1,
                    UpdateDate = @now,
                    IdUserAction = @idUserAction
                FROM dbo.T_ProductoPresentaciones p
                INNER JOIN pick ON pick.IdPresentacion = p.IdPresentacion
                WHERE p.TenantId = @TenantId
                  AND p.IdProducto = @idProducto;
            END;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idProducto,
                idUserAction,
                now
            }, cancellationToken));
    }
}
