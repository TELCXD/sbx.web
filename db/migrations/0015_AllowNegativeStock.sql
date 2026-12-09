IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_T_StockActual_Cantidad'
      AND parent_object_id = OBJECT_ID(N'dbo.T_StockActual')
)
BEGIN
    ALTER TABLE dbo.T_StockActual
        DROP CONSTRAINT CK_T_StockActual_Cantidad;
END;
GO
