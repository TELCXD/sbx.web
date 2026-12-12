param(
    [string]$Server = '.',
    [string]$SqlUser = 'sa',
    [string]$SqlPassword = 'admin2026',
    [string]$Database = 'sbx_qa',
    [int]$Port = 5200,
    [switch]$SkipBuild,
    [switch]$SkipDotnet,
    [switch]$SkipE2E
)

$ErrorActionPreference = 'Stop'

if (-not $Database.EndsWith('_qa')) {
    throw "La base de QA debe terminar en _qa. Valor recibido: $Database"
}

$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')
Set-Location $repo

Write-Host "== QA SBX ==" -ForegroundColor Cyan
Write-Host "Base: $Database | App: http://127.0.0.1:$Port"

if (-not $SkipBuild) {
    dotnet build sbx.slnx --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación.' }
}

& (Join-Path $PSScriptRoot 'reset-qa-db.ps1') `
    -Server $Server -SqlUser $SqlUser -SqlPassword $SqlPassword -Database $Database

$connectionString = "Server=$Server;Initial Catalog=$Database;Persist Security Info=False;User ID=$SqlUser;Password=$SqlPassword;MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=True;Connection Timeout=30"
$env:SBX_QA_CONNECTION = $connectionString

if (-not $SkipDotnet) {
    Write-Host '== Pruebas .NET ==' -ForegroundColor Cyan
    dotnet test sbx.slnx --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas .NET.' }
}

if (-not $SkipE2E) {
    Write-Host '== Pruebas E2E ==' -ForegroundColor Cyan

    $env:ConnectionStrings__SbxConnectionString = $connectionString
    $env:Sbx__DatabaseName = $Database
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = "http://127.0.0.1:$Port"

    $log = Join-Path $env:TEMP 'sbx-qa-app.log'
    $err = Join-Path $env:TEMP 'sbx-qa-app.err'
    Remove-Item $log, $err -ErrorAction SilentlyContinue

    $process = Start-Process dotnet `
        -ArgumentList "run --project src/Sbx.Web --no-build --urls http://127.0.0.1:$Port" `
        -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput $log -RedirectStandardError $err

    try {
        $deadline = (Get-Date).AddSeconds(90)
        $ready = $false
        while ((Get-Date) -lt $deadline) {
            try {
                $response = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/health" -UseBasicParsing -TimeoutSec 3
                if ($response.StatusCode -eq 200) { $ready = $true; break }
            } catch {
                Start-Sleep -Milliseconds 500
            }
        }

        if (-not $ready) { throw "La app QA no respondió. Revise $log" }

        sqlcmd -S $Server -U $SqlUser -P $SqlPassword -d $Database -b -i (Join-Path $repo 'qa\data\seed-qa.sql')
        if ($LASTEXITCODE -ne 0) { throw 'Falló el seed de QA.' }

        Push-Location (Join-Path $repo 'tests\Sbx.E2E')
        try {
            if (-not (Test-Path 'node_modules')) {
                npm install --no-audit --no-fund
            }
            npx playwright install chromium
            $env:SBX_QA_BASE_URL = "http://127.0.0.1:$Port"
            npx playwright test
            if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas E2E.' }
        } finally {
            Pop-Location
        }
    } finally {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        Get-Process -Name Sbx.Web -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    }
}

Write-Host 'QA finalizado correctamente.' -ForegroundColor Green
