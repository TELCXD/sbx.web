IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'CajaTotales')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'CajaTotales', N'Ver totales de caja', NULL, 27, N'caja-totales', NULL, 1, 1);
END;
GO
