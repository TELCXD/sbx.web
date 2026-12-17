using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Domain.Catalog;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Catalog;

public sealed class ProductRepository(IDbSession session, IClock clock) : IProductRepository
{
    private const string ProductProjection = """
        p.IdProducto AS Id,
        p.TenantId,
        p.Sku,
        p.CodigoBarras AS Barcode,
        ISNULL(p.Nombre, N'') AS Name,
        ISNULL(p.CostoBase, 0) AS BaseCost,
        ISNULL(p.PrecioBase, 0) AS BasePrice,
        ISNULL(p.StockMinimo, 0) AS StockMinimo,
        ISNULL(p.StockMaximo, 0) AS StockMaximo,
        ISNULL(p.EsInventariable, 0) AS IsInventoryTracked,
        ISNULL(p.Impuesto, 0) AS TaxRate,
        p.IdCategoria AS IdCategory,
        p.IdMarca AS IdBrand,
        p.IdUnidadMedida AS IdUnit,
        p.IdTribute,
        p.TipoProducto,
        ISNULL(p.TipoVenta, N'UNIDAD') AS SaleType,
        p.CreationDate,
        p.UpdateDate,
        p.IdUserAction,
        p.Activo,
        p.DeletedAt
        """;

    private const string ProductSearchFilter = """
        p.TenantId = @TenantId
          AND (@includeInactive = 1 OR p.Activo = 1)
          AND (@term IS NULL
               OR @term = N''
               OR p.Nombre LIKE N'%' + @term + N'%'
               OR p.Sku LIKE N'%' + @term + N'%'
               OR p.CodigoBarras LIKE N'%' + @term + N'%'
               OR EXISTS (
                   SELECT 1
                   FROM dbo.T_ProductoPresentaciones pp
                   WHERE pp.TenantId = p.TenantId
                     AND pp.IdProducto = p.IdProducto
                     AND pp.Activo = 1
                     AND pp.CodigoBarras LIKE N'%' + @term + N'%')
               OR (@idTerm IS NOT NULL AND p.IdProducto = @idTerm))
        """;

    private const string ProductSearchRelevanceOrder = """
        CASE
            WHEN p.Sku = @term THEN 0
            WHEN @idTerm IS NOT NULL AND p.IdProducto = @idTerm THEN 1
            WHEN p.Sku LIKE N'%' + @term + N'%' THEN 2
            WHEN p.Nombre LIKE N'%' + @term + N'%'
              OR p.CodigoBarras LIKE N'%' + @term + N'%' THEN 3
            ELSE 4
        END
        """;

    private static string BuildSearchOrder(string? term, string tieBreakerOrder)
        => string.IsNullOrWhiteSpace(term)
            ? tieBreakerOrder
            : $"{ProductSearchRelevanceOrder}, {tieBreakerOrder}";

    public async Task<IReadOnlyList<Product>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false)
    {
        var idTerm = int.TryParse(term, out var parsedId) ? parsedId : (int?)null;
        var orderBy = BuildSearchOrder(term, "p.IdProducto DESC");
        var sql = $"""
            SELECT TOP (@take)
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE {ProductSearchFilter}
            ORDER BY {orderBy}
            """;

        var products = await session.Connection.QueryAsync<Product>(
            session.Command(sql, new { term, idTerm, take, includeInactive }, cancellationToken));
        return products.ToList();
    }

    public async Task<IReadOnlyList<Product>> SearchByNameSkuIdAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false)
    {
        var idTerm = int.TryParse(term, out var parsedId) ? parsedId : (int?)null;
        var orderBy = BuildSearchOrder(term, "p.IdProducto DESC");
        var sql = $"""
            SELECT TOP (@take)
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE p.TenantId = @TenantId
              AND (@includeInactive = 1 OR p.Activo = 1)
              AND (@term IS NULL
                   OR @term = N''
                   OR p.Nombre LIKE N'%' + @term + N'%'
                   OR p.Sku LIKE N'%' + @term + N'%'
                   OR (@idTerm IS NOT NULL AND p.IdProducto = @idTerm))
            ORDER BY {orderBy}
            """;

        var products = await session.Connection.QueryAsync<Product>(
            session.Command(sql, new { term, idTerm, take, includeInactive }, cancellationToken));
        return products.ToList();
    }

    public async Task<ProductPage> SearchPageAsync(
        string? term,
        int skip,
        int take,
        string? sortBy,
        bool descending,
        int idTienda,
        CancellationToken cancellationToken,
        bool includeInactive = false)
    {
        var idTerm = int.TryParse(term, out var parsedId) ? parsedId : (int?)null;
        var normalizedSort = sortBy?.Trim().ToLowerInvariant();
        var orderBy = normalizedSort switch
        {
            "sku" => "p.Sku",
            "barcode" => "p.CodigoBarras",
            "name" => "p.Nombre",
            "price" => "DisplayPrice",
            "stock" => "StockForSort",
            _ => "p.IdProducto"
        };
        var direction = normalizedSort is null
            ? "DESC"
            : descending ? "DESC" : "ASC";
        var tieBreaker = orderBy == "p.IdProducto" ? string.Empty : ", p.IdProducto DESC";

        var sortColumns = string.Empty;
        var sortApplies = string.Empty;

        if (orderBy == "DisplayPrice")
        {
            sortColumns += ",\n    ISNULL(pr.PrecioVenta, p.PrecioBase) AS DisplayPrice";
            sortApplies += """

                OUTER APPLY (
                    SELECT TOP (1) pp.PrecioVenta
                    FROM dbo.T_ProductoPresentaciones pp
                    WHERE pp.TenantId = p.TenantId
                      AND pp.IdProducto = p.IdProducto
                      AND pp.Activo = 1
                    ORDER BY pp.EsPrincipal DESC, pp.FactorBase DESC, pp.EsBase DESC, pp.Orden DESC, pp.IdPresentacion DESC
                ) pr
                """;
        }
        else if (orderBy == "StockForSort")
        {
            sortColumns += ",\n    ISNULL(st.Stock, 0) AS StockForSort";
            sortApplies += """

                OUTER APPLY (
                    SELECT SUM(sa.Cantidad) AS Stock
                    FROM dbo.T_StockActual sa
                    WHERE sa.TenantId = p.TenantId
                      AND sa.IdTienda = @idTienda
                      AND sa.IdProducto = p.IdProducto
                ) st
                """;
        }

        var relevancePrefix = string.IsNullOrWhiteSpace(term)
            ? string.Empty
            : $"{ProductSearchRelevanceOrder}, ";
        var countSql = $"""
            SELECT COUNT(*)
            FROM dbo.T_Productos p
            WHERE {ProductSearchFilter}
            """;

        var pageSql = $"""
            SELECT
            {ProductProjection}{sortColumns}
            FROM dbo.T_Productos p{sortApplies}
            WHERE {ProductSearchFilter}
            ORDER BY {relevancePrefix}{orderBy} {direction}{tieBreaker}
            OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
            """;

        var parameters = new
        {
            term,
            idTerm,
            includeInactive,
            idTienda,
            skip = Math.Max(skip, 0),
            take = Math.Clamp(take, 1, 200)
        };

        var total = await session.Connection.QuerySingleAsync<int>(
            session.Command(countSql, parameters, cancellationToken));
        var items = await session.Connection.QueryAsync<Product>(
            session.Command(pageSql, parameters, cancellationToken));

        return new ProductPage(items.ToList(), total);
    }

    public async Task<IReadOnlyList<Product>> GetTopSellingAsync(
        int idTienda,
        int take,
        CancellationToken cancellationToken)
    {
        var sql = $"""
            WITH Ranked AS
            (
                SELECT
                    dv.IdProducto,
                    SUM(dv.Cantidad) AS UnitsSold
                FROM dbo.T_DetalleVenta dv
                INNER JOIN dbo.T_Ventas v
                    ON v.IdVenta = dv.IdVenta
                   AND v.TenantId = dv.TenantId
                   AND v.IdTienda = dv.IdTienda
                WHERE dv.TenantId = @TenantId
                  AND dv.IdTienda = @idTienda
                  AND v.TenantId = @TenantId
                  AND v.Estado = N'FACTURADA'
                GROUP BY dv.IdProducto
            )
            SELECT TOP (@take)
            {ProductProjection}
            FROM dbo.T_Productos p
            INNER JOIN Ranked r ON r.IdProducto = p.IdProducto
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
            ORDER BY r.UnitsSold DESC, p.IdProducto DESC
            """;

        var products = await session.Connection.QueryAsync<Product>(
            session.Command(sql, new { idTienda, take }, cancellationToken));
        return products.ToList();
    }

    public async Task<Product?> GetByIdIncludingInactiveAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var sql = $"""
            SELECT
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE p.TenantId = @TenantId
              AND p.IdProducto = @id
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<Product>(
            session.Command(sql, new { id }, cancellationToken));
    }

    public async Task<Product?> GetByBarcodeAsync(
        string barcode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var sql = $"""
            SELECT TOP (1)
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
              AND p.CodigoBarras = @barcode
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<Product>(
            session.Command(sql, new { barcode = barcode.Trim() }, cancellationToken));
    }

    public async Task<Product?> GetBySkuAsync(
        string sku,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            return null;
        }

        var sql = $"""
            SELECT TOP (1)
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
              AND p.Sku = @sku
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<Product>(
            session.Command(sql, new { sku = sku.Trim() }, cancellationToken));
    }

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var sql = $"""
            SELECT
            {ProductProjection}
            FROM dbo.T_Productos p
            WHERE p.TenantId = @TenantId
              AND p.Activo = 1
              AND p.IdProducto IN @ids
            """;

        var products = await session.Connection.QueryAsync<Product>(
            session.Command(sql, new { ids }, cancellationToken));
        return products.ToList();
    }

    public async Task<int> CreateAsync(
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Productos
                (TenantId, Sku, CodigoBarras, Nombre, CostoBase, PrecioBase, StockMinimo, StockMaximo,
                 EsInventariable, Impuesto, TipoProducto, TipoVenta, CreationDate, UpdateDate,
                 IdUserAction, IdCategoria, IdMarca, IdUnidadMedida, IdTribute, Activo)
            VALUES
                (@TenantId, @Sku, @Barcode, @Name, @BaseCost, @BasePrice, @StockMinimo, @StockMaximo,
                 @IsInventoryTracked, @TaxRate, @TipoProducto, @SaleType, @Now, @Now,
                 @IdUserAction, @IdCategory, @IdBrand, @IdUnit, @IdTribute, 1);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var parameters = new
        {
            request.Sku,
            Barcode = request.Barcode,
            request.Name,
            request.TipoProducto,
            request.SaleType,
            request.BaseCost,
            request.BasePrice,
            request.StockMinimo,
            request.StockMaximo,
            request.IsInventoryTracked,
            request.TaxRate,
            IdCategory = request.IdCategory,
            IdBrand = request.IdBrand,
            IdUnit = request.IdUnit,
            IdTribute = request.IdTribute,
            Now = now,
            IdUserAction = idUserAction
        };
        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, parameters, cancellationToken));
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un producto activo con ese SKU o código de barras.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int id,
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Productos
            SET Sku = @Sku,
                CodigoBarras = @Barcode,
                Nombre = @Name,
                CostoBase = @BaseCost,
                PrecioBase = @BasePrice,
                StockMinimo = @StockMinimo,
                StockMaximo = @StockMaximo,
                EsInventariable = @IsInventoryTracked,
                Impuesto = @TaxRate,
                TipoProducto = @TipoProducto,
                TipoVenta = @SaleType,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction,
                IdCategoria = @IdCategory,
                IdMarca = @IdBrand,
                IdUnidadMedida = @IdUnit,
                IdTribute = @IdTribute
            WHERE TenantId = @TenantId AND IdProducto = @Id AND Activo = 1
            """;

        var parameters = new
        {
            Id = id,
            request.Sku,
            Barcode = request.Barcode,
            request.Name,
            request.TipoProducto,
            request.SaleType,
            request.BaseCost,
            request.BasePrice,
            request.StockMinimo,
            request.StockMaximo,
            request.IsInventoryTracked,
            request.TaxRate,
            IdCategory = request.IdCategory,
            IdBrand = request.IdBrand,
            IdUnit = request.IdUnit,
            IdTribute = request.IdTribute,
            Now = now,
            IdUserAction = idUserAction
        };
        try
        {
            var affected = await session.Connection.ExecuteAsync(
                session.Command(sql, parameters, cancellationToken));
            return affected == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un producto activo con ese SKU o código de barras.",
                exception);
        }
    }

    public async Task<bool> SoftDeleteAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Productos
            SET Activo = 0,
                DeletedAt = @Now,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId AND IdProducto = @Id AND Activo = 1
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { Id = id, Now = now, IdUserAction = idUserAction }, cancellationToken));
        return affected == 1;
    }

    public async Task<bool> RestoreAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Productos
            SET Activo = 1,
                DeletedAt = NULL,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId AND IdProducto = @Id AND Activo = 0
            """;

        try
        {
            var affected = await session.Connection.ExecuteAsync(
                session.Command(sql, new { Id = id, Now = now, IdUserAction = idUserAction }, cancellationToken));
            return affected == 1;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException(
                "No se puede reactivar: ya existe un producto activo con el mismo SKU o código de barras.",
                exception);
        }
    }

    public async Task<PricingData> GetPricingDataAsync(
        int idProducto,
        int? idCliente,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                pc.PrecioEspecial AS CustomerPrice
            FROM dbo.T_PreciosCliente pc
            WHERE pc.TenantId = @TenantId
              AND pc.IdProducto = @idProducto
              AND pc.IdCliente = @idCliente
              AND @Today BETWEEN pc.FechaInicio AND pc.FechaFin
              AND EXISTS (SELECT 1 FROM dbo.T_Productos p
                          WHERE p.TenantId = @TenantId AND p.IdProducto = pc.IdProducto AND p.Activo = 1)
            ORDER BY pc.FechaFin DESC;

            SELECT TOP (1)
                pp.Precio AS ListPrice,
                lp.FechaInicio AS ListStartDate,
                lp.FechaFin AS ListEndDate
            FROM dbo.T_PreciosProducto pp
            INNER JOIN dbo.T_ListasPrecios lp ON lp.IdListaPrecio = pp.IdListaPrecio
            INNER JOIN dbo.T_Cliente c ON c.IdTipoCliente = lp.IdTipoCliente
            WHERE pp.TenantId = @TenantId
              AND lp.TenantId = @TenantId
              AND c.TenantId = @TenantId
              AND pp.IdProducto = @idProducto
              AND c.IdCliente = @idCliente
              AND pp.Precio IS NOT NULL
              AND lp.FechaInicio IS NOT NULL
              AND (lp.FechaFin IS NULL OR @Today <= lp.FechaFin)
              AND EXISTS (SELECT 1 FROM dbo.T_Productos p
                          WHERE p.TenantId = @TenantId AND p.IdProducto = pp.IdProducto AND p.Activo = 1)
            ORDER BY lp.FechaInicio DESC;

            SELECT TOP (1)
                p.Porcentaje AS PromotionPercent,
                p.FechaFin AS PromotionEndDate
            FROM dbo.T_PromocionesProductos pp
            INNER JOIN dbo.T_Promociones p ON p.IdPromocion = pp.IdPromocion
            WHERE pp.TenantId = @TenantId
              AND p.TenantId = @TenantId
              AND pp.IdProducto = @idProducto
              AND p.Porcentaje IS NOT NULL
              AND p.FechaFin IS NOT NULL
              AND @Today BETWEEN p.FechaInicio AND p.FechaFin
              AND EXISTS (SELECT 1 FROM dbo.T_Productos product
                          WHERE product.TenantId = @TenantId AND product.IdProducto = pp.IdProducto AND product.Activo = 1)
            ORDER BY p.FechaFin DESC;
            """;

        var parameters = new
        {
            idProducto,
            idCliente = idCliente ?? -1,
            Today = await clock.TodayAsync(cancellationToken)
        };
        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, parameters, cancellationToken));

        var customerPrice = await multi.ReadFirstOrDefaultAsync<decimal?>();
        var list = await multi.ReadFirstOrDefaultAsync<ListPriceRow>();
        var promotion = await multi.ReadFirstOrDefaultAsync<PromotionRow>();

        return new PricingData(
            customerPrice,
            list?.ListPrice,
            ToDateOnly(list?.ListStartDate),
            ToDateOnly(list?.ListEndDate),
            promotion?.PromotionPercent,
            ToDateOnly(promotion?.PromotionEndDate));
    }

    public async Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdCategoria AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_Categorias
            WHERE TenantId = @TenantId
            ORDER BY Nombre, IdCategoria;

            SELECT IdMarca AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_Marcas
            WHERE TenantId = @TenantId
            ORDER BY Nombre, IdMarca;

            SELECT IdUnidadMedida AS Id, ISNULL(Nombre, N'') AS Name, ISNULL(EsPeso, 0) AS IsWeight
            FROM dbo.T_UnidadMedida
            ORDER BY Nombre, IdUnidadMedida;

            SELECT IdTribute AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_Tributes
            ORDER BY Nombre, IdTribute;
            """;

        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, null, cancellationToken));

        var categories = (await multi.ReadAsync<ProductLookupOption>()).ToList();
        var brands = (await multi.ReadAsync<ProductLookupOption>()).ToList();
        var units = (await multi.ReadAsync<ProductUnitOption>()).ToList();
        var tributes = (await multi.ReadAsync<ProductLookupOption>()).ToList();

        return new ProductFormOptions(categories, brands, units, tributes);
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;

    private sealed record ListPriceRow(decimal ListPrice, DateTime ListStartDate, DateTime? ListEndDate);

    private sealed record PromotionRow(decimal PromotionPercent, DateTime PromotionEndDate);

    private static DateOnly? ToDateOnly(DateTime? value)
        => value is null ? null : DateOnly.FromDateTime(value.Value);
}
