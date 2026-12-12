param(
    [string]$Server = '.',
    [string]$SqlUser = 'sa',
    [string]$SqlPassword = 'admin2026',
    [string]$Database = 'sbx_qa'
)

$ErrorActionPreference = 'Stop'

if (-not $Database.EndsWith('_qa')) {
    throw "La base de QA debe terminar en _qa. Valor recibido: $Database"
}

$sql = @"
IF DB_ID(N'$Database') IS NOT NULL
BEGIN
    ALTER DATABASE [$Database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [$Database];
END;
CREATE DATABASE [$Database];
"@

sqlcmd -S $Server -U $SqlUser -P $SqlPassword -b -Q $sql
if ($LASTEXITCODE -ne 0) {
    throw "No se pudo recrear la base $Database."
}

Write-Host "Base $Database recreada." -ForegroundColor Green
