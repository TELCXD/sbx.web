SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

/* Tipos de promoción */
IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoPromocion WHERE Nombre = N'Porcentaje')
    INSERT INTO dbo.T_TipoPromocion (Nombre) VALUES (N'Porcentaje');
IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoPromocion WHERE Nombre = N'ValorFijo')
    INSERT INTO dbo.T_TipoPromocion (Nombre) VALUES (N'ValorFijo');
GO

/* Cabecera de promociones */
IF COL_LENGTH(N'dbo.T_Promociones', N'Valor') IS NULL
    ALTER TABLE dbo.T_Promociones ADD Valor DECIMAL(18,4) NULL;
GO
IF COL_LENGTH(N'dbo.T_Promociones', N'Activo') IS NULL
    ALTER TABLE dbo.T_Promociones
        ADD Activo BIT NOT NULL CONSTRAINT DF_T_Promociones_Activo DEFAULT (1);
GO

UPDATE dbo.T_Promociones
SET Porcentaje = NULL
WHERE Porcentaje < 0 OR Porcentaje > 100;
GO
UPDATE dbo.T_Promociones
SET Valor = NULL
WHERE Valor < 0;
GO
UPDATE dbo.T_Promociones
SET FechaFin = FechaInicio
WHERE FechaInicio IS NOT NULL
  AND FechaFin IS NOT NULL
  AND FechaFin < FechaInicio;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_Promociones_Porcentaje'
      AND parent_object_id = OBJECT_ID(N'dbo.T_Promociones')
)
    ALTER TABLE dbo.T_Promociones WITH CHECK
        ADD CONSTRAINT CK_T_Promociones_Porcentaje
        CHECK (Porcentaje IS NULL OR (Porcentaje >= 0 AND Porcentaje <= 100));
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_Promociones_Valor'
      AND parent_object_id = OBJECT_ID(N'dbo.T_Promociones')
)
    ALTER TABLE dbo.T_Promociones WITH CHECK
        ADD CONSTRAINT CK_T_Promociones_Valor
        CHECK (Valor IS NULL OR Valor >= 0);
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_Promociones_Fechas'
      AND parent_object_id = OBJECT_ID(N'dbo.T_Promociones')
)
    ALTER TABLE dbo.T_Promociones WITH CHECK
        ADD CONSTRAINT CK_T_Promociones_Fechas
        CHECK (FechaInicio IS NULL OR FechaFin IS NULL OR FechaFin >= FechaInicio);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_Promociones_Vigencia'
      AND object_id = OBJECT_ID(N'dbo.T_Promociones')
)
    CREATE NONCLUSTERED INDEX IX_T_Promociones_Vigencia
        ON dbo.T_Promociones (TenantId, Activo, FechaInicio, FechaFin)
        INCLUDE (IdTipoPromocion, Porcentaje, Valor);
GO

/* Detalle de productos/presentaciones */
IF COL_LENGTH(N'dbo.T_PromocionesProductos', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_PromocionesProductos ADD IdPresentacion INT NULL;
GO
IF COL_LENGTH(N'dbo.T_PromocionesProductos', N'IdPromocionProducto') IS NULL
    ALTER TABLE dbo.T_PromocionesProductos
        ADD IdPromocionProducto INT IDENTITY(1,1) NOT NULL;
GO

DECLARE @PromotionProductPk sysname;
DECLARE @DropPromotionProductPkSql NVARCHAR(MAX);
SELECT @PromotionProductPk = kc.name
FROM sys.key_constraints kc
WHERE kc.parent_object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
  AND kc.type = N'PK';

IF @PromotionProductPk IS NOT NULL
   AND @PromotionProductPk <> N'PK_T_PromocionesProductos'
BEGIN
    SET @DropPromotionProductPkSql =
        N'ALTER TABLE dbo.T_PromocionesProductos DROP CONSTRAINT '
        + QUOTENAME(@PromotionProductPk);
    EXEC sp_executesql @DropPromotionProductPkSql;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.key_constraints
    WHERE name = N'PK_T_PromocionesProductos'
      AND parent_object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    ALTER TABLE dbo.T_PromocionesProductos
        ADD CONSTRAINT PK_T_PromocionesProductos PRIMARY KEY (IdPromocionProducto);
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_PromocionesProductos'
      AND object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    DROP INDEX UIX_Tenant_T_PromocionesProductos ON dbo.T_PromocionesProductos;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_PromocionesProductos_Producto'
      AND object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    CREATE UNIQUE NONCLUSTERED INDEX UX_T_PromocionesProductos_Producto
        ON dbo.T_PromocionesProductos (TenantId, IdPromocion, IdProducto)
        WHERE IdPresentacion IS NULL;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_PromocionesProductos_Presentacion'
      AND object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    CREATE UNIQUE NONCLUSTERED INDEX UX_T_PromocionesProductos_Presentacion
        ON dbo.T_PromocionesProductos (TenantId, IdPromocion, IdPresentacion)
        WHERE IdPresentacion IS NOT NULL;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_PromocionesProductos_Precio'
      AND object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    CREATE NONCLUSTERED INDEX IX_T_PromocionesProductos_Precio
        ON dbo.T_PromocionesProductos (TenantId, IdProducto, IdPresentacion)
        INCLUDE (IdPromocion);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_PromocionesProductos_Presentacion'
      AND parent_object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    ALTER TABLE dbo.T_PromocionesProductos WITH CHECK
        ADD CONSTRAINT CK_T_PromocionesProductos_Presentacion
        CHECK (IdPresentacion IS NULL OR IdPresentacion > 0);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_T_PromocionesProductos_Presentacion'
      AND parent_object_id = OBJECT_ID(N'dbo.T_PromocionesProductos')
)
    ALTER TABLE dbo.T_PromocionesProductos WITH CHECK
        ADD CONSTRAINT FK_T_PromocionesProductos_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
GO

/* Datos de promoción en las líneas de venta/cotización/nota crédito */
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'IdPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD IdPromocion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'NombrePromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD NombrePromocion NVARCHAR(100) NULL;
GO
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'IdPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD IdPromocion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'NombrePromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD NombrePromocion NVARCHAR(100) NULL;
GO
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'IdPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD IdPromocion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'NombrePromocion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD NombrePromocion NVARCHAR(100) NULL;
GO
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'IdPromocion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD IdPromocion INT NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'NombrePromocion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD NombrePromocion NVARCHAR(100) NULL;
GO

/* Migrar las promociones que hoy viven en T_ProductoPresentaciones */
DECLARE @ValorFijoTypeId INT =
    (SELECT TOP (1) IdTipoPromocion FROM dbo.T_TipoPromocion WHERE Nombre = N'ValorFijo');
DECLARE @LegacyIdPresentacion INT;
DECLARE @LegacyTenantId INT;
DECLARE @LegacyIdProducto INT;
DECLARE @LegacyNombre NVARCHAR(50);
DECLARE @LegacyPrecio DECIMAL(18,4);
DECLARE @LegacyPromocional DECIMAL(18,4);
DECLARE @LegacyInicio DATE;
DECLARE @LegacyFin DATE;
DECLARE @LegacyUserId INT;
DECLARE @LegacyValor DECIMAL(18,4);
DECLARE @LegacyIdPromocion INT;

DECLARE LegacyPromotions CURSOR LOCAL FAST_FORWARD FOR
    SELECT
        p.IdPresentacion,
        p.TenantId,
        p.IdProducto,
        ISNULL(p.Nombre, N'Presentación') AS Nombre,
        ISNULL(p.PrecioVenta, 0) AS PrecioVenta,
        p.PrecioPromocional,
        CAST(p.PromocionInicio AS DATE) AS PromocionInicio,
        CAST(p.PromocionFin AS DATE) AS PromocionFin,
        p.IdUserAction
    FROM dbo.T_ProductoPresentaciones p
    WHERE p.PrecioPromocional IS NOT NULL
      AND p.Activo = 1;

OPEN LegacyPromotions;
FETCH NEXT FROM LegacyPromotions INTO
    @LegacyIdPresentacion,
    @LegacyTenantId,
    @LegacyIdProducto,
    @LegacyNombre,
    @LegacyPrecio,
    @LegacyPromocional,
    @LegacyInicio,
    @LegacyFin,
    @LegacyUserId;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @LegacyValor = CASE
        WHEN @LegacyPrecio > @LegacyPromocional
            THEN @LegacyPrecio - @LegacyPromocional
        ELSE 0
    END;

    IF @LegacyValor > 0 AND @ValorFijoTypeId IS NOT NULL
    BEGIN
        INSERT INTO dbo.T_Promociones
            (TenantId, NombrePromocion, IdTipoPromocion, Porcentaje, Valor,
             FechaInicio, FechaFin, Activo, CreationDate, IdUserAction)
        VALUES
            (@LegacyTenantId,
             CONCAT(N'Promo legado ', @LegacyIdPresentacion, N' - ', LEFT(@LegacyNombre, 50)),
             @ValorFijoTypeId,
             NULL,
             @LegacyValor,
             COALESCE(@LegacyInicio, CAST(GETDATE() AS DATE)),
             COALESCE(@LegacyFin, CONVERT(DATE, '2099-12-31')),
             1,
             SYSUTCDATETIME(),
             COALESCE(@LegacyUserId, 1));

        SET @LegacyIdPromocion = CAST(SCOPE_IDENTITY() AS INT);

        INSERT INTO dbo.T_PromocionesProductos
            (TenantId, IdPromocion, IdProducto, IdPresentacion, CreationDate, UpdateDate, IdUserAction)
        VALUES
            (@LegacyTenantId, @LegacyIdPromocion, @LegacyIdProducto, @LegacyIdPresentacion,
             SYSUTCDATETIME(), NULL, COALESCE(@LegacyUserId, 1));
    END;

    UPDATE dbo.T_ProductoPresentaciones
    SET PrecioPromocional = NULL,
        PromocionInicio = NULL,
        PromocionFin = NULL
    WHERE IdPresentacion = @LegacyIdPresentacion;

    FETCH NEXT FROM LegacyPromotions INTO
        @LegacyIdPresentacion,
        @LegacyTenantId,
        @LegacyIdProducto,
        @LegacyNombre,
        @LegacyPrecio,
        @LegacyPromocional,
        @LegacyInicio,
        @LegacyFin,
        @LegacyUserId;
END;

CLOSE LegacyPromotions;
DEALLOCATE LegacyPromotions;
GO

/* Asegurar el menú del módulo */
IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'Promociones')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'Promociones', N'Promociones de productos', NULL, 17, N'promociones', NULL, 1, 1);
END;
GO
