# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

<#
.SYNOPSIS
Checks of start-ratio.ps1 (dot-sourced): whether the Node.js on PATH fits the UI (engines.node of its package.json), installing the
UI packages, and naming the database reason of a failed start.
The packages are installed again after a Node.js change only when this script installed them: it notes the Node.js version in a file
inside node_modules. A node_modules without that file, or one that is a junction or link, is never touched, and deleting never goes
through a junction or link. Messages about the database carry no password and no connection string.
#>

$NodeVersionStampName = '.cogiart-node-version'
$IncompleteInstallStamp = 'incomplete'
$PostgreSqlDefaultPort = 5432

function Get-NodeRequirement {
    param([string]$PackageFile)
    return [string](Get-Content -LiteralPath $PackageFile -Raw | ConvertFrom-Json).engines.node
}

function Get-NodeVersion {
    $node = Get-Command node -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $node) { return $null }
    return "$(& $node.Source --version)".Trim().TrimStart('v')
}

function Test-NodeVersion {
    param([string]$Version, [string]$Requirement)
    $found = $null
    if (-not [version]::TryParse(($Version -split '-')[0], [ref]$found)) { return $false }
    foreach ($range in $Requirement -split '\|\|') {
        if ($range.Trim() -notmatch '^\^(\d+\.\d+\.\d+)$') { throw "Unsupported engines.node range: $range" }
        $minimum = [version]$Matches[1]
        if ($found.Major -eq $minimum.Major -and $found -ge $minimum) { return $true }
    }
    return $false
}

function Get-NodeProblem {
    param([string]$Requirement)
    $version = Get-NodeVersion
    if ($version -and (Test-NodeVersion -Version $version -Requirement $Requirement)) { return $null }
    $found = if ($version) { "found $version" } else { 'none was found on PATH' }
    $wanted = ($Requirement -split '\|\|' | ForEach-Object { $_.Trim().TrimStart('^') }) -join ' or '
    return "Node.js $wanted (or a newer release of the same major version) is needed, $found. Install Node.js 24 from https://nodejs.org or put it first on PATH, then start again."
}

function Test-LinkedDirectory {
    param([string]$Path)
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    return [bool]($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint))
}

function Remove-DirectoryWithoutFollowing {
    param([string]$Path)
    $entries = Get-ChildItem -LiteralPath $Path -Force | Sort-Object { $_.Name -eq $NodeVersionStampName }
    foreach ($entry in $entries) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            $entry.Delete()
        } elseif ($entry.PSIsContainer) {
            Remove-DirectoryWithoutFollowing $entry.FullName
        } else {
            Remove-Item -LiteralPath $entry.FullName -Force
        }
    }
    [IO.Directory]::Delete($Path)
}

function Test-OwnPackages {
    param([string]$Directory)
    $modules = Join-Path $Directory 'node_modules'
    return (-not (Test-LinkedDirectory $modules)) -and (Test-Path -LiteralPath (Join-Path $modules $NodeVersionStampName))
}

function Install-Packages {
    param([string]$Directory)
    $modules = Join-Path $Directory 'node_modules'
    $stamp = Join-Path $modules $NodeVersionStampName
    $version = Get-NodeVersion
    if (Test-Path -LiteralPath $modules) {
        if (-not (Test-OwnPackages $Directory)) { return }
        if ("$(Get-Content -LiteralPath $stamp -Raw)".Trim() -eq $version) { return }
        Write-Host "Installing the packages again: $modules was installed with another Node.js or not completely."
        Remove-DirectoryWithoutFollowing $modules
    }
    $installed = $false
    Push-Location $Directory
    try {
        npm ci | Out-Host
        $installed = $LASTEXITCODE -eq 0
    } finally {
        Pop-Location
        if ((Test-Path -LiteralPath $modules) -and -not (Test-LinkedDirectory $modules)) {
            Set-Content -LiteralPath $stamp -Value $(if ($installed) { $version } else { $IncompleteInstallStamp })
        }
    }
    if (-not $installed) { throw "npm ci failed in $Directory" }
}

function Test-LocalPort {
    param([int]$Port)
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        return $client.ConnectAsync('127.0.0.1', $Port).Wait(1000)
    } catch {
        return $false
    } finally {
        $client.Dispose()
    }
}

function Get-DatabaseProblem {
    param([string[]]$LogPath, [int[]]$OtherPorts = $PostgreSqlDefaultPort)
    $text = ($LogPath | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-Content -LiteralPath $_ -Raw }) -join "`n"
    if ($text -match '\b28P01\b|\b28000\b|password authentication failed|No password has been provided') {
        return 'the database refused the sign-in (wrong user name or password)'
    }
    if ($text -match 'Failed to connect to (\S+):(\d+)') {
        $hostName = $Matches[1]
        $port = [int]$Matches[2]
        if ($hostName -match '^(127\.|\[?::1|localhost)') {
            $other = $OtherPorts | Where-Object { $_ -ne $port -and (Test-LocalPort $_) } | Select-Object -First 1
            if ($other) { return "the database is set to the wrong port: nothing answers on port $port, but something listens on port $other" }
        }
        return "the database is not reachable on port $port (is PostgreSQL running, and on this port?)"
    }
    if ($text -match 'Received unexpected backend message|Npgsql\.NpgsqlException[^\r\n]*(Exception while (reading|writing)|The operation has timed out)') {
        return 'the database port does not answer like PostgreSQL (wrong port?)'
    }
    return $null
}

function Get-StartFailure {
    param([string]$App, [string]$LogFile, [string]$Otherwise)
    $errorLog = "$LogFile.err"
    $problem = Get-DatabaseProblem -LogPath $errorLog, $LogFile
    if ($problem) { return "$App did not start: $problem. Details: $errorLog" }
    return "$Otherwise, see $LogFile and $errorLog"
}
