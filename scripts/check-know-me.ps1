# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Checks the two model instructions behind «About me» (AboutMeModelTexts, MemoryTexts) with invented conversations.
Without -Run nothing is called: it checks the conversations and prints the number of calls and a rough amount of text.
With -Run it asks the real model, which costs money. Provider, key and model come from the environment only:
RATIO_GOLDEN_PROVIDER (a preset id such as deepseek), RATIO_GOLDEN_API_KEY and RATIO_GOLDEN_MODEL. The key is never printed or stored.
.PARAMETER Run
Asks the real model.
#>
param([switch]$Run)

$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path $PSScriptRoot -Parent) 'CogiArt.Ratio.Tests'
$switchName = 'RATIO_KNOW_ME_RUN'
$needed = 'RATIO_GOLDEN_PROVIDER', 'RATIO_GOLDEN_API_KEY', 'RATIO_GOLDEN_MODEL'
$before = [Environment]::GetEnvironmentVariable($switchName)

if ($Run) {
    $missing = @($needed | Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) })
    if ($missing.Count -gt 0) {
        Write-Host "Nothing was called. Not set: $($missing -join ', ')"
        exit 1
    }
}

$filter = if ($Run) { 'FullyQualifiedName~KnowMeModelTests' } else { 'FullyQualifiedName~KnowMeCaseTests' }
try {
    [Environment]::SetEnvironmentVariable($switchName, $(if ($Run) { 'yes' } else { $null }))
    $output = & dotnet test $project -m:1 --nologo --filter $filter --logger 'console;verbosity=detailed' 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
}
finally {
    [Environment]::SetEnvironmentVariable($switchName, $before)
}

# The console logger prints the lines of a test twice, as they come and again with its result: the second block is left out.
$lines = @($output | ForEach-Object { $_.Trim() } | Where-Object { $_ -like 'KNOW-ME*' })
$again = if ($lines.Count -gt 1) { [array]::IndexOf($lines, $lines[0], 1) } else { -1 }
if ($again -gt 0) { $lines = $lines[0..($again - 1)] }
$lines | ForEach-Object { Write-Host ($_ -replace '^KNOW-ME ', '') }
if ($code -ne 0) {
    Write-Host 'The check did not finish:'
    $output | Where-Object { $_ -match 'error (CS|MSB|NU)|could not be set up|Shouldly' } | Select-Object -First 10 | ForEach-Object { Write-Host $_ }
}
exit $code
