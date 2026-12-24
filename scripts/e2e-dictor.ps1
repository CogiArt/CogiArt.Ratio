# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7.0

<#
.SYNOPSIS
End-to-end test of Ratio against a real, throwaway Dictor. Builds Dictor (from -DictorRepo) and Ratio (this repository) into
-WorkRoot, starts a scripted fake model server (scripts/e2e/fake-llm-server.mjs, no real provider, no key), a Dictor and a Ratio on
their own loopback ports with their own databases (dictor_e2e_ratio, ratio_e2e) and data folders, connects them with the commands a setup
uses (dictor --app-token issue ratio | ratio --app-connection pair dictor), checks which tools run without asking, and runs five
scenarios: read, write with confirmation and job wait, names-last, cancel, wrong token. Once a run carries foreign text, a call
to Dictor waits for a reading card too: the script confirms exactly those it expects and checks their number. At the end it stops only the processes it
started, drops both databases and deletes -WorkRoot (unless -Keep). Never touches the owner's Dictor (5090, database dictor),
Klacks.Stt (5095) or Ratio (5100, database ratio).
.PARAMETER DictorRepo
Folder of the CogiArt.Dictor working copy to build (its submodule common/CogiArt.Common must be checked out). Default: the folder
CogiArt.Dictor beside the main working copy of this repository (also when the script runs from a git worktree).
.PARAMETER WorkRoot
Throwaway folder for build output, data roots, key rings and logs; deleted at the end unless -Keep.
.PARAMETER DictorPort
Loopback port of the throwaway Dictor.
.PARAMETER RatioPort
Loopback port of the throwaway Ratio.
.PARAMETER FakeModelPort
Loopback port of the fake model server.
.PARAMETER UnusedSpeechPort
A loopback port nothing listens on; the speech service address of the throwaway Dictor and Ratio points there.
.PARAMETER SkipBuild
Use the build output already in -WorkRoot.
.PARAMETER Keep
Keep -WorkRoot, the databases and the logs after the run (processes are stopped anyway).
.PARAMETER MinFreeMemoryGb
Wait before each build until this much memory is free.
.PARAMETER Psql
The psql program that creates and drops the two throwaway databases.
#>
param(
    [string]$DictorRepo,
    [string]$WorkRoot = (Join-Path ([IO.Path]::GetTempPath()) 'ratio-e2e-dictor'),
    [int]$DictorPort = 5193,
    [int]$RatioPort = 5194,
    [int]$FakeModelPort = 5196,
    [int]$UnusedSpeechPort = 5197,
    [switch]$SkipBuild,
    [switch]$Keep,
    [double]$MinFreeMemoryGb = 3,
    [string]$Psql = 'C:\PostgreSQL\19\bin\psql.exe'
)

$ErrorActionPreference = 'Stop'

$RatioRepo = Split-Path -Parent $PSScriptRoot
if (-not $DictorRepo) {
    $gitFolder = git -C $RatioRepo rev-parse --path-format=absolute --git-common-dir
    if ($LASTEXITCODE -ne 0) { throw "Cannot find the main working copy of $RatioRepo; pass -DictorRepo." }
    $DictorRepo = Join-Path (Split-Path -Parent (Split-Path -Parent $gitFolder)) 'CogiArt.Dictor'
}
$DictorDatabase = 'dictor_e2e_ratio'
$RatioDatabase = 'ratio_e2e'
$DatabaseHost = 'localhost'
$DatabasePort = 5434
$DatabaseUser = 'postgres'
$DatabasePassword = 'admin'
$OwnersOwnPorts = @(5090, 5095, 5100)
$DictorBase = "http://127.0.0.1:$DictorPort"
$RatioBase = "http://127.0.0.1:$RatioPort"
$FakeBase = "http://127.0.0.1:$FakeModelPort"
$OwnerPassword = 'e2e-owner-password-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
$RealName = 'Anna Einsetzwert'
$Placeholder = 'NAME-0001'
$Instruction = "Brief zum Termin mit $Placeholder."
$WritingModel = 'e2e-writer'
$OrchestrationModel = 'e2e-orchestrator'
$FakeProviderId = 'e2efake'
$ConnectionKey = 'dictor'
$JobWaitTimeoutSeconds = 90
$MemoryWaitMinutes = 10
$WorkRootMarker = '.ratio-e2e-workroot'
$OwnedProcessNames = @('node.exe', 'CogiArt.Dictor.Api.exe', 'CogiArt.Ratio.Api.exe', 'soffice.exe', 'soffice.bin')
$RunTimeoutSeconds = 150
$PartnerApp = 'ratio'
$DictorWaitSeconds = 15
$LongJobPolls = 2
$ReadingTools = @('get_draft', 'get_writing_result', 'list_drafts')
$WritingTools = @('create_draft', 'revise_draft')
$TokenPattern = 'dictor_mcp_[A-Za-z0-9_-]{20,}'

$script:OwnedProcesses = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
$script:Results = [System.Collections.Generic.List[object]]::new()

function Write-Step([string]$text) { Write-Host "== $text" -ForegroundColor Cyan }

function Add-Result([string]$scenario, [bool]$passed, [string]$detail) {
    $script:Results.Add([pscustomobject]@{ Scenario = $scenario; Result = $(if ($passed) { 'PASS' } else { 'FAIL' }); Detail = $detail })
    $color = if ($passed) { 'Green' } else { 'Red' }
    Write-Host ("   {0} {1}: {2}" -f $(if ($passed) { 'PASS' } else { 'FAIL' }), $scenario, $detail) -ForegroundColor $color
}

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "Assertion failed: $message" }
}

function Invoke-Psql([string]$sql) {
    $env:PGPASSWORD = $DatabasePassword
    try {
        $output = & $Psql -h $DatabaseHost -p $DatabasePort -U $DatabaseUser -w -d postgres -Atc $sql 2>&1
    } finally {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
    }
    if ($LASTEXITCODE -ne 0) { throw "psql failed: $output" }
    return $output
}

function Remove-E2eDatabase([string]$name) {
    if (@($DictorDatabase, $RatioDatabase) -notcontains $name) { throw "Refusing to drop '$name': not one of the e2e databases." }
    Invoke-Psql "DROP DATABASE IF EXISTS $name WITH (FORCE)" | Out-Null
}

function Wait-FreeMemory {
    $deadline = (Get-Date).AddMinutes($MemoryWaitMinutes)
    while ($true) {
        $freeGb = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
        if ($freeGb -ge $MinFreeMemoryGb) { return }
        if ((Get-Date) -gt $deadline) { throw ("Only {0:N1} GB free after {1} minutes; need {2} GB to build." -f $freeGb, $MemoryWaitMinutes, $MinFreeMemoryGb) }
        Write-Host ("   waiting for memory: {0:N1} GB free, need {1} GB" -f $freeGb, $MinFreeMemoryGb)
        Start-Sleep -Seconds 20
    }
}

function Test-PortInUse([int]$port) {
    return [bool](Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
}

function Start-Owned([string]$file, [string[]]$arguments, [string]$workingDirectory, [string]$log, [hashtable]$environment) {
    $saved = @{}
    foreach ($key in $environment.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key, $environment[$key])
    }
    try {
        $quoted = $arguments | ForEach-Object { '"' + ($_ -replace '"', '\"') + '"' }
        $process = Start-Process -FilePath $file -ArgumentList $quoted -WorkingDirectory $workingDirectory -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    } finally {
        foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
    }
    $script:OwnedProcesses.Add($process)
    return $process
}

function Stop-Owned {
    foreach ($process in $script:OwnedProcesses) {
        try {
            if (-not $process.HasExited) {
                $process.Kill($true)
                [void]$process.WaitForExit(15000)
            }
        } catch { Write-Host "   could not stop process $($process.Id): $_" }
    }

    foreach ($stray in Get-CimInstance Win32_Process -Filter "Name='soffice.exe' OR Name='soffice.bin'" -ErrorAction SilentlyContinue) {
        if (Test-OwnedCommandLine $stray) { Stop-Process -Id $stray.ProcessId -Force -ErrorAction SilentlyContinue }
    }
}

function Test-OwnedCommandLine($process) {
    $marker = $WorkRoot + '\'
    return ($process.CommandLine -and $process.CommandLine.IndexOf($marker, [StringComparison]::OrdinalIgnoreCase) -ge 0) -or
        ($process.ExecutablePath -and $process.ExecutablePath.StartsWith($marker, [StringComparison]::OrdinalIgnoreCase))
}

function Stop-LeftOverOwned {
    foreach ($left in Get-CimInstance Win32_Process -ErrorAction SilentlyContinue) {
        if ($left.ProcessId -ne $PID -and $OwnedProcessNames -contains $left.Name -and (Test-OwnedCommandLine $left)) {
            Write-Host "   stopping a process left over from an earlier run: $($left.Name) ($($left.ProcessId))"
            Stop-Process -Id $left.ProcessId -Force -ErrorAction SilentlyContinue
        }
    }
}

function Assert-SafeWorkRoot([string]$path) {
    $segments = $path.TrimEnd('\').Split('\', [StringSplitOptions]::RemoveEmptyEntries)
    if ($segments.Count -lt 3) { throw "The work root '$path' is too close to the drive root." }
    $protected = @($RatioRepo, $DictorRepo, $env:LOCALAPPDATA, $env:USERPROFILE, $env:TEMP) | Where-Object { $_ } |
        ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') + '\' }
    foreach ($folder in $protected) {
        if ($folder.StartsWith($path.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw "The work root '$path' contains $folder." }
    }
    if ((Test-Path $path) -and (Get-ChildItem $path -Force | Select-Object -First 1) -and -not (Test-Path (Join-Path $path $WorkRootMarker))) {
        throw "The work root '$path' exists, is not empty and was not made by this script (no $WorkRootMarker)."
    }
}

function Wait-Http([string]$url, [System.Diagnostics.Process]$process, [int]$timeoutSeconds = 120) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($process.HasExited) { throw "Process for $url exited with code $($process.ExitCode); see the logs in $WorkRoot\logs" }
        try {
            if ((Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { return }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    throw "$url did not answer within $timeoutSeconds s"
}

function New-AppClient([string]$base, [string]$guardHeader) {
    return [pscustomobject]@{
        Base = $base
        Session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
        Headers = @{ $guardHeader = '1'; 'Origin' = $base }
    }
}

function Invoke-App($client, [string]$method, [string]$path, $body = $null, [int]$timeoutSeconds = 100) {
    $parameters = @{
        Uri = $client.Base + $path
        Method = $method
        WebSession = $client.Session
        Headers = $client.Headers
        SkipHttpErrorCheck = $true
        TimeoutSec = $timeoutSeconds
        UseBasicParsing = $true
    }
    if ($null -ne $body) {
        $parameters.Body = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 20 -Compress))
        $parameters.ContentType = 'application/json; charset=utf-8'
    }
    $response = Invoke-WebRequest @parameters
    $json = $null
    $content = $response.Content -is [byte[]] ? [System.Text.Encoding]::UTF8.GetString($response.Content) : [string]$response.Content
    if ($content) {
        try { $json = $content | ConvertFrom-Json -Depth 50 } catch { $json = $null }
    }
    return [pscustomobject]@{ Status = [int]$response.StatusCode; Json = $json; Raw = $content }
}

function Invoke-AppOk($client, [string]$method, [string]$path, $body = $null, [int[]]$expected = @(200, 201, 204)) {
    $answer = Invoke-App $client $method $path $body
    if ($expected -notcontains $answer.Status) { throw "$method $path answered $($answer.Status): $($answer.Raw)" }
    return $answer
}

function Invoke-Fake([string]$method, [string]$path, $body = $null) {
    $parameters = @{ Uri = $FakeBase + $path; Method = $method; UseBasicParsing = $true; TimeoutSec = 10; Headers = @{ 'X-E2E-Control' = '1' } }
    if ($null -ne $body) {
        $parameters.Body = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 20 -Compress))
        $parameters.ContentType = 'application/json; charset=utf-8'
    }
    return (Invoke-WebRequest @parameters).Content | ConvertFrom-Json -Depth 50
}

function Set-Script([object[]]$steps) {
    Invoke-Fake POST '/__control/clear' | Out-Null
    Invoke-Fake POST '/__control/orchestration' @{ steps = $steps } | Out-Null
}

function Get-FakeRequests([string]$lane, [int]$after = 0) {
    return @(Invoke-Fake GET "/__control/requests?lane=$lane&after=$after")
}

function Get-FakeRecorded { return [int](Invoke-Fake GET '/__control/state').recorded }

function Get-LastUserText($request) {
    $user = @($request.body.messages | Where-Object { $_.role -eq 'user' })
    if ($user.Count -eq 0) { return '' }
    $content = $user[-1].content
    if ($content -is [string]) { return $content }
    return (($content | ForEach-Object { $_.text }) -join "`n")
}

function Set-FakeModel($client, [string]$taskKey, [string]$modelId) {
    $providers = Invoke-AppOk $client GET '/api/llm/providers'
    if (-not (@($providers.Json) | Where-Object { $_.providerId -eq $FakeProviderId })) {
        Invoke-AppOk $client POST '/api/llm/providers' @{
            providerId = $FakeProviderId; providerName = 'E2E fake'; requiresApiKey = $false
            baseUrl = "$FakeBase/v1/"; isEnabled = $true; priority = 1
        } | Out-Null
    }
    $added = Invoke-App $client POST '/api/llm/models' @{ modelId = $modelId; modelName = $modelId; apiModelId = $modelId; providerId = $FakeProviderId }
    if (@(200, 201, 204) -notcontains $added.Status) { throw "Adding model $modelId answered $($added.Status): $($added.Raw)" }
    Invoke-AppOk $client PUT "/api/llm/models/$modelId/enabled" @{ isEnabled = $true; enabled = $true } | Out-Null
    Invoke-AppOk $client PUT "/api/llm/tasks/$taskKey" @{ modelId = $modelId } | Out-Null
}

function Wait-Run($ratio, [string]$runId, [string[]]$until = @('Answered', 'Stopped', 'AwaitingConfirmation'), [int]$timeoutSeconds = $RunTimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $view = (Invoke-AppOk $ratio GET "/api/runs/$runId").Json
        if ($until -contains $view.status) { return $view }
        Start-Sleep -Milliseconds 500
    }
    throw "Run $runId did not reach $($until -join '/') within $timeoutSeconds s"
}

$script:ReadCards = 0

# Confirms only the reading card that the rule "foreign content and a connection that can pass things on" asks for.
function Approve-Reading($ratio, $view, [string]$tool) {
    Assert-That ($view.status -eq 'AwaitingConfirmation') "a reading card for $tool is shown (status $($view.status))"
    Assert-That (@($view.pending).Count -eq 1) "exactly one card waits ($(@($view.pending).Count))"
    $card = @($view.pending)[0]
    Assert-That ($card.toolName -eq $tool -and $card.connectionName -eq 'Dictor') "the card is for $tool of Dictor ($($card.toolName), $($card.connectionName))"
    Assert-That ($card.reason -eq 'ForeignContentOutward' -and $card.reads -eq $true) "the card says why ($($card.reason), reads=$($card.reads))"
    Invoke-AppOk $ratio POST "/api/runs/$($view.id)/confirmations/$($card.id)" @{ decision = 'Approve' } | Out-Null
    $script:ReadCards++
    return (Wait-Run $ratio $view.id)
}

function Start-Run($ratio, [string]$message) {
    return (Invoke-AppOk $ratio POST '/api/runs' @{ message = $message }).Json
}

function Get-DictorOrders($dictor) {
    return @((Invoke-AppOk $dictor GET '/api/orders').Json)
}

function Wait-DictorOrderCount($dictor, [int]$count, [int]$timeoutSeconds = $JobWaitTimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $orders = Get-DictorOrders $dictor
        if ($orders.Count -ge $count) { return $orders }
        Start-Sleep -Seconds 1
    }
    throw "Dictor did not reach $count orders within $timeoutSeconds s"
}

function Get-RatioAudit($ratio) {
    return (Invoke-AppOk $ratio GET '/api/mcp-client/audit').Json
}

# Runs the pipe of a setup: the token goes from one program into the other and never reaches this script.
function Connect-BySetup([hashtable]$dictorEnvironment, [hashtable]$ratioEnvironment) {
    $both = $dictorEnvironment + $ratioEnvironment
    $saved = @{}
    foreach ($key in $both.Keys) { $saved[$key] = [Environment]::GetEnvironmentVariable($key) }
    $script = Join-Path $WorkRoot 'pair.cmd'
    Set-Content $script -Encoding ascii -Value @(
        '@echo off',
        "(cd /d `"$dictorBin`"&& set ConnectionStrings__Default=%E2E_DICTOR_DB%&& `"$(Join-Path $dictorBin 'CogiArt.Dictor.Api.exe')`" --app-token issue $PartnerApp) | (cd /d `"$ratioBin`"&& set ConnectionStrings__Default=%E2E_RATIO_DB%&& `"$(Join-Path $ratioBin 'CogiArt.Ratio.Api.exe')`" --app-connection pair $ConnectionKey $DictorBase/mcp)")
    try {
        foreach ($key in $both.Keys) { [Environment]::SetEnvironmentVariable($key, $both[$key]) }
        $output = & cmd.exe /d /c $script 2>&1 | Out-String
        $code = $LASTEXITCODE
    } finally {
        foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
    }
    Assert-That ($output -notmatch $TokenPattern) 'the pairing shows no token'
    Assert-That ($code -eq 0) "the pairing succeeded ($code): $output"
    Write-Host "   $($output.Trim())"
}

function Wait-AuditedTool($ratio, [string]$tool, [int]$previousCount, [int]$timeoutSeconds = 60) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $count = Get-AuditCount $ratio $tool
        if ($count -gt $previousCount) { return $count }
        Start-Sleep -Milliseconds 500
    }
    throw "Ratio's audit shows no new $tool call within $timeoutSeconds s"
}

function Get-AuditCount($ratio, [string]$tool) {
    $audit = Get-RatioAudit $ratio
    $entries = if ($audit.PSObject.Properties['entries']) { @($audit.entries) } elseif ($audit.PSObject.Properties['items']) { @($audit.items) } else { @($audit) }
    return @($entries | Where-Object { ($_ | ConvertTo-Json -Depth 5 -Compress) -match "`"$tool`"" }).Count
}

function Start-Confirm($ratio, [string]$runId, [string]$pendingId) {
    $cookies = $ratio.Session.Cookies.GetCookies([uri]$ratio.Base)
    $cookieHeader = ($cookies | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join '; '
    return Start-ThreadJob -ArgumentList $ratio.Base, $runId, $pendingId, $cookieHeader -ScriptBlock {
        param($base, $runId, $pendingId, $cookieHeader)
        $headers = @{ 'X-Ratio-Request' = '1'; 'Origin' = $base; 'Cookie' = $cookieHeader }
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        $response = Invoke-WebRequest -Uri "$base/api/runs/$runId/confirmations/$pendingId" -Method POST -Headers $headers `
            -Body '{"decision":"Approve"}' -ContentType 'application/json' -SkipHttpErrorCheck -UseBasicParsing -TimeoutSec 120
        [pscustomobject]@{ Status = [int]$response.StatusCode; Raw = [string]$response.Content; Seconds = $watch.Elapsed.TotalSeconds }
    }
}

function Confirm-Pending($ratio, $view) {
    $pending = @($view.pending)[0]
    $job = Start-Confirm $ratio $view.id $pending.id
    $answer = $job | Wait-Job -Timeout 120 | Receive-Job
    Remove-Job $job -Force
    Assert-That ($answer.Status -eq 200) "confirmation answered $($answer.Status): $($answer.Raw)"
    return $answer
}

Write-Step 'Preflight'
$DictorRepo = [IO.Path]::GetFullPath($DictorRepo)
$WorkRoot = [IO.Path]::GetFullPath($WorkRoot).TrimEnd('\')
Assert-SafeWorkRoot $WorkRoot
if (Test-Path (Join-Path $WorkRoot $WorkRootMarker)) { Stop-LeftOverOwned }
foreach ($port in @($DictorPort, $RatioPort, $FakeModelPort, $UnusedSpeechPort)) {
    if ($OwnersOwnPorts -contains $port) { throw "Port $port belongs to the owner's own apps; choose another." }
    if (Test-PortInUse $port) { throw "Port $port is in use; choose another." }
}
foreach ($tool in @('dotnet', 'node')) { if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is missing" } }
if (-not (Test-Path $Psql)) { throw "psql not found at $Psql" }
if (-not (Test-Path (Join-Path $DictorRepo 'CogiArt.Dictor.Api\CogiArt.Dictor.Api.csproj'))) { throw "No Dictor at $DictorRepo" }
$dictorArtifacts = Join-Path $WorkRoot 'dictor-artifacts'
$ratioArtifacts = Join-Path $WorkRoot 'ratio-artifacts'
$dictorBin = Join-Path $dictorArtifacts 'bin\CogiArt.Dictor.Api\debug'
$ratioBin = Join-Path $ratioArtifacts 'bin\CogiArt.Ratio.Api\debug'
if ($SkipBuild -and -not ((Test-Path (Join-Path $dictorBin 'CogiArt.Dictor.Api.exe')) -and (Test-Path (Join-Path $ratioBin 'CogiArt.Ratio.Api.exe')))) {
    throw "-SkipBuild needs an earlier build in $WorkRoot (run once without -SkipBuild and with -Keep)."
}
$logs = Join-Path $WorkRoot 'logs'
$dictorData = Join-Path $WorkRoot 'dictor-data'
$ratioData = Join-Path $WorkRoot 'ratio-data'
New-Item -ItemType Directory -Force $logs, $dictorData, $ratioData | Out-Null
Set-Content (Join-Path $WorkRoot $WorkRootMarker) 'Work root of scripts/e2e-dictor.ps1 (CogiArt.Ratio); deleted at the end of a run.'
Get-ChildItem $logs -File | Remove-Item -Force
$ownersSecret = Join-Path $env:LOCALAPPDATA 'CogiArt.Dictor\instance-secret'
$ownersSecretBefore = if (Test-Path $ownersSecret) { (Get-FileHash $ownersSecret).Hash } else { $null }
function Get-Origin([string]$repo) {
    $commit = git -C $repo rev-parse --short HEAD
    $changed = @(git -C $repo status --porcelain --untracked-files=no).Count
    if ($changed -gt 0) { return "$commit + $changed changed files" } else { return $commit }
}
Write-Host "   Dictor $(Get-Origin $DictorRepo), Ratio $(Get-Origin $RatioRepo), work root $WorkRoot"

try {
    Remove-E2eDatabase $DictorDatabase
    Remove-E2eDatabase $RatioDatabase

    if (-not $SkipBuild) {
        Write-Step 'Build Dictor'
        Wait-FreeMemory
        dotnet build (Join-Path $DictorRepo 'CogiArt.Dictor.Api\CogiArt.Dictor.Api.csproj') -m:1 -c Debug --artifacts-path $dictorArtifacts -nologo -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Dictor build failed' }
        Write-Step 'Build Ratio'
        Wait-FreeMemory
        dotnet build (Join-Path $RatioRepo 'CogiArt.Ratio.Api\CogiArt.Ratio.Api.csproj') -m:1 -c Debug --artifacts-path $ratioArtifacts -nologo -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Ratio build failed' }
    }

    Write-Step 'Start fake model, Dictor, Ratio'
    $fake = Start-Owned 'node' @((Join-Path $PSScriptRoot 'e2e\fake-llm-server.mjs'), "$FakeModelPort", "--work-root=$WorkRoot\fake") $WorkRoot (Join-Path $logs 'fake-model.log') @{}
    Wait-Http "$FakeBase/v1/models" $fake 30

    $quietDatabaseLog = '--Logging:LogLevel:Microsoft.EntityFrameworkCore=Warning'
    $dictorTemp = Join-Path $WorkRoot 'dictor-temp'
    New-Item -ItemType Directory -Force $dictorTemp | Out-Null
    $environment = @{ ASPNETCORE_ENVIRONMENT = 'E2E'; DOTNET_ENVIRONMENT = 'E2E' }
    $dictorEnvironment = $environment + @{ TEMP = $dictorTemp; TMP = $dictorTemp }
    $dictorConnection = "Host=$DatabaseHost;Port=$DatabasePort;Database=$DictorDatabase;Username=$DatabaseUser;Password=$DatabasePassword"
    $dictor = Start-Owned (Join-Path $dictorBin 'CogiArt.Dictor.Api.exe') @(
        "--urls=$DictorBase", "--ConnectionStrings:Default=$dictorConnection", "--Dictor:DataRoot=$dictorData",
        "--Speech:LocalSttUrl=http://127.0.0.1:$UnusedSpeechPort/", "--Preview:ProfilePath=$(Join-Path $dictorData 'lo-profile')",
        $quietDatabaseLog
    ) $dictorBin (Join-Path $logs 'dictor.log') $dictorEnvironment
    Wait-Http "$DictorBase/api/session" $dictor

    $ratioConnection = "Host=$DatabaseHost;Port=$DatabasePort;Database=$RatioDatabase;Username=$DatabaseUser;Password=$DatabasePassword"
    $ratio = Start-Owned (Join-Path $ratioBin 'CogiArt.Ratio.Api.exe') @(
        "--urls=$RatioBase", "--ConnectionStrings:Default=$ratioConnection", "--Ratio:DataRoot=$ratioData",
        "--Speech:LocalSttUrl=http://127.0.0.1:$UnusedSpeechPort/", $quietDatabaseLog
    ) $ratioBin (Join-Path $logs 'ratio.log') $environment
    Wait-Http "$RatioBase/api/session" $ratio

    Assert-That (Test-Path (Join-Path $dictorData 'instance-secret')) 'the throwaway Dictor wrote its instance secret into the work root'
    $ownersSecretAfter = if (Test-Path $ownersSecret) { (Get-FileHash $ownersSecret).Hash } else { $null }
    Assert-That ($ownersSecretBefore -eq $ownersSecretAfter) "the owner's Dictor instance secret is untouched"

    Write-Step 'Set up both apps'
    $dictorClient = New-AppClient $DictorBase 'X-Dictor-Request'
    $ratioClient = New-AppClient $RatioBase 'X-Ratio-Request'
    Invoke-AppOk $dictorClient POST '/api/session/setup' @{ password = $OwnerPassword } | Out-Null
    Invoke-AppOk $ratioClient POST '/api/session/setup' @{ password = $OwnerPassword } | Out-Null
    Set-FakeModel $dictorClient 'writing' $WritingModel
    Set-FakeModel $ratioClient 'orchestration' $OrchestrationModel

    Write-Step 'Connect as a setup does'
    Connect-BySetup @{ E2E_DICTOR_DB = $dictorConnection; Dictor__DataRoot = $dictorData } @{
        E2E_RATIO_DB = $ratioConnection; Ratio__DataRoot = $ratioData; ASPNETCORE_ENVIRONMENT = 'E2E'; DOTNET_ENVIRONMENT = 'E2E' }
    $token = @((Invoke-AppOk $dictorClient GET '/api/mcp/tokens').Json)[0]
    $connection = @((Invoke-AppOk $ratioClient GET '/api/mcp-client/connections').Json)[0]
    $tools = @((Invoke-AppOk $ratioClient GET "/api/mcp-client/connections/$($connection.id)/tools").Json)
    Write-Host "   tools: $(($tools | ForEach-Object { "$($_.name)=$($_.policy)" }) -join ', ')"
    $allowed = @($tools | Where-Object { $_.policy -eq 'Allowed' } | ForEach-Object { $_.name } | Sort-Object)
    $asking = @($tools | Where-Object { $_.policy -eq 'Confirm' } | ForEach-Object { $_.name } | Sort-Object)
    Assert-That (($allowed -join ',') -eq ($ReadingTools -join ',')) "only the reading tools run without asking ($($allowed -join ','))"
    Assert-That (($asking -join ',') -eq ($WritingTools -join ',')) "the writing tools ask ($($asking -join ','))"
    Add-Result '0 connect' $true "paired by the commands of a setup; without asking: $($allowed -join ', '); asking each time: $($asking -join ', ')"

    Write-Step 'Scenario 2: write (card, confirm, Dictor job, job wait by Ratio)'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-DictorOrders $dictorClient).Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-WRITE-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $ratioClient 'E2E write: create a draft'
        $view = Wait-Run $ratioClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $card = @($view.pending)[0]
        Assert-That ($card.toolName -eq 'create_draft') "the card is for create_draft ($($card.toolName))"
        Assert-That ($card.arguments -match [regex]::Escape($Placeholder)) 'the card shows the stored arguments'
        Assert-That ((Get-DictorOrders $dictorClient).Count -eq $before) 'nothing reached Dictor before the click'
        $waitsBefore = Get-AuditCount $ratioClient 'get_writing_result'
        $confirm = Start-Confirm $ratioClient $view.id $card.id
        $clicked = [System.Diagnostics.Stopwatch]::StartNew()
        $waitsSeen = Wait-AuditedTool $ratioClient 'get_writing_result' ($waitsBefore + $LongJobPolls - 1) 120
        $heldSeconds = $clicked.Elapsed.TotalSeconds
        Assert-That ($heldSeconds -gt $LongJobPolls * $DictorWaitSeconds) "the order takes longer than Dictor waits itself ($([int]$heldSeconds) s)"
        Assert-That ((Invoke-AppOk $ratioClient GET "/api/runs/$($run.id)").Json.status -eq 'Working') 'Ratio still waits for the job, without a card'
        Invoke-Fake POST '/__control/release' | Out-Null
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        Assert-That ($confirmAnswer.Status -eq 200) "confirmation answered $($confirmAnswer.Status): $($confirmAnswer.Raw)"
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped')
        Assert-That ($view.status -eq 'Answered') "run answered (status $($view.status), stop $($view.stopReason))"
        Assert-That ((@($view.messages)[-1]).text -eq 'E2E-WRITE-DONE') 'the final answer is the model text'
        $orchestration = Get-FakeRequests 'orchestration' $mark
        $final = Get-LastUserText $orchestration[-1]
        Assert-That ($final -match '"turn"' -or $final -match 'orderId') 'the model got the finished writing result'
        Assert-That ($final -notmatch '\\"status\\":\\"working\\"|"status":"working"') 'the model never saw the working answer'
        $orders = Wait-DictorOrderCount $dictorClient ($before + 1)
        $script:WriteOrderId = $orders[0].id
        Add-Result '2 write' $true ("card, confirm (the confirm request, i.e. create_draft until Dictor answered 'working', took {0:N1} s of Ratio's 30 s call deadline), the model of Dictor held for {2:N0} s, Ratio waited itself with {3} calls of get_writing_result and no further card, final result to the model, order {1} in Dictor" -f $confirmAnswer.Seconds, $script:WriteOrderId, $heldSeconds, ((Get-AuditCount $ratioClient 'get_writing_result') - $waitsBefore))
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '2 write' $false "$_"
    }

    Write-Step 'Scenario 1: read (list_drafts)'
    try {
        Set-Script @(@{ tool = 'list_drafts'; arguments = @{ state = 'all' } }, @{ text = 'E2E-LIST-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $ratioClient 'E2E read: list my drafts'
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation')
        $view = Approve-Reading $ratioClient $view 'list_drafts'
        Assert-That ($view.status -eq 'Answered') "run answered after the reading card (status $($view.status), stop $($view.stopReason))"
        $orchestration = Get-FakeRequests 'orchestration' $mark
        Assert-That ($orchestration.Count -eq 2) "two model rounds ($($orchestration.Count))"
        $seen = Get-LastUserText $orchestration[1]
        Assert-That ($seen -match 'list_drafts') 'the second round carries the list_drafts result'
        if ($script:WriteOrderId) { Assert-That ($seen -match [regex]::Escape($script:WriteOrderId)) 'the result names the order from scenario 2' }
        Assert-That ($seen -match 'untrusted') 'the result is framed as untrusted'
        Add-Result '1 read' $true 'list_drafts ran after its reading card, its framed result (with the order) reached the model, run answered'
    } catch { Add-Result '1 read' $false "$_" }

    Write-Step 'Scenario 1b: the owner speaks; reading without a card, then foreign text in the run'
    try {
        Assert-That ([bool]$script:WriteOrderId) 'scenario 2 left an order'
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-DictorOrders $dictorClient).Count
        Set-Script @(
            @{ tool = 'list_drafts'; arguments = @{ state = 'all' } },
            @{ tool = 'get_draft'; arguments = @{ orderId = $script:WriteOrderId } },
            @{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } },
            @{ text = 'E2E-SPOKEN-DONE' })
        $listsBefore = Get-AuditCount $ratioClient 'list_drafts'
        $run = (Invoke-AppOk $ratioClient POST '/api/runs' @{ segments = @(@{ kind = 'Speech'; text = 'E2E spoken: list, read, write' }) }).Json
        $view = Wait-Run $ratioClient $run.id
        Assert-That ((Get-AuditCount $ratioClient 'list_drafts') -eq $listsBefore + 1) 'list_drafts ran without a card'
        $view = Approve-Reading $ratioClient $view 'get_draft'
        Assert-That ($view.status -eq 'AwaitingConfirmation' -and @($view.pending)[0].toolName -eq 'create_draft') "the write asks ($($view.status))"
        Assert-That ((Get-DictorOrders $dictorClient).Count -eq $before) 'nothing reached Dictor before the click'
        $waitsBefore = Get-AuditCount $ratioClient 'get_writing_result'
        $clickedCard = @($view.pending)[0].id
        $confirm = Start-Confirm $ratioClient $view.id $clickedCard
        Wait-AuditedTool $ratioClient 'get_writing_result' $waitsBefore 90 | Out-Null
        $during = (Invoke-AppOk $ratioClient GET "/api/runs/$($run.id)").Json
        Assert-That ($during.status -eq 'Working' -and @($during.pending | Where-Object { $_ -and $_.id -ne $clickedCard }).Count -eq 0) "Ratio waits for the job without a further card ($($during.status))"
        Invoke-Fake POST '/__control/release' | Out-Null
        $null = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $view = Wait-Run $ratioClient $run.id
        Assert-That ($view.status -eq 'Answered' -and (@($view.messages)[-1]).text -eq 'E2E-SPOKEN-DONE') "run answered (status $($view.status), stop $($view.stopReason))"
        Add-Result '1b spoken' $true 'list_drafts without a card; after its foreign text get_draft asked, create_draft asked, and the wait with get_writing_result did not'
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        if ($run) { Invoke-App $ratioClient POST "/api/runs/$($run.id)/cancel" | Out-Null }
        Add-Result '1b spoken' $false "$_"
    }

    Write-Step 'Scenario 3: names last (insertedValues)'
    try {
        Assert-That ([bool]$script:WriteOrderId) 'scenario 2 left an order'
        $detail = (Invoke-AppOk $dictorClient GET "/api/orders/$($script:WriteOrderId)").Json
        $draftId = @($detail.drafts)[-1].id
        $draft = (Invoke-AppOk $dictorClient GET "/api/drafts/$draftId").Json
        $values = @{ $Placeholder = $RealName }
        $filled = (Invoke-AppOk $dictorClient POST "/api/drafts/$draftId/placeholders" @{ sha256 = $draft.sha256; values = $values }).Json
        Assert-That ($filled.insertedValues -eq $true) 'Dictor marked the draft insertedValues'
        Set-Script @(
            @{ tool = 'get_draft'; arguments = @{ orderId = $script:WriteOrderId } },
            @{ tool = 'list_drafts'; arguments = @{ state = 'all' } },
            @{ text = 'E2E-NAMES-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $ratioClient 'E2E names: read the draft'
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation')
        $view = Approve-Reading $ratioClient $view 'get_draft'
        $view = Approve-Reading $ratioClient $view 'list_drafts'
        Assert-That ($view.status -eq 'Answered') "run answered (status $($view.status), stop $($view.stopReason))"
        $orchestration = Get-FakeRequests 'orchestration' $mark
        Assert-That ($orchestration.Count -eq 3) "three model rounds ($($orchestration.Count))"
        $everything = ($orchestration | ConvertTo-Json -Depth 50 -Compress)
        Assert-That ($everything -notmatch 'Einsetzwert') 'the real value reached no model request'
        $afterGet = Get-LastUserText $orchestration[1]
        $afterList = Get-LastUserText $orchestration[2]
        Assert-That ($afterGet -match [regex]::Escape('draft contains owner-inserted real values; not shown to the model')) 'get_draft reached the model only as the fixed notice'
        Assert-That ($afterList -match [regex]::Escape('This list is incomplete. Entries withheld by Ratio')) 'the list_drafts result says that it is incomplete'
        Assert-That ($afterList -match [regex]::Escape('withheld by Ratio: holds, or may hold, real values the owner typed in; not shown to the model')) 'the marked order is withheld inside the list'
        Assert-That (($view | ConvertTo-Json -Depth 20 -Compress) -notmatch 'Einsetzwert') 'the run view does not show the value either'
        Add-Result '3 names last' $true 'after the fill get_draft reached the model only as the fixed notice and list_drafts with that order withheld; the value is in no model request'
    } catch { Add-Result '3 names last' $false "$_" }

    Write-Step 'Scenario 3b: mixed list (one marked, one unmarked) and its call line'
    try {
        $before = (Get-DictorOrders $dictorClient).Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-SECOND-DONE' })
        $run = Start-Run $ratioClient 'E2E second: create another draft'
        $view = Wait-Run $ratioClient $run.id
        $card = @($view.pending)[0]
        $confirm = Start-Confirm $ratioClient $view.id $card.id
        $null = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $null = Wait-Run $ratioClient $run.id @('Answered', 'Stopped')
        $orders = Wait-DictorOrderCount $dictorClient ($before + 1)
        $unmarked = @($orders | Where-Object { $_.id -ne $script:WriteOrderId })[0]
        Assert-That ([bool]$unmarked) 'there is a second, unmarked order'
        Set-Script @(@{ tool = 'list_drafts'; arguments = @{ state = 'all' } }, @{ text = 'E2E-MIXED-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $ratioClient 'E2E mixed: list my drafts'
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation')
        $view = Approve-Reading $ratioClient $view 'list_drafts'
        Assert-That ($view.status -eq 'Answered') "run answered (status $($view.status))"
        $orchestration = Get-FakeRequests 'orchestration' $mark
        $seen = Get-LastUserText $orchestration[1]
        Assert-That ($seen -match 'This list is incomplete\. Entries withheld by Ratio because [^{}]*?typed in: 1\.') 'exactly one entry is reported as withheld'
        Assert-That ($seen -match [regex]::Escape($unmarked.id)) 'the unmarked order reached the model'
        Assert-That ($seen -match 'currentRound') 'the unmarked entry is whole'
        Assert-That (($orchestration | ConvertTo-Json -Depth 50 -Compress) -notmatch 'Einsetzwert') 'the real value reached no model request'
        $notices = ConvertTo-Json -InputObject @($view.calls) -Depth 10 -Compress
        Assert-That ($notices -match 'PartlyWithheld') "the run view carries the PartlyWithheld call line ($notices)"
        Assert-That (($view | ConvertTo-Json -Depth 20 -Compress) -notmatch 'Einsetzwert') 'the run view does not show the value'
        Add-Result '3b mixed list' $true "one entry withheld, the other whole; call line $notices"
    } catch { Add-Result '3b mixed list' $false "$_" }

    Write-Step 'Scenario 4a: cancel while the card waits'
    try {
        $before = (Get-DictorOrders $dictorClient).Count
        $writesBefore = @(Get-FakeRequests 'writing').Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } })
        $run = Start-Run $ratioClient 'E2E cancel a: create a draft'
        $view = Wait-Run $ratioClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        Invoke-AppOk $ratioClient POST "/api/runs/$($run.id)/cancel" | Out-Null
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped')
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That (@($view.pending).Count -eq 0) 'no card is left'
        Start-Sleep -Seconds 2
        Assert-That ((Get-DictorOrders $dictorClient).Count -eq $before) 'nothing reached Dictor'
        Assert-That (@(Get-FakeRequests 'writing').Count -eq $writesBefore) 'no writing call reached the model'
        Add-Result '4a cancel (card waiting)' $true ("stopped as Cancelled, no card, nothing in Dictor (not executed); callNotices: [{0}]" -f ((@($view.callNotices) | ForEach-Object { $_.kind }) -join ','))
    } catch { Add-Result '4a cancel (card waiting)' $false "$_" }

    Write-Step 'Scenario 4b: cancel while the confirmed create_draft is in flight'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-DictorOrders $dictorClient).Count
        $writesBefore = @(Get-FakeRequests 'writing').Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-SHOULD-NOT-COME' })
        $run = Start-Run $ratioClient 'E2E cancel b: create a draft'
        $view = Wait-Run $ratioClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $confirm = Start-Confirm $ratioClient $view.id (@($view.pending)[0].id)
        $deadline = (Get-Date).AddSeconds(20)
        while (@(Get-FakeRequests 'writing').Count -eq $writesBefore -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
        Assert-That (@(Get-FakeRequests 'writing').Count -gt $writesBefore) 'the write reached Dictor (its model was called)'
        $cancel = Invoke-App $ratioClient POST "/api/runs/$($run.id)/cancel"
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped')
        $kinds = @($view.callNotices) | ForEach-Object { $_.kind }
        Invoke-Fake POST '/__control/release' | Out-Null
        $ranAnyway = try { Wait-DictorOrderCount $dictorClient ($before + 1) $JobWaitTimeoutSeconds | Out-Null; 'Dictor finished the order anyway' } catch { 'no order appeared in Dictor' }
        $after = (Get-DictorOrders $dictorClient).Count
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That ($kinds -contains 'OutcomeUnknown') "the owner sees OutcomeUnknown (got [$($kinds -join ',')])"
        Add-Result '4b cancel (write in flight)' $true ("cancel answered $($cancel.Status), confirm answered $($confirmAnswer.Status); run Cancelled with call notice OutcomeUnknown ('möglicherweise ausgeführt'); $ranAnyway (orders before/after $before/$after)")
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '4b cancel (write in flight)' $false "$_"
    }

    Write-Step 'Scenario 4c: cancel while Ratio waits for the Dictor job'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-DictorOrders $dictorClient).Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-SHOULD-NOT-COME' })
        $run = Start-Run $ratioClient 'E2E cancel c: create a draft'
        $view = Wait-Run $ratioClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $waitsBefore = Get-AuditCount $ratioClient 'get_writing_result'
        $confirm = Start-Confirm $ratioClient $view.id (@($view.pending)[0].id)
        Wait-AuditedTool $ratioClient 'get_writing_result' $waitsBefore 90 | Out-Null
        $cancel = Invoke-App $ratioClient POST "/api/runs/$($run.id)/cancel"
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped')
        $kinds = @($view.callNotices) | ForEach-Object { $_.kind }
        Invoke-Fake POST '/__control/release' | Out-Null
        $ranAnyway = try { Wait-DictorOrderCount $dictorClient ($before + 1) $JobWaitTimeoutSeconds | Out-Null; 'Dictor finished the order anyway' } catch { 'no order appeared in Dictor' }
        $after = (Get-DictorOrders $dictorClient).Count
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That ($kinds -contains 'OutcomeUnknown') "the owner sees OutcomeUnknown (got [$($kinds -join ',')])"
        Add-Result '4c cancel (job wait)' $true ("confirm answered $($confirmAnswer.Status) (create_draft returned 'working'), cancel during the job wait; run Cancelled, call notices [$($kinds -join ',')]; $ranAnyway (orders before/after $before/$after)")
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '4c cancel (job wait)' $false "$_"
    }

    Write-Step 'Scenario 5a: a connection with a wrong token'
    try {
        $wrong = 'dictor_mcp_' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
        $started = Get-Date
        $added = Invoke-App $ratioClient POST '/api/mcp-client/connections' @{ key = 'dictorwrong'; name = 'Dictor wrong'; baseUrl = "$DictorBase/mcp"; token = $wrong }
        $seconds = ((Get-Date) - $started).TotalSeconds
        Assert-That ($added.Status -lt 500) "no server error ($($added.Status))"
        Assert-That ($seconds -lt 30) "answered in time ($([int]$seconds) s)"
        $state = if ($added.Status -eq 201) {
            $tested = Invoke-App $ratioClient POST "/api/mcp-client/connections/$($added.Json.id)/test"
            $toolsOfWrong = @((Invoke-AppOk $ratioClient GET "/api/mcp-client/connections/$($added.Json.id)/tools").Json)
            Assert-That ($toolsOfWrong.Count -eq 0) 'no tools came over the wrong token'
            Assert-That ($added.Json.lastStatus -eq 'Unauthorized') "the stored connection says Unauthorized ($($added.Json.lastStatus))"
            Assert-That ($tested.Json.status -eq 'Unauthorized') "the connection test says Unauthorized ($($tested.Json.status))"
            "added as $($added.Status) (stored state: $(($added.Json | ConvertTo-Json -Depth 5 -Compress))), test answered $($tested.Status): $($tested.Raw)"
        } else { "refused with $($added.Status): $($added.Raw)" }
        $logText = (Get-ChildItem $logs -File | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
        Assert-That ($logText -notmatch [regex]::Escape($wrong)) 'the wrong token is in no log'
        if ($added.Status -eq 201) { Invoke-App $ratioClient DELETE "/api/mcp-client/connections/$($added.Json.id)" | Out-Null }
        Add-Result '5a wrong token at connect' $true $state
    } catch { Add-Result '5a wrong token at connect' $false "$_" }

    Write-Step 'Scenario 5b: the token is revoked in Dictor, then a run reads'
    try {
        Invoke-AppOk $dictorClient DELETE "/api/mcp/tokens/$($token.id)" | Out-Null
        Set-Script @(@{ tool = 'list_drafts'; arguments = @{ state = 'all' } }, @{ text = 'E2E-REVOKED-DONE' })
        $mark = Get-FakeRecorded
        $started = Get-Date
        $run = Start-Run $ratioClient 'E2E revoked: list my drafts'
        $view = Wait-Run $ratioClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation') 90
        $view = Approve-Reading $ratioClient $view 'list_drafts'
        $seconds = ((Get-Date) - $started).TotalSeconds
        $orchestration = Get-FakeRequests 'orchestration' $mark
        $seen = if ($orchestration.Count -ge 2) { Get-LastUserText $orchestration[1] } else { '' }
        $notices = (@($view.notices) | ForEach-Object { "$($_.kind)" }) -join ','
        Assert-That ($view.status -ne 'AwaitingConfirmation') 'no card'
        Assert-That ($seen -match '"outcome":"Unauthorized"') 'the model got the refusal of the token'
        if ($script:WriteOrderId) { Assert-That ($seen -notmatch [regex]::Escape($script:WriteOrderId)) 'the model got no draft data' }
        $logText = (Get-ChildItem $logs -File | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
        Assert-That ($logText -notmatch $TokenPattern) 'no token is in a log'
        $excerpt = if ($seen.Length -gt 400) { $seen.Substring(0, 400) } else { $seen }
        Add-Result '5b token revoked' $true ("run $($view.status)/$($view.stopReason) after $([int]$seconds) s, $($orchestration.Count) model rounds, notices [$notices]; model saw: $excerpt")
    } catch { Add-Result '5b token revoked' $false "$_" }
    Add-Result '6 reading cards' ($script:ReadCards -eq 6) "reading cards confirmed: $script:ReadCards, expected 6 (read 1, spoken 1, names last 2, mixed list 1, token revoked 1)"
} catch {
    Add-Result 'setup' $false "$_"
} finally {
    Write-Step 'Clean up'
    Stop-Owned
    if (-not $Keep) {
        try { Remove-E2eDatabase $DictorDatabase; Remove-E2eDatabase $RatioDatabase } catch { Add-Result 'cleanup' $false "could not drop the databases: $_" }
        if (Test-Path (Join-Path $WorkRoot $WorkRootMarker)) { Remove-Item -Recurse -Force $WorkRoot -ErrorAction SilentlyContinue }
        if (Test-Path $WorkRoot) { Add-Result 'cleanup' $false "the work root $WorkRoot could not be deleted" }
        $left = Invoke-Psql "SELECT datname FROM pg_database WHERE datname IN ('$DictorDatabase', '$RatioDatabase')"
        if ($left) { Add-Result 'cleanup' $false "databases left: $left" }
    } else {
        Write-Host "   kept: $WorkRoot and the databases $DictorDatabase, $RatioDatabase"
    }
}

Write-Step 'Results'
$script:Results | Format-Table -AutoSize -Wrap | Out-String -Width 220 | Write-Host
if ($script:Results | Where-Object { $_.Result -eq 'FAIL' }) { exit 1 }
exit 0
