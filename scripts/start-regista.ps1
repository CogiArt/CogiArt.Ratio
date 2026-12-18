# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Starts Regista locally on http://127.0.0.1:5100: builds the UI if wwwroot is missing, starts the API in the background and waits
until GET /api/session answers. Writes the API process id to scripts/.regista.pid for stop-regista.ps1; a pid file that names no
running Regista API (regista-api.ps1) counts as stale and does not stop the start. Regista needs no speech service and starts
none.
.PARAMETER RebuildUi
Build the UI even when wwwroot already exists.
.PARAMETER TimeoutSeconds
How long to wait for the API to answer.
#>
param(
    [switch]$RebuildUi,
    [int]$TimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$apiDir = Join-Path $root 'Klacks.Regista.Api'
$uiDir = Join-Path $root 'Klacks.Regista.Ui'
$wwwroot = Join-Path $apiDir 'wwwroot'
$logFile = Join-Path $root 'regista-api.log'
$url = 'http://127.0.0.1:5100'
$environment = 'Development'

. (Join-Path $PSScriptRoot 'regista-api.ps1')

$running = Get-RegistaApiOwnProcess
if ($running) {
    Write-Host "Regista already runs (PID $($running.ProcessId)) on $url"
    exit 0
}
try {
    if ((Invoke-WebRequest -Uri "$url/api/session" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) {
        Write-Host "A Regista already answers on $url (not started by this script, or its start still runs); starting none."
        exit 0
    }
} catch { }

if ($RebuildUi -or -not (Test-Path (Join-Path $wwwroot 'index.html'))) {
    Write-Host 'Building the UI...'
    Push-Location $uiDir
    try {
        if (-not (Test-Path 'node_modules')) { npm ci }
        npm run build
        if ($LASTEXITCODE -ne 0) { throw 'UI build failed' }
    } finally { Pop-Location }
}

$env:ASPNETCORE_ENVIRONMENT = $environment
$process = Start-Process -FilePath 'dotnet' -ArgumentList @('run', '--project', $apiDir, '--no-launch-profile') `
    -RedirectStandardOutput $logFile -RedirectStandardError "$logFile.err" -WindowStyle Hidden -PassThru
Set-Content -Path $RegistaApiPidFile -Value $process.Id

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    if ($process.HasExited) { throw "Regista stopped during start, see $logFile" }
    try {
        $response = Invoke-WebRequest -Uri "$url/api/session" -UseBasicParsing -TimeoutSec 3
        if ($response.StatusCode -eq 200) {
            Write-Host "Regista runs on $url (PID $($process.Id)), log: $logFile"
            exit 0
        }
    } catch { Start-Sleep -Seconds 2 }
}
throw "Regista did not answer within $TimeoutSeconds s, see $logFile"
