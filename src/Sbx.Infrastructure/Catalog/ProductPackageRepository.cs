using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Catalog;

public sealed class ProductPackageRepository(IDbSession session) : IProductPackageRepository
{
    public async Task<IReadOnlyList<ProductPackageComponentDto>> GetComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                c.IdComponente,
                c.IdProductoPaquete,
                c.IdProducto,
                ISNULL(p.Nombre, N'') AS ProductName,
                p.Sku,
                c.IdPresentacion,
                pp.Nombre AS PresentationName,
                c.FactorPresentacion,
                c.Cantidad,
                c.CantidadBase,
                c.Orden
            FROM dbo.T_ProductoPaqueteComponentes c
            INNER JOIN dbo.T_Productos p
                ON p.IdProducto = c.IdProducto
               AND p.TenantId = c.TenantId
            LEFT JOIN dbo.T_ProductoPresentaciones pp
                ON pp.IdPresentacion = c.IdPresentacion
               AND pp.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdProductoPaquete = @idProductoPaquete
            ORDER BY c.Orden, c.IdComponente;
            """;

        var rows = await session.Connection.QueryAsync<ProductPackageComponentDto>(
            session.Command(sql, new { tenantId, idProductoPaquete }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>>> GetComponentsByPackageIdsAsync(
        int tenantId,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>();
        }

        const string sql = """
            SELECT
                c.IdComponente,
                c.IdProductoPaquete,
                c.IdProducto,
                ISNULL(p.Nombre, N'') AS ProductName,
                p.Sku,
                c.IdPresentacion,
                pp.Nombre AS PresentationName,
                c.FactorPresentacion,
                c.Cantidad,
                c.CantidadBase,
                c.Orden
            FROM dbo.T_ProductoPaqueteComponentes c
            INNER JOIN dbo.T_Productos p
                ON p.IdProducto = c.IdProducto
               AND p.TenantId = c.TenantId
            LEFT JOIN dbo.T_ProductoPresentaciones pp
                ON pp.IdPresentacion = c.IdPresentacion
               AND pp.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdProductoPaquete IN @ids
            ORDER BY c.IdProductoPaquete, c.Orden, c.IdComponente;
            """;

        var rows = await session.Connection.QueryAsync<ProductPackageComponentDto>(
            session.Command(sql, new { tenantId, ids }, cancellationToken));
        return rows
            .GroupBy(row => row.IdProductoPaquete)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<ProductPackageComponentDto>)group.ToList());
    }

    public async Task ReplaceComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        IReadOnlyList<ProductPackageComponentRequest> components,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string deleteSql = """
            DELETE FROM dbo.T_ProductoPaqueteComponentes
            WHERE TenantId = @TenantId
              AND IdProductoPaquete = @idProductoPaquete;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(deleteSql, new { tenantId, idProductoPaquete }, cancellationToken));

        const string insertSql = """
            INSERT INTO dbo.T_ProductoPaqueteComponentes
                (TenantId, IdProductoPaquete, IdProducto, IdPresentacion, Cantidad, CantidadBase,
                 FactorPresentacion, Orden, CreationDate, UpdateDate, IdUserAction)
            VALUES
                (@TenantId, @idProductoPaquete, @IdProducto, @IdPresentacion, @Cantidad, @CantidadBase,
                 @FactorPresentacion, @Orden, @Now, @Now, @IdUserAction);
            """;

        foreach (var component in components)
        {
            await session.Connection.ExecuteAsync(
                session.Command(insertSql, new
                {
                    tenantId,
                    idProductoPaquete,
                    component.IdProducto,
                    component.IdPresentacion,
                    component.Cantidad,
                    component.CantidadBase,
                    component.FactorPresentacion,
                    component.Orden,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }
    }

    public async Task DeleteComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.T_ProductoPaqueteComponentes
            WHERE TenantId = @TenantId
              AND IdProductoPaquete = @idProductoPaquete;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new { tenantId, idProductoPaquete }, cancellationToken));
    }
}
