# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7.0

<#
.SYNOPSIS
End-to-end test of Regista against a real, throwaway Pennino. Builds Pennino (from -PenninoRepo) and Regista (this repository) into
-WorkRoot, starts a scripted fake model server (scripts/e2e/fake-llm-server.mjs, no real provider, no key), a Pennino and a Regista on
their own loopback ports with their own databases (pennino_e2e_regista, regista_e2e) and data folders, connects them and runs five
scenarios: read, write with confirmation and job wait, names-last, cancel, wrong token. At the end it stops only the processes it
started, drops both databases and deletes -WorkRoot (unless -Keep). Never touches the owner's Pennino (5090, database pennino),
Klacks.Stt (5095) or Regista (5100, database regista).
.PARAMETER PenninoRepo
Folder of the Klacks.Pennino working copy to build (its submodule common/Klacks.Common must be checked out).
.PARAMETER WorkRoot
Throwaway folder for build output, data roots, key rings and logs; deleted at the end unless -Keep.
.PARAMETER PenninoPort
Loopback port of the throwaway Pennino.
.PARAMETER RegistaPort
Loopback port of the throwaway Regista.
.PARAMETER FakeModelPort
Loopback port of the fake model server.
.PARAMETER UnusedSpeechPort
A loopback port nothing listens on; Pennino's speech service address points there.
.PARAMETER SkipBuild
Use the build output already in -WorkRoot.
.PARAMETER Keep
Keep -WorkRoot, the databases and the logs after the run (processes are stopped anyway).
.PARAMETER MinFreeMemoryGb
Wait before each build until this much memory is free.
#>
param(
    [string]$PenninoRepo = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'Klacks.Pennino'),
    [string]$WorkRoot = (Join-Path ([IO.Path]::GetTempPath()) 'regista-e2e-pennino'),
    [int]$PenninoPort = 5193,
    [int]$RegistaPort = 5194,
    [int]$FakeModelPort = 5196,
    [int]$UnusedSpeechPort = 5197,
    [switch]$SkipBuild,
    [switch]$Keep,
    [double]$MinFreeMemoryGb = 3
)

$ErrorActionPreference = 'Stop'

$RegistaRepo = Split-Path -Parent $PSScriptRoot
$PenninoDatabase = 'pennino_e2e_regista'
$RegistaDatabase = 'regista_e2e'
$DatabaseHost = 'localhost'
$DatabasePort = 5434
$DatabaseUser = 'postgres'
$DatabasePassword = 'admin'
$Psql = 'C:\PostgreSQL\19\bin\psql.exe'
$OwnersOwnPorts = @(5090, 5095, 5100)
$PenninoBase = "http://127.0.0.1:$PenninoPort"
$RegistaBase = "http://127.0.0.1:$RegistaPort"
$FakeBase = "http://127.0.0.1:$FakeModelPort"
$OwnerPassword = 'e2e-owner-password-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
$RealName = 'Anna Einsetzwert'
$Placeholder = 'NAME-0001'
$Instruction = "Brief zum Termin mit $Placeholder."
$WritingModel = 'e2e-writer'
$OrchestrationModel = 'e2e-orchestrator'
$FakeProviderId = 'e2efake'
$ConnectionKey = 'pennino'
$JobWaitTimeoutSeconds = 90
$MemoryWaitMinutes = 10
$WorkRootMarker = '.regista-e2e-workroot'
$OwnedProcessNames = @('node.exe', 'Klacks.Pennino.Api.exe', 'Klacks.Regista.Api.exe', 'soffice.exe', 'soffice.bin')
$RunTimeoutSeconds = 150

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
    if (@($PenninoDatabase, $RegistaDatabase) -notcontains $name) { throw "Refusing to drop '$name': not one of the e2e databases." }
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
    $protected = @($RegistaRepo, $PenninoRepo, $env:LOCALAPPDATA, $env:USERPROFILE, $env:TEMP) | Where-Object { $_ } |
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
    if ($response.Content) {
        try { $json = $response.Content | ConvertFrom-Json -Depth 50 } catch { $json = $null }
    }
    return [pscustomobject]@{ Status = [int]$response.StatusCode; Json = $json; Raw = [string]$response.Content }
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

function Wait-Run($regista, [string]$runId, [string[]]$until = @('Answered', 'Stopped', 'AwaitingConfirmation'), [int]$timeoutSeconds = $RunTimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $view = (Invoke-AppOk $regista GET "/api/runs/$runId").Json
        if ($until -contains $view.status) { return $view }
        Start-Sleep -Milliseconds 500
    }
    throw "Run $runId did not reach $($until -join '/') within $timeoutSeconds s"
}

function Start-Run($regista, [string]$message) {
    return (Invoke-AppOk $regista POST '/api/runs' @{ message = $message }).Json
}

function Get-PenninoOrders($pennino) {
    return @((Invoke-AppOk $pennino GET '/api/orders').Json)
}

function Wait-PenninoOrderCount($pennino, [int]$count, [int]$timeoutSeconds = $JobWaitTimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $orders = Get-PenninoOrders $pennino
        if ($orders.Count -ge $count) { return $orders }
        Start-Sleep -Seconds 1
    }
    throw "Pennino did not reach $count orders within $timeoutSeconds s"
}

function Get-RegistaAudit($regista) {
    return (Invoke-AppOk $regista GET '/api/mcp-client/audit').Json
}

function Wait-AuditedTool($regista, [string]$tool, [int]$previousCount, [int]$timeoutSeconds = 60) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $count = Get-AuditCount $regista $tool
        if ($count -gt $previousCount) { return $count }
        Start-Sleep -Milliseconds 500
    }
    throw "Regista's audit shows no new $tool call within $timeoutSeconds s"
}

function Get-AuditCount($regista, [string]$tool) {
    $audit = Get-RegistaAudit $regista
    $entries = if ($audit.PSObject.Properties['entries']) { @($audit.entries) } elseif ($audit.PSObject.Properties['items']) { @($audit.items) } else { @($audit) }
    return @($entries | Where-Object { ($_ | ConvertTo-Json -Depth 5 -Compress) -match "`"$tool`"" }).Count
}

function Start-Confirm($regista, [string]$runId, [string]$pendingId) {
    $cookies = $regista.Session.Cookies.GetCookies([uri]$regista.Base)
    $cookieHeader = ($cookies | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join '; '
    return Start-ThreadJob -ArgumentList $regista.Base, $runId, $pendingId, $cookieHeader -ScriptBlock {
        param($base, $runId, $pendingId, $cookieHeader)
        $headers = @{ 'X-Regista-Request' = '1'; 'Origin' = $base; 'Cookie' = $cookieHeader }
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        $response = Invoke-WebRequest -Uri "$base/api/runs/$runId/confirmations/$pendingId" -Method POST -Headers $headers `
            -Body '{"decision":"Approve"}' -ContentType 'application/json' -SkipHttpErrorCheck -UseBasicParsing -TimeoutSec 120
        [pscustomobject]@{ Status = [int]$response.StatusCode; Raw = [string]$response.Content; Seconds = $watch.Elapsed.TotalSeconds }
    }
}

function Confirm-Pending($regista, $view) {
    $pending = @($view.pending)[0]
    $job = Start-Confirm $regista $view.id $pending.id
    $answer = $job | Wait-Job -Timeout 120 | Receive-Job
    Remove-Job $job -Force
    Assert-That ($answer.Status -eq 200) "confirmation answered $($answer.Status): $($answer.Raw)"
    return $answer
}

Write-Step 'Preflight'
$PenninoRepo = [IO.Path]::GetFullPath($PenninoRepo)
$WorkRoot = [IO.Path]::GetFullPath($WorkRoot).TrimEnd('\')
Assert-SafeWorkRoot $WorkRoot
if (Test-Path (Join-Path $WorkRoot $WorkRootMarker)) { Stop-LeftOverOwned }
foreach ($port in @($PenninoPort, $RegistaPort, $FakeModelPort, $UnusedSpeechPort)) {
    if ($OwnersOwnPorts -contains $port) { throw "Port $port belongs to the owner's own apps; choose another." }
    if (Test-PortInUse $port) { throw "Port $port is in use; choose another." }
}
foreach ($tool in @('dotnet', 'node')) { if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is missing" } }
if (-not (Test-Path $Psql)) { throw "psql not found at $Psql" }
if (-not (Test-Path (Join-Path $PenninoRepo 'Klacks.Pennino.Api\Klacks.Pennino.Api.csproj'))) { throw "No Pennino at $PenninoRepo" }
$penninoArtifacts = Join-Path $WorkRoot 'pennino-artifacts'
$registaArtifacts = Join-Path $WorkRoot 'regista-artifacts'
$penninoBin = Join-Path $penninoArtifacts 'bin\Klacks.Pennino.Api\debug'
$registaBin = Join-Path $registaArtifacts 'bin\Klacks.Regista.Api\debug'
if ($SkipBuild -and -not ((Test-Path (Join-Path $penninoBin 'Klacks.Pennino.Api.exe')) -and (Test-Path (Join-Path $registaBin 'Klacks.Regista.Api.exe')))) {
    throw "-SkipBuild needs an earlier build in $WorkRoot (run once without -SkipBuild and with -Keep)."
}
$logs = Join-Path $WorkRoot 'logs'
$penninoData = Join-Path $WorkRoot 'pennino-data'
$registaKeyRing = Join-Path $WorkRoot 'regista-keyring'
New-Item -ItemType Directory -Force $logs, $penninoData, $registaKeyRing | Out-Null
Set-Content (Join-Path $WorkRoot $WorkRootMarker) 'Work root of scripts/e2e-pennino.ps1 (Klacks.Regista); deleted at the end of a run.'
Get-ChildItem $logs -File | Remove-Item -Force
$ownersSecret = Join-Path $env:LOCALAPPDATA 'Klacks.Pennino\instance-secret'
$ownersSecretBefore = if (Test-Path $ownersSecret) { (Get-FileHash $ownersSecret).Hash } else { $null }
function Get-Origin([string]$repo) {
    $commit = git -C $repo rev-parse --short HEAD
    $changed = @(git -C $repo status --porcelain --untracked-files=no).Count
    if ($changed -gt 0) { return "$commit + $changed changed files" } else { return $commit }
}
Write-Host "   Pennino $(Get-Origin $PenninoRepo), Regista $(Get-Origin $RegistaRepo), work root $WorkRoot"

try {
    Remove-E2eDatabase $PenninoDatabase
    Remove-E2eDatabase $RegistaDatabase

    if (-not $SkipBuild) {
        Write-Step 'Build Pennino'
        Wait-FreeMemory
        dotnet build (Join-Path $PenninoRepo 'Klacks.Pennino.Api\Klacks.Pennino.Api.csproj') -m:1 -c Debug --artifacts-path $penninoArtifacts -nologo -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Pennino build failed' }
        Write-Step 'Build Regista'
        Wait-FreeMemory
        dotnet build (Join-Path $RegistaRepo 'Klacks.Regista.Api\Klacks.Regista.Api.csproj') -m:1 -c Debug --artifacts-path $registaArtifacts -nologo -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Regista build failed' }
    }

    Write-Step 'Start fake model, Pennino, Regista'
    $fake = Start-Owned 'node' @((Join-Path $PSScriptRoot 'e2e\fake-llm-server.mjs'), "$FakeModelPort", "--work-root=$WorkRoot\fake") $WorkRoot (Join-Path $logs 'fake-model.log') @{}
    Wait-Http "$FakeBase/v1/models" $fake 30

    $quietDatabaseLog = '--Logging:LogLevel:Microsoft.EntityFrameworkCore=Warning'
    $penninoTemp = Join-Path $WorkRoot 'pennino-temp'
    New-Item -ItemType Directory -Force $penninoTemp | Out-Null
    $environment = @{ ASPNETCORE_ENVIRONMENT = 'E2E'; DOTNET_ENVIRONMENT = 'E2E' }
    $penninoEnvironment = $environment + @{ TEMP = $penninoTemp; TMP = $penninoTemp }
    $penninoConnection = "Host=$DatabaseHost;Port=$DatabasePort;Database=$PenninoDatabase;Username=$DatabaseUser;Password=$DatabasePassword"
    $pennino = Start-Owned (Join-Path $penninoBin 'Klacks.Pennino.Api.exe') @(
        "--urls=$PenninoBase", "--ConnectionStrings:Default=$penninoConnection", "--Pennino:DataRoot=$penninoData",
        "--Speech:LocalSttUrl=http://127.0.0.1:$UnusedSpeechPort/", "--Preview:ProfilePath=$(Join-Path $penninoData 'lo-profile')",
        $quietDatabaseLog
    ) $penninoBin (Join-Path $logs 'pennino.log') $penninoEnvironment
    Wait-Http "$PenninoBase/api/session" $pennino

    $registaConnection = "Host=$DatabaseHost;Port=$DatabasePort;Database=$RegistaDatabase;Username=$DatabaseUser;Password=$DatabasePassword"
    $regista = Start-Owned (Join-Path $registaBin 'Klacks.Regista.Api.exe') @(
        "--urls=$RegistaBase", "--ConnectionStrings:Default=$registaConnection", "--Security:KeyRingPath=$registaKeyRing", $quietDatabaseLog
    ) $registaBin (Join-Path $logs 'regista.log') $environment
    Wait-Http "$RegistaBase/api/session" $regista

    Assert-That (Test-Path (Join-Path $penninoData 'instance-secret')) 'the throwaway Pennino wrote its instance secret into the work root'
    $ownersSecretAfter = if (Test-Path $ownersSecret) { (Get-FileHash $ownersSecret).Hash } else { $null }
    Assert-That ($ownersSecretBefore -eq $ownersSecretAfter) "the owner's Pennino instance secret is untouched"

    Write-Step 'Set up both apps'
    $penninoClient = New-AppClient $PenninoBase 'X-Pennino-Request'
    $registaClient = New-AppClient $RegistaBase 'X-Regista-Request'
    Invoke-AppOk $penninoClient POST '/api/session/setup' @{ password = $OwnerPassword } | Out-Null
    Invoke-AppOk $registaClient POST '/api/session/setup' @{ password = $OwnerPassword } | Out-Null
    Set-FakeModel $penninoClient 'writing' $WritingModel
    Set-FakeModel $registaClient 'orchestration' $OrchestrationModel

    $token = (Invoke-AppOk $penninoClient POST '/api/mcp/tokens' @{ label = 'Regista e2e'; scope = 'all-orders' } -expected @(201)).Json
    $connection = (Invoke-AppOk $registaClient POST '/api/mcp-client/connections' @{
        key = $ConnectionKey; name = 'Pennino'; baseUrl = "$PenninoBase/mcp"; token = $token.token } -expected @(201)).Json
    $tools = @((Invoke-AppOk $registaClient GET "/api/mcp-client/connections/$($connection.id)/tools").Json)
    foreach ($tool in $tools) {
        $policy = if ($tool.hints.readOnly -eq $true) { 'Allowed' } else { 'Confirm' }
        Invoke-AppOk $registaClient PUT "/api/mcp-client/tools/$($tool.id)/policy" @{ policy = $policy; fingerprint = $tool.seenFingerprint } | Out-Null
    }
    $policies = ($tools | ForEach-Object { "$($_.name)=$(if ($_.hints.readOnly -eq $true) { 'Allowed' } else { 'Confirm' })" }) -join ', '
    Write-Host "   tools: $policies"
    Assert-That (($tools | Where-Object { $_.name -eq 'create_draft' }).hints.readOnly -ne $true) 'create_draft is not read-only'

    Write-Step 'Scenario 2: write (card, confirm, Pennino job, job wait by Regista)'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-PenninoOrders $penninoClient).Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-WRITE-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $registaClient 'E2E write: create a draft'
        $view = Wait-Run $registaClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $card = @($view.pending)[0]
        Assert-That ($card.toolName -eq 'create_draft') "the card is for create_draft ($($card.toolName))"
        Assert-That ($card.arguments -match [regex]::Escape($Placeholder)) 'the card shows the stored arguments'
        Assert-That ((Get-PenninoOrders $penninoClient).Count -eq $before) 'nothing reached Pennino before the click'
        $waitsBefore = Get-AuditCount $registaClient 'get_writing_result'
        $confirm = Start-Confirm $registaClient $view.id $card.id
        $waitsSeen = Wait-AuditedTool $registaClient 'get_writing_result' $waitsBefore 90
        Invoke-Fake POST '/__control/release' | Out-Null
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        Assert-That ($confirmAnswer.Status -eq 200) "confirmation answered $($confirmAnswer.Status): $($confirmAnswer.Raw)"
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped')
        Assert-That ($view.status -eq 'Answered') "run answered (status $($view.status), stop $($view.stopReason))"
        Assert-That ((@($view.messages)[-1]).text -eq 'E2E-WRITE-DONE') 'the final answer is the model text'
        $orchestration = Get-FakeRequests 'orchestration' $mark
        $final = Get-LastUserText $orchestration[-1]
        Assert-That ($final -match '"turn"' -or $final -match 'orderId') 'the model got the finished writing result'
        Assert-That ($final -notmatch '\\"status\\":\\"working\\"|"status":"working"') 'the model never saw the working answer'
        $orders = Wait-PenninoOrderCount $penninoClient ($before + 1)
        $script:WriteOrderId = $orders[0].id
        Add-Result '2 write' $true ("card, confirm (the confirm request, i.e. create_draft until Pennino answered 'working', took {0:N1} s of Regista's 30 s call deadline), Regista waited itself with get_writing_result, final result to the model, order {1} in Pennino" -f $confirmAnswer.Seconds, $script:WriteOrderId)
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '2 write' $false "$_"
    }

    Write-Step 'Scenario 1: read (list_drafts)'
    try {
        Set-Script @(@{ tool = 'list_drafts'; arguments = @{ state = 'all' } }, @{ text = 'E2E-LIST-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $registaClient 'E2E read: list my drafts'
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation')
        Assert-That ($view.status -eq 'Answered') "run answered without a card (status $($view.status), stop $($view.stopReason))"
        $orchestration = Get-FakeRequests 'orchestration' $mark
        Assert-That ($orchestration.Count -eq 2) "two model rounds ($($orchestration.Count))"
        $seen = Get-LastUserText $orchestration[1]
        Assert-That ($seen -match 'list_drafts') 'the second round carries the list_drafts result'
        if ($script:WriteOrderId) { Assert-That ($seen -match [regex]::Escape($script:WriteOrderId)) 'the result names the order from scenario 2' }
        Assert-That ($seen -match 'untrusted') 'the result is framed as untrusted'
        Add-Result '1 read' $true 'list_drafts ran without a card, its framed result (with the order) reached the model, run answered'
    } catch { Add-Result '1 read' $false "$_" }

    Write-Step 'Scenario 3: names last (insertedValues)'
    try {
        Assert-That ([bool]$script:WriteOrderId) 'scenario 2 left an order'
        $detail = (Invoke-AppOk $penninoClient GET "/api/orders/$($script:WriteOrderId)").Json
        $draftId = @($detail.drafts)[-1].id
        $draft = (Invoke-AppOk $penninoClient GET "/api/drafts/$draftId").Json
        $values = @{ $Placeholder = $RealName }
        $filled = (Invoke-AppOk $penninoClient POST "/api/drafts/$draftId/placeholders" @{ sha256 = $draft.sha256; values = $values }).Json
        Assert-That ($filled.insertedValues -eq $true) 'Pennino marked the draft insertedValues'
        Set-Script @(
            @{ tool = 'get_draft'; arguments = @{ orderId = $script:WriteOrderId } },
            @{ tool = 'list_drafts'; arguments = @{ state = 'all' } },
            @{ text = 'E2E-NAMES-DONE' })
        $mark = Get-FakeRecorded
        $run = Start-Run $registaClient 'E2E names: read the draft'
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation')
        Assert-That ($view.status -eq 'Answered') "run answered (status $($view.status), stop $($view.stopReason))"
        $orchestration = Get-FakeRequests 'orchestration' $mark
        Assert-That ($orchestration.Count -eq 3) "three model rounds ($($orchestration.Count))"
        $everything = ($orchestration | ConvertTo-Json -Depth 50 -Compress)
        Assert-That ($everything -notmatch 'Einsetzwert') 'the real value reached no model request'
        $afterGet = Get-LastUserText $orchestration[1]
        $afterList = Get-LastUserText $orchestration[2]
        Assert-That ($afterGet -match [regex]::Escape('draft contains owner-inserted real values; not shown to the model')) 'get_draft reached the model only as the fixed notice'
        Assert-That ($afterList -match [regex]::Escape('draft contains owner-inserted real values; not shown to the model')) 'list_drafts reached the model only as the fixed notice'
        Assert-That (($view | ConvertTo-Json -Depth 20 -Compress) -notmatch 'Einsetzwert') 'the run view does not show the value either'
        Add-Result '3 names last' $true 'after the fill get_draft and list_drafts reached the model only as the fixed notice; the value is in no model request'
    } catch { Add-Result '3 names last' $false "$_" }

    Write-Step 'Scenario 4a: cancel while the card waits'
    try {
        $before = (Get-PenninoOrders $penninoClient).Count
        $writesBefore = @(Get-FakeRequests 'writing').Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } })
        $run = Start-Run $registaClient 'E2E cancel a: create a draft'
        $view = Wait-Run $registaClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        Invoke-AppOk $registaClient POST "/api/runs/$($run.id)/cancel" | Out-Null
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped')
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That (@($view.pending).Count -eq 0) 'no card is left'
        Start-Sleep -Seconds 2
        Assert-That ((Get-PenninoOrders $penninoClient).Count -eq $before) 'nothing reached Pennino'
        Assert-That (@(Get-FakeRequests 'writing').Count -eq $writesBefore) 'no writing call reached the model'
        Add-Result '4a cancel (card waiting)' $true ("stopped as Cancelled, no card, nothing in Pennino (not executed); callNotices: [{0}]" -f ((@($view.callNotices) | ForEach-Object { $_.kind }) -join ','))
    } catch { Add-Result '4a cancel (card waiting)' $false "$_" }

    Write-Step 'Scenario 4b: cancel while the confirmed create_draft is in flight'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-PenninoOrders $penninoClient).Count
        $writesBefore = @(Get-FakeRequests 'writing').Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-SHOULD-NOT-COME' })
        $run = Start-Run $registaClient 'E2E cancel b: create a draft'
        $view = Wait-Run $registaClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $confirm = Start-Confirm $registaClient $view.id (@($view.pending)[0].id)
        $deadline = (Get-Date).AddSeconds(20)
        while (@(Get-FakeRequests 'writing').Count -eq $writesBefore -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
        Assert-That (@(Get-FakeRequests 'writing').Count -gt $writesBefore) 'the write reached Pennino (its model was called)'
        $cancel = Invoke-App $registaClient POST "/api/runs/$($run.id)/cancel"
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped')
        $kinds = @($view.callNotices) | ForEach-Object { $_.kind }
        Invoke-Fake POST '/__control/release' | Out-Null
        $ranAnyway = try { Wait-PenninoOrderCount $penninoClient ($before + 1) $JobWaitTimeoutSeconds | Out-Null; 'Pennino finished the order anyway' } catch { 'no order appeared in Pennino' }
        $after = (Get-PenninoOrders $penninoClient).Count
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That ($kinds -contains 'OutcomeUnknown') "the owner sees OutcomeUnknown (got [$($kinds -join ',')])"
        Add-Result '4b cancel (write in flight)' $true ("cancel answered $($cancel.Status), confirm answered $($confirmAnswer.Status); run Cancelled with call notice OutcomeUnknown ('möglicherweise ausgeführt'); $ranAnyway (orders before/after $before/$after)")
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '4b cancel (write in flight)' $false "$_"
    }

    Write-Step 'Scenario 4c: cancel while Regista waits for the Pennino job'
    try {
        Invoke-Fake POST '/__control/hold' | Out-Null
        $before = (Get-PenninoOrders $penninoClient).Count
        Set-Script @(@{ tool = 'create_draft'; arguments = @{ instruction = $Instruction } }, @{ text = 'E2E-SHOULD-NOT-COME' })
        $run = Start-Run $registaClient 'E2E cancel c: create a draft'
        $view = Wait-Run $registaClient $run.id
        Assert-That ($view.status -eq 'AwaitingConfirmation') "run waits for the owner (status $($view.status))"
        $waitsBefore = Get-AuditCount $registaClient 'get_writing_result'
        $confirm = Start-Confirm $registaClient $view.id (@($view.pending)[0].id)
        Wait-AuditedTool $registaClient 'get_writing_result' $waitsBefore 90 | Out-Null
        $cancel = Invoke-App $registaClient POST "/api/runs/$($run.id)/cancel"
        $confirmAnswer = $confirm | Wait-Job -Timeout 120 | Receive-Job
        Remove-Job $confirm -Force
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped')
        $kinds = @($view.callNotices) | ForEach-Object { $_.kind }
        Invoke-Fake POST '/__control/release' | Out-Null
        $ranAnyway = try { Wait-PenninoOrderCount $penninoClient ($before + 1) $JobWaitTimeoutSeconds | Out-Null; 'Pennino finished the order anyway' } catch { 'no order appeared in Pennino' }
        $after = (Get-PenninoOrders $penninoClient).Count
        Assert-That ($view.status -eq 'Stopped' -and $view.stopReason -eq 'Cancelled') "run stopped as cancelled ($($view.status)/$($view.stopReason))"
        Assert-That ($kinds -contains 'OutcomeUnknown') "the owner sees OutcomeUnknown (got [$($kinds -join ',')])"
        Add-Result '4c cancel (job wait)' $true ("confirm answered $($confirmAnswer.Status) (create_draft returned 'working'), cancel during the job wait; run Cancelled, call notices [$($kinds -join ',')]; $ranAnyway (orders before/after $before/$after)")
    } catch {
        Invoke-Fake POST '/__control/release' | Out-Null
        Add-Result '4c cancel (job wait)' $false "$_"
    }

    Write-Step 'Scenario 5a: a connection with a wrong token'
    try {
        $wrong = 'pennino_mcp_' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
        $started = Get-Date
        $added = Invoke-App $registaClient POST '/api/mcp-client/connections' @{ key = 'penninowrong'; name = 'Pennino wrong'; baseUrl = "$PenninoBase/mcp"; token = $wrong }
        $seconds = ((Get-Date) - $started).TotalSeconds
        Assert-That ($added.Status -lt 500) "no server error ($($added.Status))"
        Assert-That ($seconds -lt 30) "answered in time ($([int]$seconds) s)"
        $state = if ($added.Status -eq 201) {
            $tested = Invoke-App $registaClient POST "/api/mcp-client/connections/$($added.Json.id)/test"
            $toolsOfWrong = @((Invoke-AppOk $registaClient GET "/api/mcp-client/connections/$($added.Json.id)/tools").Json)
            Assert-That ($toolsOfWrong.Count -eq 0) 'no tools came over the wrong token'
            Assert-That ($added.Json.lastStatus -eq 'Unauthorized') "the stored connection says Unauthorized ($($added.Json.lastStatus))"
            Assert-That ($tested.Json.status -eq 'Unauthorized') "the connection test says Unauthorized ($($tested.Json.status))"
            "added as $($added.Status) (stored state: $(($added.Json | ConvertTo-Json -Depth 5 -Compress))), test answered $($tested.Status): $($tested.Raw)"
        } else { "refused with $($added.Status): $($added.Raw)" }
        $logText = (Get-ChildItem $logs -File | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
        Assert-That ($logText -notmatch [regex]::Escape($wrong)) 'the wrong token is in no log'
        if ($added.Status -eq 201) { Invoke-App $registaClient DELETE "/api/mcp-client/connections/$($added.Json.id)" | Out-Null }
        Add-Result '5a wrong token at connect' $true $state
    } catch { Add-Result '5a wrong token at connect' $false "$_" }

    Write-Step 'Scenario 5b: the token is revoked in Pennino, then a run reads'
    try {
        Invoke-AppOk $penninoClient DELETE "/api/mcp/tokens/$($token.id)" | Out-Null
        Set-Script @(@{ tool = 'list_drafts'; arguments = @{ state = 'all' } }, @{ text = 'E2E-REVOKED-DONE' })
        $mark = Get-FakeRecorded
        $started = Get-Date
        $run = Start-Run $registaClient 'E2E revoked: list my drafts'
        $view = Wait-Run $registaClient $run.id @('Answered', 'Stopped', 'AwaitingConfirmation') 90
        $seconds = ((Get-Date) - $started).TotalSeconds
        $orchestration = Get-FakeRequests 'orchestration' $mark
        $seen = if ($orchestration.Count -ge 2) { Get-LastUserText $orchestration[1] } else { '' }
        $notices = (@($view.notices) | ForEach-Object { "$($_.kind)" }) -join ','
        Assert-That ($view.status -ne 'AwaitingConfirmation') 'no card'
        Assert-That ($seen -match '"outcome":"Unauthorized"') 'the model got the refusal of the token'
        if ($script:WriteOrderId) { Assert-That ($seen -notmatch [regex]::Escape($script:WriteOrderId)) 'the model got no draft data' }
        $logText = (Get-ChildItem $logs -File | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
        Assert-That ($logText -notmatch [regex]::Escape($token.token)) 'the token is in no log'
        $excerpt = if ($seen.Length -gt 400) { $seen.Substring(0, 400) } else { $seen }
        Add-Result '5b token revoked' $true ("run $($view.status)/$($view.stopReason) after $([int]$seconds) s, $($orchestration.Count) model rounds, notices [$notices]; model saw: $excerpt")
    } catch { Add-Result '5b token revoked' $false "$_" }
} catch {
    Add-Result 'setup' $false "$_"
} finally {
    Write-Step 'Clean up'
    Stop-Owned
    if (-not $Keep) {
        try { Remove-E2eDatabase $PenninoDatabase; Remove-E2eDatabase $RegistaDatabase } catch { Add-Result 'cleanup' $false "could not drop the databases: $_" }
        if (Test-Path (Join-Path $WorkRoot $WorkRootMarker)) { Remove-Item -Recurse -Force $WorkRoot -ErrorAction SilentlyContinue }
        if (Test-Path $WorkRoot) { Add-Result 'cleanup' $false "the work root $WorkRoot could not be deleted" }
        $left = Invoke-Psql "SELECT datname FROM pg_database WHERE datname IN ('$PenninoDatabase', '$RegistaDatabase')"
        if ($left) { Add-Result 'cleanup' $false "databases left: $left" }
    } else {
        Write-Host "   kept: $WorkRoot and the databases $PenninoDatabase, $RegistaDatabase"
    }
}

Write-Step 'Results'
$script:Results | Format-Table -AutoSize -Wrap | Out-String -Width 220 | Write-Host
if ($script:Results | Where-Object { $_.Result -eq 'FAIL' }) { exit 1 }
exit 0
