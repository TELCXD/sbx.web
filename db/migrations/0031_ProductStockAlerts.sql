SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_Productos', N'StockMinimo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Productos
        ADD StockMinimo DECIMAL(18, 4) NOT NULL
            CONSTRAINT DF_T_Productos_StockMinimo DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.T_Productos', N'StockMaximo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Productos
        ADD StockMaximo DECIMAL(18, 4) NOT NULL
            CONSTRAINT DF_T_Productos_StockMaximo DEFAULT (0);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_Productos_StockLimites'
      AND parent_object_id = OBJECT_ID(N'dbo.T_Productos')
)
BEGIN
    ALTER TABLE dbo.T_Productos WITH CHECK
    ADD CONSTRAINT CK_T_Productos_StockLimites
        CHECK (
            StockMinimo >= 0
            AND StockMaximo >= 0
            AND (StockMaximo = 0 OR StockMaximo >= StockMinimo)
        );
END;
GO
