-- Seed del entorno QA (base sbx_qa).
-- Crea el tenant 900 con usuarios, caja abierta, catálogo mínimo y datos base.
-- Requiere que las migraciones ya se hayan aplicado y que el tenant 900 no exista.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET NOCOUNT ON;

DECLARE @TenantId INT = 900;
DECLARE @TemplateTenant INT = 1;
DECLARE @Now DATETIME2 = SYSUTCDATETIME();
-- Contraseña QA: Test123* (hash argon2id). Solo para el entorno de pruebas.
DECLARE @Password NVARCHAR(500) = N'$argon2id$v=19$m=65536,t=3,p=1$xzomRCAqdaTWbgqMfZsS5Q$HKe1W0McApzuYq9f8F98bDM8ePgUk+eLXwIxplHLrIQ';

IF EXISTS (SELECT 1 FROM dbo.T_Tenant WHERE TenantId = @TenantId)
    THROW 51000, 'El tenant QA 900 ya existe. Ejecute reset-qa-db.ps1 antes del seed.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.T_Parametros WHERE TenantId = @TemplateTenant)
    THROW 51001, 'No existe el tenant plantilla 1 para copiar parámetros y rangos.', 1;

SET IDENTITY_INSERT dbo.T_Tenant ON;
INSERT INTO dbo.T_Tenant
    (TenantId, Nombre, Activo, CorreoContacto, Telefono, [Plan], Notas, CreationDate)
VALUES
    (@TenantId, N'QA Empresa', 1, N'qa@sbx.local', NULL, N'QA', N'Tenant de pruebas automatizadas', @Now);
SET IDENTITY_INSERT dbo.T_Tenant OFF;

DECLARE @IdTienda INT = (SELECT ISNULL(MAX(IdTienda), 0) + 1 FROM dbo.T_Tienda);
INSERT INTO dbo.T_Tienda
    (IdTienda, TenantId, NombreRazonSocial, NumeroDocumento, CorreoDistribucion, Telefono, Direccion, CreationDate, IdUserAction)
VALUES
    (@IdTienda, @TenantId, N'QA Tienda', N'900900900', N'qa@sbx.local', NULL, N'QA', @Now, NULL);

INSERT INTO dbo.T_Role (TenantId, NameRole, IdProfile, Active, CreationDate, IdUserAction)
VALUES (@TenantId, N'Administrador', 1, 1, @Now, NULL);
DECLARE @RoleAdmin INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_Role (TenantId, NameRole, IdProfile, Active, CreationDate, IdUserAction)
VALUES (@TenantId, N'Cajero', 2, 1, @Now, NULL);
DECLARE @RoleCajero INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_User
    (TenantId, IdTienda, Name, LastName, Email, IdRole, UserName, Password, CreationDate, Active, IsPlatformAdmin)
VALUES
    (@TenantId, @IdTienda, N'QA', N'Admin', NULL, @RoleAdmin, N'qa.admin', @Password, @Now, 1, 0);
DECLARE @AdminUser INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_User
    (TenantId, IdTienda, Name, LastName, Email, IdRole, UserName, Password, CreationDate, Active, IsPlatformAdmin)
VALUES
    (@TenantId, @IdTienda, N'QA', N'Cajero', NULL, @RoleCajero, N'qa.cashier', @Password, @Now, 1, 0);

-- Configuración inicial copiada de la plantilla.
INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
SELECT @TenantId, p.Nombre, p.Value
FROM dbo.T_Parametros p
WHERE p.TenantId = @TemplateTenant
  AND NOT EXISTS
  (
      SELECT 1 FROM dbo.T_Parametros np
      WHERE np.TenantId = @TenantId AND np.Nombre = p.Nombre
  );

INSERT INTO dbo.T_RangoNumeracion
    (TenantId, IdTienda, Id_TipoDocumentoRangoNumeracion, Prefijo, NumeroDesde, NumeroHasta, Consecutivo,
     NumeroResolucion, ClaveTecnica, FechaExpedicion, FechaVencimiento, Vencido, Active, EnUso,
     DocElectronico, CreationDate, IdUserAction)
SELECT
    @TenantId, @IdTienda, r.Id_TipoDocumentoRangoNumeracion, r.Prefijo, r.NumeroDesde, r.NumeroHasta,
    r.NumeroDesde - 1, r.NumeroResolucion, r.ClaveTecnica, r.FechaExpedicion, r.FechaVencimiento,
    r.Vencido, r.Active, 0, r.DocElectronico, @Now, NULL
FROM dbo.T_RangoNumeracion r
WHERE r.TenantId = @TemplateTenant
  AND r.IdTienda = 1;

INSERT INTO dbo.T_AperturaCierreCaja
    (TenantId, IdTienda, IdUserAction, FechaHoraApertura, MontoInicialDeclarado, Estado)
VALUES
    (@TenantId, @IdTienda, @AdminUser, @Now, 0, N'ABIERTA');

-- Catálogo.
INSERT INTO dbo.T_Categorias (TenantId, Nombre) VALUES (@TenantId, N'QA Categoría');
DECLARE @Categoria INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_Marcas (TenantId, Nombre) VALUES (@TenantId, N'QA Marca');
DECLARE @Marca INT = SCOPE_IDENTITY();

-- Producto simple (unidad).
INSERT INTO dbo.T_Productos
    (TenantId, Nombre, Sku, CodigoBarras, CostoBase, PrecioBase, Impuesto, EsInventariable,
     TipoProducto, Activo, TipoVenta, StockMinimo, StockMaximo, IdCategoria, IdMarca, IdUnidadMedida,
     CreationDate, IdUserAction)
VALUES
    (@TenantId, N'QA Producto Simple', N'QA-001', N'7709000000001', 6000, 10000, 19, 1,
     N'Individual', 1, N'UNIDAD', 0, 0, @Categoria, @Marca, 1, @Now, @AdminUser);
DECLARE @ProductoSimple INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_ProductoPresentaciones
    (TenantId, IdProducto, Nombre, FactorBase, PrecioVenta, PermiteCantidadDecimal, EsBase, Activo,
     Orden, CreationDate, EsPrincipal)
VALUES
    (@TenantId, @ProductoSimple, N'Unidad', 1, 10000, 0, 1, 1, 0, @Now, 1);

-- Producto con jerarquía: 1 Caja = 12 Unidades.
INSERT INTO dbo.T_Productos
    (TenantId, Nombre, Sku, CodigoBarras, CostoBase, PrecioBase, Impuesto, EsInventariable,
     TipoProducto, Activo, TipoVenta, StockMinimo, StockMaximo, IdCategoria, IdMarca, IdUnidadMedida,
     CreationDate, IdUserAction)
VALUES
    (@TenantId, N'QA Caja x12', N'QA-002', N'7709000000002', 5000, 9000, 19, 1,
     N'Individual', 1, N'UNIDAD', 0, 0, @Categoria, @Marca, 1, @Now, @AdminUser);
DECLARE @ProductoJerarquia INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_ProductoPresentaciones
    (TenantId, IdProducto, Nombre, FactorBase, PrecioVenta, PermiteCantidadDecimal, EsBase, Activo,
     Orden, CreationDate, EsPrincipal)
VALUES
    (@TenantId, @ProductoJerarquia, N'Caja', 12, 100000, 0, 0, 1, 0, @Now, 1);
DECLARE @PresentacionCaja INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_ProductoPresentaciones
    (TenantId, IdProducto, IdPresentacionPadre, Nombre, CantidadEnPadre, FactorBase, PrecioVenta,
     PermiteCantidadDecimal, EsBase, Activo, Orden, CreationDate, EsPrincipal)
VALUES
    (@TenantId, @ProductoJerarquia, @PresentacionCaja, N'Unidad', 12, 1, 9000, 0, 1, 1, 1, @Now, 0);

-- Producto por peso.
INSERT INTO dbo.T_Productos
    (TenantId, Nombre, Sku, CodigoBarras, CostoBase, PrecioBase, Impuesto, EsInventariable,
     TipoProducto, Activo, TipoVenta, StockMinimo, StockMaximo, IdCategoria, IdMarca, IdUnidadMedida,
     CreationDate, IdUserAction)
VALUES
    (@TenantId, N'QA Producto Peso', N'QA-003', N'7709000000003', 3000, 5000, 0, 1,
     N'Individual', 1, N'PESO', 0, 0, @Categoria, @Marca, 2, @Now, @AdminUser);
DECLARE @ProductoPeso INT = SCOPE_IDENTITY();

INSERT INTO dbo.T_ProductoPresentaciones
    (TenantId, IdProducto, Nombre, FactorBase, PrecioVenta, PermiteCantidadDecimal, EsBase, Activo,
     Orden, CreationDate, EsPrincipal)
VALUES
    (@TenantId, @ProductoPeso, N'Kilogramo', 1, 5000, 1, 1, 1, 0, @Now, 1);

-- Stock inicial.
INSERT INTO dbo.T_StockActual
    (IdTienda, IdProducto, CodigoLote, FechaVencimiento, Cantidad, CostoUnitario, TenantId)
VALUES
    (@IdTienda, @ProductoSimple, N'QA-LOTE', '2099-12-31', 50, 6000, @TenantId),
    (@IdTienda, @ProductoJerarquia, N'QA-LOTE', '2099-12-31', 24, 5000, @TenantId),
    (@IdTienda, @ProductoPeso, N'QA-LOTE', '2099-12-31', 100, 3000, @TenantId);

-- Clientes, vendedor y proveedor.
INSERT INTO dbo.T_Cliente
    (TenantId, NumeroDocumento, NombreRazonSocial, Estado, IdTipoCliente, CreationDate, IdUserAction)
VALUES
    (@TenantId, N'222222222222', N'Consumidor final', 1, 1, @Now, @AdminUser),
    (@TenantId, N'900123456', N'QA Cliente', 1, 1, @Now, @AdminUser);

INSERT INTO dbo.T_Vendedor
    (TenantId, NumeroDocumento, Nombre, Estado, CreationDate, IdUserAction)
VALUES
    (@TenantId, N'333', N'Usuario Pos', 1, @Now, @AdminUser),
    (@TenantId, N'444', N'QA Vendedor', 1, @Now, @AdminUser);

INSERT INTO dbo.T_Proveedores
    (TenantId, NumeroDocumento, NombreRazonSocial, Estado, CreationDate, IdUserAction)
VALUES
    (@TenantId, N'900555666', N'QA Proveedor', 1, @Now, @AdminUser);

SELECT
    @TenantId AS TenantId,
    @IdTienda AS IdTienda,
    @ProductoSimple AS ProductoSimple,
    @ProductoJerarquia AS ProductoJerarquia,
    @ProductoPeso AS ProductoPeso;
