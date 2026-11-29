[CmdletBinding()]
param(
    # Folder for the captured logs of the affected existing checks
    # (default artifacts\review-logs).
    [string]$LogRoot
)

# Focused gate for the Kingmaker native-test reservation (protocol 1,
# docs/NATIVE-RESERVATION.md) as this lab implements it: acquire before any
# mutable read, hold for the whole tool, release last only after the tool's
# own verification; refuse-before-change releases; anything unresolved stays
# reserved for the owner. Every case runs in a disposable boundary inside
# artifacts\runtime-harness-tests with a private reservation named by
# KBP_TEST_RESERVATION_ROOT (restored in finally); the machine-wide record is
# only observed, before and after. Separate Windows PowerShell processes run
# the actual entry, restoration, Restore-Local, fixture, launcher-admission
# and retirement-command scripts (test-only pause points and lab roots exist
# only in that private mode). No game, live Mods folder, owner save, lab root
# or other lab is touched. It then runs the directly affected existing checks
# (display recovery, runtime harness, the launcher -File WhatIf suite's
# ordering assertion - the rest of that suite runs the launcher against the
# lab's real roots - and the loader-baseline transaction cases) with
# captured, commit-bound output. The gate passes only when every required case ran and passed
# (exit 0); a required case that could not run makes it incomplete (exit 2);
# any failure exits 1.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')

$repo = Get-KbpRepositoryRoot
$commit = (& git -C $repo rev-parse HEAD).Trim()
$dirty = [bool](& git -C $repo status --porcelain)
$root = Join-Path $repo ('artifacts\runtime-harness-tests\reservation-' + [Guid]::NewGuid().ToString('N'))
if ([string]::IsNullOrWhiteSpace($LogRoot)) { $LogRoot = Join-Path $repo 'artifacts\review-logs' }
$results = New-Object System.Collections.Generic.List[string]
$processes = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
$handles = New-Object System.Collections.Generic.List[System.IDisposable]
$contender = Join-Path $PSScriptRoot 'NativeReservationContender.ps1'
$fixtureScript = Join-Path $PSScriptRoot 'New-KbpAutomationFixture.ps1'
$restoreLocal = Join-Path $PSScriptRoot 'Restore-Local.ps1'
$priorReservationRoot = $env:KBP_TEST_RESERVATION_ROOT
$script:caseIndex = 0

function Get-ProductionLeaseObservation {
    $path = $script:KbpReservationRecordPath
    if (Test-Path -LiteralPath $path -PathType Leaf) { return 'present:' + (Get-KbpSha256 $path) }
    return 'absent'
}

function Test-Case([string]$Name, [scriptblock]$Body) {
    $script:caseIndex++
    $case = Join-Path $root ('case' + $script:caseIndex)
    New-Item -ItemType Directory -Path (Join-Path $case 'signals') -Force | Out-Null
    $env:KBP_TEST_RESERVATION_ROOT = Join-Path $case 'reservation'
    try {
        & $Body $case
        $results.Add("PASS $Name")
    }
    catch { $results.Add("FAIL ${Name}: $($_.Exception.Message)") }
    finally {
        foreach ($handle in $handles) { $handle.Dispose() }
        $handles.Clear()
        foreach ($process in $processes) { if (-not $process.HasExited) { $process.Kill(); [void]$process.WaitForExit(5000) } }
        $processes.Clear()
        $env:KBP_TEST_RESERVATION_ROOT = $priorReservationRoot
    }
}

function Assert-That([bool]$Condition, [string]$Message) { if (-not $Condition) { throw $Message } }

function Assert-Throws([scriptblock]$Body, [string]$Fragment, [string]$Message) {
    try { & $Body }
    catch {
        if ($_.Exception.Message -notlike "*$Fragment*") { throw "$Message threw '$($_.Exception.Message)', expected '*$Fragment*'" }
        return
    }
    throw "$Message did not throw"
}

function Get-LeasePath { return (Join-Path $env:KBP_TEST_RESERVATION_ROOT 'reservation.v1.json') }
function Get-LeaseHash { return (Get-KbpSha256 (Get-LeasePath)) }
function Get-Lease { return (Read-KbpReservationRecord (Get-KbpReservationConvention)) }

function Get-GateVerdict([string[]]$Lines) {
    if (@($Lines | Where-Object { $_ -like 'FAIL*' }).Count -gt 0) { return 'fail' }
    if (@($Lines | Where-Object { $_ -like 'NOT RUN*' }).Count -gt 0) { return 'incomplete' }
    if (@($Lines | Where-Object { $_ -like 'PASS*' }).Count -eq 0) { return 'incomplete' }
    return 'pass'
}

function New-StandInLab([string]$Case, [string]$Name) {
    $lab = Join-Path $Case $Name
    foreach ($folder in @('state', 'staging', 'backups', 'evidence', 'game\Mods\Existing')) {
        New-Item -ItemType Directory -Path (Join-Path $lab $folder) -Force | Out-Null
    }
    Set-Content -LiteralPath (Join-Path $lab 'game\Kingmaker.exe') -Value 'stand-in' -Encoding Ascii
    Set-Content -LiteralPath (Join-Path $lab 'game\Mods\Existing\Info.json') -Value '{"Id":"Existing"}' -Encoding Ascii
    return $lab
}

function Get-StandInPackage([string]$Case) {
    $package = Join-Path $Case 'package.zip'
    if (-not (Test-Path -LiteralPath $package)) {
        $content = Join-Path $Case 'package-content\KingmakerBuffPlanner'
        New-Item -ItemType Directory -Path $content -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $content 'Info.json') -Value '{"Id":"KingmakerBuffPlanner"}' -Encoding Ascii
        Set-Content -LiteralPath (Join-Path $content 'KingmakerBuffPlanner.dll') -Value 'stand-in' -Encoding Ascii
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory((Split-Path -Parent $content), $package)
    }
    return $package
}

function Get-ModsText([string]$Lab) {
    $mods = Join-Path $Lab 'game\Mods'
    if (-not (Test-Path -LiteralPath $mods)) { return 'absent' }
    return (@(Get-KbpDirectoryManifest $mods) | ConvertTo-Json -Depth 5 -Compress)
}

function Enter-InProcess([string]$Case, [string]$Lab, [string]$RunId, [string]$ReservationToken, [hashtable]$Extra = @{}) {
    $arguments = @{ PackagePath = (Get-StandInPackage $Case); KingmakerInstallDir = (Join-Path $Lab 'game')
        StateRoot = (Join-Path $Lab 'state'); StagingRoot = (Join-Path $Lab 'staging'); BackupRoot = (Join-Path $Lab 'backups')
        RunId = $RunId; FixtureMode = $true; KnownKingmakerProcessIds = @(); MoveAttempts = 1; MoveDelayMilliseconds = 0; EvidenceRoot = (Join-Path $Lab 'evidence') }
    if ($ReservationToken) { $arguments.ReservationToken = $ReservationToken }
    foreach ($key in $Extra.Keys) { $arguments[$key] = $Extra[$key] }
    return Enter-KbpRuntimeTransaction @arguments
}

# Test-only pause points of the public entrypoints (Invoke-KbpTestPause).
function Request-Pause([string]$Name) {
    New-Item -ItemType Directory -Path $env:KBP_TEST_RESERVATION_ROOT -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $env:KBP_TEST_RESERVATION_ROOT "pause-$Name.request"), 'hold')
}
function Wait-Pause([string]$Name, [int]$Seconds = 120) {
    $reached = Join-Path $env:KBP_TEST_RESERVATION_ROOT "pause-$Name.reached"
    $until = (Get-Date).AddSeconds($Seconds)
    while (-not (Test-Path -LiteralPath $reached)) {
        if ((Get-Date) -gt $until) { throw "pause $Name was never reached" }
        Start-Sleep -Milliseconds 100
    }
}
function Release-Pause([string]$Name, [string]$Text = 'go') {
    [IO.File]::WriteAllText((Join-Path $env:KBP_TEST_RESERVATION_ROOT "pause-$Name.release"), $Text)
}
function Clear-Pauses {
    Get-ChildItem -LiteralPath $env:KBP_TEST_RESERVATION_ROOT -Filter 'pause-*' -File -ErrorAction SilentlyContinue | Remove-Item -Force
}
function Get-FixturePair([string]$SaveRoot) {
    return @(Get-ChildItem -LiteralPath $SaveRoot -Filter '*KBP_AUTOMATION_*' -File | Where-Object { $_.Name -notlike '*_SEED.zks' } | Sort-Object Name)
}

function Restore-InProcess([string]$Lab, [string]$RunId, [string]$BorrowedToken) {
    $arguments = @{ RunId = $RunId; StateRoot = (Join-Path $Lab 'state'); FixtureMode = $true; KnownKingmakerProcessIds = @() }
    if ($BorrowedToken) { $arguments.BorrowedToken = $BorrowedToken }
    return Restore-KbpRuntimeTransaction @arguments
}

function Start-Contender([string]$Case, [string]$Action, [string]$Name, [string]$Lab, [string]$RunId, [switch]$Barrier, [switch]$HoldUntilExitSignal) {
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $contender + '"'), '-Action', $Action,
        '-Name', $Name, '-RunId', $RunId, '-Signals', ('"' + (Join-Path $Case 'signals') + '"'), '-LabRoot', ('"' + $Lab + '"'),
        '-PackagePath', ('"' + (Get-StandInPackage $Case) + '"'))
    if ($Barrier) { $arguments += '-Barrier' }
    if ($HoldUntilExitSignal) { $arguments += '-HoldUntilExitSignal' }
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $processes.Add($process)
    return $process
}

function Quote([string]$Value) { return "'" + $Value.Replace("'", "''") + "'" }

# Runs a script with named arguments in a separate process (inheriting the
# private reservation). Writes <Name>.done or <Name>.refused (message).
function Start-ScriptChild([string]$Case, [string]$Name, [string]$Script, [hashtable]$Arguments, [string[]]$Switches = @(), [string]$Location) {
    $signals = Join-Path $Case 'signals'
    $parts = foreach ($key in $Arguments.Keys) { '-' + $key + ' ' + (Quote ([string]$Arguments[$key])) }
    $parts = @($parts) + @($Switches | ForEach-Object { '-' + $_ })
    # -Location moves only the PowerShell location (the process directory stays).
    $prefix = if ($Location) { 'Set-Location -LiteralPath ' + (Quote $Location) + '; ' } else { '' }
    $text = ($prefix + '$ErrorActionPreference = ''Stop''; try { & ' + (Quote $Script) + ' ' + ($parts -join ' ') + ' -Confirm:$false | Out-Null; ' +
        '[IO.File]::WriteAllText(' + (Quote (Join-Path $signals "$Name.done")) + ', ''ok'') } catch { [IO.File]::WriteAllText(' +
        (Quote (Join-Path $signals "$Name.refused")) + ', $_.Exception.Message); exit 3 }')
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($text))
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) -WindowStyle Hidden -PassThru
    $processes.Add($process)
    return $process
}

function Wait-Signal([string]$Case, [string]$Name, [string[]]$What, [int]$Seconds = 120) {
    $until = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $until) {
        foreach ($candidate in $What) {
            $path = Join-Path $Case "signals\$Name.$candidate"
            if (Test-Path -LiteralPath $path) {
                try { return [pscustomobject]@{ What = $candidate; Text = [IO.File]::ReadAllText($path) } } catch [IO.IOException] { }
            }
        }
        Start-Sleep -Milliseconds 100
    }
    throw "$Name reached none of: $($What -join ', ')"
}

function Wait-Status([string]$Lab, [string]$RunId, [string]$Status, [int]$Seconds = 60) {
    $statePath = Join-Path $Lab "state\transactions\$RunId\transaction.json"
    $until = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $until) {
        if (Test-Path -LiteralPath $statePath) { try { if ([string](Read-KbpJson $statePath).status -ceq $Status) { return } } catch { } }
        Start-Sleep -Milliseconds 100
    }
    throw "run $RunId never reached status $Status"
}

function Hold-File([string]$Path) {
    $handle = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    $handles.Add($handle)
    return $handle
}

function Set-Lease([string]$Holder, [int]$HolderProcessId, [string]$RunId, [string]$StateRoot = '', [string]$Token = '') {
    New-Item -ItemType Directory -Path $env:KBP_TEST_RESERVATION_ROOT -Force | Out-Null
    if (-not $Token) { $Token = [Guid]::NewGuid().ToString('N') }
    $record = [ordered]@{ protocol = 'kingmaker-native-test-reservation/1'; lab = $Holder; runId = $RunId; purpose = 'stand-in'
        token = $Token; holderProcessId = $HolderProcessId; holderStartUtc = '2020-01-01T00:00:00.0000000Z'; host = $env:COMPUTERNAME
        createdUtc = [DateTime]::UtcNow.ToString('o') }
    if ($StateRoot) { $record.stateRoot = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\') }
    [IO.File]::WriteAllText((Get-LeasePath), ($record | ConvertTo-Json))
}

function Get-DeadProcessId {
    $process = Start-Process -FilePath (Join-Path $env:WINDIR 'System32\PING.EXE') -ArgumentList @('-n', '1', '127.0.0.1') -WindowStyle Hidden -PassThru
    [void]$process.WaitForExit(10000)
    return $process.Id
}

function New-SeedSaves([string]$SaveRoot) {
    New-Item -ItemType Directory -Path $SaveRoot -Force | Out-Null
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    foreach ($save in @(@{ File = 'Manual_400_PlayerCampaign.zks'; Name = 'PlayerCampaign' }, @{ File = 'Manual_401_KBP_AUTOMATION_SEED.zks'; Name = 'KBP_AUTOMATION_SEED' })) {
        $archive = [IO.Compression.ZipFile]::Open((Join-Path $SaveRoot $save.File), [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
        try {
            $writer = [IO.StreamWriter]::new($archive.CreateEntry('header.json').Open(), [Text.Encoding]::UTF8)
            try { $writer.Write('{"Name":"' + $save.Name + '","GameName":"Disposable Automation Campaign","GameId":"11111111-2222-3333-4444-555555555555","Area":"Test Area"}') }
            finally { $writer.Dispose() }
        } finally { $archive.Dispose() }
    }
}

function Get-TreeText([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return 'absent' }
    return (@(Get-ChildItem -LiteralPath $Path -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName + '=' + (Get-KbpSha256 $_.FullName) }) -join "`n")
}

$productionBefore = Get-ProductionLeaseObservation
# The harness test registry parent key, observed before and after (the
# inert-registry case removes it only when it created it and it is empty).
$registryParent = 'HKCU:\Software\KingmakerBuffPlannerHarnessTest'
$registryParentBefore = Test-Path -LiteralPath $registryParent
try {
    New-Item -ItemType Directory -Path $root -Force | Out-Null

    Test-Case 'convention: production values exact; private mode bounded to harness roots; mixed shared/private targets refused (R1-F11)' {
        param($case)
        $saved = $env:KBP_TEST_RESERVATION_ROOT
        $env:KBP_TEST_RESERVATION_ROOT = $null
        try {
            $production = Get-KbpReservationConvention -Targets @($script:KbpRuntimeStateRoot)
            Assert-That ($production.MutexName -ceq 'Global\KingmakerNativeTest.Reservation.v1' -and -not $production.Private) "mutex $($production.MutexName)"
            Assert-That ($production.RecordPath -ceq (Join-Path $env:ProgramData 'KingmakerNativeTest\reservation.v1.json')) "record $($production.RecordPath)"
            $env:KBP_TEST_RESERVATION_ROOT = Join-Path $env:TEMP 'kbp-outside'
            Assert-Throws { Get-KbpReservationConvention } 'is not inside this checkout' 'a private root outside the harness root'
        }
        finally { $env:KBP_TEST_RESERVATION_ROOT = $saved }
        Assert-That ((Get-KbpReservationConvention -Targets @((Join-Path $case 'lab'))).RecordPath -ceq (Get-LeasePath)) 'private record path'
        Assert-Throws { Get-KbpReservationConvention -Targets @((Join-Path $case 'lab'), $script:KbpRuntimeStateRoot) } 'refused for a shared target' 'mixed targets'
        $outside = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $contender + '"'),
            '-Action', 'Enter', '-Name', 'outside', '-RunId', 'outside', '-Signals', ('"' + (Join-Path $case 'signals') + '"'), '-LabRoot', ('"' + $env:TEMP + '"'),
            '-PackagePath', ('"' + (Get-StandInPackage $case) + '"')) -WindowStyle Hidden -PassThru
        $processes.Add($outside)
        Assert-That ($outside.WaitForExit(60000) -and $outside.ExitCode -ne 0 -and -not (Test-Path -LiteralPath (Join-Path $case 'signals\outside.active'))) 'an unbounded contender ran'
    }

    Test-Case 'a lab alone (no peer, no reservation folder yet) holds the reservation across processes and releases after verified restoration' {
        param($case)
        $lab = New-StandInLab $case 'alone'
        Assert-That (-not (Test-Path -LiteralPath $env:KBP_TEST_RESERVATION_ROOT)) 'the reservation folder pre-exists'
        $statePath = Enter-InProcess $case $lab 'alone-run'
        $lease = Get-Lease
        Assert-That ($lease.lab -ceq 'KingmakerBuffPlanner' -and $lease.runId -ceq 'alone-run' -and $lease.token -ceq (Read-KbpJson $statePath).reservationToken) 'lease not journaled'
        $restored = Restore-InProcess $lab 'alone-run'
        Assert-That ($restored.restorationVerified -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'not released after verified restoration'
    }

    Test-Case 'two labs exclude each other through the reservation alone, in either arrival order (prepared, active after the entry process exited, restoring)' {
        param($case)
        $first = New-StandInLab $case 'lab-one'
        $second = New-StandInLab $case 'lab-two'
        foreach ($order in @(@('A', $first, 'B', $second), @('B2', $second, 'A2', $first))) {
            $winner = $order[0]; $winnerLab = $order[1]; $loser = $order[2]; $loserLab = $order[3]
            $loserRefused = {
                param([string]$Name)
                $before = Get-ModsText $loserLab
                [void](Start-Contender $case 'Enter' $Name $loserLab $Name)
                $outcome = Wait-Signal $case $Name @('refused', 'active')
                Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*reserved by KingmakerBuffPlanner run $winner*") "loser ${Name}: $($outcome.What) $($outcome.Text)"
                Assert-That (-not (Test-Path -LiteralPath (Join-Path $loserLab 'state\deployment.lock')) -and
                    -not (Test-Path -LiteralPath (Join-Path $loserLab "state\transactions\$Name")) -and (Get-ModsText $loserLab) -ceq $before) "loser $Name mutated its lab"
            }
            $hold = Hold-File (Join-Path $winnerLab 'game\Mods\Existing\Info.json')
            $winnerProcess = Start-Contender $case 'Enter' $winner $winnerLab $winner
            Wait-Status $winnerLab $winner 'Prepared'
            & $loserRefused "$loser-prepared"
            $hold.Dispose()
            Assert-That ((Wait-Signal $case $winner @('active', 'refused')).What -ceq 'active') 'winner failed'
            Assert-That ($winnerProcess.WaitForExit(30000)) 'winner did not exit'
            & $loserRefused "$loser-active"
            $hold = Hold-File (Join-Path $winnerLab 'game\Mods\KingmakerBuffPlanner\Info.json')
            [void](Start-Contender $case 'Restore' "$winner-restore" $winnerLab $winner)
            [void](Wait-Signal $case "$winner-restore" @('restoring'))
            Start-Sleep -Milliseconds 1500
            & $loserRefused "$loser-restoring"
            $hold.Dispose()
            Assert-That ((Wait-Signal $case "$winner-restore" @('restored', 'refused')).What -ceq 'restored') 'winner restoration failed'
            Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'winner kept its reservation'
            $after = Start-Contender $case 'Enter' "$loser-after" $loserLab "$loser-after"
            Assert-That ((Wait-Signal $case "$loser-after" @('active', 'refused')).What -ceq 'active' -and $after.WaitForExit(30000)) 'loser not admitted after release'
            [void](Restore-InProcess $loserLab "$loser-after")
        }
    }

    Test-Case 'simultaneous arrivals from a shared start barrier admit exactly one; the loser leaves no mutation' {
        param($case)
        $first = New-StandInLab $case 'lab-one'
        $second = New-StandInLab $case 'lab-two'
        foreach ($round in 1..3) {
            $start = Join-Path $case 'signals\start'
            if (Test-Path -LiteralPath $start) { Remove-Item -LiteralPath $start -Force }
            $x = Start-Contender $case 'Enter' "X$round" $first "X$round" -Barrier
            $y = Start-Contender $case 'Enter' "Y$round" $second "Y$round" -Barrier
            [void](Wait-Signal $case "X$round" @('ready')); [void](Wait-Signal $case "Y$round" @('ready'))
            [IO.File]::WriteAllText($start, 'go')
            $xo = Wait-Signal $case "X$round" @('active', 'refused'); $yo = Wait-Signal $case "Y$round" @('active', 'refused')
            Assert-That ($x.WaitForExit(30000) -and $y.WaitForExit(30000)) 'a contender did not exit'
            Assert-That (@(@($xo.What, $yo.What) | Where-Object { $_ -ceq 'active' }).Count -eq 1) "round ${round}: $($xo.What)/$($yo.What)"
            $loserLab = if ($xo.What -ceq 'refused') { $first } else { $second }
            $loserRun = if ($xo.What -ceq 'refused') { "X$round" } else { "Y$round" }
            $loserText = if ($xo.What -ceq 'refused') { $xo.Text } else { $yo.Text }
            Assert-That ($loserText -like '*reserved by KingmakerBuffPlanner*') "loser reason: $loserText"
            Assert-That (-not (Test-Path -LiteralPath (Join-Path $loserLab 'state\deployment.lock')) -and
                -not (Test-Path -LiteralPath (Join-Path $loserLab "state\transactions\$loserRun")) -and
                -not (Test-Path -LiteralPath (Join-Path $loserLab 'game\Mods\KingmakerBuffPlanner'))) "round ${round}: the loser mutated its lab"
            if ($xo.What -ceq 'active') { [void](Restore-InProcess $first "X$round") } else { [void](Restore-InProcess $second "Y$round") }
        }
    }

    Test-Case 'parser (R1-F12): incomplete records, non-UTF-8, duplicate keys (literal or escaped) and alternate field syntax refuse byte-identical on admission, recovery and release; a complete peer with a long spaced token is identified and kept' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $path = Get-LeasePath
        New-Item -ItemType Directory -Path $env:KBP_TEST_RESERVATION_ROOT -Force | Out-Null
        $stateRoot = [IO.Path]::GetFullPath((Join-Path $lab 'state')).TrimEnd('\').Replace('\', '\\')
        $own = '{"protocol":"kingmaker-native-test-reservation/1","lab":"KingmakerBuffPlanner","runId":"r","purpose":"p","token":"0123456789abcdef0123456789abcdef","holderProcessId":4,"holderStartUtc":"2020-01-01T00:00:00.0000000Z","host":"h","createdUtc":"2020-01-01T00:00:00.0000000Z","stateRoot":"' + $stateRoot + '"}'
        $bad = @(
            $own.Replace(',"token":"0123456789abcdef0123456789abcdef"', ''),
            $own.Replace(',"purpose":"p"', ''),
            $own.Replace(',"host":"h"', ''),
            $own.Replace(',"createdUtc":"2020-01-01T00:00:00.0000000Z"', ''),
            $own.Replace('"holderStartUtc":"2020-01-01T00:00:00.0000000Z"', '"holderStartUtc":"not a time"'),
            $own.Replace('"holderProcessId":4', '"holderProcessId":0'),
            $own.Replace(',"stateRoot":"' + $stateRoot + '"', ''),
            $own.Replace('0123456789abcdef0123456789abcdef', 'NOT-HEX'),
            $own.Replace('kingmaker-native-test-reservation/1', 'Kingmaker-Native-Test-Reservation/1'),
            $own.Replace('"lab":"KingmakerBuffPlanner"', '"lab":"KingmakerFlight","lab":"KingmakerBuffPlanner"'),
            $own.Replace('"lab":"KingmakerBuffPlanner"', '"lab":"KingmakerFlight","l' + [char]92 + 'u0061b":"KingmakerBuffPlanner"'),
            $own.Replace('"token":"0123456789abcdef0123456789abcdef"', '"token":"ffffffffffffffffffffffffffffffff","token":"0123456789abcdef0123456789abcdef"'),
            $own.Replace('"lab":"KingmakerBuffPlanner"', '"lab":"KingmakerBuffPlanner",''lab'':"KingmakerFlight"'),
            $own.Replace('"lab":"KingmakerBuffPlanner"', '"lab":"KingmakerBuffPlanner",lab:"KingmakerFlight"'),
            ($own.Substring(0, $own.Length - 1) + ',}'),
            $own.Replace('"purpose":"p"', '"purpose":"p" /* note */'))
        # The escaped duplicate is a genuine JSON escape in the record bytes (lab), not the literal one again.
        [IO.File]::WriteAllText($path, $bad[10])
        $escapedBytes = [IO.File]::ReadAllBytes($path)
        Assert-That ($bad[9] -cne $bad[10] -and [Text.Encoding]::ASCII.GetString($escapedBytes).Contains([string][char]92 + 'u0061b":') -and
            $escapedBytes.Length -eq [Text.Encoding]::UTF8.GetBytes($bad[9]).Length + 5) 'the escaped-key fixture is not a genuine JSON escape'
        foreach ($text in $bad) {
            [IO.File]::WriteAllText($path, $text)
            $hash = Get-LeaseHash
            Assert-Throws { Enter-InProcess $case $lab 'x' } 'malformed or of an unknown protocol' "accepted: $text"
            Assert-That ((Get-LeaseHash) -ceq $hash) 'a refused record changed'
        }
        foreach ($bytes in @([Text.Encoding]::Unicode.GetBytes($own), [byte[]](0x7B, 0xFF, 0xFE, 0x7D))) {
            [IO.File]::WriteAllBytes($path, $bytes)
            $hash = Get-LeaseHash
            Assert-Throws { Enter-InProcess $case $lab 'x' } 'malformed or of an unknown protocol' 'a non-UTF-8 record was accepted'
            Assert-That ((Get-LeaseHash) -ceq $hash) 'a non-UTF-8 record changed'
        }
        $peerToken = ('a1 ' * 100).Trim()
        [IO.File]::WriteAllText($path, '{"protocol":"kingmaker-native-test-reservation/1","lab":"Some Peer Lab","runId":"r","purpose":"peer run","token":"' + $peerToken +
            '","holderProcessId":4,"holderStartUtc":"2020-01-01T00:00:00Z","host":"other","createdUtc":"2020-01-01T00:00:00Z"}')
        $hash = Get-LeaseHash
        Assert-Throws { Enter-InProcess $case $lab 'x' } 'reserved by Some Peer Lab run r' 'a complete peer record was not identified'
        Assert-That ((Get-LeaseHash) -ceq $hash) 'the peer record changed'
        # The same reader on recovery and release: this run's own record made
        # ambiguous by an escaped-equivalent duplicate ("t\u006fken") refuses both, unchanged.
        Remove-Item -LiteralPath $path -Force
        $statePath = Enter-InProcess $case $lab 'parsed'
        $token = [string](Read-KbpJson $statePath).reservationToken
        $valid = [IO.File]::ReadAllText($path)
        $trimmed = $valid.TrimEnd()
        [IO.File]::WriteAllText($path, $trimmed.Substring(0, $trimmed.Length - 1) + ',"t' + [char]92 + 'u006fken":"' + ('f' * 32) + '"}')
        Assert-That ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($path)).Contains([string][char]92 + 'u006fken":')) 'the recovery fixture is not a genuine escaped duplicate'
        $hash = Get-LeaseHash
        Assert-Throws { & $restoreLocal -RunId 'parsed' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false } 'does not hold its Kingmaker native-test reservation' 'recovery over an ambiguous own record'
        Assert-Throws { Exit-KbpNativeReservation -RunId 'parsed' -Token $token -StateRoot (Join-Path $lab 'state') } 'does not hold its Kingmaker native-test reservation' 'release over an ambiguous own record'
        Assert-That ((Get-LeaseHash) -ceq $hash) 'an ambiguous record changed on recovery or release'
        [IO.File]::WriteAllText($path, $valid)
        [void](Restore-InProcess $lab 'parsed')
        Assert-That (-not (Test-Path -LiteralPath $path)) 'the restored run kept its reservation'
    }

    Test-Case 'live writer (R3-F1): a separate public Restore-Local leaves a live launcher''s reservation, journal and Mods unchanged; once that writer exits, recovery restores and retires it' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $writer = Start-Contender $case 'Enter' 'launcher' $lab 'live' -HoldUntilExitSignal
        Assert-That ((Wait-Signal $case 'launcher' @('active', 'refused')).What -ceq 'active') 'the stand-in launcher did not deploy'
        $statePath = Join-Path $lab 'state\transactions\live\transaction.json'
        $leaseHash = Get-LeaseHash; $journalHash = Get-KbpSha256 $statePath; $mods = Get-ModsText $lab
        [void](Start-ScriptChild $case 'recover-early' $restoreLocal @{ RunId = 'live'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        $outcome = Wait-Signal $case 'recover-early' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*still held by its live process $($writer.Id)*") "recovery under a live writer: $($outcome.Text)"
        Assert-That ((Get-LeaseHash) -ceq $leaseHash -and (Get-KbpSha256 $statePath) -ceq $journalHash -and (Get-ModsText $lab) -ceq $mods) 'the refused recovery changed something'
        [IO.File]::WriteAllText((Join-Path $case 'signals\launcher.exit'), 'go')
        Assert-That ($writer.WaitForExit(30000)) 'the stand-in launcher did not exit'
        [void](Start-ScriptChild $case 'recover-late' $restoreLocal @{ RunId = 'live'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        $outcome = Wait-Signal $case 'recover-late' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
            $null -ne (Read-KbpJson $statePath).PSObject.Properties['reservationReleasedAtUtc']) "recovery after the writer exited: $($outcome.Text)"
    }

    Test-Case 'Restored retirement (R3-F3): a crash after the Restored write is reconciled (own lock, then reservation); a released run is idempotent; an unexplained missing record refuses' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $entry = Start-Contender $case 'Enter' 'e' $lab 'crash'
        Assert-That ((Wait-Signal $case 'e' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $statePath = Join-Path $lab 'state\transactions\crash\transaction.json'
        $state = Read-KbpJson $statePath
        $restorer = Start-Contender $case 'Restore' 'r' $lab 'crash'
        Assert-That ((Wait-Signal $case 'r' @('restored', 'refused')).What -ceq 'restored' -and $restorer.WaitForExit(30000)) 'restoration failed'
        # The state a crash right after the Restored write leaves: the run's own lock and its reservation (writer gone).
        $journal = Read-KbpJson $statePath
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); Write-KbpJsonAtomic $statePath $journal
        New-KbpOwnedLock ([string]$state.lockPath) 'crash' ([string]$state.token)
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'crash' (Join-Path $lab 'state') ([string]$state.reservationToken)
        Assert-Throws { Enter-InProcess $case (New-StandInLab $case 'peer') 'peer' } 'reserved by KingmakerBuffPlanner run crash' 'a peer before reconciliation'
        & $restoreLocal -RunId 'crash' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false | Out-Null
        Assert-That (-not (Test-Path -LiteralPath ([string]$state.lockPath)) -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
            $null -ne (Read-KbpJson $statePath).PSObject.Properties['reservationReleasedAtUtc']) 'the interrupted retirement was not reconciled'
        & $restoreLocal -RunId 'crash' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false | Out-Null
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'a released run was not idempotent'
        $journal = Read-KbpJson $statePath
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); Write-KbpJsonAtomic $statePath $journal
        Assert-Throws { & $restoreLocal -RunId 'crash' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false } 'now: no record' 'an unexplained missing record'
    }

    Test-Case 'public admission (R3-F2, R1-F6, R1-F11): display phases reach the display recovery; unverified Restored, empty tokens, foreign sidecars and redirected per-run evidence refuse before any write' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        [void](Enter-InProcess $case $lab 'run')
        $statePath = Join-Path $labState 'transactions\run\transaction.json'
        $original = Read-KbpJson $statePath
        foreach ($phase in @('RecoveringMods', 'ModsRestoredPendingDisplay')) {
            $journal = Read-KbpJson $statePath
            $journal.status = $phase
            $journal | Add-Member -NotePropertyName modsRecovery -NotePropertyValue ([pscustomobject]@{ proof = 'stand-in' }) -Force
            # A current-format journal establishing the launched display run (R8-F7).
            $directory = Split-Path -Parent $statePath
            $journal.obligations = [pscustomobject]@{ displayPhysical = (Join-Path $directory 'display-physical.json'); displayRegistry = (Join-Path $directory 'display-registry.json') }
            $at = [DateTime]::UtcNow.ToString('o')
            $journal.progress = [pscustomobject]@{ format = 'kbp-run-progress/1'; registryWriteStartedAtUtc = $at; registryWrites = [pscustomobject]@{ probe = 'DWord:1' }
                registryWriteCompletedAtUtc = $at; gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at }
            Write-KbpJsonAtomic $statePath $journal
            Assert-Throws { & $restoreLocal -RunId 'run' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'Invalid display recovery roots' "the $phase phase did not reach the display recovery"
        }
        Write-KbpJsonAtomic $statePath $original
        $refusals = @(
            @{ Edit = { param($j) $j.status = 'Restored'; $j.restorationVerified = $false }; Expect = 'without verification' },
            @{ Edit = { param($j) $j.reservationToken = '' }; Expect = 'reservation token is invalid' },
            @{ Edit = { param($j) $j.status = 'Deployed' }; Expect = 'identity is invalid' })
        foreach ($refusal in $refusals) {
            $journal = Read-KbpJson $statePath
            & $refusal.Edit $journal
            Write-KbpJsonAtomic $statePath $journal
            $tree = Get-TreeText $lab; $leaseHash = Get-LeaseHash
            Assert-Throws { & $restoreLocal -RunId 'run' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } $refusal.Expect "admission ($($refusal.Expect))"
            Assert-That ((Get-TreeText $lab) -ceq $tree -and (Get-LeaseHash) -ceq $leaseHash) "a refused admission changed something ($($refusal.Expect))"
            Write-KbpJsonAtomic $statePath $original
        }
        Write-KbpJsonAtomic (Join-Path $labState 'transactions\run\protected-saves-before.json') ([ordered]@{ runId = 'another-run'; compared = $false })
        Assert-Throws { & $restoreLocal -RunId 'run' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'does not belong to run run' 'a foreign sidecar'
        Remove-Item -LiteralPath (Join-Path $labState 'transactions\run\protected-saves-before.json') -Force
        $outside = Join-Path $env:TEMP ('kbp-outside-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $outside | Out-Null
        try {
            New-Item -ItemType Junction -Path (Join-Path $labEvidence 'run') -Target $outside | Out-Null
            Assert-Throws { & $restoreLocal -RunId 'run' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'refused for a shared target' 'a redirected per-run evidence folder'
            Assert-That (@(Get-ChildItem -LiteralPath $outside -Force).Count -eq 0) 'something was written through the redirected folder'
        }
        finally {
            if (Test-Path -LiteralPath (Join-Path $labEvidence 'run')) { [IO.Directory]::Delete((Join-Path $labEvidence 'run')) }
            Remove-Item -LiteralPath $outside -Recurse -Force
        }
    }

    Test-Case 'delayed install (R3-F9): a backup changed while the restore rename waits is refused at the next attempt, before it is installed' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $entry = Start-Contender $case 'Enter' 'e' $lab 'delayed'
        Assert-That ((Wait-Signal $case 'e' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $backupFile = Join-Path $lab 'backups\delayed\Mods.original\Existing\Info.json'
        $hold = Hold-File $backupFile
        [void](Start-Contender $case 'Restore' 'r' $lab 'delayed')
        $until = (Get-Date).AddSeconds(60)
        while ((Test-Path -LiteralPath (Join-Path $lab 'game\Mods')) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
        Start-Sleep -Milliseconds 1500
        $writer = [IO.File]::Open($backupFile, [IO.FileMode]::Append, [IO.FileAccess]::Write, [IO.FileShare]::ReadWrite)
        try { $bytes = [Text.Encoding]::ASCII.GetBytes('changed during the wait'); $writer.Write($bytes, 0, $bytes.Length) } finally { $writer.Dispose() }
        $hold.Dispose()
        $outcome = Wait-Signal $case 'r' @('restored', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not match the recorded original manifest*') "the changed backup was installed: $($outcome.Text)"
        Assert-That (-not (Test-Path -LiteralPath (Join-Path $lab 'game\Mods')) -and (Test-Path -LiteralPath $backupFile)) 'the changed backup moved'
        Assert-That ((Get-Lease).runId -ceq 'delayed') 'the refused restoration released its reservation'
    }

    Test-Case 'retirement (R3-F8): non-interactive and verified even under an inherited low ConfirmPreference' {
        param($case)
        $lease = Enter-KbpNativeReservation -RunId 'quiet' -Purpose 'test' -StateRoot (Join-Path $case 'state')
        $saved = $ConfirmPreference
        try { $ConfirmPreference = 'Low'; Exit-KbpNativeReservation -RunId 'quiet' -Token $lease.token -StateRoot (Join-Path $case 'state') }
        finally { $ConfirmPreference = $saved }
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'the record was not removed'
    }

    Test-Case 'binding (R2-F9): a forwarded token admits only its own run and state root; a restoration continues only the journaled reservation; foreign, missing or unreadable leases refuse and leave everything' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $other = New-StandInLab $case 'other'
        $lease = Enter-KbpNativeReservation -RunId 'run-a' -Purpose 'test' -StateRoot (Join-Path $lab 'state')
        Assert-Throws { Enter-InProcess $case $lab 'run-b' $lease.token } 'does not hold its Kingmaker native-test reservation' 'a token borrowed for another run'
        Assert-Throws { Enter-InProcess $case $other 'run-a' $lease.token } 'does not hold its Kingmaker native-test reservation' 'a token borrowed for another state root'
        Assert-That (@(Get-ChildItem -LiteralPath (Join-Path $lab 'state') -Force).Count -eq 0 -and @(Get-ChildItem -LiteralPath (Join-Path $other 'state') -Force).Count -eq 0) 'a refused borrower created work'
        [void](Enter-InProcess $case $lab 'run-a' $lease.token)
        Assert-That ((Get-Lease).token -ceq $lease.token) 'the borrowed reservation changed'
        Assert-Throws { Restore-InProcess $lab 'run-a' ([Guid]::NewGuid().ToString('N')) } 'does not name the caller' 'a restoration with another borrowed token'
        $live = Get-ModsText $lab
        foreach ($replacement in @('foreign', 'missing', 'unreadable')) {
            $saved = [IO.File]::ReadAllBytes((Get-LeasePath))
            switch ($replacement) {
                'foreign' { Set-Lease 'KingmakerWakingRune' 4 'wr' }
                'missing' { Remove-Item -LiteralPath (Get-LeasePath) -Force }
                'unreadable' { [IO.File]::WriteAllText((Get-LeasePath), '{ not json') }
            }
            $hash = if (Test-Path -LiteralPath (Get-LeasePath)) { Get-LeaseHash } else { 'absent' }
            Assert-Throws { Restore-InProcess $lab 'run-a' } 'does not hold its Kingmaker native-test reservation' "restoration under a $replacement lease"
            Assert-That ((Get-ModsText $lab) -ceq $live -and $(if (Test-Path -LiteralPath (Get-LeasePath)) { Get-LeaseHash } else { 'absent' }) -ceq $hash) "the $replacement lease case changed something"
            [IO.File]::WriteAllBytes((Get-LeasePath), $saved)
        }
        $restored = Restore-InProcess $lab 'run-a' $lease.token
        Assert-That ($restored.restorationVerified -and (Get-Lease).token -ceq $lease.token) 'a borrowing restoration released the caller''s reservation'
        Exit-KbpNativeReservation -RunId 'run-a' -Token $lease.token -StateRoot (Join-Path $lab 'state')
    }

    Test-Case 'loss during a blocked move (R1-F7): the next attempt stops before moving; the replacement stays; the reservation is not released' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $entry = Start-Contender $case 'Enter' 'e' $lab 'moving'
        Assert-That ((Wait-Signal $case 'e' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $hold = Hold-File (Join-Path $lab 'game\Mods\KingmakerBuffPlanner\Info.json')
        [void](Start-Contender $case 'Restore' 'r' $lab 'moving')
        [void](Wait-Signal $case 'r' @('restoring'))
        Start-Sleep -Milliseconds 2500
        $live = Get-ModsText $lab
        Set-Lease 'KingmakerFlight' 4 'flight-took-over'
        $replacement = Get-LeaseHash
        $hold.Dispose()
        $outcome = Wait-Signal $case 'r' @('restored', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*') "restoration went on: $($outcome.Text)"
        Assert-That ((Get-LeaseHash) -ceq $replacement -and (Get-ModsText $lab) -ceq $live -and (Test-Path -LiteralPath (Join-Path $lab 'backups\moving\Mods.original'))) 'a move happened after the loss'
    }

    Test-Case 'backup verification (R1-F9): a missing or mismatched original refuses before any move, in the active and the resumed layout; the failed run keeps its reservation' {
        param($case)
        foreach ($layout in @('active-missing', 'active-mismatch', 'resumed-mismatch')) {
            $env:KBP_TEST_RESERVATION_ROOT = Join-Path $case "reservation-$layout"
            $lab = New-StandInLab $case "lab-$layout"
            $statePath = Enter-InProcess $case $lab 'run'
            $backup = Join-Path $lab 'backups\run\Mods.original'
            if ($layout -ceq 'resumed-mismatch') {
                [IO.Directory]::Move((Join-Path $lab 'game\Mods'), (Join-Path $lab 'backups\run\Mods.staged'))
                $state = Read-KbpJson $statePath; $state.status = 'RestorationFailed'; Write-KbpJsonAtomic $statePath $state
            }
            if ($layout -ceq 'active-missing') { [IO.Directory]::Move($backup, (Join-Path $lab 'moved-away')) }
            else { [IO.File]::AppendAllText((Join-Path $backup 'Existing\Info.json'), 'altered') }
            $live = Get-ModsText $lab
            $backupText = Get-TreeText $backup
            Assert-Throws { Restore-InProcess $lab 'run' } $(if ($layout -ceq 'active-missing') { 'backup is missing' } else { 'does not match the recorded original manifest' }) "restore ($layout)"
            Assert-That ((Get-ModsText $lab) -ceq $live -and (Get-TreeText $backup) -ceq $backupText) "something moved ($layout)"
            Assert-That ((Get-Lease).runId -ceq 'run') "the failed restoration released ($layout)"
        }
    }

    Test-Case 'refusals before any shared change release; a failure after one keeps the reservation for the owner' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        New-KbpOwnedLock (Join-Path $lab 'state\deployment.lock') 'stale' 'token'
        Assert-Throws { Enter-InProcess $case $lab 'refused' } 'Unresolved runtime deployment lock' 'entry over an unresolved lock'
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'the refused entry kept the reservation'
        $failing = New-StandInLab $case 'failing'
        Assert-Throws { Enter-KbpRuntimeTransaction -PackagePath (Get-StandInPackage $case) -KingmakerInstallDir (Join-Path $failing 'game') `
            -StateRoot (Join-Path $failing 'state') -StagingRoot (Join-Path $failing 'staging') -BackupRoot (Join-Path $failing 'backups') `
            -RunId 'failing' -FixtureMode -KnownKingmakerProcessIds @() -ExpectedPackageSha256 ('0' * 64) } 'changed after admission' 'entry with a refused package copy'
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'the failed entry kept the reservation'
        $peer = New-StandInLab $case 'peer'
        $process = Start-Contender $case 'Enter' 'after-refusal' $peer 'after-refusal'
        Assert-That ((Wait-Signal $case 'after-refusal' @('active', 'refused')).What -ceq 'active' -and $process.WaitForExit(30000)) 'no contender admitted after the releases'
        Assert-That ((Get-Lease).runId -ceq 'after-refusal') 'the active transaction does not hold the reservation'
    }

    Test-Case 'a separate Restore-Local cannot interleave with an entry still running for the same run (per-run mutex)' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $hold = Hold-File (Join-Path $lab 'game\Mods\Existing\Info.json')
        $entry = Start-Contender $case 'Enter' 'slow' $lab 'slow'
        Wait-Status $lab 'slow' 'Prepared'
        [void](Start-ScriptChild $case 'restore-early' $restoreLocal @{ RunId = 'slow'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        $outcome = Wait-Signal $case 'restore-early' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and ($outcome.Text -like '*Another restore is active*' -or $outcome.Text -like '*still held by its live process*')) "a restoration interleaved with the entry: $($outcome.Text)"
        $hold.Dispose()
        Assert-That ((Wait-Signal $case 'slow' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'the entry failed'
        [void](Start-ScriptChild $case 'restore-late' $restoreLocal @{ RunId = 'slow'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        Assert-That ((Wait-Signal $case 'restore-late' @('done', 'refused')).What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the standalone continuation did not restore and release'
    }

    Test-Case 'public Restore-Local admits before any change: a peer''s lease refuses the ordinary and the Mods-only route; a journal it does not know refuses' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        [void](Enter-InProcess $case $lab 'legacy')
        $statePath = Join-Path $labState 'transactions\legacy\transaction.json'
        $state = Read-KbpJson $statePath
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        $state.PSObject.Properties.Remove('reservationToken'); Write-KbpJsonAtomic $statePath $state
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $baseline = Save-KbpProtectedSaveBaseline -TransactionDirectory (Split-Path -Parent $statePath) -RunId 'legacy' -Scenario 'live-cast-qual' `
            -FixtureFamily 'Automation' -WorkingFileName 'Manual_2_KBP_AUTOMATION_WORKING.zks' -SaveRoot $saveRoot -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $saveRoot)
        Set-Lease 'KingmakerWakingRune' 4 'wr'
        $leaseHash = Get-LeaseHash; $labTree = Get-TreeText $lab
        foreach ($modsOnly in @($false, $true)) {
            $routeArgs = @{ RunId = 'legacy'; StateRoot = $labState; EvidenceRoot = $labEvidence; Confirm = $false }
            if ($modsOnly) { $routeArgs.RestoreModsOnly = $true }
            Assert-Throws { & $restoreLocal @routeArgs } 'reserved by KingmakerWakingRune run wr' "Restore-Local (Mods only: $modsOnly) under a peer's lease"
            Assert-That ((Get-LeaseHash) -ceq $leaseHash -and (Get-TreeText $lab) -ceq $labTree -and -not [bool](Read-KbpJson $baseline).compared) 'a refused recovery changed something'
        }
        $state = Read-KbpJson $statePath; $state.status = 'Deployed'; Write-KbpJsonAtomic $statePath $state
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        $labTree = Get-TreeText $lab
        Assert-Throws { & $restoreLocal -RunId 'legacy' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'identity is invalid' 'Restore-Local over an unknown phase'
        Assert-That ((Get-TreeText $lab) -ceq $labTree -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'an invalid journal admitted something'
    }

    $gameRunning = @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue).Count -ne 0
    $fixtureCase = 'fixture script (R1-F2, R1-F3, R1-F4, R1-F7, R2-F5): reserves before any read; journals its reservation and protected inventory; a failed run keeps it; -Recover by a separate process continues it once the writer exited, verifies the journaled inventory, and retires it'
    if ($gameRunning) { $results.Add("NOT RUN ${fixtureCase}: a Kingmaker process is running (the fixture script checks for a real game)") }
    else {
    Test-Case $fixtureCase {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'
        Set-Lease 'KingmakerFlight' 4 'flight'
        $savesText = Get-TreeText $saveRoot
        Assert-Throws { & $fixtureScript -RunId 'held' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot (Join-Path $case 'archive-held') -Confirm:$false | Out-Null } 'reserved by KingmakerFlight run flight' 'bootstrap under a held reservation'
        Assert-That ((Get-TreeText $saveRoot) -ceq $savesText -and -not (Test-Path -LiteralPath $state)) 'the refused bootstrap read into or changed state'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        & $fixtureScript -RunId 'boot' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot (Join-Path $case 'archive') -Confirm:$false | Out-Null
        $journal = Read-KbpJson (Join-Path $state 'boot\transaction.json')
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath)) -and $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc'] -and
            $null -ne $journal.PSObject.Properties['protectedInventory']) 'a verified bootstrap kept its reservation or journaled no inventory'
        & $fixtureScript -RunId 'td' -Teardown -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot (Join-Path $case 'archive') -Confirm:$false | Out-Null
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath)) -and @(Get-ChildItem -LiteralPath $saveRoot -Filter '*KBP_AUTOMATION_BASELINE*').Count -eq 0) 'a verified teardown kept its reservation'
        # A bootstrap (separate process) whose rollback fails keeps its lock and reservation.
        $failing = Start-ScriptChild $case 'fail' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-fail'); FailAfterStage = 'Published' } @('FailRollback')
        Assert-That ((Wait-Signal $case 'fail' @('done', 'refused')).What -ceq 'refused' -and $failing.WaitForExit(30000)) 'the injected failure did not fail'
        Assert-That ((Get-Lease).runId -ceq 'fail' -and (Test-Path -LiteralPath (Join-Path $state 'fixture.lock'))) 'the failed run released its lock or reservation'
        # A protected save added meanwhile: the separate recovery rolls back, finds the journaled inventory changed, and keeps both guards.
        Remove-Item -LiteralPath (Join-Path $state 'fail\staging\foreign-rollback-blocker.txt') -Force
        [IO.File]::WriteAllText((Join-Path $saveRoot 'Manual_399_Added.zks'), 'added by someone else')
        [void](Start-ScriptChild $case 'recover-drift' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-drift' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*added:Manual_399_Added.zks*') "recovery passed over an added protected save: $($outcome.Text)"
        Assert-That ((Get-Lease).runId -ceq 'fail' -and (Test-Path -LiteralPath (Join-Path $state 'fixture.lock'))) 'the drift released the lock or reservation'
        # The owner removes the added file and the drift marker after review; recovery then finishes and retires the reservation.
        Remove-Item -LiteralPath (Join-Path $saveRoot 'Manual_399_Added.zks') -Force
        $journal = Read-KbpJson (Join-Path $state 'fail\transaction.json'); $journal.PSObject.Properties.Remove('protectedSaveDrift'); Write-KbpJsonAtomic (Join-Path $state 'fail\transaction.json') $journal
        [void](Start-ScriptChild $case 'recover' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and -not (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and
            $null -ne (Read-KbpJson (Join-Path $state 'fail\transaction.json')).PSObject.Properties['reservationReleasedAtUtc']) "recovery did not finish and retire: $($outcome.Text)"
        # R1-F4: a terminal run whose lock is gone but whose inventory was never
        # verified is retired only after a successful comparison with its
        # journaled inventory; R1-F2: a refusal of the adopted reservation
        # before any change keeps it.
        $failJournal = Join-Path $state 'fail\transaction.json'
        $journal = Read-KbpJson $failJournal
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); $journal.PSObject.Properties.Remove('inventoryVerifiedAtUtc')
        Write-KbpJsonAtomic $failJournal $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'fail' $state ([string]$journal.reservationToken)
        [IO.File]::WriteAllText((Join-Path $saveRoot 'Manual_398_Added.zks'), 'added after the rollback')
        [void](Start-ScriptChild $case 'recover-terminal' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-terminal' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*added:Manual_398_Added.zks*' -and (Get-Lease).runId -ceq 'fail') "a terminal run retired without its inventory verified: $($outcome.Text)"
        Remove-Item -LiteralPath (Join-Path $saveRoot 'Manual_398_Added.zks') -Force
        [void](Start-ScriptChild $case 'recover-refused' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-refused' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*observed protected-save changes*' -and (Get-Lease).runId -ceq 'fail' -and
            $null -eq (Read-KbpJson $failJournal).PSObject.Properties['reservationReleasedAtUtc']) "a refusal released the adopted reservation: $($outcome.Text)"
        $journal = Read-KbpJson $failJournal; $journal.PSObject.Properties.Remove('protectedSaveDrift'); Write-KbpJsonAtomic $failJournal $journal
        [void](Start-ScriptChild $case 'recover-verified' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-verified' @('done', 'refused')
        $journal = Read-KbpJson $failJournal
        Assert-That ($outcome.What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and $null -ne $journal.PSObject.Properties['inventoryVerifiedAtUtc'] -and
            $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']) "the verified terminal recovery did not retire: $($outcome.Text)"
        # A cached verification marker never stands in for the journaled inventory.
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); $journal.PSObject.Properties.Remove('protectedInventory')
        $journal.inventoryVerifiedAtUtc = 'cached'
        Write-KbpJsonAtomic $failJournal $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'fail' $state ([string]$journal.reservationToken)
        [void](Start-ScriptChild $case 'recover-cached' $fixtureScript @{ RunId = 'fail'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-cached' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*journaled no protected-save inventory*' -and (Get-Lease).runId -ceq 'fail') "a cached marker retired a run without its inventory: $($outcome.Text)"
    }
    }

    Test-Case 'launcher and deployment order (R1-F5, R1-F7, R2-F2, R2-F7, R3-F5, R3-F7): configuration-only targets, forwarded reservation checked first, baselines before deployment, baselines in the locked pre-staging step, fresh checks before settings, input dispatch and cleanup, retained outcome in its own field' {
        param($case)
        $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'))
        $at = [ordered]@{
            targets = $text.IndexOf('$script:KbpRuntimeEvidenceRoot, (Get-KbpConfiguredGamePath))')
            reserve = $text.IndexOf('$launchLease = Enter-KbpNativeReservation -RunId $launchRunId')
            display = $text.IndexOf('$admissionDisplaySnapshot = Get-KbpSessionDisplaySnapshot')
            loader = $text.IndexOf('$installedLoader = Assert-KbpInstallationPreflight')
            saves = $text.IndexOf('Get-KbpDisposableSavePair -Family $FixtureFamily')
            steamSafety = $text.IndexOf('$steamSafety = Assert-KbpSteamSafety')
            runId = $text.IndexOf('$runId = $launchRunId')
            runIdCheck = $text.IndexOf('throw "Runtime run ID is already present and cannot be reused')
            obligations = $text.IndexOf('$runObligations = [ordered]@{}')
            capture = $text.IndexOf('$launchBaselines = {')
            workingRecheck = $text.IndexOf('throw "The WORKING save changed after it was bound: $($savePair.working.fileName)"')
            deploy = $text.IndexOf('-Obligations $runObligations -BeforeStaging $launchBaselines -Provenance $launchProvenance')
            settings = $text.IndexOf("Test-KbpLaunchLease 'before the windowed game settings'")
            launchCheck = $text.IndexOf('if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }')
            steam = $text.IndexOf('[void](Start-Process -FilePath $SteamPath')
            inputCheck = $text.IndexOf("if (-not (Test-KbpLaunchLease)) { throw `$launchLeaseLost }`n                    try {")
            registryCheck = $text.IndexOf("Invoke-KbpCleanupStep `$launchLatch 'after the game exit wait; before the game registry restoration'")
            workingCheck = $text.IndexOf("Test-KbpLaunchLease 'before the WORKING save rollback'")
            restore = $text.IndexOf('-SkipProtectedSaveComparison -ReservationToken $launchLease.token')
            observe = $text.IndexOf('$finalKingmakerExited = @(Get-Process -Name $script:KbpGameProcessNames')
            release = $text.IndexOf('Complete-KbpRunReservation -StateRoot $script:KbpRuntimeStateRoot -RunId $launchRunId')
            record = $text.IndexOf('$terminal = Write-KbpRunTerminalRecords') }
        $text = $text.Replace("`r`n", "`n")
        $at.inputCheck = $text.IndexOf("if (-not (Test-KbpLaunchLease)) { throw `$launchLeaseLost }`n                    try {")
        $keys = @($at.Keys)
        foreach ($i in 1..($keys.Count - 1)) {
            if ($keys[$i] -ceq 'inputCheck') { continue }
            Assert-That ($at[$keys[$i - 1]] -ge 0 -and $at[$keys[$i]] -gt $at[$keys[$i - 1]]) "launcher order: $($keys[$i - 1]) ($($at[$keys[$i - 1]])) before $($keys[$i]) ($($at[$keys[$i]]))"
        }
        Assert-That ($at.inputCheck -gt 0 -and $text.Contains("Test-KbpLaunchLease 'physical input; after the hover, before the dispatch'") -and
            $text.Contains('if ($null -ne $launchLeaseLost) { throw $launchLeaseLost }')) 'the physical-input loop does not check ownership before each attempt and dispatch'
        Assert-That ($text.Contains('ReservationFailure = $reservationFailure') -and $text.Contains("`$failureParts.Add('Reservation: ' + `$reservationFailure)") -and
            -not $text.Contains('@(Get-KbpRunUnsettledReasons')) 'a retained reservation does not reach its own completion field and the command result'
        $deploy = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Deploy-Local.ps1'))
        $assertAt = $deploy.IndexOf('Assert-KbpNativeReservation -RunId $RunId -Token $ReservationToken')
        $reserveAt = $deploy.IndexOf('$deployLease = Enter-KbpNativeReservation')
        $firstProbe = [Math]::Min($deploy.IndexOf('validate-package.ps1'), $deploy.IndexOf('Assert-KbpInstallationPreflight'))
        Assert-That ($assertAt -gt 0 -and $reserveAt -gt 0 -and $assertAt -lt $firstProbe -and $reserveAt -lt $firstProbe -and
            $deploy.IndexOf('Get-KbpConfiguredGamePath') -lt $reserveAt -and -not $deploy.Substring(0, $reserveAt).Contains('Get-KbpGamePath')) 'deployment probes the installation before its reservation'
        $common = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1'))
        $entry = $common.Substring($common.IndexOf('function Enter-KbpRuntimeTransaction'))
        Assert-That ($entry.IndexOf('Enter-KbpNativeReservation -RunId $RunId -Purpose ''runtime-transaction''') -lt $entry.IndexOf('Assert-KbpNotRunning') -and
            $entry.IndexOf('Enter-KbpNativeReservation -RunId $RunId -Purpose ''runtime-transaction''') -lt $entry.IndexOf('Resolve-Path -LiteralPath $KingmakerInstallDir')) 'the entry observes processes or the installation before its reservation'
    }

    Test-Case 'settlement (R2-F6, R2-F7, R4-F1, R4-F5, R5-F1): a clean settlement counts zero reasons; legacy or interrupted journals stay unsettled; the evidence root is the journal''s; obligations and run-bound receipts need typed evidence once their mutation started; an acknowledged change counts only once resolved' {
        param($case)
        $state = Join-Path $case 'state'; $staging = Join-Path $case 'staging'; $backups = Join-Path $case 'backups'
        New-Item -ItemType Directory -Path $state, $staging, $backups -Force | Out-Null
        $reasons = Get-KbpRunUnsettledReasons $state 'none' $staging $backups
        $consumed = New-Object System.Collections.Generic.List[string]
        foreach ($reason in (Get-KbpRunUnsettledReasons $state 'none' $staging $backups)) { $consumed.Add($reason) }
        Assert-That ($reasons.Count -eq 0 -and $consumed.Count -eq 0 -and (Test-KbpRunSettled $state 'none' $staging $backups)) "a run with no work counts reasons ($($reasons.Count)/$($consumed.Count))"
        New-Item -ItemType Directory -Path (Join-Path $backups 'held') | Out-Null
        Assert-That (-not (Test-KbpRunSettled $state 'held' $staging $backups)) 'an owned backup copy left by a failed entry counts as settled'
        Assert-That (Test-KbpRunSettled $state 'held' $staging $backups @{ created = $false }) 'a pre-existing path counts as the residue of an invocation that created nothing'
        $directory = Join-Path $state 'transactions\r'; New-Item -ItemType Directory -Path $directory -Force | Out-Null
        $path = Join-Path $directory 'transaction.json'
        $evidenceRoot = Join-Path $case 'evidence'; New-Item -ItemType Directory -Path (Join-Path $evidenceRoot 'r') -Force | Out-Null
        $launched = [ordered]@{ format = 'kbp-run-progress/1'; gameLaunchStartedAtUtc = '2026-01-01T00:00:01Z'; gameLaunchObservedAtUtc = '2026-01-01T00:00:02Z' }
        # A windowed run: the declared settings write completed before the launch.
        $windowed = [ordered]@{ format = 'kbp-run-progress/1'; registryWriteStartedAtUtc = '2026-01-01T00:00:00Z'; registryWrites = [ordered]@{ probe = 'DWord:1' }
            registryWriteCompletedAtUtc = '2026-01-01T00:00:00Z'; gameLaunchStartedAtUtc = '2026-01-01T00:00:01Z'; gameLaunchObservedAtUtc = '2026-01-01T00:00:02Z' }
        $unlaunched = [ordered]@{ format = 'kbp-run-progress/1' }
        $journal = { param($Obligations, $Progress = $launched, $Evidence = $evidenceRoot)
            $j = [ordered]@{ status = 'Restored'; restorationVerified = $true; obligations = $Obligations; progress = $Progress }
            if ($null -ne $Evidence) { $j.evidenceRoot = $Evidence }
            Write-KbpJsonAtomic $path $j }
        Write-KbpJsonAtomic $path ([ordered]@{ status = 'Restored'; restorationVerified = 'true'; obligations = [ordered]@{}; evidenceRoot = $evidenceRoot })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'a string-valued verification counts'
        Write-KbpJsonAtomic $path ([ordered]@{ status = 'Restored'; restorationVerified = $true; evidenceRoot = $evidenceRoot })
        Assert-That (((Get-KbpRunUnsettledReasons $state 'r') -join ';') -like '*obligations were never journaled*') 'a journal without obligations (legacy or interrupted) counts as settled'
        & $journal ([ordered]@{}) $launched $null
        Assert-That (((Get-KbpRunUnsettledReasons $state 'r') -join ';') -like '*evidence location is not journaled*') 'a journal without its evidence root counts as settled'
        & $journal ([ordered]@{})
        Assert-That ((Get-KbpRunUnsettledReasons $state 'r').Count -eq 0) 'a proven standalone run with no obligations is unsettled'
        # The Heroism preparation in the journal's evidence folder is reconciled
        # too: undeclared, or declared elsewhere, it is unsettled.
        $heroism = Join-Path $evidenceRoot 'r\heroism-preparation-transaction.json'
        Write-KbpJsonAtomic $heroism ([ordered]@{ runId = 'r'; status = 'BackedUp'; workingPath = (Join-Path $case 'absent-working.zks'); originalSha256 = ('0' * 64) })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'an undeclared, unfinished Heroism preparation was ignored'
        & $journal ([ordered]@{ heroismPreparation = (Join-Path $case 'elsewhere\r\heroism-preparation-transaction.json') })
        Assert-That (((Get-KbpRunUnsettledReasons $state 'r') -join ';') -like '*heroismPreparation is unknown or names another location*') 'a declared alternate location superseded the actual receipt'
        # Declared, at its place, but its mutation (the game launch) never started: no evidence is needed and nothing is replayed.
        & $journal ([ordered]@{ heroismPreparation = $heroism }) $unlaunched
        Assert-That (Test-KbpRunSettled $state 'r') "an unincurred Heroism preparation was required: $((Get-KbpRunUnsettledReasons $state 'r') -join '; ')"
        & $journal ([ordered]@{ heroismPreparation = $heroism })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'an incurred, unfinished Heroism preparation counted as settled'
        Remove-Item -LiteralPath $heroism -Force
        & $journal ([ordered]@{ displayRegistry = '' })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'an empty obligation value counted'
        & $journal ([ordered]@{})
        Write-KbpJsonAtomic (Join-Path $directory 'display-physical.json') ([ordered]@{ runId = 'r'; restored = $false })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'an unlisted run-bound receipt was ignored'
        Remove-Item -LiteralPath (Join-Path $directory 'display-physical.json') -Force
        # A declared baseline whose capture never completed, in a run that never launched, keeps nothing.
        & $journal ([ordered]@{ protectedSaves = (Join-Path $directory 'protected-saves-before.json'); displayPhysical = (Join-Path $directory 'display-physical.json') }) $unlaunched
        Assert-That (Test-KbpRunSettled $state 'r') "an uncaptured, unincurred baseline kept the run unsettled: $((Get-KbpRunUnsettledReasons $state 'r') -join '; ')"
        $obligations = [ordered]@{ protectedSaves = (Join-Path $directory 'protected-saves-before.json'); displayRegistry = (Join-Path $directory 'display-registry.json')
            displayPhysical = (Join-Path $directory 'display-physical.json'); heroismPreparation = $heroism }
        & $journal $obligations $windowed
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'missing evidence of incurred obligations counts as settled'
        Write-KbpJsonAtomic $obligations.protectedSaves ([ordered]@{ runId = 'r'; compared = $true; blocking = @('changed:Manual_1.zks') })
        Write-KbpJsonAtomic $obligations.displayRegistry ([ordered]@{ runId = 'r'; restored = $true })
        Write-KbpJsonAtomic $obligations.displayPhysical ([ordered]@{ runId = 'r'; restored = $true })
        Write-KbpJsonAtomic $obligations.heroismPreparation ([ordered]@{ runId = 'r'; status = 'Prepared' })
        Assert-That ((Get-KbpRunUnsettledReasons $state 'r') -contains 'its protected-save comparison is neither clean nor an acknowledged, resolved change') 'a blocking comparison counts as settled'
        $violations = Join-Path $state 'protected-save-violations'; New-Item -ItemType Directory -Path (Join-Path $violations 'acknowledged') -Force | Out-Null
        Write-KbpJsonAtomic (Join-Path $violations 'r.json') ([ordered]@{ runId = 'r'; blocking = @('changed:Manual_1.zks') })
        Write-KbpJsonAtomic (Join-Path $violations 'acknowledged\r.json') ([ordered]@{ runId = 'r'; violationRecordSha256 = (Get-KbpSha256 (Join-Path $violations 'r.json')) })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'an acknowledged but unresolved change counts as settled'
        $acknowledged = Get-KbpViolationAcknowledgement $state 'r'
        Write-KbpJsonAtomic $obligations.protectedSaves ([ordered]@{ runId = 'r'; compared = $true; blocking = @('changed:Manual_1.zks')
            resolution = [ordered]@{ violationRecordSha256 = $acknowledged.violationRecordSha256; acknowledgementSha256 = $acknowledged.acknowledgementSha256 } })
        Assert-That (Test-KbpRunSettled $state 'r') "a resolved, acknowledged change was refused: $((Get-KbpRunUnsettledReasons $state 'r') -join '; ')"
        [IO.File]::AppendAllText((Join-Path $violations 'r.json'), ' ')
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'a resolution of other record bytes counts'
        Write-KbpJsonAtomic $obligations.protectedSaves ([ordered]@{ runId = 'r'; compared = $true; blocking = @() })
        Remove-Item -LiteralPath $violations -Recurse -Force
        Assert-That (Test-KbpRunSettled $state 'r') "settled evidence was refused: $((Get-KbpRunUnsettledReasons $state 'r') -join '; ')"
        Write-KbpJsonAtomic $obligations.displayRegistry ([ordered]@{ runId = 'other'; restored = $true })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'another run''s receipt counts'
        New-KbpOwnedLock (Join-Path $state 'deployment.lock') 'r' 't'
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'a run with its own lock counts as settled'
    }

    Test-Case 'entry obligations, baselines and provenance (R2-F6, R2-F7, R3-F5, R3-F4, R5-F1): obligations journaled with the first state; baselines taken under the lock before staging; a failure after them keeps the lock and reservation and is settled under that lock; a pre-existing run path is kept and is not the caller''s residue; an owned entry releases only after its local mutex' {
        param($case)
        $hookLab = New-StandInLab $case 'hooked'
        $seen = @{}
        $baselineStep = {
            param([string]$TransactionDirectory)
            $seen.lock = Test-Path -LiteralPath (Join-Path $hookLab 'state\deployment.lock')
            $seen.staged = Test-Path -LiteralPath (Join-Path $hookLab 'staging\hooked')
            $seen.obligations = (Read-KbpJson (Join-Path $TransactionDirectory 'transaction.json')).obligations
            Write-KbpJsonAtomic (Join-Path $TransactionDirectory 'protected-saves-before.json') ([ordered]@{ runId = 'hooked'; compared = $false; blocking = @() })
        }
        $intent = [ordered]@{ protectedSaves = (Join-Path $hookLab 'state\transactions\hooked\protected-saves-before.json') }
        [void](Enter-InProcess $case $hookLab 'hooked' -Extra @{ Obligations = $intent; BeforeStaging = $baselineStep })
        Assert-That ($seen.lock -and -not $seen.staged -and [string]$seen.obligations.protectedSaves -ceq $intent.protectedSaves) "the baseline step did not run under the lock before staging with the journaled obligations: $($seen | ConvertTo-Json -Compress)"
        [void](Restore-InProcess $hookLab 'hooked')
        Assert-That ((Get-Lease).runId -ceq 'hooked') 'a restored run with an outstanding baseline comparison released its reservation'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # A failure after a durable baseline: no in-entry rollback; the run
        # keeps its lock and reservation, and recovery compares the saves
        # under that lock before it restores and releases (lock, then lease).
        $failing = New-StandInLab $case 'failing'
        $failingSaves = Join-Path $case 'failing-saves'; New-SeedSaves $failingSaves
        $failingBaseline = Join-Path $failing 'state\transactions\failing\protected-saves-before.json'
        $failingStep = {
            param([string]$TransactionDirectory)
            [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $TransactionDirectory -RunId 'failing' -Scenario 'live-cast-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'Manual_2_KBP_AUTOMATION_WORKING.zks' -SaveRoot $failingSaves -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $failingSaves))
            throw 'baseline step failed'
        }
        Assert-Throws { Enter-InProcess $case $failing 'failing' -Extra @{ Obligations = [ordered]@{ protectedSaves = $failingBaseline }; BeforeStaging = $failingStep } } 'baseline step failed' 'a failing baseline step'
        Assert-That ([string](Read-KbpJson (Join-Path $failing 'state\transactions\failing\transaction.json')).status -ceq 'Preparing' -and
            (Test-Path -LiteralPath (Join-Path $failing 'state\deployment.lock')) -and (Get-Lease).runId -ceq 'failing') 'a failure after a baseline rolled back, released its lock or released the reservation'
        & $restoreLocal -RunId 'failing' -StateRoot (Join-Path $failing 'state') -EvidenceRoot (Join-Path $failing 'evidence') -Confirm:$false | Out-Null
        $compared = Read-KbpJson $failingBaseline
        Assert-That ((Test-KbpTrue $compared.compared) -and @($compared.blocking).Count -eq 0 -and -not (Test-Path -LiteralPath (Join-Path $failing 'state\protected-save-violations\failing.json')) -and
            -not (Test-Path -LiteralPath (Join-Path $failing 'state\deployment.lock')) -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the kept run was not compared under its lock, restored and released'
        $lab = New-StandInLab $case 'lab'
        $lease = Enter-KbpNativeReservation -RunId 'prov' -Purpose 'test' -StateRoot (Join-Path $lab 'state')
        New-Item -ItemType Directory -Path (Join-Path $lab 'backups\prov') | Out-Null
        [IO.File]::WriteAllText((Join-Path $lab 'backups\prov\earlier.txt'), 'an earlier attempt')
        $provenance = @{ created = $false }
        Assert-Throws { Enter-InProcess $case $lab 'prov' $lease.token -Extra @{ Provenance = $provenance } } 'Run-owned path already exists' 'an entry over a pre-existing run path'
        Assert-That (-not $provenance.created -and (Test-Path -LiteralPath (Join-Path $lab 'backups\prov\earlier.txt')) -and
            (Test-KbpRunSettled (Join-Path $lab 'state') 'prov' (Join-Path $lab 'staging') (Join-Path $lab 'backups') $provenance) -and
            -not (Test-KbpRunSettled (Join-Path $lab 'state') 'prov' (Join-Path $lab 'staging') (Join-Path $lab 'backups'))) 'provenance did not tell a pre-existing path from the entry''s residue'
        Exit-KbpNativeReservation -RunId 'prov' -Token $lease.token -StateRoot (Join-Path $lab 'state')
        # An owned entry whose staging fails rolls back; its reservation goes
        # only after its per-run mutex (observed free when the record is gone).
        $owned = New-StandInLab $case 'owned'
        $badContent = Join-Path $case 'bad-package\KingmakerBuffPlanner'
        New-Item -ItemType Directory -Path $badContent -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $badContent 'Info.json') -Value '{"Id":"KingmakerBuffPlanner"}' -Encoding Ascii
        $badPackage = Join-Path $case 'bad-package.zip'
        [IO.Compression.ZipFile]::CreateFromDirectory((Split-Path -Parent $badContent), $badPackage)
        Assert-Throws { Enter-InProcess $case $owned 'owned' -Extra @{ PackagePath = $badPackage } } 'does not contain the expected standalone mod' 'an owned entry whose staging fails'
        $runMutex = [Threading.Mutex]::new($false, 'Global\KbpRestore-owned')
        $free = $false
        try { $free = $runMutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $free = $true }
        if ($free) { $runMutex.ReleaseMutex() }
        $runMutex.Dispose()
        Assert-That ($free -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and [string](Read-KbpJson (Join-Path $owned 'state\transactions\owned\transaction.json')).status -ceq 'Restored') 'the owned, rolled-back entry kept its reservation or its mutex'
    }

    Test-Case 'recovery order and authority (R3-F4, R1-F6, R1-F11): the reservation is claimed before any sidecar decision; inconsistent retirement metadata and invalid transaction-path values refuse before any change; destinations are rebuilt after the claim; a redirected transaction folder is outside the private boundary' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        $writer = Start-Contender $case 'Enter' 'launcher' $lab 'order' -HoldUntilExitSignal
        Assert-That ((Wait-Signal $case 'launcher' @('active', 'refused')).What -ceq 'active') 'the stand-in launcher did not deploy'
        $statePath = Join-Path $labState 'transactions\order\transaction.json'
        Write-KbpJsonAtomic (Join-Path $labState 'transactions\order\display-physical.json') ([ordered]@{ runId = 'another-run'; restored = $false })
        $restoreArgs = @{ RunId = 'order'; StateRoot = $labState; EvidenceRoot = $labEvidence }
        [void](Start-ScriptChild $case 'under-writer' $restoreLocal $restoreArgs)
        $outcome = Wait-Signal $case 'under-writer' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*still held by its live process $($writer.Id)*") "a sidecar was decided before the reservation: $($outcome.Text)"
        [IO.File]::WriteAllText((Join-Path $case 'signals\launcher.exit'), 'go')
        Assert-That ($writer.WaitForExit(30000)) 'the stand-in launcher did not exit'
        [void](Start-ScriptChild $case 'after-writer' $restoreLocal $restoreArgs)
        $outcome = Wait-Signal $case 'after-writer' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not belong to run order*' -and (Get-Lease).runId -ceq 'order') "the sidecar under both guards: $($outcome.Text)"
        Remove-Item -LiteralPath (Join-Path $labState 'transactions\order\display-physical.json') -Force
        $original = [IO.File]::ReadAllBytes($statePath)
        $token = [string](Get-Lease).token
        # Retirement metadata is checked before the reservation is claimed (the
        # record stays byte-identical); the transaction-path values only after
        # it, under both guards (the claim re-registers the same token).
        foreach ($edit in @(
                @{ Do = { param($j) $j | Add-Member -NotePropertyName reservationReleasedAtUtc -NotePropertyValue $null -Force }; Expect = 'retirement inconsistently'; Claimed = $false },
                @{ Do = { param($j) $j.status = 'Restored'; $j.restorationVerified = $true; $j | Add-Member -NotePropertyName reservationReleasedAtUtc -NotePropertyValue 'soon' -Force }; Expect = 'retirement inconsistently'; Claimed = $false },
                @{ Do = { param($j) $j.PSObject.Properties.Remove('stagedQuarantine') }; Expect = 'no valid stagedQuarantine'; Claimed = $true },
                @{ Do = { param($j) $j.lockPath = (Join-Path $lab 'elsewhere\deployment.lock') }; Expect = 'no valid lockPath'; Claimed = $true },
                @{ Do = { param($j) $j.originalBackup = (Join-Path $lab 'backups\other-run\Mods.original') }; Expect = 'no valid originalBackup'; Claimed = $true },
                @{ Do = { param($j) $j.modsPath = '' }; Expect = 'no valid modsPath'; Claimed = $true })) {
            $journal = Read-KbpJson $statePath
            & $edit.Do $journal
            Write-KbpJsonAtomic $statePath $journal
            $tree = Get-TreeText $lab; $leaseHash = Get-LeaseHash
            [void](Start-ScriptChild $case 'edited' $restoreLocal $restoreArgs)
            $outcome = Wait-Signal $case 'edited' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*$($edit.Expect)*") "admission ($($edit.Expect)): $($outcome.Text)"
            $leaseKept = if ($edit.Claimed) { (Get-Lease).runId -ceq 'order' -and [string](Get-Lease).token -ceq $token } else { (Get-LeaseHash) -ceq $leaseHash }
            Assert-That ((Get-TreeText $lab) -ceq $tree -and $leaseKept) "a refused admission changed something ($($edit.Expect))"
            Remove-Item -LiteralPath (Join-Path $case 'signals\edited.refused') -Force
            [IO.File]::WriteAllBytes($statePath, $original)
        }
        [void](Start-ScriptChild $case 'finish' $restoreLocal $restoreArgs)
        Assert-That ((Wait-Signal $case 'finish' @('done', 'refused')).What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the valid recovery did not finish and retire'
        # A redirected per-run transaction folder refuses before anything is written through it.
        $outside = Join-Path $env:TEMP ('kbp-outside-' + [Guid]::NewGuid().ToString('N'))
        Move-Item -LiteralPath (Join-Path $labState 'transactions\order') -Destination $outside
        try {
            New-Item -ItemType Junction -Path (Join-Path $labState 'transactions\order') -Target $outside | Out-Null
            $outsideTree = Get-TreeText $outside
            Assert-Throws { & $restoreLocal @restoreArgs -Confirm:$false } 'refused for a shared target' 'a redirected transaction folder'
            Assert-That ((Get-TreeText $outside) -ceq $outsideTree -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'something was written through the redirected transaction folder'
        }
        finally {
            if (Test-Path -LiteralPath (Join-Path $labState 'transactions\order')) { [IO.Directory]::Delete((Join-Path $labState 'transactions\order')) }
            Remove-Item -LiteralPath $outside -Recurse -Force
        }
    }

    Test-Case 'released retries and protected-save resolution (R4-F4, R4-F5, R5-F7): a released run is only verified, never rebound; an interrupted retirement is journaled by the next recovery and a successor is kept; a kept run''s acknowledged, restored change is resolved beside the first comparison and retired' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        $statePath = Enter-InProcess $case $lab 'done'
        [void](Restore-InProcess $lab 'done')
        $journalHash = Get-KbpSha256 $statePath
        & $restoreLocal -RunId 'done' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false | Out-Null
        Assert-That ((Get-KbpSha256 $statePath) -ceq $journalHash -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'a settled released run was rebound or kept a reservation'
        # A released run with outstanding evidence refuses without being reopened.
        Write-KbpJsonAtomic (Join-Path (Split-Path -Parent $statePath) 'display-physical.json') ([ordered]@{ runId = 'done'; restored = $false })
        Assert-Throws { & $restoreLocal -RunId 'done' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'retirement is journaled but it is not settled' 'a released run with outstanding evidence'
        Assert-That ((Get-KbpSha256 $statePath) -ceq $journalHash -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'a refused released retry reopened the run or kept a reservation'
        Remove-Item -LiteralPath (Join-Path (Split-Path -Parent $statePath) 'display-physical.json') -Force
        # An interrupted retirement (record removed, completion not journaled) is journaled by the next recovery; a successor's record stays.
        $journal = Read-KbpJson $statePath
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc')
        $journal | Add-Member -NotePropertyName reservationRetiringToken -NotePropertyValue ([string]$journal.reservationToken)
        # The attempt set the record's deletion disposition (R8-F6).
        $journal | Add-Member -NotePropertyName reservationRetirementAttempt -NotePropertyValue 'attempt-1'
        $journal | Add-Member -NotePropertyName reservationRetirementDisposed -NotePropertyValue 'attempt-1'
        Write-KbpJsonAtomic $statePath $journal
        Set-Lease 'KingmakerFlight' 4 'successor'
        $successor = Get-LeaseHash
        Assert-Throws { & $restoreLocal -RunId 'done' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'reserved by KingmakerFlight run successor' 'recovery of an interrupted retirement under a successor'
        $journal = Read-KbpJson $statePath
        Assert-That ((Get-LeaseHash) -ceq $successor -and $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc'] -and
            $null -eq $journal.PSObject.Properties['reservationRetiringToken']) 'the completed retirement was not journaled, or the successor changed'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # A kept run (its comparison found a change): acknowledged, then restored by hand, then resolved and retired.
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $resDirectory = Join-Path $labState 'transactions\res'
        $baseline = Join-Path $resDirectory 'protected-saves-before.json'
        $capture = { param([string]$TransactionDirectory)
            [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $TransactionDirectory -RunId 'res' -Scenario 'live-cast-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'Manual_2_KBP_AUTOMATION_WORKING.zks' -SaveRoot $saveRoot -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $saveRoot)) }
        $resState = Enter-InProcess $case $lab 'res' -Extra @{ Obligations = [ordered]@{ protectedSaves = $baseline }; BeforeStaging = $capture }
        $player = Join-Path $saveRoot 'Manual_400_PlayerCampaign.zks'
        $playerBytes = [IO.File]::ReadAllBytes($player)
        [IO.File]::AppendAllText($player, 'changed by the run')
        Assert-Throws { & $restoreLocal -RunId 'res' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'Protected saves changed during run res' 'the comparison of a changed save'
        Assert-That ([string](Read-KbpJson $resState).status -ceq 'Restored' -and (Get-Lease).runId -ceq 'res') 'the changed run was not restored with its reservation kept'
        Assert-Throws { & $restoreLocal -RunId 'res' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'is not settled' 'an unacknowledged change'
        & (Join-Path $PSScriptRoot 'Confirm-KbpProtectedSaveReview.ps1') -RunId 'res' -ReviewedBy 'gate' -Note 'stand-in review' -StateRoot $labState -Confirm:$false | Out-Null
        Assert-Throws { & $restoreLocal -RunId 'res' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'is not settled' 'an acknowledged change whose saves were not restored'
        Assert-That ($null -eq (Read-KbpJson $baseline).PSObject.Properties['resolution'] -and (Get-Lease).runId -ceq 'res') 'an unrestored change was resolved or released'
        [IO.File]::WriteAllBytes($player, $playerBytes)
        & $restoreLocal -RunId 'res' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false | Out-Null
        $resolved = Read-KbpJson $baseline
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath)) -and $null -ne $resolved.PSObject.Properties['resolution'] -and (Test-KbpTrue $resolved.compared) -and
            @($resolved.blocking) -ccontains 'changed:Manual_400_PlayerCampaign.zks' -and $null -ne (Read-KbpJson $resState).PSObject.Properties['reservationReleasedAtUtc']) 'the resolved change was not recorded beside the first comparison and retired'
    }

    Test-Case 'retirement command (R3-F6, R5-F6): the owner''s exceptional retirement deletes only the inspected bytes through the same exclusive handle, under the mutex, and only an ambiguous record or this lab''s own record with an exited writer' {
        param($case)
        $clear = Join-Path $PSScriptRoot 'Clear-KbpNativeReservation.ps1'
        New-Item -ItemType Directory -Path $env:KBP_TEST_RESERVATION_ROOT -Force | Out-Null
        [IO.File]::WriteAllText((Get-LeasePath), '{ unreadable')
        $inspected = Get-LeaseHash
        Set-Lease 'KingmakerFlight' 4 'successor'
        $successor = Get-LeaseHash
        Assert-Throws { & $clear -RecordSha256 $inspected -Confirm:$false } 'not the one inspected' 'clearing a replaced record'
        Assert-That ((Get-LeaseHash) -ceq $successor) 'the successor record changed'
        Assert-Throws { & $clear -RecordSha256 $successor -Confirm:$false } 'resolved in that lab' 'clearing a peer''s record with its exact digest'
        Assert-That ((Get-LeaseHash) -ceq $successor) 'the peer record changed'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        $live = Enter-KbpNativeReservation -RunId 'live' -Purpose 'test' -StateRoot (Join-Path $case 'state')
        Assert-Throws { & $clear -RecordSha256 (Get-LeaseHash) -Confirm:$false } 'is running or not conclusively exited' 'clearing a live writer''s record with its exact digest'
        Assert-That ((Get-Lease).token -ceq $live.token) 'the live record changed'
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'abandoned' (Join-Path $case 'state') ('a' * 32)
        & $clear -RecordSha256 (Get-LeaseHash) -Confirm:$false | Out-Null
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'an own record with an exited writer was not removed'
        # A record held open by another process cannot be swapped under the clearing handle: it refuses, and the record stays.
        [IO.File]::WriteAllText((Get-LeasePath), '{ unreadable')
        $inspected = Get-LeaseHash
        $shared = [IO.File]::Open((Get-LeasePath), [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
        $handles.Add($shared)
        Assert-Throws { & $clear -RecordSha256 $inspected -Confirm:$false } 'being used by another process' 'clearing a record another handle holds'
        $shared.Dispose()
        Assert-That ((Get-LeaseHash) -ceq $inspected) 'the held record changed'
        $convention = Get-KbpReservationConvention
        $holder = New-Object System.Threading.Mutex($false, [string]$convention.MutexName)
        [void]$holder.WaitOne()
        try {
            [void](Start-ScriptChild $case 'clear-busy' $clear @{ RecordSha256 = $inspected })
            Start-Sleep -Milliseconds 1500
            Assert-That (Test-Path -LiteralPath (Get-LeasePath)) 'the record was removed while another process held the mutex'
        }
        finally { $holder.ReleaseMutex(); $holder.Dispose() }
        Assert-That ((Wait-Signal $case 'clear-busy' @('done', 'refused')).What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the inspected ambiguous record was not removed once the mutex was free'
    }

    Test-Case 'completion record (R4-F1, R4-F2): a kept reservation is recorded in its own field; an isolated display failure stays recoverable; an added failure is still refused; an unreadable journal still yields the record' {
        param($case)
        . (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
        $diagnostic = 'Physical display state changed during run disp: primarySize:1920x1080->1280x720. Refusing to overwrite a potentially newer user change; the pending snapshot must be reviewed before another run.'
        $failure = 'Mods restoration failed for disp (Restore-Local.ps1 -RunId disp recovers it once the cause is fixed): ' + $diagnostic + ' | ' +
            'Display/game-settings restoration verification failed after the windowed run (Restore-Local.ps1 -RunId disp retries or preserves it for review): ' + $diagnostic
        $common = @{ RunId = 'disp'; Scenario = 'live-workspace-qual'; FixtureFamily = 'Automation'; ProfileId = 'native-only'; GameResultStatus = 'PASS'
            HarnessSucceeded = $true; KingmakerExited = $true; ProtectedSavesCompared = $true; ProtectedSavesApplicable = $true }
        $record = New-KbpRunCompletionRecord @common -RestoreFailure $failure -ReservationFailure 'Kingmaker native-test reservation kept for the owner (run disp is not verified restored: x)'
        Assert-That (-not $record.complete -and [string]$record.reservationFailure -like 'Kingmaker native-test reservation kept*' -and $record.restorationFailure -ceq $failure) 'the kept reservation was not recorded apart'
        Assert-KbpDisplayOnlyFailure ([pscustomobject]$record) 'disp'
        $added = New-KbpRunCompletionRecord @common -RestoreFailure ($failure + ' | another failure')
        Assert-Throws { Assert-KbpDisplayOnlyFailure ([pscustomobject]$added) 'disp' } 'does not establish an isolated display verification failure' 'an added failure'
        $clean = New-KbpRunCompletionRecord @common
        Assert-That ($null -eq $clean.reservationFailure) 'a released reservation was recorded as kept'
        $unreadable = Join-Path $case 'transaction.json'
        [IO.File]::WriteAllText($unreadable, '{ not json')
        $fromUnreadable = New-KbpRunCompletionRecord @common -TransactionStatePath $unreadable
        Assert-That (-not $fromUnreadable.complete -and -not $fromUnreadable.restorationVerified -and -not [string]::IsNullOrEmpty([string]$fromUnreadable.transactionStateError)) 'an unreadable journal suppressed or passed the terminal record'
    }

    Test-Case 'teardown journal (R4-F3, R4-F8): a delayed confirmation refuses a changed manifest; a teardown stopped after its first deletion is finished from its journal (its root and pair only) by a separate -Recover; a deleted file that is back is an incident; a completed teardown is only verified' {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'; $archive = Join-Path $case 'archive'
        & $fixtureScript -RunId 'boot' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot $archive -Confirm:$false | Out-Null
        $manifestPath = Join-Path $archive 'fixture-manifest.json'
        $pair = @(Get-FixturePair $saveRoot)
        Assert-That ($pair.Count -eq 2) 'the bootstrap did not create the pair'
        $savesText = Get-TreeText $saveRoot
        Request-Pause 'teardown-confirmation'
        [void](Start-ScriptChild $case 'delayed' $fixtureScript @{ RunId = 'td-delayed'; SaveRoot = $saveRoot; StateRoot = $state; ManifestPath = $manifestPath } @('Teardown'))
        Wait-Pause 'teardown-confirmation'
        $manifestBytes = [IO.File]::ReadAllBytes($manifestPath)
        $changed = Read-KbpJson $manifestPath
        $changed | Add-Member -NotePropertyName note -NotePropertyValue 'changed while the owner confirmed'
        Write-KbpJsonAtomic $manifestPath $changed
        Release-Pause 'teardown-confirmation'
        $outcome = Wait-Signal $case 'delayed' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*manifest changed*') "the delayed teardown: $($outcome.Text)"
        Assert-That ((Get-TreeText $saveRoot) -ceq $savesText -and -not (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
            -not (Test-Path -LiteralPath (Join-Path $state 'td-delayed\teardown.json'))) 'the refused teardown changed something or kept a guard'
        [IO.File]::WriteAllBytes($manifestPath, $manifestBytes)
        Clear-Pauses
        Request-Pause 'teardown-between-deletions'
        $stopped = Start-ScriptChild $case 'stopped' $fixtureScript @{ RunId = 'td'; SaveRoot = $saveRoot; StateRoot = $state; ManifestPath = $manifestPath } @('Teardown')
        Wait-Pause 'teardown-between-deletions'
        Release-Pause 'teardown-between-deletions' 'abort'
        Assert-That ((Wait-Signal $case 'stopped' @('done', 'refused')).What -ceq 'refused' -and $stopped.WaitForExit(30000)) 'the stopped teardown did not fail'
        $journalPath = Join-Path $state 'td\teardown.json'
        $journal = Read-KbpJson $journalPath
        $baselineFile = Join-Path $saveRoot ([string](Read-KbpJson $manifestPath).baseline.fileName)
        $workingFile = Join-Path $saveRoot ([string](Read-KbpJson $manifestPath).working.fileName)
        Assert-That ([string]$journal.status -ceq 'Deleting' -and @($journal.deleted) -contains $baselineFile -and [string]$journal.saveRoot -eq $saveRoot -and -not (Test-Path -LiteralPath $baselineFile) -and
            (Test-Path -LiteralPath $workingFile) -and (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and (Get-Lease).runId -ceq 'td') 'the stopped teardown did not keep its journal, lock and reservation'
        Clear-Pauses
        # Another save root (a copy with a matching inventory) is never the consented one.
        $copyRoot = Join-Path $case 'saves-copy'
        Copy-Item -LiteralPath $saveRoot -Destination $copyRoot -Recurse
        $copyText = Get-TreeText $copyRoot
        [void](Start-ScriptChild $case 'recover-copy' $fixtureScript @{ RunId = 'td'; SaveRoot = $copyRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-copy' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*names save root*' -and (Get-TreeText $copyRoot) -ceq $copyText -and (Test-Path -LiteralPath $workingFile) -and
            (Get-Lease).runId -ceq 'td') "recovery used another save root: $($outcome.Text)"
        [void](Start-ScriptChild $case 'recover-td' $fixtureScript @{ RunId = 'td'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-td' @('done', 'refused')
        $journal = Read-KbpJson $journalPath
        Assert-That ($outcome.What -ceq 'done' -and @(Get-FixturePair $saveRoot).Count -eq 0 -and -not (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and
            -not (Test-Path -LiteralPath (Get-LeasePath)) -and [string]$journal.status -ceq 'Completed' -and $null -ne $journal.PSObject.Properties['inventoryVerifiedSha256'] -and
            $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']) "the journaled teardown was not finished: $($outcome.Text)"
        # A completed teardown whose retirement was lost is only verified (nothing is deleted); a deleted file that is back is an incident.
        $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); Write-KbpJsonAtomic $journalPath $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'td' $state ([string]$journal.reservationToken)
        Copy-Item -LiteralPath (Join-Path $archive (Split-Path -Leaf $baselineFile)) -Destination $baselineFile
        [void](Start-ScriptChild $case 'recover-back' $fixtureScript @{ RunId = 'td'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'recover-back' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*is back*' -and (Test-Path -LiteralPath $baselineFile) -and (Get-Lease).runId -ceq 'td' -and
            [string](Read-KbpJson $journalPath).reappeared -eq $baselineFile) "a deleted file that came back was not an incident: $($outcome.Text)"
    }

    Test-Case 'bootstrap retirement from actual results (R5-F2, R4-F8, R1-F7): a lock this run could not remove keeps the reservation (a same-run replacement, a failed staging rollback); a full verified rollback releases it; a record lost between rollback deletions stops the next deletion and an unreadable record still leaves its incident' {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'
        $lockPath = Join-Path $state 'fixture.lock'
        Request-Pause 'bootstrap-lock-release'
        [void](Start-ScriptChild $case 'replaced' $fixtureScript @{ RunId = 'replaced'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-replaced'); FailAfterStage = 'Staged' })
        Wait-Pause 'bootstrap-lock-release'
        Remove-Item -LiteralPath $lockPath -Force
        New-KbpOwnedLock $lockPath 'replaced' ([Guid]::NewGuid().ToString('N'))
        $lockHash = Get-KbpSha256 $lockPath
        Release-Pause 'bootstrap-lock-release'
        Assert-That ((Wait-Signal $case 'replaced' @('done', 'refused')).What -ceq 'refused') 'the failed bootstrap succeeded'
        Assert-That ((Get-KbpSha256 $lockPath) -ceq $lockHash -and @(Get-FixturePair $saveRoot).Count -eq 0 -and (Get-Lease).runId -ceq 'replaced') 'the replacement lock was removed, the save folder changed, or the reservation was released'
        Remove-Item -LiteralPath $lockPath -Force
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        $stagedState = Join-Path $case 'fixture-state-staged'
        [void](Start-ScriptChild $case 'staged' $fixtureScript @{ RunId = 'staged'; SaveRoot = $saveRoot; StateRoot = $stagedState; ArchiveRoot = (Join-Path $case 'archive-staged'); FailAfterStage = 'Staged' } @('FailRollback'))
        Assert-That ((Wait-Signal $case 'staged' @('done', 'refused')).What -ceq 'refused') 'the failed bootstrap succeeded'
        Assert-That ((Test-Path -LiteralPath (Join-Path $stagedState 'fixture.lock')) -and (Get-Lease).runId -ceq 'staged') 'a failed staging rollback released the reservation while its lock remains'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        [void](Start-ScriptChild $case 'published' $fixtureScript @{ RunId = 'published'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-published'); FailAfterStage = 'Published' })
        Assert-That ((Wait-Signal $case 'published' @('done', 'refused')).What -ceq 'refused') 'the failed bootstrap succeeded'
        $published = Read-KbpJson (Join-Path $state 'published\transaction.json')
        Assert-That (-not (Test-Path -LiteralPath $lockPath) -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and [string]$published.status -ceq 'RolledBack' -and
            $null -ne $published.PSObject.Properties['inventoryVerifiedSha256'] -and $null -ne $published.PSObject.Properties['reservationReleasedAtUtc'] -and
            @(Get-FixturePair $saveRoot).Count -eq 0) 'a fully verified rollback kept its reservation'
        Request-Pause 'rollback-deleted'
        [void](Start-ScriptChild $case 'rollback' $fixtureScript @{ RunId = 'rb'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-rb'); FailAfterStage = 'Published' })
        Wait-Pause 'rollback-deleted'
        $remaining = @(Get-FixturePair $saveRoot)
        Assert-That ($remaining.Count -eq 1) "the rollback paused with $($remaining.Count) fixture files"
        $exclusive = [IO.File]::Open((Get-LeasePath), [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        $handles.Add($exclusive)
        Release-Pause 'rollback-deleted'
        $outcome = Wait-Signal $case 'rollback' @('done', 'refused')
        $exclusive.Dispose()
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*') "the rollback went on after the record became unreadable: $($outcome.Text)"
        Assert-That (Test-Path -LiteralPath $remaining[0].FullName) 'a deletion happened after the loss'
        $incident = Read-KbpJson (Join-Path $state 'rb\reservation-incident.json')
        Assert-That ([string]$incident.recordSha256 -ceq 'unavailable' -and (Get-Lease).runId -ceq 'rb') 'the unreadable record''s incident was not kept, or the record changed'
    }

    Test-Case 'older fixture journal (R5-F5): a fresh reservation for a journal that names none is bound to it before rollback; a recovery stopped after its first deletion is continued by the next' {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'
        # A bootstrap whose own rollback stops after its first deletion (lock and journal kept), recorded as an older journal without a token.
        Request-Pause 'rollback-deleted'
        [void](Start-ScriptChild $case 'fail' $fixtureScript @{ RunId = 'old'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive'); FailAfterStage = 'Published' })
        Wait-Pause 'rollback-deleted'
        Release-Pause 'rollback-deleted' 'abort'
        Assert-That ((Wait-Signal $case 'fail' @('done', 'refused')).What -ceq 'refused' -and @(Get-FixturePair $saveRoot).Count -eq 1) 'the stopped bootstrap rollback did not leave one fixture file'
        $journalPath = Join-Path $state 'old\transaction.json'
        $journal = Read-KbpJson $journalPath
        $journal.PSObject.Properties.Remove('reservationToken'); Write-KbpJsonAtomic $journalPath $journal
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        Request-Pause 'rollback-deleted'
        [void](Start-ScriptChild $case 'first' $fixtureScript @{ RunId = 'old'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        Wait-Pause 'rollback-deleted'
        Release-Pause 'rollback-deleted' 'abort'
        Assert-That ((Wait-Signal $case 'first' @('done', 'refused')).What -ceq 'refused') 'the stopped recovery succeeded'
        $journal = Read-KbpJson $journalPath
        Assert-That ([string]$journal.reservationToken -ceq [string](Get-Lease).token -and @(Get-FixturePair $saveRoot).Count -eq 0 -and
            (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and [string]$journal.status -cne 'RolledBack') 'the fresh reservation was not bound before the rollback, or the stopped recovery finished'
        Clear-Pauses
        [void](Start-ScriptChild $case 'second' $fixtureScript @{ RunId = 'old'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'second' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'done' -and @(Get-FixturePair $saveRoot).Count -eq 0 -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
            -not (Test-Path -LiteralPath (Join-Path $state 'fixture.lock'))) "the next recovery did not continue the bound reservation: $($outcome.Text)"
    }

    Test-Case 'launcher admission (R4-F8, R5-F3): an allowance-bound scenario without -RunId refuses before anything is reserved; the public launcher reserves before its first read and refuses a held reservation; without -RunId it reserves under the generated run ID; under private lab roots it always stops at the test boundary and releases' {
        param($case)
        $testLab = Join-Path $case 'lab'
        New-Item -ItemType Directory -Path $testLab | Out-Null
        $launcher = Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'
        $priorLabRoot = $env:KBP_TEST_LAB_ROOT
        $env:KBP_TEST_LAB_ROOT = $testLab
        try {
            foreach ($scenario in @('live-cast-probe', 'live-cast-qual', 'live-classic-cast', 'live-workspace-physical')) {
                [void](Start-ScriptChild $case "mandatory-$scenario" $launcher @{ Scenario = $scenario; TimeoutSeconds = '900' })
                $outcome = Wait-Signal $case "mandatory-$scenario" @('done', 'refused')
                Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*$scenario requires an explicit -RunId matching the allowance*" -and
                    -not (Test-Path -LiteralPath (Get-LeasePath)) -and @(Get-ChildItem -LiteralPath $testLab -Force).Count -eq 0) "the mandatory run ID of ${scenario}: $($outcome.Text)"
            }
            Set-Lease 'KingmakerWakingRune' 4 'wr'
            $hash = Get-LeaseHash
            [void](Start-ScriptChild $case 'held' $launcher @{ RunId = 'explicit-run' })
            $outcome = Wait-Signal $case 'held' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*reserved by KingmakerWakingRune run wr*') "the launcher under a held reservation: $($outcome.Text)"
            Assert-That ((Get-LeaseHash) -ceq $hash -and @(Get-ChildItem -LiteralPath $testLab -Force).Count -eq 0) 'the refused launcher changed the record or created something'
            Remove-Item -LiteralPath (Get-LeasePath) -Force
            Request-Pause 'launch-reserved'
            [void](Start-ScriptChild $case 'generated' $launcher @{ Scenario = 'mod-load-smoke' })
            Wait-Pause 'launch-reserved'
            $lease = Get-Lease
            Assert-That ([string]$lease.runId -cmatch '^[0-9]{8}T[0-9]{13}Z-mod-load-smoke$' -and [string]$lease.purpose -ceq 'runtime-launch' -and
                [string]$lease.stateRoot -eq (Join-Path $testLab 'runtime-state')) "the generated run's reservation: $($lease | ConvertTo-Json -Compress)"
            Release-Pause 'launch-reserved' 'abort'
            $outcome = Wait-Signal $case 'generated' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*Stopped by the test at launch-reserved*' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
                @(Get-ChildItem -LiteralPath $testLab -Force).Count -eq 0) "the stopped launcher kept its reservation or created something: $($outcome.Text)"
            Clear-Pauses
            [void](Start-ScriptChild $case 'boundary' $launcher @{ RunId = 'boundary-run' })
            $outcome = Wait-Signal $case 'boundary' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*Stopped at the private test boundary*' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
                @(Get-ChildItem -LiteralPath $testLab -Force).Count -eq 0) "the launcher went past the private test boundary: $($outcome.Text)"
        }
        finally { $env:KBP_TEST_LAB_ROOT = $priorLabRoot }
    }

    Test-Case 'unincurred receipts and run destinations (R5-F1, R6-F1, R2-F7): a receipt whose mutation never started is closed without replay and an uncaptured one keeps nothing; staging is removed only as the folder the run created and marked; destinations aliasing another role refuse; the evidence root is the journal''s' {
        param($case)
        # A failure after the baseline step, before any mutation: the display
        # receipt is closed without replay (the display is never read), an
        # uncaptured registry obligation keeps nothing, and the saves are
        # compared under the held lock.
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        $saves = Join-Path $case 'saves'; New-SeedSaves $saves
        $transactionDirectory = Join-Path $labState 'transactions\pre'
        $display = [pscustomobject]@{ primarySize = '1920x1080'; primaryWidth = 1920; primaryHeight = 1080; virtualLeft = 0; virtualTop = 0; virtualWidth = 1920; virtualHeight = 1080; monitorCount = 1 }
        $step = { param([string]$TransactionDirectory)
            [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $TransactionDirectory -RunId 'pre' -Scenario 'live-cast-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'Manual_2_KBP_AUTOMATION_WORKING.zks' -SaveRoot $saves -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $saves))
            Save-KbpPhysicalDisplaySnapshotFile -Path (Join-Path $TransactionDirectory 'display-physical.json') -Snapshot $display -RunId 'pre' -ExpectedWindowSize '1280x720'
            throw 'stopped before the registry capture' }
        $declared = [ordered]@{ protectedSaves = (Join-Path $transactionDirectory 'protected-saves-before.json'); displayPhysical = (Join-Path $transactionDirectory 'display-physical.json')
            displayRegistry = (Join-Path $transactionDirectory 'display-registry.json') }
        Assert-Throws { Enter-InProcess $case $lab 'pre' -Extra @{ Obligations = $declared; BeforeStaging = $step } } 'stopped before the registry capture' 'a baseline step stopped before its last capture'
        & $restoreLocal -RunId 'pre' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false | Out-Null
        $closed = Read-KbpJson (Join-Path $transactionDirectory 'display-physical.json')
        Assert-That ((Test-KbpTrue $closed.restored) -and $closed.incurred -eq $false -and $null -eq $closed.PSObject.Properties['observedAfter'] -and
            -not (Test-Path -LiteralPath (Join-Path $transactionDirectory 'display-registry.json')) -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'an unincurred receipt was replayed or verified, or the run was not settled'
        # Staging that is not the run's marked folder is kept and fails the restoration.
        $statePath = Enter-InProcess $case $lab 'marked'
        $journal = Read-KbpJson $statePath
        New-Item -ItemType Directory -Path ([string]$journal.stagingRunRoot) -Force | Out-Null
        Remove-Item -LiteralPath (Join-Path ([string]$journal.stagingRunRoot) '.kbp-staging-owner') -Force -ErrorAction SilentlyContinue
        [IO.File]::WriteAllText((Join-Path ([string]$journal.stagingRunRoot) 'other.txt'), 'not the run''s')
        Assert-Throws { Restore-InProcess $lab 'marked' } 'not the one this run created' 'restoring over an unmarked staging folder'
        Assert-That ((Test-Path -LiteralPath (Join-Path ([string]$journal.stagingRunRoot) 'other.txt')) -and (Get-Lease).runId -ceq 'marked') 'an unmarked staging folder was removed, or the failed restoration released its reservation'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # A staging path aliasing the backup role refuses before any change.
        $alias = New-StandInLab $case 'alias'
        $aliasState = Enter-InProcess $case $alias 'aliased'
        $aliasJournal = Read-KbpJson $aliasState
        Restore-InProcess $alias 'aliased' | Out-Null
        $aliasJournal = Read-KbpJson $aliasState
        $aliasJournal.status = 'Active'; $aliasJournal.restorationVerified = $false
        $aliasJournal.PSObject.Properties.Remove('reservationReleasedAtUtc')
        $aliasJournal.stagingRunRoot = (Join-Path $alias 'backups\aliased')
        Write-KbpJsonAtomic $aliasState $aliasJournal
        New-KbpOwnedLock (Join-Path $alias 'state\deployment.lock') 'aliased' ([string]$aliasJournal.token)
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'aliased' (Join-Path $alias 'state') ([string]$aliasJournal.reservationToken)
        $tree = Get-TreeText $alias
        Assert-Throws { & $restoreLocal -RunId 'aliased' -StateRoot (Join-Path $alias 'state') -EvidenceRoot (Join-Path $alias 'evidence') -Confirm:$false } 'alias each other' 'a staging path aliasing the backup folder'
        Assert-That ((Get-TreeText $alias) -ceq $tree) 'an aliased destination was acted on'
        # Another evidence root than the journal's refuses.
        Assert-Throws { & $restoreLocal -RunId 'aliased' -StateRoot (Join-Path $alias 'state') -EvidenceRoot (Join-Path $case 'elsewhere') -Confirm:$false } 'names the evidence root' 'a recovery with another evidence root'
    }

    Test-Case 'handle-bound reservation updates (R6-F8, R5-F7, R6-F5): release and takeover verify and remove the same file; a held record refuses with its incident; a failed completion write is journaled by the next recovery; a lost removal is never recorded as completed; an undecodable pre-existing journal never strands a fresh claim' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $lease = Enter-KbpNativeReservation -RunId 'held' -Purpose 'test' -StateRoot (Join-Path $lab 'state')
        New-Item -ItemType Directory -Path (Join-Path $lab 'state\transactions\held') -Force | Out-Null
        $holder = [IO.File]::Open((Get-LeasePath), [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
        $handles.Add($holder)
        $hash = $null
        Assert-Throws { Exit-KbpNativeReservation -RunId 'held' -Token $lease.token -StateRoot (Join-Path $lab 'state') -IncidentDirectory (Join-Path $lab 'state\transactions\held') } 'does not hold its Kingmaker native-test reservation' 'a release while another handle holds the record'
        $holder.Dispose()
        Assert-That ((Get-Lease).token -ceq $lease.token -and (Test-Path -LiteralPath (Join-Path $lab 'state\transactions\held\reservation-incident.json'))) 'the held record changed or its incident was not kept'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # A completion write that fails after the removal: reported, then journaled by the next recovery.
        $entry = Start-Contender $case 'Enter' 'e1' $lab 'journaled'
        Assert-That ((Wait-Signal $case 'e1' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $statePath = Join-Path $lab 'state\transactions\journaled\transaction.json'
        Request-Pause 'retirement-removed'
        [void](Start-ScriptChild $case 'retire' $restoreLocal @{ RunId = 'journaled'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        Wait-Pause 'retirement-removed'
        (Get-Item -LiteralPath $statePath).IsReadOnly = $true
        Release-Pause 'retirement-removed'
        $outcome = Wait-Signal $case 'retire' @('done', 'refused')
        (Get-Item -LiteralPath $statePath).IsReadOnly = $false
        $journal = Read-KbpJson $statePath
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath)) -and $null -ne $journal.PSObject.Properties['reservationRetiringToken'] -and
            $null -eq $journal.PSObject.Properties['reservationReleasedAtUtc']) "the removed but unjournaled retirement: $($outcome.What) $($outcome.Text)"
        Clear-Pauses
        # An earlier incident of the run is preserved; the verified attempt's outcome is still journaled (R8-F6).
        $earlierIncident = Join-Path (Split-Path -Parent $statePath) 'reservation-incident.json'
        Write-KbpJsonAtomic $earlierIncident ([ordered]@{ runId = 'journaled'; progress = 'an earlier operation' })
        $earlierHash = Get-KbpSha256 $earlierIncident
        & $restoreLocal -RunId 'journaled' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false | Out-Null
        $journal = Read-KbpJson $statePath
        Assert-That ($null -ne $journal.PSObject.Properties['reservationReleasedAtUtc'] -and $null -eq $journal.PSObject.Properties['reservationRetiringToken'] -and
            -not (Test-Path -LiteralPath (Get-LeasePath)) -and (Get-KbpSha256 $earlierIncident) -ceq $earlierHash) 'the next recovery did not journal the completed retirement, or the earlier incident changed'
        # A removal refused because the reservation was replaced: journaled as refused, never as completed.
        $entry = Start-Contender $case 'Enter' 'e2' $lab 'lost'
        Assert-That ((Wait-Signal $case 'e2' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $lostState = Join-Path $lab 'state\transactions\lost\transaction.json'
        Request-Pause 'retirement-pending'
        [void](Start-ScriptChild $case 'lose' $restoreLocal @{ RunId = 'lost'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        Wait-Pause 'retirement-pending'
        Set-Lease 'KingmakerFlight' 4 'successor'
        $successor = Get-LeaseHash
        Release-Pause 'retirement-pending'
        Assert-That ((Wait-Signal $case 'lose' @('done', 'refused')).What -ceq 'refused') 'a removal under a successor succeeded'
        Clear-Pauses
        Assert-Throws { & $restoreLocal -RunId 'lost' -StateRoot (Join-Path $lab 'state') -EvidenceRoot (Join-Path $lab 'evidence') -Confirm:$false } 'does not hold its Kingmaker native-test reservation' 'recovery after a lost removal'
        $journal = Read-KbpJson $lostState
        Assert-That ((Get-LeaseHash) -ceq $successor -and $null -eq $journal.PSObject.Properties['reservationReleasedAtUtc'] -and
            $null -ne $journal.PSObject.Properties['reservationRetirementRefused'] -and -not [string]::IsNullOrEmpty([string]$journal.reservationRetirementRefused.attempt)) 'a lost removal was recorded as a completed retirement, without its attempt, or the successor changed'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # An undecodable journal of the same run never strands a fresh claim (entry and fixture).
        $broken = New-StandInLab $case 'broken'
        New-Item -ItemType Directory -Path (Join-Path $broken 'state\transactions\broken') -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $broken 'state\transactions\broken\transaction.json'), '{ not json')
        Assert-Throws { Enter-InProcess $case $broken 'broken' } '' 'an entry over an undecodable journal'
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'an undecodable journal stranded the entry''s fresh claim'
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $fixtureState = Join-Path $case 'fixture-state'
        New-Item -ItemType Directory -Path (Join-Path $fixtureState 'fx') -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $fixtureState 'fx\transaction.json'), '{ not json')
        Assert-Throws { & $fixtureScript -RunId 'fx' -SaveRoot $saveRoot -StateRoot $fixtureState -ArchiveRoot (Join-Path $case 'archive') -Confirm:$false | Out-Null } '' 'a bootstrap over an undecodable journal'
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'an undecodable fixture journal stranded the fresh claim'
    }

    Test-Case 'entry admission lock (R5-F4, R8-F4, R9-F5): a temporary admission lock that is gone when admission stops is not the run''s work and the claim is released; a surviving one keeps it; an owned folder holding unexpected contents is kept, reported and keeps the claim' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        Request-Pause 'entry-locked'
        [void](Start-Contender $case 'Enter' 'temporary' $lab 'temporary')
        Wait-Pause 'entry-locked'
        Remove-Item -LiteralPath (Join-Path $lab 'state\deployment.lock') -Force
        Release-Pause 'entry-locked' 'abort'
        Assert-That ((Wait-Signal $case 'temporary' @('active', 'refused')).What -ceq 'refused') 'the stopped entry activated'
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath)) -and -not (Test-Path -LiteralPath (Join-Path $lab 'state\transactions\temporary'))) 'a refusal whose admission lock is gone kept the claim'
        Clear-Pauses
        Request-Pause 'entry-locked'
        [void](Start-Contender $case 'Enter' 'surviving' $lab 'surviving')
        Wait-Pause 'entry-locked'
        Release-Pause 'entry-locked' 'abort'
        Assert-That ((Wait-Signal $case 'surviving' @('active', 'refused')).What -ceq 'refused') 'the stopped entry activated'
        Assert-That ((Get-Lease).runId -ceq 'surviving' -and (Test-Path -LiteralPath (Join-Path $lab 'state\deployment.lock'))) 'a surviving admission lock released the claim'
        Clear-Pauses
        if (Test-Path -LiteralPath (Get-LeasePath)) { Remove-Item -LiteralPath (Get-LeasePath) -Force }
        # R8-F4: unexpected contents in an owned pre-journal folder survive the cleanup: kept, named, and the run keeps its claim.
        $outstandingLab = New-StandInLab $case 'outstanding'
        Request-Pause 'entry-locked'
        [void](Start-Contender $case 'Enter' 'outstanding' $outstandingLab 'outstanding')
        Wait-Pause 'entry-locked'
        # R9-F5: the destination occupied (a package.zip of known bytes) before the entry could create it: kept and reported as such.
        $unexpected = Join-Path $outstandingLab 'backups\outstanding\package.zip'
        New-Item -ItemType Directory -Path (Split-Path -Parent $unexpected) -Force | Out-Null
        [IO.File]::WriteAllText($unexpected, 'not the run''s package')
        $unexpectedHash = Get-KbpSha256 $unexpected
        Release-Pause 'entry-locked'
        $outcome = Wait-Signal $case 'outstanding' @('active', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*still to clean up*$(Split-Path -Parent $unexpected)*occupied before this entry could create it*" -and
            (Test-Path -LiteralPath $unexpected) -and (Get-KbpSha256 $unexpected) -ceq $unexpectedHash -and (Get-Lease).runId -ceq 'outstanding') "an occupied destination was cleared or misreported: $($outcome.Text)"
    }

    Test-Case 'fixture save-folder identity and final states (R6-F3, R6-F4, R6-F9, R7-F5, R7-F6, R8-F5): terminal recovery refuses a replica at the journaled path; a teardown whose fixture lock disappears, or whose save folder is replaced, stops before its second deletion; a rollback that loses its lock keeps the remaining file; a publication into a replaced folder refuses; a rollback whose deleted file is back keeps its guards; a seed without its campaign identity locks nothing' {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'; $archive = Join-Path $case 'archive'
        # A rollback whose deleted file comes back.
        Request-Pause 'rollback-deleted'
        [void](Start-ScriptChild $case 'back' $fixtureScript @{ RunId = 'back'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-back'); FailAfterStage = 'Published' })
        Wait-Pause 'rollback-deleted'
        $journal = Read-KbpJson (Join-Path $state 'back\transaction.json')
        $deleted = @($journal.publishedPaths | Where-Object { -not (Test-Path -LiteralPath $_) })[0]
        Copy-Item -LiteralPath (Join-Path (Join-Path $case 'archive-back') (Split-Path -Leaf $deleted)) -Destination $deleted
        Release-Pause 'rollback-deleted'
        $outcome = Wait-Signal $case 'back' @('done', 'refused')
        $journal = Read-KbpJson (Join-Path $state 'back\transaction.json')
        Assert-That ($outcome.Text -like '*is back*' -and (Test-Path -LiteralPath $deleted) -and (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and
            (Get-Lease).runId -ceq 'back' -and [string]$journal.status -cne 'RolledBack' -and [string]$journal.reappeared -eq $deleted) "a rollback with a file back settled: $($outcome.Text)"
        # Terminal recovery: a replica at the journaled path is not the journaled folder.
        $original = Join-Path $case 'saves-original'
        Move-Item -LiteralPath $saveRoot -Destination $original
        Copy-Item -LiteralPath $original -Destination $saveRoot -Recurse
        $journal.PSObject.Properties.Remove('reappeared'); Write-KbpJsonAtomic (Join-Path $state 'back\transaction.json') $journal
        [void](Start-ScriptChild $case 'replica' $fixtureScript @{ RunId = 'back'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        $outcome = Wait-Signal $case 'replica' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*is not the folder the journal*' -and (Get-Lease).runId -ceq 'back') "recovery used a replica of the save folder: $($outcome.Text)"
        Remove-Item -LiteralPath $saveRoot -Recurse -Force
        Move-Item -LiteralPath $original -Destination $saveRoot
        Remove-Item -LiteralPath $deleted -Force
        [void](Start-ScriptChild $case 'finish' $fixtureScript @{ RunId = 'back'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
        Assert-That ((Wait-Signal $case 'finish' @('done', 'refused')).What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the recovery of the journaled folder did not finish'
        Clear-Pauses
        # A teardown whose fixture lock disappears between its deletions.
        & $fixtureScript -RunId 'boot' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot $archive -Confirm:$false | Out-Null
        $manifestPath = Join-Path $archive 'fixture-manifest.json'
        $workingFile = Join-Path $saveRoot ([string](Read-KbpJson $manifestPath).working.fileName)
        Request-Pause 'teardown-between-deletions'
        [void](Start-ScriptChild $case 'unlocked' $fixtureScript @{ RunId = 'td'; SaveRoot = $saveRoot; StateRoot = $state; ManifestPath = $manifestPath } @('Teardown'))
        Wait-Pause 'teardown-between-deletions'
        Remove-Item -LiteralPath (Join-Path $state 'fixture.lock') -Force
        Release-Pause 'teardown-between-deletions'
        $outcome = Wait-Signal $case 'unlocked' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*no longer holds its fixture lock*' -and (Test-Path -LiteralPath $workingFile) -and
            (Get-Lease).runId -ceq 'td' -and $null -ne (Read-KbpJson (Join-Path $state 'td\teardown.json')).PSObject.Properties['lockLost']) "a teardown without its lock went on: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        $swap = { param([string]$Root) $away = $Root + '-away'; Move-Item -LiteralPath $Root -Destination $away; Copy-Item -LiteralPath $away -Destination $Root -Recurse; $away }
        # R6-F3: the save folder replaced by a replica between the teardown's deletions: the second deletion refuses.
        $tdSaves = Join-Path $case 'td-saves'; New-SeedSaves $tdSaves
        $tdState = Join-Path $case 'td-state'; $tdArchive = Join-Path $case 'td-archive'
        & $fixtureScript -RunId 'boot2' -SaveRoot $tdSaves -StateRoot $tdState -ArchiveRoot $tdArchive -Confirm:$false | Out-Null
        $tdManifest = Join-Path $tdArchive 'fixture-manifest.json'
        $tdWorking = [string](Read-KbpJson $tdManifest).working.fileName
        Request-Pause 'teardown-between-deletions'
        [void](Start-ScriptChild $case 'td-swap' $fixtureScript @{ RunId = 'td2'; SaveRoot = $tdSaves; StateRoot = $tdState; ManifestPath = $tdManifest } @('Teardown'))
        Wait-Pause 'teardown-between-deletions'
        $tdAway = & $swap $tdSaves
        Release-Pause 'teardown-between-deletions'
        $outcome = Wait-Signal $case 'td-swap' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*is not the folder the journal*' -and (Test-Path -LiteralPath (Join-Path $tdAway $tdWorking)) -and
            (Test-Path -LiteralPath (Join-Path $tdSaves $tdWorking))) "the second teardown deletion used a replica of the save folder: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        # R7-F6: the fixture lock lost while a bootstrap rollback is between its deletions: the remaining file is kept.
        $rbSaves = Join-Path $case 'rb-saves'; New-SeedSaves $rbSaves
        $rbState = Join-Path $case 'rb-state'
        Request-Pause 'rollback-deleted'
        [void](Start-ScriptChild $case 'rb-lock' $fixtureScript @{ RunId = 'rb2'; SaveRoot = $rbSaves; StateRoot = $rbState; ArchiveRoot = (Join-Path $case 'rb-archive'); FailAfterStage = 'Published' })
        Wait-Pause 'rollback-deleted'
        $rbRemaining = @(Get-FixturePair $rbSaves)
        Remove-Item -LiteralPath (Join-Path $rbState 'fixture.lock') -Force
        Release-Pause 'rollback-deleted'
        $outcome = Wait-Signal $case 'rb-lock' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $rbRemaining.Count -eq 1 -and (Test-Path -LiteralPath $rbRemaining[0].FullName) -and (Get-Lease).runId -ceq 'rb2') "a rollback without its lock deleted the remaining file: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        # R8-F5: the save folder replaced between the two publications: the second refuses and nothing is published into the replica.
        $pubSaves = Join-Path $case 'pub-saves'; New-SeedSaves $pubSaves
        $pubState = Join-Path $case 'pub-state'
        Request-Pause 'bootstrap-published-baseline'
        [void](Start-ScriptChild $case 'pub-swap' $fixtureScript @{ RunId = 'pub'; SaveRoot = $pubSaves; StateRoot = $pubState; ArchiveRoot = (Join-Path $case 'pub-archive') })
        Wait-Pause 'bootstrap-published-baseline'
        $pubAway = & $swap $pubSaves
        $replicaBefore = Get-TreeText $pubSaves
        Release-Pause 'bootstrap-published-baseline'
        $outcome = Wait-Signal $case 'pub-swap' @('done', 'refused')
        $pubJournal = Read-KbpJson (Join-Path $pubState 'pub\transaction.json')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*is not the folder the journal*' -and (Get-TreeText $pubSaves) -ceq $replicaBefore -and
            [string]$pubJournal.status -cne 'Completed' -and @(Get-FixturePair $pubAway).Count -eq 1) "a publication went into a replica of the save folder: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Clear-Pauses
        # R7-F5: a seed without its campaign identity is refused before anything is locked.
        $noIdSaves = Join-Path $case 'noid-saves'; New-Item -ItemType Directory -Path $noIdSaves | Out-Null
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::Open((Join-Path $noIdSaves 'Manual_401_KBP_AUTOMATION_SEED.zks'), [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
        try { $w = [IO.StreamWriter]::new($zip.CreateEntry('header.json').Open(), [Text.Encoding]::UTF8); try { $w.Write('{"Name":"KBP_AUTOMATION_SEED","Area":"Test Area"}') } finally { $w.Dispose() } }
        finally { $zip.Dispose() }
        $noIdState = Join-Path $case 'noid-state'
        Assert-Throws { & $fixtureScript -RunId 'noid' -SaveRoot $noIdSaves -StateRoot $noIdState -ArchiveRoot (Join-Path $case 'noid-archive') -Confirm:$false } 'campaign identity' 'a seed without its campaign identity'
        Assert-That (-not (Test-Path -LiteralPath (Join-Path $noIdState 'fixture.lock')) -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'a seed without its campaign identity left a lock or a reservation'
    }

    Test-Case 'launcher latch and terminal records (R6-F2, R1-F7, R4-F1): a loss a borrowed helper recorded, or one already seen, stops every later shared step even when the record reads as the run''s again; an unreadable journal still yields both terminal records' {
        param($case)
        $state = Join-Path $case 'state'
        New-Item -ItemType Directory -Path (Join-Path $state 'transactions\run') -Force | Out-Null
        $lease = Enter-KbpNativeReservation -RunId 'run' -Purpose 'test' -StateRoot $state
        $latch = New-KbpLeaseLatch 'run' ([string]$lease.token) $state @()
        Assert-That (Test-KbpLeaseLatch $latch 'first') 'an owned reservation failed the latch'
        $saved = [IO.File]::ReadAllBytes((Get-LeasePath))
        Set-Lease 'KingmakerFlight' 4 'took-over'
        Assert-That (-not (Test-KbpLeaseLatch $latch 'after the wait')) 'a replaced record passed the latch'
        [IO.File]::WriteAllBytes((Get-LeasePath), $saved)
        Assert-That (-not (Test-KbpLeaseLatch $latch 'before the Mods restoration')) 'a latched loss was forgotten when the record read as the run''s again'
        # A loss a borrowed helper records after the latch began stops it too.
        $fresh = New-KbpLeaseLatch 'run' ([string]$lease.token) $state @()
        Write-KbpReservationIncident (Join-Path $state 'transactions\run') 'run' 'a borrowed helper''s loss' 'helper' (Get-KbpReservationConvention)
        Assert-That (-not (Test-KbpLeaseLatch $fresh 'after the deployment') -and $fresh.Lost -like '*loss is recorded*') 'a helper''s recorded loss did not stop the launcher'
        Exit-KbpNativeReservation -RunId 'run' -Token $lease.token -StateRoot $state
        $evidence = Join-Path $case 'evidence'; New-Item -ItemType Directory -Path $evidence | Out-Null
        $unreadable = Join-Path $case 'transaction.json'
        [IO.File]::WriteAllText($unreadable, '{ not json')
        $orchestration = [ordered]@{ schemaVersion = 1; runId = 'run'; status = 'IN PROGRESS'; stage = 'waiting-for-result' }
        $terminal = Write-KbpRunTerminalRecords -EvidenceDirectory $evidence -GameStatus 'PASS' -Orchestration $orchestration -CompletionArguments @{
            RunId = 'run'; Scenario = 'live-workspace-qual'; FixtureFamily = 'Automation'; ProfileId = 'native-only'; GameResultStatus = 'PASS'
            HarnessSucceeded = $true; KingmakerExited = $true; TransactionStatePath = $unreadable; ProtectedSavesCompared = $true; ProtectedSavesApplicable = $true }
        $written = Read-KbpJson (Join-Path $evidence 'run-completion.json')
        $orchestrated = Read-KbpJson (Join-Path $evidence 'orchestration.json')
        Assert-That ($null -eq $terminal.Failure -and -not $written.complete -and -not [string]::IsNullOrEmpty([string]$written.transactionStateError) -and
            [string]$orchestrated.finalStatus -ceq 'FAIL' -and [string]$orchestrated.stage -ceq 'incomplete') 'an unreadable journal suppressed a terminal record or passed the run'
    }

    Test-Case 'private deployment and inert registry recovery (R6-F7, R1-F6): a private standalone deployment uses only its reserved installation; a Restored run restores only the exact registry receipt its obligation names, only after its write started, into the test lab''s inert key' {
        param($case)
        $testLab = Join-Path $case 'lab'
        foreach ($folder in @('runtime-state', 'runtime-staging', 'runtime-backups', 'runtime-evidence', 'game\Mods\Existing')) { New-Item -ItemType Directory -Path (Join-Path $testLab $folder) -Force | Out-Null }
        $priorLabRoot = $env:KBP_TEST_LAB_ROOT
        $env:KBP_TEST_LAB_ROOT = $testLab
        $testKey = Get-KbpTestRegistryKey $testLab
        # The harness test parent key is removed afterwards only if this case
        # created it and it is then empty (never one that pre-existed).
        $testParent = Split-Path -Parent $testKey
        $parentCreated = -not (Test-Path -LiteralPath $testParent)
        try {
            [void](Start-ScriptChild $case 'deploy' (Join-Path $PSScriptRoot 'Deploy-Local.ps1') @{ PackagePath = (Get-StandInPackage $case); RunId = 'private-deploy' })
            $outcome = Wait-Signal $case 'deploy' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like "*reserved Kingmaker folder does not contain Kingmaker.exe: $(Join-Path $testLab 'game')*" -and
                -not (Test-Path -LiteralPath (Get-LeasePath))) "the private deployment used another installation: $($outcome.Text)"
            Set-Content -LiteralPath (Join-Path $testLab 'game\Kingmaker.exe') -Value 'stand-in' -Encoding Ascii
            Set-Content -LiteralPath (Join-Path $testLab 'game\Mods\Existing\Info.json') -Value '{"Id":"Existing"}' -Encoding Ascii
            $labState = Join-Path $testLab 'runtime-state'
            $statePath = Enter-KbpRuntimeTransaction -PackagePath (Get-StandInPackage $case) -KingmakerInstallDir (Join-Path $testLab 'game') -StateRoot $labState `
                -StagingRoot (Join-Path $testLab 'runtime-staging') -BackupRoot (Join-Path $testLab 'runtime-backups') -RunId 'reg' -FixtureMode -KnownKingmakerProcessIds @() `
                -EvidenceRoot (Join-Path $testLab 'runtime-evidence') -Obligations ([ordered]@{ displayRegistry = (Join-Path $labState 'transactions\reg\display-registry.json') })
            [void](Restore-KbpRuntimeTransaction -RunId 'reg' -StateRoot $labState -FixtureMode -KnownKingmakerProcessIds @())
            New-Item -Path $testKey -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name 'Screenmanager Fullscreen mode_h3630240806' -PropertyType DWord -Value 1 -Force | Out-Null
            $receipt = Join-Path $labState 'transactions\reg\display-registry.json'
            Save-KbpRegistrySnapshotFile -Path $receipt -KeyPath $testKey -Snapshot (Get-KbpRegistryValueSnapshot -KeyPath $testKey) -RunId 'reg'
            Set-ItemProperty -LiteralPath $testKey -Name 'Screenmanager Fullscreen mode_h3630240806' -Value 3
            $journal = Read-KbpJson $statePath
            $journal.PSObject.Properties.Remove('reservationReleasedAtUtc')
            Write-KbpJsonAtomic $statePath $journal
            $value = { (Get-ItemProperty -LiteralPath $testKey -Name 'Screenmanager Fullscreen mode_h3630240806').'Screenmanager Fullscreen mode_h3630240806' }
            $recover = { param([string]$Name)
                Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'reg' $labState ([string]$journal.reservationToken)
                [void](Start-ScriptChild $case $Name $restoreLocal @{ RunId = 'reg' })
                Wait-Signal $case $Name @('done', 'refused') }
            # An obligation naming another receipt: refused, nothing written.
            $journal.obligations.displayRegistry = (Join-Path $labState 'transactions\reg\other.json'); Write-KbpJsonAtomic $statePath $journal
            $outcome = & $recover 'other-receipt'
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*exact receipt*' -and (& $value) -eq 3) "a registry receipt the obligation does not name was restored: $($outcome.Text)"
            # The exact receipt, its write never started: closed without replay (the later value is preserved).
            $journal.obligations.displayRegistry = $receipt; Write-KbpJsonAtomic $statePath $journal
            $outcome = & $recover 'unincurred'
            Assert-That ($outcome.What -ceq 'done' -and (& $value) -eq 3 -and (Read-KbpJson $receipt).incurred -eq $false -and -not (Test-Path -LiteralPath (Get-LeasePath))) "an unincurred registry receipt was replayed: $($outcome.What) $($outcome.Text)"
            # After a pre-launch write started: only the values it wrote, still as
            # it wrote them, come back; a written value changed since is a
            # recorded conflict; an unrelated value is untouched. A receipt
            # changed between admission and dispatch is preserved and refuses.
            $fullscreen = 'Screenmanager Fullscreen mode_h3630240806'; $native = 'Screenmanager Resolution Use Native_h1405027254'
            Set-ItemProperty -LiteralPath $testKey -Name $fullscreen -Value 1
            New-ItemProperty -LiteralPath $testKey -Name $native -PropertyType DWord -Value 1 -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name 'Unrelated' -PropertyType DWord -Value 1 -Force | Out-Null
            Save-KbpRegistrySnapshotFile -Path $receipt -KeyPath $testKey -Snapshot (Get-KbpRegistryValueSnapshot -KeyPath $testKey) -RunId 'reg'
            Set-ItemProperty -LiteralPath $testKey -Name $fullscreen -Value 0
            Set-ItemProperty -LiteralPath $testKey -Name $native -Value 7
            Set-ItemProperty -LiteralPath $testKey -Name 'Unrelated' -Value 9
            $journal = Read-KbpJson $statePath
            $journal.PSObject.Properties.Remove('reservationReleasedAtUtc')
            $journal | Add-Member -NotePropertyName progress -NotePropertyValue ([pscustomobject]@{ format = 'kbp-run-progress/1'; registryWriteStartedAtUtc = [DateTime]::UtcNow.ToString('o')
                registryWrites = [pscustomobject]@{ $fullscreen = (Get-KbpRegistryCanonical 'DWord' 0); $native = (Get-KbpRegistryCanonical 'DWord' 0) }
                registryValueStates = [pscustomobject]@{ $fullscreen = 'completed'; $native = 'completed' } }) -Force
            Write-KbpJsonAtomic $statePath $journal
            $named = { param([string]$Name) (Get-ItemProperty -LiteralPath $testKey -Name $Name).$Name }
            Request-Pause 'registry-dispatch'
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'reg' $labState ([string]$journal.reservationToken)
            [void](Start-ScriptChild $case 'changed-receipt' $restoreLocal @{ RunId = 'reg' })
            Wait-Pause 'registry-dispatch'
            $changedReceipt = Read-KbpJson $receipt; $changedReceipt | Add-Member -NotePropertyName note -NotePropertyValue 'changed after admission' -Force; Write-KbpJsonAtomic $receipt $changedReceipt
            $changedHash = Get-KbpSha256 $receipt
            Release-Pause 'registry-dispatch'
            $outcome = Wait-Signal $case 'changed-receipt' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*changed after admission*' -and (Get-KbpSha256 $receipt) -ceq $changedHash -and (& $named $fullscreen) -eq 0) "a receipt changed at dispatch was consumed: $($outcome.Text)"
            Clear-Pauses
            $changedReceipt.PSObject.Properties.Remove('note'); Write-KbpJsonAtomic $receipt $changedReceipt
            # R7-F3: the launch dispatch definitely failed after the completed settings write: still only the owned values (the unrelated edit stays).
            $journal = Read-KbpJson $statePath
            foreach ($mark in @('registryWriteCompletedAtUtc', 'gameLaunchStartedAtUtc', 'gameLaunchFailedAtUtc')) { $journal.progress | Add-Member -NotePropertyName $mark -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force }
            Write-KbpJsonAtomic $statePath $journal
            # R8-F2: a loss after the wait, at the write dispatch, stops the write; the successor is kept.
            Request-Pause 'registry-dispatch'
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'reg' $labState ([string]$journal.reservationToken)
            [void](Start-ScriptChild $case 'lost-dispatch' $restoreLocal @{ RunId = 'reg' })
            Wait-Pause 'registry-dispatch'
            Set-Lease 'KingmakerFlight' 4 'took-over'
            $successor = Get-LeaseHash
            Release-Pause 'registry-dispatch'
            $outcome = Wait-Signal $case 'lost-dispatch' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*' -and (Get-LeaseHash) -ceq $successor -and
                (& $named $fullscreen) -eq 0 -and -not (Test-KbpTrue (Read-KbpJson $receipt).restored)) "the registry write was dispatched after a loss: $($outcome.Text)"
            Clear-Pauses
            # R1-F6: a receipt absent at admission that arrives later is never replayed or closed.
            $held = Join-Path $case 'held-receipt.json'
            Move-Item -LiteralPath $receipt -Destination $held
            Request-Pause 'recovery-admitted'
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'reg' $labState ([string]$journal.reservationToken)
            [void](Start-ScriptChild $case 'late-receipt' $restoreLocal @{ RunId = 'reg' })
            Wait-Pause 'recovery-admitted'
            Move-Item -LiteralPath $held -Destination $receipt
            $lateHash = Get-KbpSha256 $receipt
            Release-Pause 'recovery-admitted'
            $outcome = Wait-Signal $case 'late-receipt' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and (Get-KbpSha256 $receipt) -ceq $lateHash -and (& $named $fullscreen) -eq 0) "a receipt absent at admission was consumed: $($outcome.What) $($outcome.Text)"
            Clear-Pauses
            $outcome = & $recover 'incurred'
            $restoredReceipt = Read-KbpJson $receipt
            Assert-That ($outcome.What -ceq 'done' -and (& $named $fullscreen) -eq 1 -and (& $named $native) -eq 7 -and (& $named 'Unrelated') -eq 9 -and
                @($restoredReceipt.conflictingValues) -ccontains $native -and (Test-KbpTrue $restoredReceipt.restored) -and -not (Test-Path -LiteralPath (Get-LeasePath))) "the pre-launch restoration was not limited to the owned values: $($outcome.What) $($outcome.Text)"
        }
        finally {
            $env:KBP_TEST_LAB_ROOT = $priorLabRoot
            if (Test-Path -LiteralPath $testKey) { Remove-Item -LiteralPath $testKey -Recurse -Force }
            if ($parentCreated -and (Test-Path -LiteralPath $testParent) -and @(Get-ChildItem -LiteralPath $testParent).Count -eq 0 -and
                @((Get-Item -LiteralPath $testParent).Property).Count -eq 0) { Remove-Item -LiteralPath $testParent -Force }
        }
    }

    Test-Case 'takeover and retirement records (R7-F1, R7-F4, R5-F7, R8-F6): a failed takeover keeps the existing record; no record can replace the verified one during a takeover; a bound retirement needs its readable journal; a repair waits for a retirer, never marks its refused removal completed, and concludes nothing without the attempt''s verification' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $state = Join-Path $lab 'state'
        New-Item -ItemType Directory -Path (Join-Path $state 'transactions\take') -Force | Out-Null
        $token = 'b' * 32
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'take' $state $token
        $before = Get-LeaseHash
        (Get-Item -LiteralPath (Get-LeasePath)).IsReadOnly = $true
        try { Assert-Throws { Resume-KbpNativeReservation -RunId 'take' -Token $token -StateRoot $state } '' 'a takeover whose replacement cannot be written' }
        finally { (Get-Item -LiteralPath (Get-LeasePath)).IsReadOnly = $false }
        Assert-That ((Get-LeaseHash) -ceq $before -and @(Get-ChildItem -LiteralPath $env:KBP_TEST_RESERVATION_ROOT -File).Count -eq 1) 'a failed takeover changed the record or left files behind'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # The verified record is rewritten through its own exclusive handle: nothing else can replace it in between.
        $entry = Start-Contender $case 'Enter' 'e' $lab 'swap'
        Assert-That ((Wait-Signal $case 'e' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        $swapToken = [string](Read-KbpJson (Join-Path $state 'transactions\swap\transaction.json')).reservationToken
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'swap' $state $swapToken
        Request-Pause 'takeover-verified'
        [void](Start-ScriptChild $case 'take' $restoreLocal @{ RunId = 'swap'; StateRoot = $state; EvidenceRoot = (Join-Path $lab 'evidence') })
        Wait-Pause 'takeover-verified'
        # No other writer can change the verified record in place; a successor installed by rename is put back, never displaced.
        $inPlace = $false
        try { [IO.File]::WriteAllText((Get-LeasePath), '{}'); $inPlace = $true } catch { }
        $replacement = Join-Path $case 'successor.json'
        $successorRecord = [ordered]@{ protocol = 'kingmaker-native-test-reservation/1'; lab = 'KingmakerFlight'; runId = 'successor'; purpose = 'stand-in'; token = ('f' * 32)
            holderProcessId = 4; holderStartUtc = '2020-01-01T00:00:00.0000000Z'; host = $env:COMPUTERNAME; createdUtc = [DateTime]::UtcNow.ToString('o') }
        [IO.File]::WriteAllText($replacement, ($successorRecord | ConvertTo-Json))
        [IO.File]::Replace($replacement, (Get-LeasePath), [NullString]::Value)
        $successor = Get-LeaseHash
        Release-Pause 'takeover-verified'
        $outcome = Wait-Signal $case 'take' @('done', 'refused')
        Assert-That (-not $inPlace -and $outcome.What -ceq 'refused' -and $outcome.Text -like '*replaced during the takeover*' -and (Get-LeaseHash) -ceq $successor) "a successor installed during a takeover was displaced: $($outcome.Text)"
        Clear-Pauses
        if (Test-Path -LiteralPath (Get-LeasePath)) { Remove-Item -LiteralPath (Get-LeasePath) -Force }
        # A pending retirement whose attempt was never verified concludes nothing (R8-F6).
        $unverifiedLab = New-StandInLab $case 'unverified-lab'
        $entry = Start-Contender $case 'Enter' 'e3' $unverifiedLab 'unverified'
        Assert-That ((Wait-Signal $case 'e3' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $unverifiedPath = Join-Path $unverifiedLab 'state\transactions\unverified\transaction.json'
        $unverified = Read-KbpJson $unverifiedPath
        $unverified | Add-Member -NotePropertyName reservationRetiringToken -NotePropertyValue ([string]$unverified.reservationToken) -Force
        $unverified | Add-Member -NotePropertyName reservationRetirementAttempt -NotePropertyValue 'attempt-b' -Force
        $unverified | Add-Member -NotePropertyName reservationRetirementDisposed -NotePropertyValue 'attempt-a' -Force
        Write-KbpJsonAtomic $unverifiedPath $unverified
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        Repair-KbpRetirementJournal -JournalPath $unverifiedPath -StateRoot (Join-Path $unverifiedLab 'state') -RunId 'unverified'
        Assert-That ($null -eq (Read-KbpJson $unverifiedPath).PSObject.Properties['reservationReleasedAtUtc']) 'another attempt''s verification completed a retirement'
        # A bound retirement with an unreadable journal keeps the reservation.
        $lease = Enter-KbpNativeReservation -RunId 'bound' -Purpose 'test' -StateRoot $state
        New-Item -ItemType Directory -Path (Join-Path $state 'transactions\bound') -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $state 'transactions\bound\transaction.json'), '{ not json')
        Assert-Throws { Complete-KbpRunReservation -StateRoot $state -RunId 'bound' -Token $lease.token } '' 'a bound retirement with an unreadable journal'
        Assert-That ((Get-Lease).token -ceq $lease.token) 'an unreadable bound journal released the reservation'
        Exit-KbpNativeReservation -RunId 'bound' -Token $lease.token -StateRoot $state
        # A repair started while a retirer holds the mutex waits; the retirer's refused removal is never marked completed.
        $raceLab = New-StandInLab $case 'race-lab'
        $entry = Start-Contender $case 'Enter' 'e2' $raceLab 'race'
        Assert-That ((Wait-Signal $case 'e2' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $raceState = Join-Path $raceLab 'state\transactions\race\transaction.json'
        Request-Pause 'retirement-pending'
        [void](Start-ScriptChild $case 'retirer' $restoreLocal @{ RunId = 'race'; StateRoot = (Join-Path $raceLab 'state'); EvidenceRoot = (Join-Path $raceLab 'evidence') })
        Wait-Pause 'retirement-pending'
        Set-Lease 'KingmakerFlight' 4 'successor'
        [void](Start-ScriptChild $case 'repairer' $restoreLocal @{ RunId = 'race'; StateRoot = (Join-Path $raceLab 'state'); EvidenceRoot = (Join-Path $raceLab 'evidence') })
        Start-Sleep -Milliseconds 2000
        Release-Pause 'retirement-pending'
        [void](Wait-Signal $case 'retirer' @('done', 'refused'))
        [void](Wait-Signal $case 'repairer' @('done', 'refused'))
        $journal = Read-KbpJson $raceState
        Assert-That ($null -eq $journal.PSObject.Properties['reservationReleasedAtUtc'] -and $null -ne $journal.PSObject.Properties['reservationRetirementRefused']) 'a concurrent repair marked a refused removal completed'
        Clear-Pauses
    }

    Test-Case 'admitted installation, progress and pre-journal guards (R6-F1, R7-F2, R7-F3, R7-F5, R6-F2, R8-F1): a journal naming another installation or a relative destination refuses; contradictory progress is unknown history and the launch outcome is its own state; an entry for another installation than the pinned one refuses; a journal without valid progress keeps its pending receipts; fully unwound pre-journal work is not the run''s; a changed registered writer, or a helper''s loss without an incident, is a loss for the caller' {
        param($case)
        $lab = New-StandInLab $case 'lab'
        $labState = Join-Path $lab 'state'; $labEvidence = Join-Path $lab 'evidence'
        $statePath = Enter-InProcess $case $lab 'inst'
        $journal = Read-KbpJson $statePath
        $other = New-StandInLab $case 'other'
        $original = [IO.File]::ReadAllBytes($statePath)
        $journal.gameRoot = (Join-Path $other 'game'); $journal.modsPath = (Join-Path $other 'game\Mods')
        Write-KbpJsonAtomic $statePath $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'inst' $labState ([string]$journal.reservationToken)
        $tree = Get-TreeText $other
        Assert-Throws { & $restoreLocal -RunId 'inst' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'not the one its reservation was admitted for' 'a journal naming another installation'
        Assert-That ((Get-TreeText $other) -ceq $tree) 'the other installation was touched'
        [IO.File]::WriteAllBytes($statePath, $original)
        # R6-F1: a relative destination is ambiguous: refused at admission.
        $journal = Read-KbpJson $statePath
        $journal.modsPath = 'game\Mods'
        Write-KbpJsonAtomic $statePath $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'inst' $labState ([string]$journal.reservationToken)
        $labTree = Get-TreeText (Join-Path $lab 'game')
        Assert-Throws { & $restoreLocal -RunId 'inst' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } '' 'a relative journal destination'
        Assert-That ((Get-TreeText (Join-Path $lab 'game')) -ceq $labTree) 'a relative journal destination was used'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        [IO.File]::WriteAllBytes($statePath, $original)
        # R7-F2: contradictory progress is unknown history; R7-F3: the launch outcome is its own state.
        $p = { param([hashtable]$Progress, $Obligations = $null)
            $record = [pscustomobject]@{ progress = [pscustomobject]($Progress + @{ format = 'kbp-run-progress/1' }) }
            if ($null -ne $Obligations) { $record | Add-Member -NotePropertyName obligations -NotePropertyValue ([pscustomobject]$Obligations) }
            Get-KbpRunProgress $record }
        $at = '2026-01-01T00:00:00Z'; $writes = [pscustomobject]@{ probe = 'DWord:1' }
        Assert-That ($null -eq (& $p @{ registryWrites = $writes })) 'recorded writes without their start marker were accepted'
        Assert-That ($null -eq (& $p @{ registryWriteStartedAtUtc = $at; registryWrites = [pscustomobject]@{} })) 'a start marker with no recorded writes was accepted'
        Assert-That ($null -eq (& $p @{ registryWriteCompletedAtUtc = $at })) 'a completion without its intent was accepted'
        Assert-That ($null -eq (& $p @{ gameLaunchStartedAtUtc = $at } @{ displayRegistry = 'x' })) 'a launch without the declared settings write was accepted'
        Assert-That ($null -eq (& $p @{ gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at; gameLaunchFailedAtUtc = $at })) 'two launch outcomes were accepted'
        Assert-That ($null -eq (& $p @{ gameLaunchObservedAtUtc = $at })) 'a launch outcome without its dispatch was accepted'
        $indeterminate = & $p @{ gameLaunchStartedAtUtc = $at }
        $failed = & $p @{ gameLaunchStartedAtUtc = $at; gameLaunchFailedAtUtc = $at }
        $observed = & $p @{ gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at }
        Assert-That ($indeterminate.Launch -ceq 'indeterminate' -and $indeterminate.GameLaunch -and $failed.Launch -ceq 'failed' -and -not $failed.GameLaunch -and
            $observed.Launch -ceq 'observed' -and $observed.GameLaunch) 'the launch outcomes were not distinguished'
        # R8-F1: a borrowed reservation pinned to another installation admits no entry.
        $pinnedLab = New-StandInLab $case 'pinned'
        $pinned = Enter-KbpNativeReservation -RunId 'pinned' -Purpose 'test' -StateRoot (Join-Path $pinnedLab 'state') -Installation (Join-Path $other 'game')
        $pinnedTree = Get-TreeText (Join-Path $pinnedLab 'game')
        Assert-Throws { Enter-InProcess $case $pinnedLab 'pinned' $pinned.token } 'was not admitted for the installation' 'an entry for another installation than the pinned one'
        Assert-That ((Get-TreeText (Join-Path $pinnedLab 'game')) -ceq $pinnedTree -and -not (Test-Path -LiteralPath (Join-Path $pinnedLab 'state\transactions\pinned\transaction.json'))) 'the entry changed the unpinned installation'
        Exit-KbpNativeReservation -RunId 'pinned' -Token $pinned.token -StateRoot (Join-Path $pinnedLab 'state')
        # Progress that cannot be established: the pending display receipt is kept and the run stays unsettled.
        $display = [pscustomobject]@{ primarySize = '1920x1080'; primaryWidth = 1920; primaryHeight = 1080; virtualLeft = 0; virtualTop = 0; virtualWidth = 1920; virtualHeight = 1080; monitorCount = 1 }
        $receipt = Join-Path (Split-Path -Parent $statePath) 'display-physical.json'
        Save-KbpPhysicalDisplaySnapshotFile -Path $receipt -Snapshot $display -RunId 'inst' -ExpectedWindowSize '1280x720'
        $journal = Read-KbpJson $statePath
        $journal.obligations = [pscustomobject]@{ displayPhysical = $receipt }
        $journal.progress = [pscustomobject]@{ gameLaunchStartedAtUtc = $null }
        Write-KbpJsonAtomic $statePath $journal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'inst' $labState ([string]$journal.reservationToken)
        Assert-Throws { & $restoreLocal -RunId 'inst' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'progress record is missing or invalid' 'a journal without valid progress'
        Assert-That (-not (Test-KbpTrue (Read-KbpJson $receipt).restored) -and (Get-Lease).runId -ceq 'inst') 'a journal without valid progress closed its receipt or released'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # An indeterminate dispatch keeps the launch receipt pending in recovery; a definite failure closes it unincurred.
        Save-KbpPhysicalDisplaySnapshotFile -Path $receipt -Snapshot $display -RunId 'inst' -ExpectedWindowSize '1280x720'
        foreach ($outcomeName in @('indeterminate', 'failed')) {
            $journal = Read-KbpJson $statePath
            $journal.obligations = [pscustomobject]@{ displayPhysical = $receipt }
            $journal.progress = [pscustomobject]@{ format = 'kbp-run-progress/1'; gameLaunchStartedAtUtc = $at }
            if ($outcomeName -ceq 'failed') { $journal.progress | Add-Member -NotePropertyName gameLaunchFailedAtUtc -NotePropertyValue $at }
            Write-KbpJsonAtomic $statePath $journal
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'inst' $labState ([string]$journal.reservationToken)
            $receiptHash = Get-KbpSha256 $receipt
            if ($outcomeName -ceq 'indeterminate') {
                Assert-Throws { & $restoreLocal -RunId 'inst' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false } 'no known outcome' 'an indeterminate launch'
                Assert-That ((Get-KbpSha256 $receipt) -ceq $receiptHash -and (Get-Lease).runId -ceq 'inst') 'an indeterminate launch consumed its receipt or released'
            } else {
                & $restoreLocal -RunId 'inst' -StateRoot $labState -EvidenceRoot $labEvidence -Confirm:$false | Out-Null
                Assert-That ((Read-KbpJson $receipt).incurred -eq $false -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'a definitely failed launch did not close its receipt unincurred'
            }
        }
        Remove-Item -LiteralPath $receipt -Force
        # Pre-journal work removed again leaves nothing of the run.
        $unwound = New-StandInLab $case 'unwound'
        $lease = Enter-KbpNativeReservation -RunId 'unwound' -Purpose 'test' -StateRoot (Join-Path $unwound 'state')
        $provenance = @{ created = $false }
        Assert-Throws { Enter-InProcess $case $unwound 'unwound' $lease.token -Extra @{ Provenance = $provenance; ExpectedPackageSha256 = ('0' * 64) } } 'changed after admission' 'a refused package copy'
        Assert-That (-not $provenance.created) 'fully unwound pre-journal work was attributed to the run'
        # A changed registered writer is a loss for the caller, recorded as the run's incident.
        $incidentDirectory = Join-Path $unwound 'state\transactions\unwound'; New-Item -ItemType Directory -Path $incidentDirectory -Force | Out-Null
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'unwound' (Join-Path $unwound 'state') $lease.token
        Assert-Throws { Assert-KbpNativeReservation -RunId 'unwound' -Token $lease.token -StateRoot (Join-Path $unwound 'state') -IncidentDirectory $incidentDirectory -Progress 'borrowed' } 'does not hold its Kingmaker native-test reservation' 'a changed registered writer'
        Assert-That (Test-Path -LiteralPath (Join-Path $incidentDirectory 'reservation-incident.json')) 'a changed registered writer left no incident'
        # R6-F2: a loss a borrowed helper detected without writing any incident reaches the caller's latch.
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        $shared = Enter-KbpNativeReservation -RunId 'shared' -Purpose 'test' -StateRoot (Join-Path $unwound 'state')
        $sharedLatch = New-KbpLeaseLatch 'shared' ([string]$shared.token) (Join-Path $unwound 'state') @()
        $sharedBytes = [IO.File]::ReadAllBytes((Get-LeasePath))
        Set-Lease 'KingmakerFlight' 4 'took-over'
        Assert-Throws { Assert-KbpNativeReservation -RunId 'shared' -Token $shared.token -StateRoot (Join-Path $unwound 'state') -Progress 'a borrowed helper' } 'does not hold' 'the helper''s check'
        [IO.File]::WriteAllBytes((Get-LeasePath), $sharedBytes)
        $sharedStep = Invoke-KbpCleanupStep $sharedLatch 'after the helper' { 'ran' }
        Assert-That (-not $sharedStep.Ran -and -not (Test-Path -LiteralPath (Join-Path $unwound 'state\transactions\shared'))) 'a helper''s loss without an incident did not reach the caller'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
    }

    Test-Case 'fixture paths and terminal states (R6-F3, R7-F6, R7-F7, R8-F8, R9-F8): a relative save root is the folder at the PowerShell location; a rolled-back run is only verified with or without its lock and a returned file is kept; an obstructed staging cleanup is retried from its journaled identity' {
        param($case)
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'; $archive = Join-Path $case 'archive'
        & $fixtureScript -RunId 'boot' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot $archive -Confirm:$false | Out-Null
        [void](Start-ScriptChild $case 'relative' $fixtureScript @{ RunId = 'td'; SaveRoot = 'saves'; StateRoot = 'fixture-state'; ManifestPath = 'archive\fixture-manifest.json' } @('Teardown') -Location $case)
        $outcome = Wait-Signal $case 'relative' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'done' -and @(Get-FixturePair $saveRoot).Count -eq 0 -and [string](Read-KbpJson (Join-Path $state 'td\teardown.json')).saveRoot -eq $saveRoot) "a relative save root was not the folder at the PowerShell location: $($outcome.Text)"
        # A rolled-back run whose deleted file is back: kept and recorded, with or without its lock.
        try { & $fixtureScript -RunId 'rolled' -SaveRoot $saveRoot -StateRoot $state -ArchiveRoot (Join-Path $case 'archive-rolled') -FailAfterStage 'Published' -Confirm:$false | Out-Null } catch { }
        $journalPath = Join-Path $state 'rolled\transaction.json'
        $journal = Read-KbpJson $journalPath
        Assert-That ([string]$journal.status -ceq 'RolledBack' -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the failed bootstrap did not roll back and release'
        $returned = [string]@($journal.publishedPaths)[0]
        Copy-Item -LiteralPath (Join-Path (Join-Path $case 'archive-rolled') (Split-Path -Leaf $returned)) -Destination $returned
        foreach ($withLock in @($false, $true)) {
            $journal = Read-KbpJson $journalPath
            $journal.PSObject.Properties.Remove('reservationReleasedAtUtc'); $journal.PSObject.Properties.Remove('reappeared')
            Write-KbpJsonAtomic $journalPath $journal
            if ($withLock -and -not (Test-Path -LiteralPath (Join-Path $state 'fixture.lock'))) { New-KbpOwnedLock (Join-Path $state 'fixture.lock') 'rolled' ([string]$journal.token) }
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'rolled' $state ([string]$journal.reservationToken)
            [void](Start-ScriptChild $case "verify-$withLock" $fixtureScript @{ RunId = 'rolled'; SaveRoot = $saveRoot; StateRoot = $state } @('Recover'))
            $outcome = Wait-Signal $case "verify-$withLock" @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*is back*' -and (Test-Path -LiteralPath $returned) -and
                [string](Read-KbpJson $journalPath).reappeared -eq $returned) "a rolled-back run deleted or overlooked a returned file (lock: $withLock): $($outcome.Text)"
            Remove-Item -LiteralPath (Get-LeasePath) -Force
        }
        # Staging cleanup obstructed after its first step is retried from its journaled identity.
        $stagingState = Join-Path $case 'staging-state'; New-Item -ItemType Directory -Path $stagingState | Out-Null
        $stage = Join-Path $case 'staging\run'; New-Item -ItemType Directory -Path $stage -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $stage '.kbp-staging-owner'), ('c' * 32))
        [IO.File]::WriteAllText((Join-Path $stage 'obstruction.txt'), 'in the way')
        $stagePath = Join-Path $stagingState 'transaction.json'
        Write-KbpJsonAtomic $stagePath ([ordered]@{ token = ('c' * 32); stagingRunRoot = $stage })
        $stagingRecord = Read-KbpJson $stagePath
        Assert-Throws { Remove-KbpRunStaging $stagingRecord $stagePath -EmptyOnly } '' 'an obstructed staging cleanup'
        Remove-Item -LiteralPath (Join-Path $stage 'obstruction.txt') -Force
        Remove-KbpRunStaging (Read-KbpJson $stagePath) $stagePath -EmptyOnly
        Assert-That (-not (Test-Path -LiteralPath $stage)) 'the obstructed staging cleanup could not be retried'
        # R8-F8: a mark naming another token is preserved with its folder even when the identity was journaled.
        New-Item -ItemType Directory -Path $stage -Force | Out-Null
        [IO.File]::WriteAllText((Join-Path $stage '.kbp-staging-owner'), ('c' * 32))
        Write-KbpJsonAtomic $stagePath ([ordered]@{ token = ('c' * 32); stagingRunRoot = $stage })
        [IO.File]::WriteAllText((Join-Path $stage 'obstruction.txt'), 'in the way')
        Assert-Throws { Remove-KbpRunStaging (Read-KbpJson $stagePath) $stagePath -EmptyOnly } '' 'an obstructed staging cleanup'
        Remove-Item -LiteralPath (Join-Path $stage 'obstruction.txt') -Force
        [IO.File]::WriteAllText((Join-Path $stage '.kbp-staging-owner'), ('d' * 32))
        Assert-Throws { Remove-KbpRunStaging (Read-KbpJson $stagePath) $stagePath -EmptyOnly } 'not the one this run created' 'a conflicting staging mark'
        Assert-That (([IO.File]::ReadAllText((Join-Path $stage '.kbp-staging-owner'))) -ceq ('d' * 32)) 'a conflicting staging mark was removed'
        # R9-F8: a folder holding a bystander file at the mark's pathname, with the identity journaled: ordinary cleanup refuses and keeps it.
        Remove-Item -LiteralPath (Join-Path $stage '.kbp-staging-owner') -Force
        $stagingRecord = Read-KbpJson $stagePath
        $stagingRecord | Add-Member -NotePropertyName stagingCleanupIdentity -NotePropertyValue (Get-KbpDirectoryIdentity $stage) -Force
        Write-KbpJsonAtomic $stagePath $stagingRecord
        New-Item -ItemType Directory -Path (Join-Path $stage '.kbp-staging-owner') | Out-Null
        [IO.File]::WriteAllText((Join-Path $stage '.kbp-staging-owner\bystander.txt'), 'bystander')
        Assert-Throws { Remove-KbpRunStaging (Read-KbpJson $stagePath) $stagePath } 'not the one this run created' 'a folder at the staging mark''s pathname'
        Assert-That (([IO.File]::ReadAllText((Join-Path $stage '.kbp-staging-owner\bystander.txt'))) -ceq 'bystander') 'the bystander at the mark''s pathname was removed'
    }

    Test-Case 'launcher cleanup steps and terminal records (R1-F7, R4-F1, R7-F9): a loss stops the dispatch of every later cleanup step even when the record reads as the run''s again; an early failure still writes both terminal records; an identity error prevents completion' {
        param($case)
        $state = Join-Path $case 'state'
        New-Item -ItemType Directory -Path (Join-Path $state 'transactions\run') -Force | Out-Null
        $lease = Enter-KbpNativeReservation -RunId 'run' -Purpose 'test' -StateRoot $state
        $latch = New-KbpLeaseLatch 'run' ([string]$lease.token) $state @()
        $dispatched = New-Object System.Collections.Generic.List[string]
        $settings = Invoke-KbpCleanupStep $latch 'settings' { $dispatched.Add('settings'); 'done' }
        $saved = [IO.File]::ReadAllBytes((Get-LeasePath))
        Set-Lease 'KingmakerFlight' 4 'took-over'
        $saves = Invoke-KbpCleanupStep $latch 'saves' { $dispatched.Add('saves') }
        [IO.File]::WriteAllBytes((Get-LeasePath), $saved)
        $mods = Invoke-KbpCleanupStep $latch 'mods' { $dispatched.Add('mods') }
        Assert-That ($settings.Ran -and $settings.Output -ceq 'done' -and -not $saves.Ran -and -not $mods.Ran -and ($dispatched -join ',') -ceq 'settings') "cleanup went on after a loss: $($dispatched -join ',')"
        # A helper's loss recorded after the latch began stops it too.
        $fresh = New-KbpLeaseLatch 'run' ([string]$lease.token) $state @()
        Assert-That (Test-KbpLeaseLatch $fresh 'before') 'the fresh latch did not hold the reservation'
        Write-KbpReservationIncident (Join-Path $state 'transactions\run') 'run' 'a borrowed helper''s loss' 'helper' (Get-KbpReservationConvention)
        Assert-That (-not (Invoke-KbpCleanupStep $fresh 'after the helper' { $dispatched.Add('late') }).Ran -and $dispatched -notcontains 'late') 'a helper''s recorded loss did not stop the later step'
        Exit-KbpNativeReservation -RunId 'run' -Token $lease.token -StateRoot $state
        $evidence = Join-Path $case 'evidence'; New-Item -ItemType Directory -Path $evidence | Out-Null
        $completion = { param([string]$Journal, [string]$IdentityError)
            $arguments = @{ RunId = 'run'; Scenario = 'live-workspace-qual'; FixtureFamily = 'Automation'; ProfileId = 'native-only'; GameResultStatus = 'PASS'
                HarnessSucceeded = $true; KingmakerExited = $true; TransactionStatePath = $Journal; ProtectedSavesCompared = $true; ProtectedSavesApplicable = $true }
            if ($IdentityError) { $arguments.CompatibilityIdentityError = $IdentityError }
            $result = Write-KbpRunTerminalRecords -EvidenceDirectory $evidence -GameStatus 'none' -Orchestration $null -CompletionArguments $arguments
            [pscustomobject]@{ Terminal = $result; Written = (Read-KbpJson (Join-Path $evidence 'run-completion.json')); Orchestrated = (Read-KbpJson (Join-Path $evidence 'orchestration.json')) } }
        # An unreadable journal alone: both records are written; the run is not complete.
        $unreadable = Join-Path $case 'transaction.json'
        [IO.File]::WriteAllText($unreadable, '{ not json')
        $alone = & $completion $unreadable $null
        Assert-That ($null -eq $alone.Terminal.Failure -and -not $alone.Written.complete -and -not [string]::IsNullOrEmpty([string]$alone.Written.transactionStateError) -and
            $null -eq $alone.Written.compatibilityIdentityError -and [string]$alone.Orchestrated.finalStatus -ceq 'FAIL' -and [string]$alone.Orchestrated.transactionStatePath -eq $unreadable) 'an unreadable journal omitted a terminal record or passed'
        # An identity error with a readable Restored journal that is otherwise complete: the error alone prevents completion.
        $readable = Join-Path $case 'restored.json'
        Write-KbpJsonAtomic $readable ([ordered]@{ status = 'Restored'; restorationVerified = $true })
        $control = & $completion $readable $null
        $identity = & $completion $readable 'the loader digest could not be computed'
        Assert-That ($control.Written.complete -and $identity.Written.restorationVerified -and $null -eq $identity.Written.transactionStateError -and -not $identity.Written.complete -and
            [string]$identity.Written.compatibilityIdentityError -like '*loader digest*' -and [string]$identity.Orchestrated.finalStatus -ceq 'FAIL') 'an identity error did not prevent an otherwise complete run'
    }

    Test-Case 'progress, receipts and local authority (R9-F1, R7-F2, R7-F3, R1-F6, R6-F1, R9-F2): an indeterminate launch holds every unsafe step; contradictions hold registry dispatch and retirement; only values actually written come back; a rejected or substituted receipt is never used; registry dispatch rechecks the admitted local lock' {
        param($case)
        $testLab = Join-Path $case 'lab'
        foreach ($folder in @('runtime-state', 'runtime-staging', 'runtime-backups', 'runtime-evidence', 'game\Mods\Existing', 'saves')) { New-Item -ItemType Directory -Path (Join-Path $testLab $folder) -Force | Out-Null }
        Set-Content -LiteralPath (Join-Path $testLab 'game\Kingmaker.exe') -Value 'stand-in' -Encoding Ascii
        Set-Content -LiteralPath (Join-Path $testLab 'game\Mods\Existing\Info.json') -Value '{"Id":"Existing"}' -Encoding Ascii
        $labState = Join-Path $testLab 'runtime-state'; $labEvidence = Join-Path $testLab 'runtime-evidence'
        $testKey = Get-KbpTestRegistryKey $testLab
        $testParent = Split-Path -Parent $testKey
        $parentCreated = -not (Test-Path -LiteralPath $testParent)
        $priorLabRoot = $env:KBP_TEST_LAB_ROOT
        $env:KBP_TEST_LAB_ROOT = $testLab
        try {
            $statePath = Enter-KbpRuntimeTransaction -PackagePath (Get-StandInPackage $case) -KingmakerInstallDir (Join-Path $testLab 'game') -StateRoot $labState `
                -StagingRoot (Join-Path $testLab 'runtime-staging') -BackupRoot (Join-Path $testLab 'runtime-backups') -RunId 'r9' -FixtureMode -KnownKingmakerProcessIds @() -EvidenceRoot $labEvidence
            $directory = Split-Path -Parent $statePath
            $token = [string](Read-KbpJson $statePath).reservationToken
            $receipt = Join-Path $directory 'display-registry.json'
            $fs = 'Screenmanager Fullscreen mode_h3630240806'; $nat = 'Screenmanager Resolution Use Native_h1405027254'; $loc = 'LocalePref_h3990592140'
            New-Item -Path $testKey -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name $fs -PropertyType DWord -Value 1 -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name $nat -PropertyType DWord -Value 1 -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name $loc -PropertyType Binary -Value ([Text.Encoding]::ASCII.GetBytes("enGB`0")) -Force | Out-Null
            Save-KbpRegistrySnapshotFile -Path $receipt -KeyPath $testKey -Snapshot (Get-KbpRegistryValueSnapshot -KeyPath $testKey) -RunId 'r9'
            $receiptBytes = [IO.File]::ReadAllBytes($receipt)
            # The run's writes: both DWORDs (the locale is planned).
            Set-ItemProperty -LiteralPath $testKey -Name $fs -Value 0
            Set-ItemProperty -LiteralPath $testKey -Name $nat -Value 0
            $named = { param([string]$Name) (Get-ItemProperty -LiteralPath $testKey -Name $Name).$Name }
            $at = [DateTime]::UtcNow.ToString('o')
            $planned = [pscustomobject]@{ $fs = (Get-KbpRegistryCanonical 'DWord' 0); $nat = (Get-KbpRegistryCanonical 'DWord' 0); $loc = (Get-KbpRegistryCanonical 'Binary' ([byte[]][Text.Encoding]::ASCII.GetBytes("zhCN`0"))) }
            $setJournal = { param($Obligations, [hashtable]$Progress)
                $j = Read-KbpJson $statePath
                $j | Add-Member -NotePropertyName obligations -NotePropertyValue ([pscustomobject]$Obligations) -Force
                $j | Add-Member -NotePropertyName progress -NotePropertyValue ([pscustomobject](@{ format = 'kbp-run-progress/1' } + $Progress)) -Force
                Write-KbpJsonAtomic $statePath $j }
            $recover = { param([string]$Name, [string]$Pause, [scriptblock]$AtPause)
                Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'r9' $labState $token
                if ($Pause) { Request-Pause $Pause }
                [void](Start-ScriptChild $case $Name $restoreLocal @{ RunId = 'r9' })
                if ($Pause) { Wait-Pause $Pause; & $AtPause; Release-Pause $Pause }
                $result = Wait-Signal $case $Name @('done', 'refused')
                Clear-Pauses
                $result }
            $declared = @{ displayRegistry = $receipt }
            $written = @{ registryWriteStartedAtUtc = $at; registryWrites = $planned; registryValueStates = [pscustomobject]@{ $fs = 'completed'; $nat = 'completed'; $loc = 'completed' }; registryWriteCompletedAtUtc = $at }
            $mods = Get-TreeText (Join-Path $testLab 'game\Mods')
            # R6-F1: the admitted local lock replaced at the registry dispatch of an active run: nothing is written, the replacement stays.
            & $setJournal $declared $written
            $lockPath = Join-Path $labState 'deployment.lock'
            $lockBytes = [IO.File]::ReadAllBytes($lockPath)
            $outcome = & $recover 'lock' 'registry-dispatch' {
                $lock = Read-KbpJson $lockPath; $lock.token = ('e' * 32); Write-KbpJsonAtomic $lockPath $lock
                $script:replacedLock = Get-KbpSha256 $lockPath }
            Assert-That ($outcome.What -ceq 'refused' -and (& $named $fs) -eq 0 -and (Get-KbpSha256 $lockPath) -ceq $script:replacedLock -and (Get-Lease).runId -ceq 'r9' -and
                (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $mods) "a registry dispatch used a replaced local lock: $($outcome.Text)"
            [IO.File]::WriteAllBytes($lockPath, $lockBytes)
            # R6-F1: the lock replaced and the Active journal turned into an unverified Restored one at the dispatch: the phase change needs a fresh admission.
            $journalBytes = [IO.File]::ReadAllBytes($statePath)
            $outcome = & $recover 'phase' 'registry-dispatch' {
                $lock = Read-KbpJson $lockPath; $lock.token = ('e' * 32); Write-KbpJsonAtomic $lockPath $lock
                $script:replacedLock = Get-KbpSha256 $lockPath
                $j = Read-KbpJson $statePath; $j.status = 'Restored'; $j.restorationVerified = $false; Write-KbpJsonAtomic $statePath $j }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*changed its phase after admission*' -and (& $named $fs) -eq 0 -and
                [Convert]::ToBase64String([IO.File]::ReadAllBytes($receipt)) -ceq [Convert]::ToBase64String($receiptBytes) -and (Get-KbpSha256 $lockPath) -ceq $script:replacedLock -and
                (Get-Lease).runId -ceq 'r9') "a phase change at the dispatch bypassed the admitted lock: $($outcome.Text)"
            [IO.File]::WriteAllBytes($lockPath, $lockBytes); [IO.File]::WriteAllBytes($statePath, $journalBytes)
            # R6-F1: an admitted Active journal changed to an unverified Restored one (its lock present): a fresh admission is needed; nothing moves, the lock stays.
            & $setJournal @{} @{}
            $journalBytes = [IO.File]::ReadAllBytes($statePath)
            $outcome = & $recover 'unverified-terminal' 'recovery-admitted' { $j = Read-KbpJson $statePath; $j.status = 'Restored'; $j.restorationVerified = $false; Write-KbpJsonAtomic $statePath $j }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*changed its phase after admission*' -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($lockPath)) -ceq [Convert]::ToBase64String($lockBytes) -and
                (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $mods -and (Get-Lease).runId -ceq 'r9') "an unverified terminal phase reconciled or moved: $($outcome.Text)"
            # R6-F1: a Restored journal without its restoration proof never reconciles its lock.
            $j = Read-KbpJson $statePath; $j.status = 'Restored'; $j.restorationVerified = $true; $j.restoredAtUtc = $null; Write-KbpJsonAtomic $statePath $j
            $outcome = & $recover 'proofless'
            Assert-That ($outcome.What -ceq 'refused' -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($lockPath)) -ceq [Convert]::ToBase64String($lockBytes) -and
                (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $mods -and (Get-Lease).runId -ceq 'r9') "a proof-less Restored journal reconciled its lock: $($outcome.Text)"
            [IO.File]::WriteAllBytes($statePath, $journalBytes)
            & $setJournal $declared $written
            # R1-F6: a borrowed recovery never admits a receipt its launcher rejected (replaced before cleanup).
            Resume-KbpNativeReservation -RunId 'r9' -Token $token -StateRoot $labState
            $replacement = Read-KbpJson $receipt; $replacement.values.$fs.data = '5'; Write-KbpJsonAtomic $receipt $replacement
            $replacementHash = Get-KbpSha256 $receipt
            Assert-Throws { & $restoreLocal -RunId 'r9' -StateRoot $labState -EvidenceRoot $labEvidence -ReservationToken $token -CallerReceipts @{ 'display-registry.json' = ([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($receiptBytes)) -replace '-', '').ToLowerInvariant() } -Confirm:$false } 'is not the one its launcher holds' 'a borrowed recovery of a rejected receipt'
            Assert-That ((& $named $fs) -eq 0 -and (Get-KbpSha256 $receipt) -ceq $replacementHash -and (Get-Lease).runId -ceq 'r9') 'a rejected receipt was replayed or changed, or the reservation went'
            [IO.File]::WriteAllBytes($receipt, $receiptBytes)
            # R9-F1: an inert dispatch with no observed process (the default empty obligation map) holds everything; a second contender refuses.
            & $setJournal @{} @{ gameLaunchStartedAtUtc = $at }
            $outcome = & $recover 'indeterminate'
            $peerLab = New-StandInLab $case 'peer'
            [void](Start-Contender $case 'Enter' 'peer' $peerLab 'peer')
            $peer = Wait-Signal $case 'peer' @('active', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*no known outcome*' -and (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $mods -and
                (Test-Path -LiteralPath $lockPath) -and (Get-Lease).runId -ceq 'r9' -and $peer.What -ceq 'refused') "an indeterminate launch released or restored: $($outcome.Text) / peer: $($peer.What)"
            # R10-F2: a current journal whose progress is missing, or of another type: the staged tree, lock and reservation survive; the next contender refuses.
            foreach ($damage in @('missing', 'type')) {
                $j = Read-KbpJson $statePath; $j.obligations = [pscustomobject]@{}
                if ($damage -ceq 'missing') { $j.PSObject.Properties.Remove('progress') } else { $j | Add-Member -NotePropertyName progress -NotePropertyValue 'broken' -Force }
                Write-KbpJsonAtomic $statePath $j
                $outcome = & $recover "progress-$damage"
                [void](Start-Contender $case 'Enter' "peer-$damage" $peerLab "peer-$damage")
                $peer = Wait-Signal $case "peer-$damage" @('active', 'refused')
                Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*progress record is missing or invalid*' -and (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $mods -and
                    (Test-Path -LiteralPath $lockPath) -and (Get-Lease).runId -ceq 'r9' -and $peer.What -ceq 'refused') "a current journal without valid progress ($damage) was cleaned up: $($outcome.Text)"
            }
            # R7-F2: an otherwise valid Active journal without any obligation map: no replay authority.
            $j = Read-KbpJson $statePath; $j.PSObject.Properties.Remove('obligations')
            $j | Add-Member -NotePropertyName progress -NotePropertyValue ([pscustomobject](@{ format = 'kbp-run-progress/1'; gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at } + $written)) -Force
            Write-KbpJsonAtomic $statePath $j
            $outcome = & $recover 'no-map'
            Assert-That ($outcome.What -ceq 'refused' -and (& $named $fs) -eq 0 -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($receipt)) -ceq [Convert]::ToBase64String($receiptBytes) -and
                (Get-Lease).runId -ceq 'r9') "a journal without its obligation map replayed the receipt: $($outcome.Text)"
            # R7-F2: an active owner-display run (no display obligations) with an unexpected registry receipt: never replayed, the run stays held.
            & $setJournal @{} @{}
            $outcome = & $recover 'unexpected'
            Assert-That ($outcome.What -ceq 'refused' -and (& $named $fs) -eq 0 -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($receipt)) -ceq [Convert]::ToBase64String($receiptBytes) -and
                (Get-Lease).runId -ceq 'r9') "an undeclared receipt was replayed or the run settled: $($outcome.Text)"
            # R7-F2: a recorded settings write without its declared receipt, and a windowed launch without the settings completion: explicit holds.
            foreach ($contradiction in @(
                    @{ Name = 'undeclared-write'; Obligations = @{}; Progress = @{ registryWriteStartedAtUtc = $at; registryWrites = $planned } },
                    @{ Name = 'incomplete-launch'; Obligations = $declared; Progress = @{ registryWriteStartedAtUtc = $at; registryWrites = $planned; gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at } })) {
                & $setJournal $contradiction.Obligations $contradiction.Progress
                $outcome = & $recover $contradiction.Name
                Assert-That ($outcome.What -ceq 'refused' -and ($outcome.Text -like '*contradicts its obligations*' -or $outcome.Text -like '*does not establish that exact receipt*') -and (& $named $fs) -eq 0 -and
                    [Convert]::ToBase64String([IO.File]::ReadAllBytes($receipt)) -ceq [Convert]::ToBase64String($receiptBytes) -and (Get-Lease).runId -ceq 'r9') "the $($contradiction.Name) contradiction was not held: $($outcome.Text)"
            }
            # R9-F2: a physical display baseline substituted at recovery-admitted (matching the current display) is never certified or rewritten.
            $physical = Join-Path $directory 'display-physical.json'
            $odd = [pscustomobject]@{ primarySize = '7x7'; primaryWidth = 7; primaryHeight = 7; virtualLeft = 0; virtualTop = 0; virtualWidth = 7; virtualHeight = 7; monitorCount = 1 }
            Save-KbpPhysicalDisplaySnapshotFile -Path $physical -Snapshot $odd -RunId 'r9' -ExpectedWindowSize '1280x720'
            & $setJournal @{ displayPhysical = $physical } @{ gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at }
            Remove-Item -LiteralPath $receipt -Force
            $outcome = & $recover 'physical' 'recovery-admitted' {
                Save-KbpPhysicalDisplaySnapshotFile -Path $physical -Snapshot (Get-KbpSessionDisplaySnapshot) -RunId 'r9' -ExpectedWindowSize '1280x720'
                $script:substituted = Get-KbpSha256 $physical }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*display-physical.json changed after admission*' -and (Get-KbpSha256 $physical) -ceq $script:substituted -and
                (Get-Lease).runId -ceq 'r9') "a substituted physical baseline was used: $($outcome.Text)"
            # R9-F2: the physical baseline replaced between its digest check and its consumption: the replacement is put back, nothing is certified.
            Save-KbpPhysicalDisplaySnapshotFile -Path $physical -Snapshot (Get-KbpSessionDisplaySnapshot) -RunId 'r9' -ExpectedWindowSize '1280x720'
            $outcome = & $recover 'physical-consumed' 'physical-verify' {
                Save-KbpPhysicalDisplaySnapshotFile -Path $physical -Snapshot $odd -RunId 'r9' -ExpectedWindowSize '1280x720'
                $script:substituted = Get-KbpSha256 $physical }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*changed while it was being consumed*' -and (Get-KbpSha256 $physical) -ceq $script:substituted -and
                -not (Test-KbpTrue (Read-KbpJson $physical).restored) -and (Get-Lease).runId -ceq 'r9') "a physical baseline replaced during its consumption was certified: $($outcome.Text)"
            Remove-Item -LiteralPath $physical -Force
            # R9-F2: a protected-save baseline substituted at recovery-admitted is never compared or rewritten.
            $saves = Join-Path $testLab 'saves'
            [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $directory -RunId 'r9' -Scenario 'live-workspace-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'working' -SaveRoot $saves -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $saves))
            $baselineFile = Join-Path $directory 'protected-saves-before.json'
            & $setJournal @{ protectedSaves = $baselineFile } @{}
            $outcome = & $recover 'baseline' 'recovery-admitted' {
                $b = Read-KbpJson $baselineFile; $b | Add-Member -NotePropertyName substituted -NotePropertyValue $true -Force; Write-KbpJsonAtomic $baselineFile $b
                $script:substituted = Get-KbpSha256 $baselineFile }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*protected-saves-before.json changed after admission*' -and (Get-KbpSha256 $baselineFile) -ceq $script:substituted -and
                (Get-Lease).runId -ceq 'r9') "a substituted protected-save baseline was used: $($outcome.Text)"
            # R9-F2: a pending baseline replaced at recovery-admitted by one marked clean: refused before anything is decided from it.
            $b = Read-KbpJson $baselineFile; $b.compared = $false; Write-KbpJsonAtomic $baselineFile $b
            $outcome = & $recover 'baseline-clean' 'recovery-admitted' {
                $c = Read-KbpJson $baselineFile; $c.compared = $true; $c | Add-Member -NotePropertyName comparedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
                Write-KbpJsonAtomic $baselineFile $c
                $script:substituted = Get-KbpSha256 $baselineFile }
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*protected-saves-before.json changed after admission*' -and (Get-KbpSha256 $baselineFile) -ceq $script:substituted -and
                (Get-Lease).runId -ceq 'r9') "a baseline marked clean after admission skipped the comparison: $($outcome.Text)"
            # R11-F5: damaged progress with a pending baseline: the comparison is held and the baseline bytes stay.
            $b = Read-KbpJson $baselineFile; $b.compared = $false; $b.PSObject.Properties.Remove('comparedAtUtc'); Write-KbpJsonAtomic $baselineFile $b
            $pendingHash = Get-KbpSha256 $baselineFile
            $j = Read-KbpJson $statePath; $savedProgress = $j.progress; $j.progress = 'broken'; Write-KbpJsonAtomic $statePath $j
            $outcome = & $recover 'held-comparison'
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*comparison*is held*' -and (Get-KbpSha256 $baselineFile) -ceq $pendingHash -and
                -not (Test-KbpTrue (Read-KbpJson $baselineFile).compared) -and (Get-Lease).runId -ceq 'r9') "a comparison ran on damaged progress: $($outcome.Text)"
            $j = Read-KbpJson $statePath; $j.progress = $savedProgress; Write-KbpJsonAtomic $statePath $j
            # R11-F1: a receipt update interrupted after its swap with different displaced bytes is held; a matching interruption is completed.
            $updated = Join-Path $directory 'display-physical.json'
            Save-KbpPhysicalDisplaySnapshotFile -Path $updated -Snapshot $odd -RunId 'r9' -ExpectedWindowSize '1280x720'
            [IO.File]::WriteAllText($updated + '.displaced', 'other bytes')
            Write-KbpJsonAtomic ($updated + '.update-pending') ([ordered]@{ expectedSha256 = ('0' * 64); writtenSha256 = (Get-KbpSha256 $updated) })
            $outcome = & $recover 'interrupted-update'
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*interrupted with displaced bytes*' -and ([IO.File]::ReadAllText($updated + '.displaced')) -ceq 'other bytes' -and
                (Test-Path -LiteralPath ($updated + '.update-pending')) -and (Get-Lease).runId -ceq 'r9') "an ambiguous interrupted update was consumed: $($outcome.Text)"
            Write-KbpJsonAtomic ($updated + '.update-pending') ([ordered]@{ expectedSha256 = (Get-KbpSha256 ($updated + '.displaced')); writtenSha256 = (Get-KbpSha256 $updated) })
            Resolve-KbpReceiptUpdate $updated
            Assert-That (-not (Test-Path -LiteralPath ($updated + '.displaced')) -and -not (Test-Path -LiteralPath ($updated + '.update-pending'))) 'a matching interrupted update was not completed'
            Remove-Item -LiteralPath $updated -Force
            # R9-F7: a relative journaled evidence root with a pending comparison: refused before either evidence directory changes.
            $b = Read-KbpJson $baselineFile; $b.compared = $false; $b.PSObject.Properties.Remove('comparedAtUtc'); Write-KbpJsonAtomic $baselineFile $b
            $evidenceBefore = Get-TreeText $labEvidence
            $j = Read-KbpJson $statePath; $j.evidenceRoot = 'runtime-evidence'; Write-KbpJsonAtomic $statePath $j
            $outcome = & $recover 'relative-evidence'
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*invalid evidence root*' -and (Get-TreeText $labEvidence) -ceq $evidenceBefore -and
                (Get-Lease).runId -ceq 'r9') "a relative evidence root was not refused: $($outcome.Text)"
            Remove-Item -LiteralPath $baselineFile -Force
            # R9-F7: the admitted root replaced after admission while an unfinished, undeclared preparation receipt stays in the original: held.
            $j = Read-KbpJson $statePath; $j.evidenceRoot = $labEvidence; Write-KbpJsonAtomic $statePath $j
            $preparation = Join-Path $labEvidence 'r9\heroism-preparation-transaction.json'
            New-Item -ItemType Directory -Path (Split-Path -Parent $preparation) -Force | Out-Null
            Write-KbpJsonAtomic $preparation ([ordered]@{ runId = 'r9'; status = 'BackedUp' })
            $otherEvidence = Join-Path $testLab 'other-evidence'; New-Item -ItemType Directory -Path $otherEvidence | Out-Null
            $evidenceBefore = Get-TreeText $labEvidence
            $outcome = & $recover 'replaced-evidence' 'recovery-admitted' { $k = Read-KbpJson $statePath; $k.evidenceRoot = $otherEvidence; Write-KbpJsonAtomic $statePath $k }
            Assert-That ($outcome.What -ceq 'refused' -and (Get-TreeText $labEvidence) -ceq $evidenceBefore -and @(Get-ChildItem -LiteralPath $otherEvidence -Force).Count -eq 0 -and
                (Get-Lease).runId -ceq 'r9') "a replaced evidence root settled the run: $($outcome.Text)"
            Remove-Item -LiteralPath $preparation -Force
            $j = Read-KbpJson $statePath; $j.evidenceRoot = $labEvidence; Write-KbpJsonAtomic $statePath $j
            # R7-F3: a settings batch that failed before the locale call: the completed write and the interrupted one come back; the unattempted locale's independent edit stays.
            [IO.File]::WriteAllBytes($receipt, $receiptBytes)
            $edited = [Text.Encoding]::ASCII.GetBytes("frFR`0")
            Set-ItemProperty -LiteralPath $testKey -Name $loc -Value $edited
            & $setJournal $declared @{ registryWriteStartedAtUtc = $at; registryWrites = $planned; registryValueStates = [pscustomobject]@{ $fs = 'completed'; $nat = 'attempted' } }
            $outcome = & $recover 'partial'
            $restoredReceipt = Read-KbpJson $receipt
            Assert-That ($outcome.What -ceq 'done' -and (& $named $fs) -eq 1 -and (& $named $nat) -eq 1 -and
                [Convert]::ToBase64String([byte[]](& $named $loc)) -ceq [Convert]::ToBase64String($edited) -and @($restoredReceipt.conflictingValues) -notcontains $loc -and
                -not (Test-Path -LiteralPath (Get-LeasePath))) "a partial settings batch restored an unattempted value or missed a written one: $($outcome.What) $($outcome.Text)"
            # R7-F3: interrupted right after the batch intent, before the first value: nothing was attempted, so an independent locale set to the planned bytes stays.
            $j = Read-KbpJson $statePath; $j.PSObject.Properties.Remove('reservationReleasedAtUtc'); Write-KbpJsonAtomic $statePath $j
            [IO.File]::WriteAllBytes($receipt, $receiptBytes)
            $plannedLocale = [Text.Encoding]::ASCII.GetBytes("zhCN`0")
            Set-ItemProperty -LiteralPath $testKey -Name $loc -Value $plannedLocale
            Set-ItemProperty -LiteralPath $testKey -Name $fs -Value 0
            & $setJournal $declared @{}
            $plannedValues = [ordered]@{}; foreach ($p in $planned.PSObject.Properties) { $plannedValues[$p.Name] = [string]$p.Value }
            Set-KbpRunProgress $statePath 'registryWrite' -Values $plannedValues
            $intent = (Read-KbpJson $statePath).progress
            Assert-That ($null -ne $intent.PSObject.Properties['registryValueStates'] -and @($intent.registryValueStates.PSObject.Properties).Count -eq 0) 'the production intent did not persist the empty per-value state'
            $outcome = & $recover 'before-first-value'
            Assert-That ($outcome.What -ceq 'done' -and [Convert]::ToBase64String([byte[]](& $named $loc)) -ceq [Convert]::ToBase64String($plannedLocale) -and (& $named $fs) -eq 0) "an unattempted value was treated as the run's write: $($outcome.What) $($outcome.Text)"
            # R10-F6: the reservation lost between two attempted value writes: no later setting changes, the successor's record survives, the loss is recorded.
            $valuesDirectory = Join-Path $labState 'transactions\values'; New-Item -ItemType Directory -Path $valuesDirectory -Force | Out-Null
            $valuesLease = Enter-KbpNativeReservation -RunId 'values' -Purpose 'test' -StateRoot $labState
            $valuesLatch = New-KbpLeaseLatch 'values' ([string]$valuesLease.token) $labState @()
            $heightValueName = 'Screenmanager Resolution Height_h2627697771'
            if ((Get-ItemProperty -LiteralPath $testKey).PSObject.Properties[$heightValueName]) { Remove-ItemProperty -LiteralPath $testKey -Name $heightValueName }
            $valuesJournal = Join-Path $valuesDirectory 'transaction.json'
            Write-KbpJsonAtomic $valuesJournal ([ordered]@{ runId = 'values'; progress = [ordered]@{ format = 'kbp-run-progress/1' } })
            $valuesPlan = Get-KbpWindowedScreenWrites '1280x720'
            Set-KbpRunProgress $valuesJournal 'registryWrite' -Values $valuesPlan
            $widthValueName = 'Screenmanager Resolution Width_h182942802'
            $localeBefore = [Convert]::ToBase64String([byte[]](& $named $loc))
            # The production recorder with the launcher's ownership check (the latch); only the replacement is injected, at the attempted boundary.
            $recorder = New-KbpValueRecorder $valuesJournal { param([string]$Name)
                if ($Name -ceq $heightValueName) { Set-Lease 'KingmakerFlight' 4 'successor'; $script:successorHash = Get-LeaseHash }
                if (-not (Test-KbpLeaseLatch $valuesLatch "before the game setting $Name")) { throw $valuesLatch.Lost } }
            $stopped = $null
            try { Set-KbpWindowedScreenValues -KeyPath $testKey -Size '1280x720' -OnValue $recorder } catch { $stopped = $_.Exception.Message }
            $states = (Read-KbpJson $valuesJournal).progress.registryValueStates
            Assert-That ($stopped -like '*does not hold*' -and (& $named $widthValueName) -eq 1280 -and [string]$states.$widthValueName -ceq 'completed' -and
                [string]$states.$heightValueName -ceq 'attempted' -and $null -eq (Get-ItemProperty -LiteralPath $testKey).PSObject.Properties[$heightValueName] -and
                [Convert]::ToBase64String([byte[]](& $named $loc)) -ceq $localeBefore -and
                (Get-LeaseHash) -ceq $script:successorHash -and (Test-Path -LiteralPath (Join-Path $valuesDirectory 'reservation-incident.json'))) "a value write went on after the loss: $stopped"
            # R9-F2: the comparison, closure and resolution helpers themselves refuse a baseline swapped after admission.
            $helperDir = Join-Path $testLab 'helper-baseline'; New-Item -ItemType Directory -Path $helperDir | Out-Null
            $helperBaseline = Save-KbpProtectedSaveBaseline -TransactionDirectory $helperDir -RunId 'r9' -Scenario 'live-workspace-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'working' -SaveRoot (Join-Path $testLab 'saves') -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot (Join-Path $testLab 'saves'))
            $admittedBaseline = Get-KbpSha256 $helperBaseline
            $swapped = Read-KbpJson $helperBaseline; $swapped | Add-Member -NotePropertyName swapped -NotePropertyValue $true -Force; Write-KbpJsonAtomic $helperBaseline $swapped
            $swappedHash = Get-KbpSha256 $helperBaseline
            $helperRefusals = @(
                $(try { [void](Complete-KbpProtectedSaveComparison -BaselinePath $helperBaseline -EvidenceDirectory $helperDir -StateRoot $labState -ExpectedSha256 $admittedBaseline); 'ran' } catch { $_.Exception.Message }),
                $(try { [void](Close-KbpUnverifiableProtectedSaveComparison -BaselinePath $helperBaseline -Reason 'comparison-failed' -EvidenceDirectory $helperDir -StateRoot $labState -RunId 'r9' -ExpectedSha256 $admittedBaseline); 'ran' } catch { $_.Exception.Message }),
                $(try { [void](Resolve-KbpProtectedSaveViolation -BaselinePath $helperBaseline -StateRoot $labState -ExpectedSha256 $admittedBaseline); 'ran' } catch { $_.Exception.Message }))
            Assert-That (@($helperRefusals | Where-Object { $_ -like '*changed after admission*' }).Count -eq 3 -and (Get-KbpSha256 $helperBaseline) -ceq $swappedHash) "a baseline helper consumed a swapped baseline: $($helperRefusals -join ' | ')"
            # R7-F2: the shared declared-obligation decision (launcher cleanup and recovery): no map, a null map or another place grants no replay.
            $receiptPlace = Join-Path $directory 'display-registry.json'
            Assert-That (-not (Test-KbpDeclaredReceipt ([pscustomobject]@{ status = 'Active' }) 'displayRegistry' $receiptPlace) -and
                -not (Test-KbpDeclaredReceipt ([pscustomobject]@{ obligations = $null }) 'displayRegistry' $receiptPlace) -and
                -not (Test-KbpDeclaredReceipt ([pscustomobject]@{ obligations = [pscustomobject]@{ displayRegistry = (Join-Path $directory 'other.json') } }) 'displayRegistry' $receiptPlace) -and
                (Test-KbpDeclaredReceipt ([pscustomobject]@{ obligations = [pscustomobject]@{ displayRegistry = $receiptPlace } }) 'displayRegistry' $receiptPlace)) 'the declared-obligation decision granted replay without its exact obligation'
            # R10-F1/R11-F5: the shared comparison decision (launcher and recovery) holds unavailable, damaged or undecidable progress.
            $decide = { param($Progress) Get-KbpComparisonHold ([pscustomobject]@{ obligations = [pscustomobject]@{}; progress = $Progress }) }
            Assert-That ((& $decide ([pscustomobject]@{ format = 'kbp-run-progress/1'; gameLaunchStartedAtUtc = $at })) -like '*no known outcome*' -and
                (& $decide 'broken') -like '*missing or invalid*' -and (Get-KbpComparisonHold ([pscustomobject]@{ obligations = [pscustomobject]@{} })) -like '*missing or invalid*' -and
                $null -eq (& $decide ([pscustomobject]@{ format = 'kbp-run-progress/1'; gameLaunchStartedAtUtc = $at; gameLaunchObservedAtUtc = $at }))) 'the comparison decision did not hold undecidable progress'
            Remove-Item -LiteralPath (Get-LeasePath) -Force
        }
        finally {
            $env:KBP_TEST_LAB_ROOT = $priorLabRoot
            Clear-Pauses
            if (Test-Path -LiteralPath $testKey) { Remove-Item -LiteralPath $testKey -Recurse -Force }
            if ($parentCreated -and (Test-Path -LiteralPath $testParent) -and @(Get-ChildItem -LiteralPath $testParent).Count -eq 0 -and
                @((Get-Item -LiteralPath $testParent).Property).Count -eq 0) { Remove-Item -LiteralPath $testParent -Force }
        }
    }

    Test-Case 'reservation transfer, removal evidence and losses (R9-F4, R8-F6, R6-F2, R8-F1): an interrupted takeover leaves a complete record that still excludes peers and is recovered; ownership proven before an interrupted removal concludes nothing; a loss is latched even when its incident cannot be written, and an inner loss is terminal; the installation is read only from the verified record; an explicit installation is retired and verified again' {
        param($case)
        # R9-F4: a takeover interrupted after its atomic replacement.
        $lab = New-StandInLab $case 'lab'
        $entry = Start-Contender $case 'Enter' 'e1' $lab 'xfer'
        Assert-That ((Wait-Signal $case 'e1' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        Request-Pause 'takeover-replaced'
        $taker = Start-ScriptChild $case 'taker' $restoreLocal @{ RunId = 'xfer'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') }
        Wait-Pause 'takeover-replaced'
        $taker.Kill(); [void]$taker.WaitForExit(30000)
        Clear-Pauses
        $record = Get-Lease
        $peerLab = New-StandInLab $case 'peer'
        [void](Start-Contender $case 'Enter' 'peer' $peerLab 'peer')
        $peer = Wait-Signal $case 'peer' @('active', 'refused')
        Assert-That ([string]$record.runId -ceq 'xfer' -and [int]$record.holderProcessId -eq $taker.Id -and $peer.What -ceq 'refused') "the interrupted takeover left no complete record or admitted a peer: $($record | ConvertTo-Json -Compress) / $($peer.What)"
        [void](Start-ScriptChild $case 'after' $restoreLocal @{ RunId = 'xfer'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') })
        $outcome = Wait-Signal $case 'after' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'done' -and -not (Test-Path -LiteralPath (Get-LeasePath))) "the owning lab could not recover after the interrupted takeover: $($outcome.Text)"
        # R9-F4: a successor installed during the takeover and the takeover interrupted after displacing it: the retry stops and keeps the successor's exact bytes.
        $lab2 = New-StandInLab $case 'lab2'
        $entry = Start-Contender $case 'Enter' 'e9' $lab2 'xfer2'
        $entered = Wait-Signal $case 'e9' @('active', 'refused')
        Assert-That ($entered.What -ceq 'active' -and $entry.WaitForExit(30000)) "entry failed: $($entered.Text)"
        Request-Pause 'takeover-verified'; Request-Pause 'takeover-replaced'
        $taker = Start-ScriptChild $case 'taker2' $restoreLocal @{ RunId = 'xfer2'; StateRoot = (Join-Path $lab2 'state'); EvidenceRoot = (Join-Path $lab2 'evidence') }
        Wait-Pause 'takeover-verified'
        $successorFile = Join-Path $case 'successor-record.json'
        [IO.File]::WriteAllText($successorFile, ([ordered]@{ protocol = 'kingmaker-native-test-reservation/1'; lab = 'KingmakerFlight'; runId = 'successor'; purpose = 'stand-in'; token = ('f' * 32)
            holderProcessId = 4; holderStartUtc = '2020-01-01T00:00:00.0000000Z'; host = $env:COMPUTERNAME; createdUtc = [DateTime]::UtcNow.ToString('o') } | ConvertTo-Json))
        $successorBytes = [Convert]::ToBase64String([IO.File]::ReadAllBytes($successorFile))
        [IO.File]::Replace($successorFile, (Get-LeasePath), [NullString]::Value)
        Release-Pause 'takeover-verified'
        Wait-Pause 'takeover-replaced'
        $taker.Kill(); [void]$taker.WaitForExit(30000)
        Clear-Pauses
        $displaced = (Get-LeasePath) + '.takeover-backup'
        [void](Start-ScriptChild $case 'retry2' $restoreLocal @{ RunId = 'xfer2'; StateRoot = (Join-Path $lab2 'state'); EvidenceRoot = (Join-Path $lab2 'evidence') })
        $outcome = Wait-Signal $case 'retry2' @('done', 'refused')
        [void](Start-Contender $case 'Enter' 'peer2' $peerLab 'peer2')
        $peer = Wait-Signal $case 'peer2' @('active', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*interrupted takeover left a record*' -and
            [Convert]::ToBase64String([IO.File]::ReadAllBytes($displaced)) -ceq $successorBytes -and
            (Test-Path -LiteralPath (Join-Path $lab2 'state\transactions\xfer2\reservation-incident.json')) -and $peer.What -ceq 'refused') "the retry discarded a displaced successor: $($outcome.Text) / $($peer.What)"
        Remove-Item -LiteralPath $displaced -Force
        # R9-F4: the same lab, run, root and token, but another live writer, displaced by an interrupted takeover: kept, recorded, recovery refused.
        $public = Get-Lease
        $liveWriter = [ordered]@{}; foreach ($p in $public.PSObject.Properties) { $liveWriter[$p.Name] = $p.Value }
        $liveWriter.holderProcessId = $PID; $liveWriter.holderStartUtc = (Get-Process -Id $PID).StartTime.ToUniversalTime().ToString('o')
        [IO.File]::WriteAllText($displaced, ($liveWriter | ConvertTo-Json))
        $liveBytes = [Convert]::ToBase64String([IO.File]::ReadAllBytes($displaced))
        $incidentsBefore = @(Get-ChildItem -LiteralPath (Join-Path $lab2 'state\transactions\xfer2') -Filter 'reservation-incident*.json').Count
        $publicHash = Get-LeaseHash
        [void](Start-ScriptChild $case 'retry3' $restoreLocal @{ RunId = 'xfer2'; StateRoot = (Join-Path $lab2 'state'); EvidenceRoot = (Join-Path $lab2 'evidence') })
        $outcome = Wait-Signal $case 'retry3' @('done', 'refused')
        [void](Start-Contender $case 'Enter' 'peer3' $peerLab 'peer3')
        $peer = Wait-Signal $case 'peer3' @('active', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*interrupted takeover left a record*' -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($displaced)) -ceq $liveBytes -and
            (Get-LeaseHash) -ceq $publicHash -and @(Get-ChildItem -LiteralPath (Join-Path $lab2 'state\transactions\xfer2') -Filter 'reservation-incident*.json').Count -gt $incidentsBefore -and
            $peer.What -ceq 'refused') "a displaced record of another live writer was removed: $($outcome.Text) / $($peer.What)"
        Remove-Item -LiteralPath $displaced -Force; Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R8-F6: a retirer interrupted after verifying ownership and before the deletion disposition; a successor arrives after its handle closed.
        $entry = Start-Contender $case 'Enter' 'e2' $lab 'held'
        Assert-That ((Wait-Signal $case 'e2' @('active', 'refused')).What -ceq 'active' -and $entry.WaitForExit(30000)) 'entry failed'
        $heldJournal = Join-Path $lab 'state\transactions\held\transaction.json'
        Request-Pause 'retirement-held'
        $retirer = Start-ScriptChild $case 'retirer' $restoreLocal @{ RunId = 'held'; StateRoot = (Join-Path $lab 'state'); EvidenceRoot = (Join-Path $lab 'evidence') }
        Wait-Pause 'retirement-held'
        $retirer.Kill(); [void]$retirer.WaitForExit(30000)
        Clear-Pauses
        Set-Lease 'KingmakerFlight' 4 'successor'
        Repair-KbpRetirementJournal -JournalPath $heldJournal -StateRoot (Join-Path $lab 'state') -RunId 'held'
        $journal = Read-KbpJson $heldJournal
        Assert-That ($null -eq $journal.PSObject.Properties['reservationReleasedAtUtc'] -and $null -ne $journal.PSObject.Properties['reservationRetiringToken'] -and
            (Get-Lease).runId -ceq 'successor') 'a removal proven only by ownership was stamped completed'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R6-F2: a loss whose incident cannot be written is still latched for the caller.
        $state = Join-Path $case 'state'; New-Item -ItemType Directory -Path $state -Force | Out-Null
        # The incident folder denies file creation: the write itself throws during persistence.
        $blocked = Join-Path $case 'incident-denied'; New-Item -ItemType Directory -Path $blocked | Out-Null
        $acl = Get-Acl -LiteralPath $blocked
        $deny = New-Object Security.AccessControl.FileSystemAccessRule([Security.Principal.WindowsIdentity]::GetCurrent().User, 'CreateFiles', 'Deny')
        $acl.AddAccessRule($deny); Set-Acl -LiteralPath $blocked -AclObject $acl
        $lease = Enter-KbpNativeReservation -RunId 'loss' -Purpose 'test' -StateRoot $state
        $latch = New-KbpLeaseLatch 'loss' ([string]$lease.token) $state @()
        $saved = [IO.File]::ReadAllBytes((Get-LeasePath))
        Set-Lease 'KingmakerFlight' 4 'took-over'
        $persistence = ''
        try { Assert-KbpNativeReservation -RunId 'loss' -Token $lease.token -StateRoot $state -IncidentDirectory $blocked -Progress 'borrowed' }
        catch { $persistence = $_.Exception.Message }
        finally { $acl.RemoveAccessRule($deny) | Out-Null; Set-Acl -LiteralPath $blocked -AclObject $acl }
        Assert-That ($persistence -like '*does not hold*its incident could not be recorded*' -and @(Get-ChildItem -LiteralPath $blocked -Force).Count -eq 0) "the incident persistence failure branch was not reached: $persistence"
        [IO.File]::WriteAllBytes((Get-LeasePath), $saved)
        $dispatched = New-Object System.Collections.Generic.List[string]
        $later = Invoke-KbpCleanupStep $latch 'later' { $dispatched.Add('later') }
        Assert-That (-not $later.Ran -and $dispatched.Count -eq 0) 'a loss whose incident could not be written was lost'
        Exit-KbpNativeReservation -RunId 'loss' -Token $lease.token -StateRoot $state
        # R6-F2: an ownership loss inside a cleanup action (registry dispatch) is terminal: the save comparison step is never dispatched.
        $lease = Enter-KbpNativeReservation -RunId 'inner' -Purpose 'test' -StateRoot $state
        $latch = New-KbpLeaseLatch 'inner' ([string]$lease.token) $state @()
        $saved = [IO.File]::ReadAllBytes((Get-LeasePath))
        $registry = Invoke-KbpCleanupStep $latch 'registry' {
            Set-Lease 'KingmakerFlight' 4 'took-over'
            Assert-KbpNativeReservation -RunId 'inner' -Token $lease.token -StateRoot $state -Progress 'at the game registry write' }
        [IO.File]::WriteAllBytes((Get-LeasePath), $saved)
        $comparison = Invoke-KbpCleanupStep $latch 'protected-save comparison' { $dispatched.Add('comparison') }
        Assert-That ($null -ne $registry.Lost -and -not $comparison.Ran -and $dispatched.Count -eq 0) 'an inner ownership loss was treated as an ordinary error'
        Exit-KbpNativeReservation -RunId 'inner' -Token $lease.token -StateRoot $state
        # R8-F1: the record replaced after the claim, before the installation read: refused, the incident kept, the successor kept.
        $claimLab = New-StandInLab $case 'claim'
        $claimState = Enter-InProcess $case $claimLab 'claimed'
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'claimed' (Join-Path $claimLab 'state') ([string](Read-KbpJson $claimState).reservationToken)
        Request-Pause 'recovery-claimed'
        [void](Start-ScriptChild $case 'claimed' $restoreLocal @{ RunId = 'claimed'; StateRoot = (Join-Path $claimLab 'state'); EvidenceRoot = (Join-Path $claimLab 'evidence') })
        Wait-Pause 'recovery-claimed'
        Set-Lease 'KingmakerFlight' 4 'successor'
        $successor = Get-LeaseHash
        Release-Pause 'recovery-claimed'
        $outcome = Wait-Signal $case 'claimed' @('done', 'refused')
        Clear-Pauses
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*' -and (Get-LeaseHash) -ceq $successor -and
            (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $claimState) 'reservation-incident.json'))) "the installation was read from a record no longer this run's: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R8-F1: a borrowed entry reads the installation from the read that verifies the holder: a replaced record stops it.
        $borrowLab = New-StandInLab $case 'borrow'
        $borrowLease = Enter-KbpNativeReservation -RunId 'borrowed' -Purpose 'test' -StateRoot (Join-Path $borrowLab 'state') -Installation (Join-Path $borrowLab 'game')
        $borrowEvidence = Join-Path $borrowLab 'evidence\borrowed'; New-Item -ItemType Directory -Path $borrowEvidence -Force | Out-Null
        Set-Lease 'KingmakerFlight' 4 'successor'
        $borrowSuccessor = Get-LeaseHash
        Assert-Throws { Enter-InProcess $case $borrowLab 'borrowed' $borrowLease.token } 'does not hold its Kingmaker native-test reservation' 'a borrowed entry over a replaced record'
        Assert-That (-not (Test-Path -LiteralPath (Join-Path $borrowLab 'state\transactions\borrowed\transaction.json')) -and (Get-LeaseHash) -ceq $borrowSuccessor -and
            (Test-Path -LiteralPath (Join-Path $borrowEvidence 'reservation-incident.json'))) 'a borrowed entry over a replaced record created work, changed the successor or left no run-bound incident'
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R8-F1: an explicit installation other than the default is retired, then verified again from the journal.
        $altLab = New-StandInLab $case 'alt'
        New-Item -ItemType Directory -Path (Join-Path $altLab 'altgame\Mods\Existing') -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $altLab 'altgame\Kingmaker.exe') -Value 'stand-in' -Encoding Ascii
        Set-Content -LiteralPath (Join-Path $altLab 'altgame\Mods\Existing\Info.json') -Value '{"Id":"Existing"}' -Encoding Ascii
        $altMods = Get-TreeText (Join-Path $altLab 'altgame\Mods')
        [void](Enter-KbpRuntimeTransaction -PackagePath (Get-StandInPackage $case) -KingmakerInstallDir (Join-Path $altLab 'altgame') -StateRoot (Join-Path $altLab 'state') `
            -StagingRoot (Join-Path $altLab 'staging') -BackupRoot (Join-Path $altLab 'backups') -RunId 'alt' -FixtureMode -KnownKingmakerProcessIds @() -EvidenceRoot (Join-Path $altLab 'evidence'))
        & $restoreLocal -RunId 'alt' -StateRoot (Join-Path $altLab 'state') -EvidenceRoot (Join-Path $altLab 'evidence') -Confirm:$false | Out-Null
        Assert-That ((Get-TreeText (Join-Path $altLab 'altgame\Mods')) -ceq $altMods -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the explicit installation was not restored and retired'
        & $restoreLocal -RunId 'alt' -StateRoot (Join-Path $altLab 'state') -EvidenceRoot (Join-Path $altLab 'evidence') -Confirm:$false | Out-Null
        Assert-That (-not (Test-Path -LiteralPath (Get-LeasePath))) 'the retired explicit installation could not be verified again'
    }

    Test-Case 'fixture sealed identities and initialization (R9-F3, R8-F3, R7-F5): a published file whose payload changed survives rollback with its guards; a Completed journal with retirement pending settles only with its sealed pair; a rollback-only journal binds the release; a failure right after acquisition leaves no guard and admits the next contender' {
        param($case)
        $alter = { param([string]$Path)
            Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
            $zip = [IO.Compression.ZipFile]::Open($Path, [IO.Compression.ZipArchiveMode]::Update)
            try { $w = [IO.StreamWriter]::new($zip.CreateEntry('extra.bin').Open()); try { $w.Write('changed payload') } finally { $w.Dispose() } } finally { $zip.Dispose() } }
        # R9-F3: the baseline's payload changed (role and campaign header intact) after its publication.
        $saveRoot = Join-Path $case 'saves'; New-SeedSaves $saveRoot
        $state = Join-Path $case 'fixture-state'
        Request-Pause 'bootstrap-published-baseline'
        [void](Start-ScriptChild $case 'payload' $fixtureScript @{ RunId = 'payload'; SaveRoot = $saveRoot; StateRoot = $state; ArchiveRoot = (Join-Path $case 'archive-payload') })
        Wait-Pause 'bootstrap-published-baseline'
        $baseline = @(Get-FixturePair $saveRoot)[0].FullName
        & $alter $baseline
        $changed = Get-KbpSha256 $baseline
        Release-Pause 'bootstrap-published-baseline'
        $outcome = Wait-Signal $case 'payload' @('done', 'refused')
        Clear-Pauses
        Assert-That ($outcome.What -ceq 'refused' -and (Test-Path -LiteralPath $baseline) -and (Get-KbpSha256 $baseline) -ceq $changed -and
            (Test-Path -LiteralPath (Join-Path $state 'fixture.lock')) -and (Get-Lease).runId -ceq 'payload' -and
            [string](Read-KbpJson (Join-Path $state 'payload\transaction.json')).sealMismatch -eq $baseline) "rollback deleted a file that failed its sealed identity: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R11-F4: the reservation replaced inside the publication, after its journal write and before the move: nothing is published, the successor and an incident stay.
        $publishSaves = Join-Path $case 'publish-saves'; New-SeedSaves $publishSaves
        $publishState = Join-Path $case 'publish-state'
        Request-Pause 'bootstrap-before-publish'
        [void](Start-ScriptChild $case 'publish' $fixtureScript @{ RunId = 'publish'; SaveRoot = $publishSaves; StateRoot = $publishState; ArchiveRoot = (Join-Path $case 'archive-publish') })
        Wait-Pause 'bootstrap-before-publish'
        Set-Lease 'KingmakerFlight' 4 'successor'
        $publishSuccessor = Get-LeaseHash
        Release-Pause 'bootstrap-before-publish'
        $outcome = Wait-Signal $case 'publish' @('done', 'refused')
        Clear-Pauses
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*' -and @(Get-FixturePair $publishSaves).Count -eq 0 -and
            (Get-LeaseHash) -ceq $publishSuccessor -and (Test-Path -LiteralPath (Join-Path $publishState 'publish\reservation-incident.json'))) "a publication went on after the loss: $($outcome.Text)"
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R9-F3: a Completed journal whose retirement is pending, its baseline changed since: the pair check refuses and keeps the reservation.
        $sealedSaves = Join-Path $case 'sealed-saves'; New-SeedSaves $sealedSaves
        $sealedState = Join-Path $case 'sealed-state'
        & $fixtureScript -RunId 'sealed' -SaveRoot $sealedSaves -StateRoot $sealedState -ArchiveRoot (Join-Path $case 'archive-sealed') -Confirm:$false | Out-Null
        $sealedJournalPath = Join-Path $sealedState 'sealed\transaction.json'
        $sealedJournal = Read-KbpJson $sealedJournalPath
        $sealedJournal.PSObject.Properties.Remove('reservationReleasedAtUtc'); Write-KbpJsonAtomic $sealedJournalPath $sealedJournal
        Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'sealed' $sealedState ([string]$sealedJournal.reservationToken)
        $sealedBaseline = Join-Path $sealedSaves ([string]$sealedJournal.baselineName)
        & $alter $sealedBaseline
        $changed = Get-KbpSha256 $sealedBaseline
        [void](Start-ScriptChild $case 'sealed-recover' $fixtureScript @{ RunId = 'sealed'; SaveRoot = $sealedSaves; StateRoot = $sealedState } @('Recover'))
        $outcome = Wait-Signal $case 'sealed-recover' @('done', 'refused')
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*sealed identity*' -and (Get-KbpSha256 $sealedBaseline) -ceq $changed -and (Get-Lease).runId -ceq 'sealed') "a Completed journal settled with a changed pair: $($outcome.Text)"
        # R9-F3: without journaled seals the transaction-bound manifest supplies them; without that either, the file and reservation are kept.
        $otherArchive = Join-Path $case 'archive-other'; New-Item -ItemType Directory -Path $otherArchive | Out-Null
        $otherManifest = Read-KbpJson (Join-Path $case 'archive-sealed\fixture-manifest.json')
        $otherManifest.baseline.sha256 = $changed
        Write-KbpJsonAtomic (Join-Path $otherArchive 'fixture-manifest.json') $otherManifest
        foreach ($missing in @('seal', 'seal-and-manifest', 'other-archive')) {
            $sealedJournal = Read-KbpJson $sealedJournalPath
            $sealedJournal.PSObject.Properties.Remove('sealedSha256')
            if ($missing -ceq 'seal-and-manifest') { $sealedJournal.PSObject.Properties.Remove('manifestPath') }
            if ($missing -ceq 'other-archive') { $sealedJournal | Add-Member -NotePropertyName manifestPath -NotePropertyValue (Join-Path $otherArchive 'fixture-manifest.json') -Force }
            Write-KbpJsonAtomic $sealedJournalPath $sealedJournal
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'sealed' $sealedState ([string]$sealedJournal.reservationToken)
            [void](Start-ScriptChild $case "unsealed-$missing" $fixtureScript @{ RunId = 'sealed'; SaveRoot = $sealedSaves; StateRoot = $sealedState } @('Recover'))
            $outcome = Wait-Signal $case "unsealed-$missing" @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*sealed identity*' -and (Get-KbpSha256 $sealedBaseline) -ceq $changed -and (Get-Lease).runId -ceq 'sealed') "a journal without its seals ($missing) settled: $($outcome.Text)"
        }
        Remove-Item -LiteralPath (Get-LeasePath) -Force
        # R8-F3: the archive destination occupied: staging succeeds, the first ordinary journal write is skipped; the rollback's journal binds the release.
        $occupiedSaves = Join-Path $case 'occupied-saves'; New-SeedSaves $occupiedSaves
        $occupiedState = Join-Path $case 'occupied-state'
        $occupiedArchive = Join-Path $case 'occupied-archive'; New-Item -ItemType Directory -Path $occupiedArchive | Out-Null
        [void](Start-ScriptChild $case 'occupied' $fixtureScript @{ RunId = 'occupied'; SaveRoot = $occupiedSaves; StateRoot = $occupiedState; ArchiveRoot = $occupiedArchive })
        $outcome = Wait-Signal $case 'occupied' @('done', 'refused')
        $occupiedJournal = Read-KbpJson (Join-Path $occupiedState 'occupied\transaction.json')
        Assert-That ($outcome.What -ceq 'refused' -and [string]$occupiedJournal.status -ceq 'RolledBack' -and $null -ne $occupiedJournal.PSObject.Properties['reservationReleasedAtUtc'] -and
            -not (Test-Path -LiteralPath (Join-Path $occupiedState 'fixture.lock')) -and -not (Test-Path -LiteralPath (Get-LeasePath))) "a rollback-only journal did not bind and complete the release: $($outcome.Text)"
        [void](Start-ScriptChild $case 'occupied-recover' $fixtureScript @{ RunId = 'occupied'; SaveRoot = $occupiedSaves; StateRoot = $occupiedState } @('Recover'))
        $diagnosis = Wait-Signal $case 'occupied-recover' @('done', 'refused')
        Assert-That ($diagnosis.What -ceq 'refused' -and $diagnosis.Text -like '*is finished (RolledBack) and its reservation is retired; nothing to recover*' -and
            $null -ne (Read-KbpJson (Join-Path $occupiedState 'occupied\transaction.json')).PSObject.Properties['reservationReleasedAtUtc'] -and
            -not (Test-Path -LiteralPath (Get-LeasePath)) -and -not (Test-Path -LiteralPath (Join-Path $occupiedState 'fixture.lock'))) "the recovery after a rollback-only journal did not diagnose a finished run: $($diagnosis.What) $($diagnosis.Text)"
        Write-Host "R8-F3 diagnosis: $($diagnosis.Text)"
        # R7-F5: a failure right after acquisition (fixture and launcher): the original diagnostic, no guard or journal, the next contender admitted.
        $initSaves = Join-Path $case 'init-saves'; New-SeedSaves $initSaves
        $initState = Join-Path $case 'init-state'
        Request-Pause 'fixture-initialization'
        [void](Start-ScriptChild $case 'init' $fixtureScript @{ RunId = 'init'; SaveRoot = $initSaves; StateRoot = $initState; ArchiveRoot = (Join-Path $case 'archive-init') })
        Wait-Pause 'fixture-initialization'
        Release-Pause 'fixture-initialization' 'abort'
        $outcome = Wait-Signal $case 'init' @('done', 'refused')
        Clear-Pauses
        Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*fixture-initialization*' -and -not (Test-Path -LiteralPath (Join-Path $initState 'fixture.lock')) -and
            -not (Test-Path -LiteralPath (Join-Path $initState 'init\transaction.json')) -and -not (Test-Path -LiteralPath (Get-LeasePath))) "a fixture initialization failure left a guard: $($outcome.Text)"
        & $fixtureScript -RunId 'init2' -SaveRoot $initSaves -StateRoot $initState -ArchiveRoot (Join-Path $case 'archive-init2') -Confirm:$false | Out-Null
        Assert-That (@(Get-FixturePair $initSaves).Count -eq 2 -and -not (Test-Path -LiteralPath (Get-LeasePath))) 'the next fixture contender was not admitted'
        $launcher = Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'
        $launchLab = Join-Path $case 'launch-lab'; New-Item -ItemType Directory -Path $launchLab | Out-Null
        $priorLabRoot = $env:KBP_TEST_LAB_ROOT
        $env:KBP_TEST_LAB_ROOT = $launchLab
        try {
            Request-Pause 'launch-initialization'
            [void](Start-ScriptChild $case 'launch-init' $launcher @{ RunId = 'init-run' })
            Wait-Pause 'launch-initialization'
            Release-Pause 'launch-initialization' 'abort'
            $outcome = Wait-Signal $case 'launch-init' @('done', 'refused')
            Clear-Pauses
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*launch-initialization*' -and -not (Test-Path -LiteralPath (Get-LeasePath)) -and
                @(Get-ChildItem -LiteralPath $launchLab -Force).Count -eq 0) "a launcher initialization failure left a guard: $($outcome.Text)"
            [void](Start-ScriptChild $case 'launch-next' $launcher @{ RunId = 'next-run' })
            $outcome = Wait-Signal $case 'launch-next' @('done', 'refused')
            Assert-That ($outcome.What -ceq 'refused' -and $outcome.Text -like '*Stopped at the private test boundary*' -and -not (Test-Path -LiteralPath (Get-LeasePath))) "the next launcher was not admitted: $($outcome.Text)"
        }
        finally { $env:KBP_TEST_LAB_ROOT = $priorLabRoot }
    }

    Test-Case 'display recovery under its lease (R1-F7, R7-F8, R8-F7, R6-F1, R9-F6): the public Mods-only recovery uses its admitted installation and a loss after the first rename (candidate quarantined) stops it before the second (original back), with the run''s incident' {
        param($case)
        $testLab = Join-Path $case 'lab'
        foreach ($folder in @('runtime-state', 'runtime-staging', 'runtime-backups', 'runtime-evidence', 'game\Mods\Existing', 'saves')) { New-Item -ItemType Directory -Path (Join-Path $testLab $folder) -Force | Out-Null }
        Set-Content -LiteralPath (Join-Path $testLab 'game\Kingmaker.exe') -Value 'stand-in' -Encoding Ascii
        Set-Content -LiteralPath (Join-Path $testLab 'game\Mods\Existing\Info.json') -Value '{"Id":"Existing"}' -Encoding Ascii
        $labState = Join-Path $testLab 'runtime-state'; $labEvidence = Join-Path $testLab 'runtime-evidence'
        $testKey = Get-KbpTestRegistryKey $testLab
        $testParent = Split-Path -Parent $testKey
        $parentCreated = -not (Test-Path -LiteralPath $testParent)
        $priorLabRoot = $env:KBP_TEST_LAB_ROOT
        try {
            $statePath = Enter-KbpRuntimeTransaction -PackagePath (Get-StandInPackage $case) -KingmakerInstallDir (Join-Path $testLab 'game') -StateRoot $labState `
                -StagingRoot (Join-Path $testLab 'runtime-staging') -BackupRoot (Join-Path $testLab 'runtime-backups') -RunId 'disp' -FixtureMode -KnownKingmakerProcessIds @() -EvidenceRoot $labEvidence
            $journal = Read-KbpJson $statePath
            $directory = Split-Path -Parent $statePath
            $runEvidence = Join-Path $labEvidence 'disp'; New-Item -ItemType Directory -Path $runEvidence -Force | Out-Null
            Start-Sleep -Milliseconds 20
            $original = [pscustomobject]@{ primarySize = '7x7'; primaryWidth = 7; primaryHeight = 7; virtualLeft = 0; virtualTop = 0; virtualWidth = 7; virtualHeight = 7; monitorCount = 1 }
            Save-KbpPhysicalDisplaySnapshotFile -Path (Join-Path $directory 'display-physical.json') -Snapshot $original -RunId 'disp' -ExpectedWindowSize '1280x720'
            New-Item -Path $testKey -Force | Out-Null
            New-ItemProperty -LiteralPath $testKey -Name 'probe' -PropertyType DWord -Value 1 -Force | Out-Null
            Save-KbpRegistrySnapshotFile -Path (Join-Path $directory 'display-registry.json') -KeyPath $testKey -Snapshot (Get-KbpRegistryValueSnapshot -KeyPath $testKey) -RunId 'disp'
            $registryReceipt = Read-KbpJson (Join-Path $directory 'display-registry.json')
            $registryReceipt.restored = $true; $registryReceipt | Add-Member -NotePropertyName restoredAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
            Write-KbpJsonAtomic (Join-Path $directory 'display-registry.json') $registryReceipt
            $saves = Join-Path $testLab 'saves'
            [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $directory -RunId 'disp' -Scenario 'live-workspace-qual' -FixtureFamily 'Automation' `
                -WorkingFileName 'working' -SaveRoot $saves -Snapshot (Get-KbpSaveFolderSnapshot -SaveRoot $saves))
            $baseline = Read-KbpJson (Join-Path $directory 'protected-saves-before.json')
            $baseline.compared = $true; $baseline | Add-Member -NotePropertyName comparedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
            Write-KbpJsonAtomic (Join-Path $directory 'protected-saves-before.json') $baseline
            Write-KbpJsonAtomic (Join-Path $runEvidence 'protected-saves.json') ([ordered]@{ runId = 'disp'; fixtureFamily = 'Automation'; violations = @(); blocking = @() })
            $detail = 'Physical display state changed during run disp: primarySize:7x7->1920x1080. Refusing to overwrite a potentially newer user change; the pending snapshot must be reviewed before another run.'
            Write-KbpJsonAtomic (Join-Path $runEvidence 'run-completion.json') ([ordered]@{ runId = 'disp'; scenario = 'live-workspace-qual'; fixtureFamily = 'Automation'
                fixture = @{ workingFileName = 'working' }; kingmakerExited = $true; complete = $false; restorationVerified = $false; protectedSavesApplicable = $true
                protectedSavesCompared = $true; protectedSavesClean = $true; completedAtUtc = [DateTime]::UtcNow.AddSeconds(1).ToString('o')
                restorationFailure = "Mods restoration failed for disp (Restore-Local.ps1 -RunId disp recovers it once the cause is fixed): $detail | Display/game-settings restoration verification failed after the windowed run (Restore-Local.ps1 -RunId disp retries or preserves it for review): $detail" })
            # A current-format journal establishes the launched display run (R8-F7).
            $journal = Read-KbpJson $statePath
            $journal.obligations = [pscustomobject]@{ displayPhysical = (Join-Path $directory 'display-physical.json'); displayRegistry = (Join-Path $directory 'display-registry.json') }
            $now = [DateTime]::UtcNow.ToString('o')
            foreach ($mark in @('registryWriteStartedAtUtc', 'registryWriteCompletedAtUtc', 'gameLaunchStartedAtUtc', 'gameLaunchObservedAtUtc')) { $journal.progress | Add-Member -NotePropertyName $mark -NotePropertyValue $now -Force }
            $journal.progress | Add-Member -NotePropertyName registryWrites -NotePropertyValue ([pscustomobject]@{ probe = 'DWord:2' }) -Force
            $journal.progress.PSObject.Properties.Remove('gameLaunchObservedAtUtc')
            Write-KbpJsonAtomic $statePath $journal
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'disp' $labState ([string]$journal.reservationToken)
            $candidate = Get-TreeText (Join-Path $testLab 'game\Mods')
            $env:KBP_TEST_LAB_ROOT = $testLab
            # R8-F7: without the observed launch the journal does not establish the display run; nothing moves.
            [void](Start-ScriptChild $case 'unlaunched' $restoreLocal @{ RunId = 'disp' } @('RestoreModsOnly'))
            $unlaunched = Wait-Signal $case 'unlaunched' @('done', 'refused')
            Assert-That ($unlaunched.What -ceq 'refused' -and $unlaunched.Text -like '*no known outcome*' -and
                (Get-TreeText (Join-Path $testLab 'game\Mods')) -ceq $candidate) "display recovery ran for a journal without an observed launch: $($unlaunched.Text)"
            # R8-F7: a damaged current journal (progress of another type, or without its format) never selects the legacy chronology.
            $intact = Get-TreeText $testLab
            foreach ($damage in @('type', 'format')) {
                $journal = Read-KbpJson $statePath
                $journal.progress | Add-Member -NotePropertyName gameLaunchObservedAtUtc -NotePropertyValue $now -Force
                if ($damage -ceq 'type') { $journal.progress = 'broken' } else { $journal.progress.PSObject.Properties.Remove('format') }
                Write-KbpJsonAtomic $statePath $journal
                $intact = Get-TreeText (Join-Path $testLab 'game')
                [void](Start-ScriptChild $case "damaged-$damage" $restoreLocal @{ RunId = 'disp' } @('RestoreModsOnly'))
                $damaged = Wait-Signal $case "damaged-$damage" @('done', 'refused')
                Assert-That ($damaged.What -ceq 'refused' -and ($damaged.Text -like '*does not establish a launched display run*' -or $damaged.Text -like '*progress record is missing or invalid*') -and (Get-TreeText (Join-Path $testLab 'game')) -ceq $intact -and
                    (Test-Path -LiteralPath ([string]$journal.originalBackup))) "a damaged current journal ($damage) reached the display recovery: $($damaged.Text)"
            }
            $journal = Read-KbpJson $statePath
            $journal.progress = [pscustomobject]@{ format = 'kbp-run-progress/1' }
            foreach ($mark in @('registryWriteStartedAtUtc', 'registryWriteCompletedAtUtc', 'gameLaunchStartedAtUtc', 'gameLaunchObservedAtUtc')) { $journal.progress | Add-Member -NotePropertyName $mark -NotePropertyValue $now -Force }
            $journal.progress | Add-Member -NotePropertyName registryWrites -NotePropertyValue ([pscustomobject]@{ probe = 'DWord:2' }) -Force
            Write-KbpJsonAtomic $statePath $journal
            # R6-F1: the local token changed after admission: the display recovery moves nothing and the changed journal stays.
            $validJournal = [IO.File]::ReadAllBytes($statePath)
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'disp' $labState ([string]$journal.reservationToken)
            Request-Pause 'recovery-admitted'
            [void](Start-ScriptChild $case 'token' $restoreLocal @{ RunId = 'disp' } @('RestoreModsOnly'))
            Wait-Pause 'recovery-admitted'
            $tokenJournal = Read-KbpJson $statePath; $tokenJournal.token = ('f' * 32); Write-KbpJsonAtomic $statePath $tokenJournal
            $tokenHash = Get-KbpSha256 $statePath
            Release-Pause 'recovery-admitted'
            $tokenOutcome = Wait-Signal $case 'token' @('done', 'refused')
            Clear-Pauses
            Assert-That ($tokenOutcome.What -ceq 'refused' -and $tokenOutcome.Text -like '*local token after admission*' -and (Get-TreeText (Join-Path $testLab 'game')) -ceq $intact -and
                (Get-KbpSha256 $statePath) -ceq $tokenHash -and (Get-Lease).runId -ceq 'disp') "the display recovery used a changed local token: $($tokenOutcome.Text)"
            [IO.File]::WriteAllBytes($statePath, $validJournal)
            $journal = Read-KbpJson $statePath
            $relative = { param([string]$Path) (@(Get-ChildItem -LiteralPath $Path -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($Path.Length) + '=' + (Get-KbpSha256 $_.FullName) }) -join "`n") }
            $candidate = & $relative (Join-Path $testLab 'game\Mods')
            $original = Get-TreeText ([string]$journal.originalBackup)
            Request-Pause 'display-recovery-between-renames'
            [void](Start-ScriptChild $case 'display' $restoreLocal @{ RunId = 'disp' } @('RestoreModsOnly'))
            Wait-Pause 'display-recovery-between-renames'
            # Observed between the renames: the candidate is quarantined, the original not yet back.
            $between = -not (Test-Path -LiteralPath (Join-Path $testLab 'game\Mods')) -and (& $relative ([string]$journal.stagedQuarantine)) -ceq $candidate -and
                (Get-TreeText ([string]$journal.originalBackup)) -ceq $original
            Set-Lease 'KingmakerFlight' 4 'took-over'
            $successor = Get-LeaseHash
            Release-Pause 'display-recovery-between-renames'
            $outcome = Wait-Signal $case 'display' @('done', 'refused')
            $incident = Read-KbpJson (Join-Path $directory 'reservation-incident.json')
            Assert-That ($between -and $outcome.What -ceq 'refused' -and $outcome.Text -like '*does not hold its Kingmaker native-test reservation*' -and (Get-LeaseHash) -ceq $successor -and
                [string]$incident.progress -ceq 'display recovery' -and -not (Test-Path -LiteralPath (Join-Path $testLab 'game\Mods')) -and
                (Get-TreeText ([string]$journal.originalBackup)) -ceq $original) "the display recovery went on after the loss between its renames (between=$between): $($outcome.Text)"
            Clear-Pauses
            # R9-F6: the original backup changed immediately before the second rename (both guards valid): live Mods stays vacant, the candidate quarantined, the changed backup in place.
            Set-Lease 'KingmakerBuffPlanner' (Get-DeadProcessId) 'disp' $labState ([string]$journal.reservationToken)
            Request-Pause 'display-recovery-before-restore'
            [void](Start-ScriptChild $case 'backup' $restoreLocal @{ RunId = 'disp' } @('RestoreModsOnly'))
            Wait-Pause 'display-recovery-before-restore'
            [IO.File]::AppendAllText((Join-Path ([string]$journal.originalBackup) 'Existing\Info.json'), 'changed')
            $changedBackup = Get-TreeText ([string]$journal.originalBackup)
            Release-Pause 'display-recovery-before-restore'
            $backupOutcome = Wait-Signal $case 'backup' @('done', 'refused')
            Assert-That ($backupOutcome.What -ceq 'refused' -and $backupOutcome.Text -like '*backup changed before its restoration*' -and -not (Test-Path -LiteralPath (Join-Path $testLab 'game\Mods')) -and
                (& $relative ([string]$journal.stagedQuarantine)) -ceq $candidate -and (Get-TreeText ([string]$journal.originalBackup)) -ceq $changedBackup -and
                (Test-Path -LiteralPath (Join-Path $labState 'deployment.lock')) -and (Get-Lease).runId -ceq 'disp') "a changed backup was installed: $($backupOutcome.What) $($backupOutcome.Text)"
        }
        finally {
            $env:KBP_TEST_LAB_ROOT = $priorLabRoot
            Clear-Pauses
            if (Test-Path -LiteralPath $testKey) { Remove-Item -LiteralPath $testKey -Recurse -Force }
            if ($parentCreated -and (Test-Path -LiteralPath $testParent) -and @(Get-ChildItem -LiteralPath $testParent).Count -eq 0) { Remove-Item -LiteralPath $testParent -Force }
        }
    }

    Test-Case 'affected launcher WhatIf ordering assertion (R3-F5): the WORKING re-check is in the baseline step the transaction runs under its lock' {
        param($case)
        $suite = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Test-RuntimeLauncherFileWhatIf.ps1'))
        $start = $suite.IndexOf('# Re-review (harness): the WORKING save is re-checked with the protected')
        $end = if ($start -lt 0) { -1 } else { $suite.IndexOf("throw 'The launcher does not bind the probe allowance", $start) }
        Assert-That ($start -ge 0 -and $end -gt $start) 'the WhatIf suite''s ordering assertion was not found'
        $launcherText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'))
        $ordered = $true
        Invoke-Expression ($suite.Substring($start, $end - $start) + '$ordered = $false }')
        Assert-That $ordered 'the WhatIf suite''s ordering assertion fails on this launcher'
    }

    Test-Case 'the gate verdict is incomplete when a required case is not run, and failing on any failure (R1-F13)' {
        param($case)
        Assert-That ((Get-GateVerdict @('PASS a', 'PASS b')) -ceq 'pass') 'complete run'
        Assert-That ((Get-GateVerdict @('PASS a', 'NOT RUN b: a Kingmaker process is running')) -ceq 'incomplete') 'a skipped required case passed'
        Assert-That ((Get-GateVerdict @('PASS a', 'NOT RUN b: x', 'FAIL c: y')) -ceq 'fail') 'a failure was not failing'
        Assert-That ((Get-GateVerdict @()) -ceq 'incomplete') 'an empty run passed'
    }
    # --- the directly affected existing checks, each in its own process and private boundary, with their output in
    #     this log and a commit-bound copy under artifacts\review-logs.
    New-Item -ItemType Directory -Path $LogRoot -Force | Out-Null
    $package = Join-Path $repo ('artifacts\local-runtime\' + (Get-KbpVersion) + '\KingmakerBuffPlanner-' + (Get-KbpVersion) + '-local-runtime.zip')
    foreach ($check in @(@{ Name = 'Test-DisplayModsRecovery'; Pass = 'Display Mods recovery: PASS=18 FAIL=0'; Needs = $null },
            @{ Name = 'Test-RuntimeHarness'; Pass = 'Runtime harness filesystem tests: PASS='; Needs = $package })) {
        if ($check.Needs -and -not (Test-Path -LiteralPath $check.Needs -PathType Leaf)) {
            $results.Add("NOT RUN affected existing check $($check.Name): its local package is not built ($($check.Needs))")
            continue
        }
        $log = Join-Path $LogRoot ("$($check.Name)-$($commit.Substring(0, 12)).log")
        $priorPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try { $output = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "$($check.Name).ps1") 2>&1 | ForEach-Object { "$_" }) }
        finally { $ErrorActionPreference = $priorPreference }
        $exit = $LASTEXITCODE
        [IO.File]::WriteAllLines($log, [string[]](@("commit=$commit dirty=$dirty check=$($check.Name)") + $output + @("exit=$exit")))
        $summary = @($output | Where-Object { $_ -like "$($check.Pass)*" }) | Select-Object -Last 1
        if ($exit -eq 0 -and $summary) { $results.Add("PASS affected existing check $($check.Name): $summary") }
        else { $results.Add("FAIL affected existing check $($check.Name): exit $exit (log $log)") }
    }
    # Loader-baseline (R1-F15): it tests the committed HEAD through a clone. The transaction cases are this change's
    # affected cases and must all pass; every other failing case must fail identically on the merge base (the same suite
    # run from a temporary worktree of the base), whose matched output is printed here.
    if ($dirty) { $results.Add('NOT RUN affected loader-baseline cases: the worktree is not clean (the suite tests committed HEAD)') }
    else {
        function Invoke-LoaderSuite([string]$Checkout, [string]$Label) {
            $report = Join-Path ([IO.Path]::GetTempPath()) ('kbp-loader-report-' + [Guid]::NewGuid().ToString('N') + '.json')
            $logFile = [IO.Path]::GetTempFileName()
            $priorPreference = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Checkout 'scripts\Test-LoaderBaseline.ps1') -ReportPath $report *> $logFile }
            finally { $ErrorActionPreference = $priorPreference }
            $suiteExit = $LASTEXITCODE
            Copy-Item -LiteralPath $logFile -Destination (Join-Path $LogRoot ("Test-LoaderBaseline-$Label.log")) -Force
            Remove-Item -LiteralPath $logFile -Force
            $suiteCases = @()
            if (Test-Path -LiteralPath $report) { $suiteCases = @((Get-Content -LiteralPath $report -Raw | ConvertFrom-Json).cases); Remove-Item -LiteralPath $report -Force }
            return [pscustomobject]@{ Exit = $suiteExit; Cases = $suiteCases }
        }
        $candidate = Invoke-LoaderSuite $repo $commit.Substring(0, 12)
        foreach ($loaderCase in $candidate.Cases) { Write-Host ("LOADER {0} {1} :: {2}" -f $(if ($loaderCase.passed) { 'PASS' } else { 'FAIL' }), $loaderCase.name, $loaderCase.detail) }
        $transactionCases = @($candidate.Cases | Where-Object { [string]$_.name -like 'transaction-*' })
        $transactionFailed = @($transactionCases | Where-Object { -not $_.passed })
        $otherFailed = @($candidate.Cases | Where-Object { [string]$_.name -notlike 'transaction-*' -and -not $_.passed })
        $baseCommit = (& git -C $repo merge-base HEAD origin/main).Trim()
        # A destination unique to this invocation; only a worktree this
        # invocation verifiably created there is removed.
        $baseTree = Join-Path $repo ('artifacts\loader-base-' + $baseCommit.Substring(0, 12) + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 12))
        $baseResult = $null
        $baseProblem = $null
        $ownsBaseTree = $false
        # git and the base build write progress to stderr (an ErrorRecord in Windows PowerShell 5.1): captured, not thrown.
        $priorPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            if (Test-Path -LiteralPath $baseTree) { throw "the base worktree destination already exists: $baseTree" }
            & git -C $repo worktree add --detach $baseTree $baseCommit *> $null
            $ownsBaseTree = $LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath (Join-Path $baseTree '.git') -PathType Leaf) -and
                ((& git -C $baseTree rev-parse HEAD) | Select-Object -First 1).Trim() -ceq $baseCommit
            if (-not $ownsBaseTree) { throw "the base worktree was not created at $baseTree" }
            Copy-Item -LiteralPath (Join-Path $repo 'GamePath.props') -Destination $baseTree
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $baseTree 'scripts\Build-Local.ps1') *> $null
            if ($LASTEXITCODE -ne 0) { throw "the base build failed (exit $LASTEXITCODE)" }
            $baseResult = Invoke-LoaderSuite $baseTree ('base-' + $baseCommit.Substring(0, 12))
        }
        catch { $baseProblem = $_.Exception.Message }
        finally {
            if ($ownsBaseTree) { & git -C $repo worktree remove --force $baseTree *> $null }
            $ErrorActionPreference = $priorPreference
        }
        # A failure matches only with the same diagnostic once checkout paths,
        # temporary names, GUIDs, digests and script positions are set aside.
        $normalize = {
            param([string]$Detail, [string]$Checkout)
            $text = $Detail.Replace($Checkout, '<checkout>')
            $text = [regex]::Replace($text, '[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}', '<guid>')
            $text = [regex]::Replace($text, '[0-9A-Fa-f]{32,}', '<hex>')
            $text = [regex]::Replace($text, '\.ps1:[0-9]+ char:[0-9]+', '.ps1:<position>')
            return [regex]::Replace($text, '\s+', ' ').Trim()
        }
        $unmatched = @()
        foreach ($failedCase in $otherFailed) {
            $baseCase = if ($null -eq $baseResult) { $null } else { @($baseResult.Cases | Where-Object { [string]$_.name -ceq [string]$failedCase.name }) | Select-Object -First 1 }
            $candidateText = & $normalize ([string]$failedCase.detail) $repo
            $baseText = if ($null -eq $baseCase) { $null } else { & $normalize ([string]$baseCase.detail) $baseTree }
            $same = $null -ne $baseCase -and -not $baseCase.passed -and $candidateText -ceq $baseText
            Write-Host ("LOADER-MATCH {0} {1}`n  candidate {2}: {3}`n  base {4}: {5}" -f $failedCase.name, $(if ($same) { 'same-diagnostic' } else { 'UNCLASSIFIED' }),
                $commit.Substring(0, 12), $candidateText, $baseCommit.Substring(0, 12),
                $(if ($null -eq $baseCase) { 'missing' } elseif ($baseCase.passed) { 'PASS ' + $baseText } else { 'FAIL ' + $baseText }))
            if (-not $same) { $unmatched += [string]$failedCase.name }
        }
        if ($null -ne $baseProblem) { $results.Add("FAIL affected loader-baseline cases: the base comparison could not run ($baseProblem)") }
        elseif ($transactionCases.Count -ge 6 -and $transactionFailed.Count -eq 0 -and $unmatched.Count -eq 0) {
            $results.Add("PASS affected loader-baseline cases: transaction $($transactionCases.Count)/$($transactionCases.Count); the $($otherFailed.Count) other failing cases fail with the same diagnostic on base $($baseCommit.Substring(0, 12)) (suite exits $($candidate.Exit)/$($baseResult.Exit))")
        }
        else { $results.Add("FAIL affected loader-baseline cases: transaction failures $($transactionFailed.Count) of $($transactionCases.Count); unclassified (no same failure on base): $($unmatched -join ', ')") }
    }
}
finally {
    $env:KBP_TEST_RESERVATION_ROOT = $priorReservationRoot
    foreach ($process in $processes) { if (-not $process.HasExited) { $process.Kill() } }
    if (Test-Path -LiteralPath $root) {
        $resolved = [IO.Path]::GetFullPath($root)
        [void](Assert-KbpPathWithin -Path $resolved -Root (Join-Path $repo 'artifacts\runtime-harness-tests'))
        Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
    }
}
if (-not $registryParentBefore -and (Test-Path -LiteralPath $registryParent)) { $results.Add("FAIL the harness test registry key $registryParent was left behind") }
elseif ($registryParentBefore) { $results.Add("PASS the harness test registry key $registryParent pre-existed and was left as it was") }
else { $results.Add("PASS the harness test registry key $registryParent is absent after the run") }
$productionAfter = Get-ProductionLeaseObservation
if ($productionAfter -ceq $productionBefore) { $results.Add("PASS the machine-wide reservation record was not touched ($productionBefore before and after)") }
else { $results.Add("FAIL the machine-wide reservation record changed during the gate: $productionBefore -> $productionAfter") }

$results | ForEach-Object { Write-Host $_ }
$verdict = Get-GateVerdict $results.ToArray()
$counts = @{ pass = @($results | Where-Object { $_ -like 'PASS*' }).Count; fail = @($results | Where-Object { $_ -like 'FAIL*' }).Count
    notrun = @($results | Where-Object { $_ -like 'NOT RUN*' }).Count }
Write-Host "RESULT verdict=$verdict commit=$commit dirty=$dirty total=$($results.Count) passed=$($counts.pass) failed=$($counts.fail) notrun=$($counts.notrun)"
if ($verdict -ceq 'fail') { exit 1 }
if ($verdict -ceq 'incomplete') { exit 2 }
exit 0
