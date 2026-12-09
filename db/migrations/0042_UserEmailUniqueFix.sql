SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

DECLARE @Constraint sysname;
DECLARE @Sql NVARCHAR(MAX);

SELECT @Constraint = kc.name
FROM sys.key_constraints kc
JOIN sys.index_columns ic
    ON ic.object_id = kc.parent_object_id
   AND ic.index_id = kc.unique_index_id
JOIN sys.columns c
    ON c.object_id = ic.object_id
   AND c.column_id = ic.column_id
WHERE kc.parent_object_id = OBJECT_ID(N'dbo.T_User')
  AND kc.type = N'UQ'
  AND c.name = N'Email';

IF @Constraint IS NOT NULL
BEGIN
    SET @Sql = N'ALTER TABLE dbo.T_User DROP CONSTRAINT ' + QUOTENAME(@Constraint) + N';';
    EXEC sp_executesql @Sql;
END
GO

UPDATE dbo.T_User
SET Email = NULL
WHERE Email = N'';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_T_User_Email'
      AND object_id = OBJECT_ID(N'dbo.T_User')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_T_User_Email
        ON dbo.T_User(Email)
        WHERE Email IS NOT NULL;
GO
