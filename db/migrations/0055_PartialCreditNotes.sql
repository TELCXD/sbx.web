IF COL_LENGTH(N'dbo.T_NotaCredito', N'IdAperturaCierreCaja') IS NULL
    ALTER TABLE dbo.T_NotaCredito ADD IdAperturaCierreCaja INT NULL;
GO

IF COL_LENGTH(N'dbo.T_NotaCredito', N'IdMetodoPago') IS NULL
    ALTER TABLE dbo.T_NotaCredito ADD IdMetodoPago INT NULL;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_NotaCreditoDetalle_DetalleVenta'
      AND object_id = OBJECT_ID(N'dbo.T_NotaCreditoDetalle')
)
    CREATE NONCLUSTERED INDEX IX_T_NotaCreditoDetalle_DetalleVenta
        ON dbo.T_NotaCreditoDetalle (TenantId, IdDetalleVenta)
        INCLUDE (IdNotaCredito, Cantidad, CantidadBase, Descuento, Impuesto);
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_NotaCredito_Venta'
      AND object_id = OBJECT_ID(N'dbo.T_NotaCredito')
)
    CREATE NONCLUSTERED INDEX IX_T_NotaCredito_Venta
        ON dbo.T_NotaCredito (TenantId, IdVenta)
        INCLUDE (Estado, IdAperturaCierreCaja, IdMetodoPago);
GO
