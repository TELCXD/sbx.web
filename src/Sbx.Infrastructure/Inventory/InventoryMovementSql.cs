namespace Sbx.Infrastructure.Inventory;

internal static class InventoryMovementSql
{
    public const string Union = """
        SELECT
            N'Entrada' AS Tipo,
            e.IdEntradasInventario AS IdMovimiento,
            e.CreationDate,
            d.IdProducto,
            ISNULL(p.Nombre, N'') AS Producto,
            ISNULL(p.CodigoBarras, N'') AS Barcode,
            d.CodigoLote,
            d.FechaVencimiento,
            d.Cantidad,
            d.CostoUnitario,
            ISNULL(d.NombrePresentacion, N'') AS PresentationName,
            ISNULL(d.FactorPresentacion, 1) AS FactorPresentacion,
            ISNULL(d.CantidadPresentacion, d.Cantidad) AS CantidadPresentacion,
            ISNULL(d.CantidadBase, d.Cantidad) AS CantidadBase,
            te.Nombre AS TipoDocumento,
            e.NumFactura,
            e.Comentario,
            ISNULL(u.UserName, N'') AS Usuario,
            ISNULL(pr.NombreRazonSocial, N'') AS Proveedor,
            e.IdUserAction
        FROM dbo.T_DetalleEntradasInventario d
        INNER JOIN dbo.T_EntradasInventario e
            ON e.TenantId = d.TenantId
           AND e.IdEntradasInventario = d.IdEntradasInventario
        INNER JOIN dbo.T_Productos p
            ON p.TenantId = d.TenantId
           AND p.IdProducto = d.IdProducto
           AND (@includeInactive = 1 OR p.Activo = 1)
        LEFT JOIN dbo.T_TipoEntrada te
            ON te.IdTipoEntrada = e.IdTipoEntrada
        LEFT JOIN dbo.T_User u
            ON u.TenantId = e.TenantId
           AND u.IdUser = e.IdUserAction
        LEFT JOIN dbo.T_Proveedores pr
            ON pr.IdProveedor = e.IdProveedor
           AND pr.TenantId = e.TenantId
        WHERE e.TenantId = @TenantId
          AND e.IdTienda = @idTienda

        UNION ALL

        SELECT
            N'Salida' AS Tipo,
            s.IdSalidasInventario AS IdMovimiento,
            s.CreationDate,
            d.IdProducto,
            ISNULL(p.Nombre, N'') AS Producto,
            ISNULL(p.CodigoBarras, N'') AS Barcode,
            d.CodigoLote,
            d.FechaVencimiento,
            d.Cantidad,
            d.CostoUnitario,
            ISNULL(d.NombrePresentacion, N'') AS PresentationName,
            ISNULL(d.FactorPresentacion, 1) AS FactorPresentacion,
            ISNULL(d.CantidadPresentacion, d.Cantidad) AS CantidadPresentacion,
            ISNULL(d.CantidadBase, d.Cantidad) AS CantidadBase,
            ts.Nombre AS TipoDocumento,
            s.NumFactura,
            s.Comentario,
            ISNULL(u.UserName, N'') AS Usuario,
            ISNULL(pr.NombreRazonSocial, N'') AS Proveedor,
            s.IdUserAction
        FROM dbo.T_DetalleSalidasInventario d
        INNER JOIN dbo.T_SalidasInventario s
            ON s.TenantId = d.TenantId
           AND s.IdSalidasInventario = d.IdSalidasInventario
        INNER JOIN dbo.T_Productos p
            ON p.TenantId = d.TenantId
           AND p.IdProducto = d.IdProducto
           AND (@includeInactive = 1 OR p.Activo = 1)
        LEFT JOIN dbo.T_TipoSalida ts
            ON ts.IdTipoSalida = s.IdTipoSalida
        LEFT JOIN dbo.T_User u
            ON u.TenantId = s.TenantId
           AND u.IdUser = s.IdUserAction
        LEFT JOIN dbo.T_Proveedores pr
            ON pr.IdProveedor = s.IdProveedor
           AND pr.TenantId = s.TenantId
        WHERE s.TenantId = @TenantId
          AND s.IdTienda = @idTienda
        """;
}
