SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

DECLARE @Constraint sysname;
DECLARE @Sql NVARCHAR(MAX);

SELECT @Constraint = kc.name
FROM sys.key_constraints kc
INNER JOIN sys.index_columns ic
    ON ic.object_id = kc.parent_object_id
   AND ic.index_id = kc.unique_index_id
INNER JOIN sys.columns c
    ON c.object_id = ic.object_id
   AND c.column_id = ic.column_id
WHERE kc.parent_object_id = OBJECT_ID(N'dbo.T_User')
  AND kc.type = N'UQ'
  AND c.name = N'IdentificationNumber';

IF @Constraint IS NOT NULL
BEGIN
    SET @Sql = N'ALTER TABLE dbo.T_User DROP CONSTRAINT ' + QUOTENAME(@Constraint) + N';';
    EXEC sp_executesql @Sql;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_User_IdentificationNumber'
      AND object_id = OBJECT_ID(N'dbo.T_User')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_User_IdentificationNumber
        ON dbo.T_User (TenantId, IdentificationNumber)
        WHERE IdentificationNumber IS NOT NULL;
GO

DECLARE @Constraint sysname;
DECLARE @Sql NVARCHAR(MAX);

SELECT @Constraint = kc.name
FROM sys.key_constraints kc
INNER JOIN sys.index_columns ic
    ON ic.object_id = kc.parent_object_id
   AND ic.index_id = kc.unique_index_id
INNER JOIN sys.columns c
    ON c.object_id = ic.object_id
   AND c.column_id = ic.column_id
WHERE kc.parent_object_id = OBJECT_ID(N'dbo.T_User')
  AND kc.type = N'UQ'
  AND c.name = N'TelephoneNumber';

IF @Constraint IS NOT NULL
BEGIN
    SET @Sql = N'ALTER TABLE dbo.T_User DROP CONSTRAINT ' + QUOTENAME(@Constraint) + N';';
    EXEC sp_executesql @Sql;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_User_TelephoneNumber'
      AND object_id = OBJECT_ID(N'dbo.T_User')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_User_TelephoneNumber
        ON dbo.T_User (TenantId, TelephoneNumber)
        WHERE TelephoneNumber IS NOT NULL;
GO
