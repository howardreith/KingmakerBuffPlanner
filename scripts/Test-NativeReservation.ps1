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
# the actual entry, restoration, Restore-Local and fixture scripts. No game,
# live Mods folder, owner save, lab root or other lab is touched. It then runs
# the directly affected existing checks (display recovery, runtime harness,
# and the loader-baseline transaction cases) with captured, commit-bound
# output. The gate passes only when every required case ran and passed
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

function Enter-InProcess([string]$Case, [string]$Lab, [string]$RunId, [string]$ReservationToken) {
    $arguments = @{ PackagePath = (Get-StandInPackage $Case); KingmakerInstallDir = (Join-Path $Lab 'game')
        StateRoot = (Join-Path $Lab 'state'); StagingRoot = (Join-Path $Lab 'staging'); BackupRoot = (Join-Path $Lab 'backups')
        RunId = $RunId; FixtureMode = $true; KnownKingmakerProcessIds = @(); MoveAttempts = 1; MoveDelayMilliseconds = 0 }
    if ($ReservationToken) { $arguments.ReservationToken = $ReservationToken }
    return Enter-KbpRuntimeTransaction @arguments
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
function Start-ScriptChild([string]$Case, [string]$Name, [string]$Script, [hashtable]$Arguments, [string[]]$Switches = @()) {
    $signals = Join-Path $Case 'signals'
    $parts = foreach ($key in $Arguments.Keys) { '-' + $key + ' ' + (Quote ([string]$Arguments[$key])) }
    $parts = @($parts) + @($Switches | ForEach-Object { '-' + $_ })
    $text = ('$ErrorActionPreference = ''Stop''; try { & ' + (Quote $Script) + ' ' + ($parts -join ' ') + ' -Confirm:$false | Out-Null; ' +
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
            if (Test-Path -LiteralPath $path) { return [pscustomobject]@{ What = $candidate; Text = [IO.File]::ReadAllText($path) } }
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
    Add-Type -AssemblyName System.IO.Compression.FileSystem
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

    Test-Case 'parser (R1-F12): incomplete records, non-UTF-8 and duplicate keys (literal or escaped) refuse byte-identical; a complete peer with a long spaced token is identified and kept' {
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
            $own.Replace('"lab":"KingmakerBuffPlanner"', '"lab":"KingmakerFlight","lab":"KingmakerBuffPlanner"'),
            $own.Replace('"token":"0123456789abcdef0123456789abcdef"', '"token":"ffffffffffffffffffffffffffffffff","token":"0123456789abcdef0123456789abcdef"'))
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
        $text = [IO.File]::ReadAllText($fixtureScript)
        $at = [ordered]@{
            reserve = $text.IndexOf('else { $fixtureLease = Enter-KbpNativeReservation')
            firstRead = $text.IndexOf("Get-ChildItem -LiteralPath `$SaveRoot")
            teardownReread = $text.IndexOf('$manifestNow = Read-KbpJson $ManifestPath')
            firstDelete = $text.IndexOf("Assert-KbpFixtureLease 'teardown; before deleting the baseline'")
            secondDelete = $text.IndexOf("Assert-KbpFixtureLease 'teardown; baseline deleted, working not yet'") }
        Assert-That ($at.reserve -gt 0 -and $at.firstRead -gt $at.reserve -and $at.firstDelete -gt $at.teardownReread -and $at.secondDelete -gt $at.firstDelete) "fixture order: $($at | ConvertTo-Json -Compress)"
        Assert-That ($text.Contains("try { Assert-KbpFixtureLease 'bootstrap failed; before rollback' }") -and $text.Contains('Remove-KbpOwnedLock $lockPath $RunId $token') -and
            -not $text.Contains('fixtureLeaseLost')) 'the bootstrap rollback or lock removal does not use a fresh check and its own token'
    }
    }

    Test-Case 'launcher and deployment order (R1-F5, R1-F7, R2-F2, R2-F7, R3-F5, R3-F7): configuration-only targets, forwarded reservation checked first, baselines before deployment, fresh checks before input and cleanup, obligations journaled, retained outcome reported' {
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
            capture = $text.IndexOf('$capturedSaves = Get-KbpSaveFolderSnapshot')
            deploy = $text.IndexOf('-ReservationToken $launchLease.token `')
            obligations = $text.IndexOf('$obligationState | Add-Member -NotePropertyName obligations')
            launchCheck = $text.IndexOf('if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }')
            steam = $text.IndexOf('[void](Start-Process -FilePath $SteamPath')
            inputCheck = $text.IndexOf("if (-not (Test-KbpLaunchLease)) { throw `$launchLeaseLost }`n                    try {")
            registryCheck = $text.IndexOf("Test-KbpLaunchLease 'after the game exit wait; before the game registry restoration'")
            workingCheck = $text.IndexOf("Test-KbpLaunchLease 'before the WORKING save rollback'")
            restore = $text.IndexOf('-SkipProtectedSaveComparison -ReservationToken $launchLease.token')
            observe = $text.IndexOf('$finalKingmakerExited = @(Get-Process -Name Kingmaker')
            release = $text.IndexOf('Complete-KbpRunReservation -StateRoot $script:KbpRuntimeStateRoot -RunId $launchRunId')
            record = $text.IndexOf('$completionRecord = New-KbpRunCompletionRecord') }
        $text = $text.Replace("`r`n", "`n")
        $at.inputCheck = $text.IndexOf("if (-not (Test-KbpLaunchLease)) { throw `$launchLeaseLost }`n                    try {")
        $keys = @($at.Keys)
        foreach ($i in 1..($keys.Count - 1)) {
            if ($keys[$i] -ceq 'inputCheck') { continue }
            Assert-That ($at[$keys[$i - 1]] -ge 0 -and $at[$keys[$i]] -gt $at[$keys[$i - 1]]) "launcher order: $($keys[$i - 1]) ($($at[$keys[$i - 1]])) before $($keys[$i]) ($($at[$keys[$i]]))"
        }
        Assert-That ($at.inputCheck -gt 0) 'the physical-input loop does not check ownership before each attempt'
        $firstRunIdAssignment = [regex]::Match($text, '(?mi)^\s*\$runid\s*=')
        Assert-That ($firstRunIdAssignment.Success -and $text.Substring($firstRunIdAssignment.Index).TrimStart().StartsWith('$runId = $launchRunId')) 'the run-ID parameter is overwritten before the explicit-ID checks'
        Assert-That ($text.Contains('# The retained or failed outcome always reaches the completion record and the command result.') -and
            $text.Contains('if ($null -ne $leaseFailure) {') -and $text.Contains('$completionExited = $finalKingmakerExited')) 'a retained reservation does not reach the completion record'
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

    Test-Case 'settlement (R2-F6, R2-F7): owned paths left by an unjournaled entry and every journaled obligation need typed evidence' {
        param($case)
        $state = Join-Path $case 'state'; $staging = Join-Path $case 'staging'; $backups = Join-Path $case 'backups'
        New-Item -ItemType Directory -Path $state, $staging, $backups -Force | Out-Null
        Assert-That (Test-KbpRunSettled $state 'none' $staging $backups) 'a run with no work is unsettled'
        New-Item -ItemType Directory -Path (Join-Path $backups 'held') | Out-Null
        Assert-That (-not (Test-KbpRunSettled $state 'held' $staging $backups)) 'an owned backup copy left by a failed entry counts as settled'
        $directory = Join-Path $state 'transactions\r'; New-Item -ItemType Directory -Path $directory -Force | Out-Null
        $path = Join-Path $directory 'transaction.json'
        Write-KbpJsonAtomic $path ([ordered]@{ status = 'Restored'; restorationVerified = 'true' })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'a string-valued verification counts'
        $evidence = Join-Path $case 'evidence'; New-Item -ItemType Directory -Path $evidence | Out-Null
        $obligations = [ordered]@{ protectedSaves = (Join-Path $directory 'protected-saves-before.json'); displayRegistry = (Join-Path $directory 'display-registry.json')
            displayPhysical = (Join-Path $directory 'display-physical.json'); heroismPreparation = (Join-Path $evidence 'heroism-preparation-transaction.json') }
        Write-KbpJsonAtomic $path ([ordered]@{ status = 'Restored'; restorationVerified = $true; obligations = $obligations })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'missing obligation evidence counts as settled'
        Write-KbpJsonAtomic $obligations.protectedSaves ([ordered]@{ runId = 'r'; compared = $true; blocking = @('changed:Manual_1.zks') })
        Write-KbpJsonAtomic $obligations.displayRegistry ([ordered]@{ runId = 'r'; restored = $true })
        Write-KbpJsonAtomic $obligations.displayPhysical ([ordered]@{ runId = 'r'; restored = $true })
        Write-KbpJsonAtomic $obligations.heroismPreparation ([ordered]@{ runId = 'r'; status = 'Prepared' })
        Assert-That ((Get-KbpRunUnsettledReasons $state 'r') -contains 'its protected-save comparison is not made clean') 'a blocking comparison counts as settled'
        Write-KbpJsonAtomic $obligations.protectedSaves ([ordered]@{ runId = 'r'; compared = $true; blocking = @() })
        Assert-That (Test-KbpRunSettled $state 'r') "settled evidence was refused: $((Get-KbpRunUnsettledReasons $state 'r') -join '; ')"
        Write-KbpJsonAtomic $obligations.displayRegistry ([ordered]@{ runId = 'other'; restored = $true })
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'another run''s sidecar counts'
        New-KbpOwnedLock (Join-Path $state 'deployment.lock') 'r' 't'
        Assert-That (-not (Test-KbpRunSettled $state 'r')) 'a run with its own lock counts as settled'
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
    foreach ($check in @(@{ Name = 'Test-DisplayModsRecovery'; Pass = 'Display Mods recovery: PASS=16 FAIL=0'; Needs = $null },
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
        $baseTree = Join-Path $repo ('artifacts\loader-base-' + $baseCommit.Substring(0, 12))
        $baseResult = $null
        # git and the base build write progress to stderr (an ErrorRecord in Windows PowerShell 5.1): captured, not thrown.
        $priorPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            if (Test-Path -LiteralPath $baseTree) { & git -C $repo worktree remove --force $baseTree *> $null }
            & git -C $repo worktree add --detach $baseTree $baseCommit *> $null
            Copy-Item -LiteralPath (Join-Path $repo 'GamePath.props') -Destination $baseTree
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $baseTree 'scripts\Build-Local.ps1') *> $null
            $baseResult = Invoke-LoaderSuite $baseTree ('base-' + $baseCommit.Substring(0, 12))
        }
        finally {
            if (Test-Path -LiteralPath $baseTree) { & git -C $repo worktree remove --force $baseTree *> $null }
            $ErrorActionPreference = $priorPreference
        }
        $unmatched = @()
        foreach ($failedCase in $otherFailed) {
            $baseCase = @($baseResult.Cases | Where-Object { [string]$_.name -ceq [string]$failedCase.name }) | Select-Object -First 1
            Write-Host ("LOADER-MATCH {0}`n  candidate {1}: {2}`n  base {3}: {4}" -f $failedCase.name, $commit.Substring(0, 12), $failedCase.detail, $baseCommit.Substring(0, 12),
                $(if ($null -eq $baseCase) { 'missing' } elseif ($baseCase.passed) { 'PASS ' + $baseCase.detail } else { 'FAIL ' + $baseCase.detail }))
            if ($null -eq $baseCase -or $baseCase.passed) { $unmatched += [string]$failedCase.name }
        }
        if ($transactionCases.Count -ge 6 -and $transactionFailed.Count -eq 0 -and $unmatched.Count -eq 0) {
            $results.Add("PASS affected loader-baseline cases: transaction $($transactionCases.Count)/$($transactionCases.Count); the $($otherFailed.Count) other failing cases fail identically on base $($baseCommit.Substring(0, 12)) (suite exits $($candidate.Exit)/$($baseResult.Exit))")
        }
        else { $results.Add("FAIL affected loader-baseline cases: transaction failures $($transactionFailed.Count) of $($transactionCases.Count); not matched on base: $($unmatched -join ', ')") }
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
