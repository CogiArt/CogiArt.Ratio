# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Shared by start-ratio.ps1 and stop-ratio.ps1 (dot-sourced): the pid file of the Ratio API and the identity check of the process
it names. A process id may be reused by Windows after a restart or a crash, so the id alone is never trusted: only a dotnet process
whose command line names CogiArt.Ratio.Api counts as Ratio's own. Any other content of the pid file is stale and the file is
deleted.
#>

$RatioApiPidFile = Join-Path $PSScriptRoot '.ratio.pid'
$RatioApiProcessName = 'dotnet.exe'
$RatioApiMarker = 'CogiArt.Ratio.Api'

function Get-RatioApiOwnProcess {
    if (-not (Test-Path $RatioApiPidFile)) { return $null }
    $processId = 0
    $process = $null
    if ([int]::TryParse("$(Get-Content $RatioApiPidFile -Raw)".Trim(), [ref]$processId) -and $processId -gt 0) {
        $process = Get-CimInstance Win32_Process -Filter "ProcessId = $processId" -ErrorAction SilentlyContinue
    }
    if ($process -and $process.Name -eq $RatioApiProcessName -and $process.CommandLine -and
        $process.CommandLine.IndexOf($RatioApiMarker, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        return $process
    }
    Remove-Item $RatioApiPidFile -ErrorAction SilentlyContinue
    Write-Host 'Removed a stale Ratio pid file (the process id belongs to no Ratio API).'
    return $null
}
