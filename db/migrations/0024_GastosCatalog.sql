SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.T_GastosCategorias', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_GastosCategorias
    (
        IdCategoriaGasto INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_GastosCategorias PRIMARY KEY,
        Nombre NVARCHAR(100) NOT NULL,
        Orden INT NOT NULL CONSTRAINT DF_T_GastosCategorias_Orden DEFAULT (0),
        Activo BIT NOT NULL CONSTRAINT DF_T_GastosCategorias_Activo DEFAULT (1),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_GastosCategorias_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT UQ_T_GastosCategorias_Nombre UNIQUE (Nombre),
        CONSTRAINT FK_T_GastosCategorias_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser)
    );
END;
GO
IF OBJECT_ID(N'dbo.T_GastosSubcategorias', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_GastosSubcategorias
    (
        IdSubcategoriaGasto INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_GastosSubcategorias PRIMARY KEY,
        IdCategoriaGasto INT NOT NULL,
        Nombre NVARCHAR(100) NOT NULL,
        Orden INT NOT NULL CONSTRAINT DF_T_GastosSubcategorias_Orden DEFAULT (0),
        Activo BIT NOT NULL CONSTRAINT DF_T_GastosSubcategorias_Activo DEFAULT (1),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_GastosSubcategorias_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT UQ_T_GastosSubcategorias_Categoria_Nombre UNIQUE (IdCategoriaGasto, Nombre),
        CONSTRAINT FK_T_GastosSubcategorias_Categoria FOREIGN KEY (IdCategoriaGasto) REFERENCES dbo.T_GastosCategorias(IdCategoriaGasto),
        CONSTRAINT FK_T_GastosSubcategorias_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser)
    );
END;
GO
IF OBJECT_ID(N'dbo.T_GastosDetalles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_GastosDetalles
    (
        IdDetalleGasto INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_GastosDetalles PRIMARY KEY,
        IdSubcategoriaGasto INT NOT NULL,
        Nombre NVARCHAR(100) NOT NULL,
        Orden INT NOT NULL CONSTRAINT DF_T_GastosDetalles_Orden DEFAULT (0),
        Activo BIT NOT NULL CONSTRAINT DF_T_GastosDetalles_Activo DEFAULT (1),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_GastosDetalles_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT UQ_T_GastosDetalles_Subcategoria_Nombre UNIQUE (IdSubcategoriaGasto, Nombre),
        CONSTRAINT FK_T_GastosDetalles_Subcategoria FOREIGN KEY (IdSubcategoriaGasto) REFERENCES dbo.T_GastosSubcategorias(IdSubcategoriaGasto),
        CONSTRAINT FK_T_GastosDetalles_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser)
    );
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_GastosSubcategorias_Categoria'
      AND object_id = OBJECT_ID(N'dbo.T_GastosSubcategorias')
)
BEGIN
    CREATE INDEX IX_T_GastosSubcategorias_Categoria
    ON dbo.T_GastosSubcategorias (IdCategoriaGasto, Activo, Orden);
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_GastosDetalles_Subcategoria'
      AND object_id = OBJECT_ID(N'dbo.T_GastosDetalles')
)
BEGIN
    CREATE INDEX IX_T_GastosDetalles_Subcategoria
    ON dbo.T_GastosDetalles (IdSubcategoriaGasto, Activo, Orden);
END;
GO
INSERT INTO dbo.T_GastosCategorias (Nombre, Orden, Activo, CreationDate, IdUserAction)
SELECT v.Nombre, v.Orden, 1, SYSUTCDATETIME(), 1
FROM (VALUES
    (N'Gastos operativos', 1),
    (N'Gastos de personal', 2),
    (N'Gastos administrativos', 3),
    (N'Gastos de ventas y marketing', 4),
    (N'Gastos financieros', 5),
    (N'Gastos misceláneos', 6)
) v (Nombre, Orden)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.T_GastosCategorias c WHERE c.Nombre = v.Nombre
);
GO
INSERT INTO dbo.T_GastosSubcategorias
    (IdCategoriaGasto, Nombre, Orden, Activo, CreationDate, IdUserAction)
SELECT c.IdCategoriaGasto, v.Nombre, v.Orden, 1, SYSUTCDATETIME(), 1
FROM (VALUES
    (N'Gastos operativos', N'Servicios públicos', 1),
    (N'Gastos operativos', N'Alquiler o hipoteca', 2),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', 3),
    (N'Gastos de personal', N'Salarios', 1),
    (N'Gastos de personal', N'Prestaciones sociales', 2),
    (N'Gastos de personal', N'Bonificaciones', 3),
    (N'Gastos de personal', N'Capacitación', 4),
    (N'Gastos administrativos', N'Papelería', 1),
    (N'Gastos administrativos', N'Software o licencias', 2),
    (N'Gastos administrativos', N'Honorarios', 3),
    (N'Gastos de ventas y marketing', N'Publicidad', 1),
    (N'Gastos de ventas y marketing', N'Diseño gráfico', 2),
    (N'Gastos de ventas y marketing', N'Obsequios', 3),
    (N'Gastos financieros', N'Intereses bancarios', 1),
    (N'Gastos financieros', N'Comisiones', 2),
    (N'Gastos financieros', N'Costos de transferencias', 3),
    (N'Gastos misceláneos', N'Gastos menores no recurrentes', 1)
) v (Categoria, Nombre, Orden)
INNER JOIN dbo.T_GastosCategorias c ON c.Nombre = v.Categoria
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.T_GastosSubcategorias s
    WHERE s.IdCategoriaGasto = c.IdCategoriaGasto
      AND s.Nombre = v.Nombre
);
GO
INSERT INTO dbo.T_GastosDetalles
    (IdSubcategoriaGasto, Nombre, Orden, Activo, CreationDate, IdUserAction)
SELECT s.IdSubcategoriaGasto, v.Nombre, v.Orden, 1, SYSUTCDATETIME(), 1
FROM (VALUES
    (N'Gastos operativos', N'Servicios públicos', N'Agua', 1),
    (N'Gastos operativos', N'Servicios públicos', N'Luz', 2),
    (N'Gastos operativos', N'Servicios públicos', N'Internet', 3),
    (N'Gastos operativos', N'Servicios públicos', N'Teléfono', 4),
    (N'Gastos operativos', N'Alquiler o hipoteca', N'Local', 1),
    (N'Gastos operativos', N'Alquiler o hipoteca', N'Oficina', 2),
    (N'Gastos operativos', N'Alquiler o hipoteca', N'Bodega', 3),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', N'Equipos', 1),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', N'Local', 2),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', N'Oficina', 3),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', N'Bodega', 4),
    (N'Gastos operativos', N'Mantenimiento y reparaciones', N'Software', 5),
    (N'Gastos de personal', N'Salarios', N'Salarios', 1),
    (N'Gastos de personal', N'Prestaciones sociales', N'Seguridad social', 1),
    (N'Gastos de personal', N'Prestaciones sociales', N'Salud', 2),
    (N'Gastos de personal', N'Prestaciones sociales', N'Pensión', 3),
    (N'Gastos de personal', N'Prestaciones sociales', N'Primas', 4),
    (N'Gastos de personal', N'Prestaciones sociales', N'Cesantías', 5),
    (N'Gastos de personal', N'Bonificaciones', N'Bonificaciones', 1),
    (N'Gastos de personal', N'Capacitación', N'Capacitación', 1),
    (N'Gastos administrativos', N'Papelería', N'Papelería', 1),
    (N'Gastos administrativos', N'Software o licencias', N'Antivirus', 1),
    (N'Gastos administrativos', N'Software o licencias', N'Office', 2),
    (N'Gastos administrativos', N'Software o licencias', N'POS', 3),
    (N'Gastos administrativos', N'Honorarios', N'Contador', 1),
    (N'Gastos administrativos', N'Honorarios', N'Asesorías', 2),
    (N'Gastos de ventas y marketing', N'Publicidad', N'Redes sociales', 1),
    (N'Gastos de ventas y marketing', N'Publicidad', N'Google Ads', 2),
    (N'Gastos de ventas y marketing', N'Publicidad', N'Volantes', 3),
    (N'Gastos de ventas y marketing', N'Diseño gráfico', N'Diseño gráfico', 1),
    (N'Gastos de ventas y marketing', N'Diseño gráfico', N'Creación de contenido', 2),
    (N'Gastos de ventas y marketing', N'Obsequios', N'Clientes', 1),
    (N'Gastos de ventas y marketing', N'Obsequios', N'Proveedores', 2),
    (N'Gastos financieros', N'Intereses bancarios', N'Intereses bancarios', 1),
    (N'Gastos financieros', N'Comisiones', N'Comisiones', 1),
    (N'Gastos financieros', N'Costos de transferencias', N'Costos de transferencias', 1),
    (N'Gastos misceláneos', N'Gastos menores no recurrentes', N'Eventos', 1),
    (N'Gastos misceláneos', N'Gastos menores no recurrentes', N'Regalos', 2),
    (N'Gastos misceláneos', N'Gastos menores no recurrentes', N'Imprevistos', 3)
) v (Categoria, Subcategoria, Nombre, Orden)
INNER JOIN dbo.T_GastosCategorias c ON c.Nombre = v.Categoria
INNER JOIN dbo.T_GastosSubcategorias s
    ON s.IdCategoriaGasto = c.IdCategoriaGasto
   AND s.Nombre = v.Subcategoria
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.T_GastosDetalles d
    WHERE d.IdSubcategoriaGasto = s.IdSubcategoriaGasto
      AND d.Nombre = v.Nombre
);
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'IdCategoriaGasto') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD IdCategoriaGasto INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'IdSubcategoriaGasto') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD IdSubcategoriaGasto INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'IdDetalleGasto') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD IdDetalleGasto INT NULL;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_CategoriaGasto')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_CategoriaGasto
        FOREIGN KEY (IdCategoriaGasto) REFERENCES dbo.T_GastosCategorias(IdCategoriaGasto);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_SubcategoriaGasto')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_SubcategoriaGasto
        FOREIGN KEY (IdSubcategoriaGasto) REFERENCES dbo.T_GastosSubcategorias(IdSubcategoriaGasto);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_DetalleGasto')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_DetalleGasto
        FOREIGN KEY (IdDetalleGasto) REFERENCES dbo.T_GastosDetalles(IdDetalleGasto);
END;
GO
UPDATE g
SET IdCategoriaGasto = c.IdCategoriaGasto
FROM dbo.T_Gastos g
INNER JOIN dbo.T_GastosCategorias c
    ON c.Nombre = LTRIM(RTRIM(g.Categoria))
WHERE g.IdCategoriaGasto IS NULL
  AND ISNULL(g.Categoria, N'') <> N'';
GO
UPDATE g
SET IdSubcategoriaGasto = s.IdSubcategoriaGasto
FROM dbo.T_Gastos g
INNER JOIN dbo.T_GastosCategorias c
    ON c.IdCategoriaGasto = g.IdCategoriaGasto
INNER JOIN dbo.T_GastosSubcategorias s
    ON s.IdCategoriaGasto = c.IdCategoriaGasto
   AND s.Nombre = LTRIM(RTRIM(g.Subcategoria))
WHERE g.IdSubcategoriaGasto IS NULL
  AND ISNULL(g.Subcategoria, N'') <> N'';
GO
UPDATE g
SET IdDetalleGasto = d.IdDetalleGasto
FROM dbo.T_Gastos g
INNER JOIN dbo.T_GastosSubcategorias s
    ON s.IdSubcategoriaGasto = g.IdSubcategoriaGasto
INNER JOIN dbo.T_GastosDetalles d
    ON d.IdSubcategoriaGasto = s.IdSubcategoriaGasto
   AND d.Nombre = LTRIM(RTRIM(g.Detalle))
WHERE g.IdDetalleGasto IS NULL
  AND ISNULL(g.Detalle, N'') <> N'';
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_Gastos_Tenant_Tienda_Categoria'
      AND object_id = OBJECT_ID(N'dbo.T_Gastos')
)
BEGIN
    CREATE INDEX IX_T_Gastos_Tenant_Tienda_Categoria
    ON dbo.T_Gastos (TenantId, IdTienda, IdCategoriaGasto, IdSubcategoriaGasto, IdDetalleGasto);
END;
GO
IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'GastosCategorias')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'GastosCategorias', N'Catálogo de categorías de gastos', NULL, 27, N'gastos-categorias', NULL, 1, 1);
END;
GO
