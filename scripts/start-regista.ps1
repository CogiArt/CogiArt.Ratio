# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Starts Regista locally on http://127.0.0.1:5100: builds the UI if wwwroot is missing, starts the API in the background and waits
until GET /api/session answers. Writes the API process id to scripts/.regista.pid for stop-regista.ps1; a pid file that names no
running Regista API (regista-api.ps1) counts as stale and does not stop the start. Regista uses the local speech service
Klacks.Stt for the microphone but starts none (one Stt per PC, started by its own owner, e.g. Pennino's or Distill's script or the
installed service): the script reads Speech:LocalSttUrl like the API (appsettings.json, appsettings.<environment>.json, then the
environment variable Speech__LocalSttUrl; the bearer key is Speech__ApiKey, a secret file or the environment, never printed) and only
warns when nothing answers on its /health. A speech problem never stops the start.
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

function Get-RegistaSttUrl {
    $value = $null
    foreach ($name in @('appsettings.json', "appsettings.$environment.json")) {
        $file = Join-Path $apiDir $name
        if (-not (Test-Path $file)) { continue }
        $json = Get-Content $file -Raw | ConvertFrom-Json -AsHashtable
        if ($json.ContainsKey('Speech') -and $json.Speech -is [hashtable] -and $json.Speech.ContainsKey('LocalSttUrl')) {
            $value = [string]$json.Speech.LocalSttUrl
        }
    }
    $variables = [Environment]::GetEnvironmentVariables()
    if ($variables.Contains('Speech__LocalSttUrl')) { $value = [string]$variables['Speech__LocalSttUrl'] }
    if ([string]::IsNullOrWhiteSpace($value)) { return $null }
    return $value.Trim()
}

function Test-RegistaStt {
    $sttUrl = Get-RegistaSttUrl
    if (-not $sttUrl) { Write-Warning 'No Speech:LocalSttUrl is set: Regista runs without a local speech service.'; return }
    try {
        if ((Invoke-WebRequest -Uri ($sttUrl.TrimEnd('/') + '/health') -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { return }
    } catch { }
    Write-Warning "Klacks.Stt does not answer on ${sttUrl}: the microphone of Regista will not work until it runs (Regista starts none)."
}
Test-RegistaStt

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
