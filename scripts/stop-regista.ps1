# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Stops the Regista API started by start-regista.ps1, using only the process id in scripts/.regista.pid and its children. The pid is
accepted only when it still names a dotnet process running Klacks.Regista.Api (regista-api.ps1); otherwise the stale pid file is
deleted and nothing is stopped. No other app (Pennino, Distill, Klacks.Stt) is ever touched.
#>
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'regista-api.ps1')
if (-not (Test-Path $RegistaApiPidFile)) {
    Write-Host 'Regista is not running (no PID file).'
    exit 0
}
$process = Get-RegistaApiOwnProcess
if (-not $process) {
    Write-Host 'Regista is not running (the PID file named no Regista API); nothing was stopped.'
    exit 0
}
$processId = $process.ProcessId
$children = Get-CimInstance Win32_Process -Filter "ParentProcessId = $processId" -ErrorAction SilentlyContinue |
    Where-Object { $_.CreationDate -ge $process.CreationDate }
foreach ($child in $children) { Stop-Process -Id $child.ProcessId -Force -ErrorAction SilentlyContinue }
Stop-Process -Id $processId -Force -ErrorAction SilentlyContinue
Remove-Item $RegistaApiPidFile -ErrorAction SilentlyContinue
Write-Host "Regista stopped (PID $processId)."
