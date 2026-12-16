SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.T_Separados', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_Separados
    (
        IdSeparado INT IDENTITY(1,1) NOT NULL,
        TenantId INT NOT NULL,
        IdTienda INT NOT NULL,
        Numero NVARCHAR(30) NOT NULL CONSTRAINT DF_T_Separados_Numero DEFAULT (N''),
        IdCliente INT NULL,
        IdVendedor INT NULL,
        IdMetodoPago INT NULL,
        Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_T_Separados_Estado DEFAULT (N'ABIERTO'),
        Total DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_Separados_Total DEFAULT (0),
        Abonado DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_Separados_Abonado DEFAULT (0),
        Saldo DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_Separados_Saldo DEFAULT (0),
        FechaVencimiento DATE NULL,
        IdVenta INT NULL,
        CreationDate DATETIME2(7) NOT NULL,
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        EstadoAt DATETIME2(7) NULL,
        EstadoBy INT NULL,
        CONSTRAINT PK_T_Separados PRIMARY KEY CLUSTERED (IdSeparado),
        CONSTRAINT CK_T_Separados_Estado CHECK (Estado IN (N'ABIERTO', N'FACTURADO', N'CANCELADO'))
    );
END;
GO

IF OBJECT_ID(N'dbo.T_SeparadoDetalle', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_SeparadoDetalle
    (
        IdSeparadoDetalle INT IDENTITY(1,1) NOT NULL,
        TenantId INT NOT NULL,
        IdTienda INT NOT NULL,
        IdSeparado INT NOT NULL,
        IdProducto INT NOT NULL,
        Sku NVARCHAR(100) NULL,
        CodigoBarras NVARCHAR(100) NULL,
        NombreProducto NVARCHAR(250) NOT NULL,
        Cantidad DECIMAL(18,4) NOT NULL,
        CantidadBase DECIMAL(18,4) NOT NULL,
        IdPresentacion INT NULL,
        NombrePresentacion NVARCHAR(150) NULL,
        FactorPresentacion DECIMAL(18,4) NOT NULL CONSTRAINT DF_T_SeparadoDetalle_Factor DEFAULT (1),
        UnidadMedida NVARCHAR(100) NULL,
        PrecioUnitario DECIMAL(18,2) NOT NULL,
        CostoUnitario DECIMAL(18,2) NOT NULL,
        Descuento DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_SeparadoDetalle_Descuento DEFAULT (0),
        Impuesto DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_SeparadoDetalle_Impuesto DEFAULT (0),
        NombreTributo NVARCHAR(100) NULL,
        CodigoLote NVARCHAR(100) NULL,
        FechaVencimiento DATE NULL,
        IdPromocion INT NULL,
        NombrePromocion NVARCHAR(150) NULL,
        TipoPromocion NVARCHAR(50) NULL,
        ValorPromocion DECIMAL(18,2) NULL,
        FinPromocion DATE NULL,
        CONSTRAINT PK_T_SeparadoDetalle PRIMARY KEY CLUSTERED (IdSeparadoDetalle),
        CONSTRAINT FK_T_SeparadoDetalle_Separado FOREIGN KEY (IdSeparado) REFERENCES dbo.T_Separados(IdSeparado)
    );
END;
GO

IF OBJECT_ID(N'dbo.T_SeparadoStock', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_SeparadoStock
    (
        IdSeparadoStock INT IDENTITY(1,1) NOT NULL,
        TenantId INT NOT NULL,
        IdTienda INT NOT NULL,
        IdSeparado INT NOT NULL,
        IdProducto INT NOT NULL,
        CodigoLote NVARCHAR(100) NOT NULL,
        FechaVencimiento DATE NOT NULL,
        CantidadBase DECIMAL(18,4) NOT NULL,
        CostoUnitario DECIMAL(18,2) NOT NULL,
        IdPresentacion INT NULL,
        NombrePresentacion NVARCHAR(150) NULL,
        FactorPresentacion DECIMAL(18,4) NOT NULL CONSTRAINT DF_T_SeparadoStock_Factor DEFAULT (1),
        CantidadPresentacion DECIMAL(18,4) NOT NULL CONSTRAINT DF_T_SeparadoStock_CantPresentacion DEFAULT (0),
        CONSTRAINT PK_T_SeparadoStock PRIMARY KEY CLUSTERED (IdSeparadoStock),
        CONSTRAINT FK_T_SeparadoStock_Separado FOREIGN KEY (IdSeparado) REFERENCES dbo.T_Separados(IdSeparado)
    );
END;
GO

IF OBJECT_ID(N'dbo.T_SeparadoAbonos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_SeparadoAbonos
    (
        IdAbono INT IDENTITY(1,1) NOT NULL,
        TenantId INT NOT NULL,
        IdTienda INT NOT NULL,
        IdSeparado INT NOT NULL,
        IdMetodoPago INT NOT NULL,
        IdBanco INT NULL,
        Monto DECIMAL(18,2) NOT NULL,
        Recibido DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_SeparadoAbonos_Recibido DEFAULT (0),
        Cambio DECIMAL(18,2) NOT NULL CONSTRAINT DF_T_SeparadoAbonos_Cambio DEFAULT (0),
        Referencia NVARCHAR(100) NULL,
        IdAperturaCierreCaja INT NULL,
        CreationDate DATETIME2(7) NOT NULL,
        IdUserAction INT NULL,
        CONSTRAINT PK_T_SeparadoAbonos PRIMARY KEY CLUSTERED (IdAbono),
        CONSTRAINT FK_T_SeparadoAbonos_Separado FOREIGN KEY (IdSeparado) REFERENCES dbo.T_Separados(IdSeparado)
    );
END;
GO

IF COL_LENGTH(N'dbo.T_PagosVenta', N'IdSeparadoAbono') IS NULL
BEGIN
    ALTER TABLE dbo.T_PagosVenta ADD IdSeparadoAbono INT NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoSalida WHERE Nombre = N'Separado')
BEGIN
    INSERT INTO dbo.T_TipoSalida (Nombre) VALUES (N'Separado');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoEntrada WHERE Nombre = N'Devolución separado')
BEGIN
    INSERT INTO dbo.T_TipoEntrada (Nombre) VALUES (N'Devolución separado');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'Separados')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'Separados', N'Apartados con abonos', NULL, 22, N'separados', NULL, 1, 1);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_Separados_Tenant_Tienda_Estado'
      AND object_id = OBJECT_ID(N'dbo.T_Separados')
)
BEGIN
    CREATE INDEX IX_T_Separados_Tenant_Tienda_Estado
        ON dbo.T_Separados (TenantId, IdTienda, Estado, CreationDate);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_SeparadoAbonos_Tenant_Tienda_Sesion'
      AND object_id = OBJECT_ID(N'dbo.T_SeparadoAbonos')
)
BEGIN
    CREATE INDEX IX_T_SeparadoAbonos_Tenant_Tienda_Sesion
        ON dbo.T_SeparadoAbonos (TenantId, IdTienda, IdAperturaCierreCaja);
END;
GO
