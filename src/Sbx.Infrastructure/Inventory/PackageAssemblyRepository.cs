using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Inventory;

public sealed class PackageAssemblyRepository(IDbSession session) : IPackageAssemblyRepository
{
    public async Task<int> CreateHeaderAsync(
        int tenantId,
        int idTienda,
        int idProductoPaquete,
        decimal cantidad,
        DateOnly? expiration,
        decimal costoTotal,
        decimal costoUnitario,
        string? comentario,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_ArmadoPaquete
                (TenantId, IdTienda, Numero, IdProductoPaquete, Cantidad, CodigoLote, FechaVencimiento,
                 CostoTotal, CostoUnitario, Comentario, Estado, CreationDate, UpdateDate, IdUserAction)
            VALUES
                (@TenantId, @idTienda, NULL, @idProductoPaquete, @cantidad, NULL, @expiration,
                 @costoTotal, @costoUnitario, @comentario, N'REGISTRADO', @Now, @Now, @idUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new
            {
                tenantId,
                idTienda,
                idProductoPaquete,
                cantidad,
                expiration = expiration.HasValue
                    ? expiration.Value.ToDateTime(TimeOnly.MinValue)
                    : (DateTime?)null,
                costoTotal,
                costoUnitario,
                comentario,
                Now = now,
                idUserAction
            }, cancellationToken));
    }

    public async Task UpdateNumberAsync(
        int tenantId,
        int idArmado,
        string numero,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ArmadoPaquete
            SET Numero = @numero,
                CodigoLote = @numero,
                UpdateDate = @Now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdArmado = @idArmado;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new { tenantId, idArmado, numero, Now = now, idUserAction }, cancellationToken));
    }

    public async Task CreateDetailAsync(
        int tenantId,
        int idArmado,
        int idProducto,
        int? idPresentacion,
        string? presentationName,
        decimal factorPresentacion,
        decimal cantidadBase,
        decimal cantidadPresentacion,
        decimal cantidadPorPaquete,
        decimal costoUnitario,
        string lot,
        DateOnly expiration,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_ArmadoPaqueteDetalle
                (TenantId, IdArmado, IdProducto, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 CantidadBase, CantidadPresentacion, CantidadPorPaquete, CostoUnitario, CodigoLote,
                 FechaVencimiento, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @idArmado, @idProducto, @idPresentacion, @presentationName, @factorPresentacion,
                 @cantidadBase, @cantidadPresentacion, @cantidadPorPaquete, @costoUnitario, @lot,
                 @expiration, @Now, @idUserAction);
            """;

        await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                tenantId,
                idArmado,
                idProducto,
                idPresentacion,
                presentationName,
                factorPresentacion,
                cantidadBase,
                cantidadPresentacion,
                cantidadPorPaquete,
                costoUnitario,
                lot,
                expiration = expiration.ToDateTime(TimeOnly.MinValue),
                Now = now,
                idUserAction
            }, cancellationToken));
    }

    public Task<PackageAssemblyDto?> GetByLotAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        string lot,
        CancellationToken cancellationToken)
        => GetAsync(
            tenantId,
            idTienda,
            "a.IdProductoPaquete = @idProducto AND a.CodigoLote = @lot",
            new { tenantId, idTienda, idProducto, lot },
            cancellationToken);

    public Task<PackageAssemblyDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idArmado,
        CancellationToken cancellationToken)
        => GetAsync(
            tenantId,
            idTienda,
            "a.IdArmado = @idArmado",
            new { tenantId, idTienda, idArmado },
            cancellationToken);

    private async Task<PackageAssemblyDto?> GetAsync(
        int tenantId,
        int idTienda,
        string filter,
        object parameters,
        CancellationToken cancellationToken)
    {
        var headerSql = $"""
            SELECT
                a.IdArmado,
                a.IdProductoPaquete,
                ISNULL(a.Numero, N'') AS Numero,
                ISNULL(a.CodigoLote, N'') AS Lote,
                CAST(a.FechaVencimiento AS DATE) AS Expiration,
                a.Cantidad,
                a.CostoTotal,
                a.CostoUnitario,
                ISNULL(a.Estado, N'REGISTRADO') AS Estado
            FROM dbo.T_ArmadoPaquete a
            WHERE a.TenantId = @TenantId
              AND a.IdTienda = @idTienda
              AND {filter};
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<AssemblyHeaderRow>(
            session.Command(headerSql, parameters, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string detailSql = """
            SELECT
                d.IdProducto,
                d.IdPresentacion,
                d.NombrePresentacion AS PresentationName,
                d.FactorPresentacion,
                d.CantidadBase,
                d.CantidadPorPaquete,
                d.CostoUnitario,
                ISNULL(d.CodigoLote, N'') AS Lot,
                CAST(d.FechaVencimiento AS DATE) AS Expiration
            FROM dbo.T_ArmadoPaqueteDetalle d
            WHERE d.TenantId = @TenantId
              AND d.IdArmado = @idArmado
            ORDER BY d.IdDetalleArmado;
            """;

        var detailRows = await session.Connection.QueryAsync<AssemblyDetailRow>(
            session.Command(detailSql, new { tenantId, idArmado = header.IdArmado }, cancellationToken));

        return new PackageAssemblyDto(
            header.IdArmado,
            header.IdProductoPaquete,
            header.Numero,
            header.Lote,
            header.Expiration.HasValue
                ? DateOnly.FromDateTime(header.Expiration.Value)
                : null,
            header.Cantidad,
            header.CostoTotal,
            header.CostoUnitario,
            header.Estado,
            detailRows.Select(row => new PackageAssemblyComponentDto(
                row.IdProducto,
                row.IdPresentacion,
                row.PresentationName,
                row.FactorPresentacion,
                row.CantidadBase,
                row.CantidadPorPaquete,
                row.CostoUnitario,
                row.Lot,
                row.Expiration.HasValue
                    ? DateOnly.FromDateTime(row.Expiration.Value)
                    : Sbx.Domain.Inventory.InventoryDates.NoExpiration)).ToList());
    }

    public async Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
        int tenantId,
        int idTienda,
        string? term,
        bool includeAnnulled,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                a.IdArmado,
                ISNULL(a.Numero, N'') AS Numero,
                a.CreationDate,
                ISNULL(p.Nombre, N'') AS PackageName,
                a.Cantidad,
                ISNULL(a.CodigoLote, N'') AS Lote,
                CAST(a.FechaVencimiento AS DATE) AS Expiration,
                a.CostoTotal,
                a.CostoUnitario,
                ISNULL(a.Estado, N'REGISTRADO') AS Estado,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserName
            FROM dbo.T_ArmadoPaquete a
            INNER JOIN dbo.T_Productos p
                ON p.IdProducto = a.IdProductoPaquete
               AND p.TenantId = a.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = a.IdUserAction
               AND u.TenantId = a.TenantId
            WHERE a.TenantId = @TenantId
              AND a.IdTienda = @idTienda
              AND (@includeAnnulled = 1 OR a.Estado = N'REGISTRADO')
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(a.Numero, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(a.CodigoLote, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.Nombre, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY a.CreationDate DESC, a.IdArmado DESC;
            """;

        var rows = await session.Connection.QueryAsync<AssemblyListRow>(
            session.Command(sql, new { tenantId, idTienda, term, includeAnnulled, take }, cancellationToken));

        return rows.Select(row => new PackageAssemblyListItem(
            row.IdArmado,
            row.Numero,
            row.CreationDate,
            row.PackageName,
            row.Cantidad,
            row.Lote,
            row.Expiration.HasValue ? DateOnly.FromDateTime(row.Expiration.Value) : null,
            row.CostoTotal,
            row.CostoUnitario,
            row.Estado,
            row.UserName)).ToList();
    }

    public async Task<bool> HasSalesForLotAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        string lot,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_DetalleVenta dv
                WHERE dv.TenantId = @TenantId
                  AND dv.IdTienda = @idTienda
                  AND dv.IdProducto = @idProducto
                  AND dv.CodigoLote = @lot
            )
            OR EXISTS
            (
                SELECT 1
                FROM dbo.T_DetalleVenta_Suspendidas dvs
                INNER JOIN dbo.T_Ventas_Suspendidas vs
                    ON vs.IdVenta_Suspendidas = dvs.IdVenta_Suspendidas
                   AND vs.TenantId = dvs.TenantId
                WHERE dvs.TenantId = @TenantId
                  AND dvs.IdTienda = @idTienda
                  AND dvs.IdProducto = @idProducto
                  AND dvs.CodigoLote = @lot
                  AND vs.Estado = N'SUSPENDIDA'
            )
            THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { tenantId, idTienda, idProducto, lot }, cancellationToken));
    }

    public async Task MarkAnnulledAsync(
        int tenantId,
        int idArmado,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_ArmadoPaquete
            SET Estado = N'ANULADO',
                AnuladoAt = @Now,
                IdUserActionAnulacion = @idUserAction,
                UpdateDate = @Now
            WHERE TenantId = @TenantId
              AND IdArmado = @idArmado
              AND Estado = N'REGISTRADO';
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { tenantId, idArmado, idUserAction, Now = now }, cancellationToken));
        if (affected != 1)
        {
            throw new InvalidOperationException("El armado no existe o ya fue anulado.");
        }
    }

    private sealed record AssemblyHeaderRow(
        int IdArmado,
        int IdProductoPaquete,
        string Numero,
        string Lote,
        DateTime? Expiration,
        decimal Cantidad,
        decimal CostoTotal,
        decimal CostoUnitario,
        string Estado);

    private sealed record AssemblyDetailRow(
        int IdProducto,
        int? IdPresentacion,
        string? PresentationName,
        decimal FactorPresentacion,
        decimal CantidadBase,
        decimal CantidadPorPaquete,
        decimal CostoUnitario,
        string Lot,
        DateTime? Expiration);

    private sealed record AssemblyListRow(
        int IdArmado,
        string Numero,
        DateTime CreationDate,
        string PackageName,
        decimal Cantidad,
        string Lote,
        DateTime? Expiration,
        decimal CostoTotal,
        decimal CostoUnitario,
        string Estado,
        string UserName);
}
