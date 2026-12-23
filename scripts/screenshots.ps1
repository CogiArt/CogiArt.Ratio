# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Re-shoots the shell screens under docs/screens (main, memory, settings and profile in light and dark, plus the narrow main page). Starts its
own Ratio API on a free loopback port with a scratch database and a scratch data folder, shoots with headless Edge (scripts/screens/
shoot-shell.mjs) and removes the scratch database, the data folder and the API afterwards. The theme is set only through the app's
own appearance select, and the script fails when the select does not show the rendered theme. Needs the built UI in
CogiArt.Ratio.Api/wwwroot (npm run build in CogiArt.Ratio.Ui, or -RebuildUi), a running PostgreSQL and node 22 or newer.
.PARAMETER WorkDir
A folder for the scratch data (data root, browser profile, API log); created and removed by the script. Default: below the local
application data folder.
.PARAMETER PgHost
The PostgreSQL host and port of the scratch database, default localhost:5434.
.PARAMETER RebuildUi
Build the UI first.
#>
param(
    [string]$WorkDir = (Join-Path $env:LOCALAPPDATA "CogiArt.Ratio.Screens"),
    [string]$PgHost = 'localhost',
    [int]$PgPort = 5434,
    [string]$PgUser = 'postgres',
    [switch]$RebuildUi,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$apiDir = Join-Path $root 'CogiArt.Ratio.Api'
$uiDir = Join-Path $root 'CogiArt.Ratio.Ui'
$outDir = Join-Path $root 'docs\screens'
$psql = 'C:\PostgreSQL\19\bin\psql.exe'
$edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
$ownerPassword = 'screenshot-owner-pw-12345'
$databaseName = 'ratio_screens_' + [Guid]::NewGuid().ToString('N').Substring(0, 8)

if (-not $env:PGPASSWORD) { throw 'Set PGPASSWORD for the scratch database (psql runs with -w).' }
if ($RebuildUi -or -not (Test-Path (Join-Path $apiDir 'wwwroot\index.html'))) {
    Push-Location $uiDir
    try { npm run build; if ($LASTEXITCODE -ne 0) { throw 'UI build failed' } } finally { Pop-Location }
}

$listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
$listener.Start(); $apiPort = $listener.LocalEndpoint.Port; $listener.Stop()
$listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0)
$listener.Start(); $debugPort = $listener.LocalEndpoint.Port; $listener.Stop()

New-Item -ItemType Directory -Force -Path $WorkDir | Out-Null
$api = $null
try {
    & $psql -w -h $PgHost -p $PgPort -U $PgUser -d postgres -c "CREATE DATABASE $databaseName" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'The scratch database could not be created' }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Urls = "http://127.0.0.1:$apiPort"
    $env:ConnectionStrings__Default = "Host=$PgHost;Port=$PgPort;Database=$databaseName;Username=$PgUser;Password=$env:PGPASSWORD"
    $env:Ratio__DataRoot = Join-Path $WorkDir 'data'
    $api = Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--project', $apiDir, '--no-launch-profile') `
        -RedirectStandardOutput (Join-Path $WorkDir 'api.log') -RedirectStandardError (Join-Path $WorkDir 'api.err') -WindowStyle Hidden -PassThru
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $up = $false
    while (-not $up -and (Get-Date) -lt $deadline) {
        if ($api.HasExited) { throw "The API stopped during start, see $WorkDir\api.err" }
        try { $up = (Invoke-WebRequest -Uri "http://127.0.0.1:$apiPort/api/session" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200 } catch { Start-Sleep -Seconds 2 }
    }
    if (-not $up) {
        Get-Content (Join-Path $WorkDir 'api.log'), (Join-Path $WorkDir 'api.err') -Tail 15 -ErrorAction SilentlyContinue | Write-Host
        throw "The API did not answer within $TimeoutSeconds s"
    }

    node (Join-Path $PSScriptRoot 'screens\shoot-shell.mjs') "http://127.0.0.1:$apiPort" $outDir $edge $debugPort (Join-Path $WorkDir 'edge-profile') $ownerPassword
    if ($LASTEXITCODE -ne 0) { throw 'Shooting failed' }
} finally {
    if ($api) { & taskkill.exe /T /F /PID $api.Id 2>&1 | Out-Null }
    Get-CimInstance Win32_Process -Filter "Name = 'msedge.exe'" | Where-Object { $_.CommandLine -like "*$WorkDir*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Seconds 2
    & $psql -w -h $PgHost -p $PgPort -U $PgUser -d postgres -c "DROP DATABASE IF EXISTS $databaseName WITH (FORCE)" | Out-Null
    Remove-Item -Recurse -Force $WorkDir -ErrorAction SilentlyContinue
}
