# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Shared by start-regista.ps1 and stop-regista.ps1 (dot-sourced): the pid file of the Regista API and the identity check of the process
it names. A process id may be reused by Windows after a restart or a crash, so the id alone is never trusted: only a dotnet process
whose command line names Klacks.Regista.Api counts as Regista's own. Any other content of the pid file is stale and the file is
deleted.
#>

$RegistaApiPidFile = Join-Path $PSScriptRoot '.regista.pid'
$RegistaApiProcessName = 'dotnet.exe'
$RegistaApiMarker = 'Klacks.Regista.Api'

function Get-RegistaApiOwnProcess {
    if (-not (Test-Path $RegistaApiPidFile)) { return $null }
    $processId = 0
    $process = $null
    if ([int]::TryParse("$(Get-Content $RegistaApiPidFile -Raw)".Trim(), [ref]$processId) -and $processId -gt 0) {
        $process = Get-CimInstance Win32_Process -Filter "ProcessId = $processId" -ErrorAction SilentlyContinue
    }
    if ($process -and $process.Name -eq $RegistaApiProcessName -and $process.CommandLine -and
        $process.CommandLine.IndexOf($RegistaApiMarker, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        return $process
    }
    Remove-Item $RegistaApiPidFile -ErrorAction SilentlyContinue
    Write-Host 'Removed a stale Regista pid file (the process id belongs to no Regista API).'
    return $null
}
