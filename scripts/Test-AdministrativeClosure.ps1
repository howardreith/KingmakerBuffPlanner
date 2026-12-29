[CmdletBinding()]
param(
    # Every case has its own fresh fixture, so by default four processes
    # share them; one of them alone: -Part 1..4.
    [ValidateRange(0, 4)][int]$Part = 0)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Part -eq 0) {
    $logs = Join-Path ([IO.Path]::GetTempPath()) ('kbp-closure-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($logs)
    try {
        # Input is redirected on purpose: nobody can type a confirmation here.
        [IO.File]::WriteAllText("$logs\input", '')
        $parts = @(foreach ($number in 1..4) {
            $process = Start-Process powershell.exe -NoNewWindow -PassThru -RedirectStandardInput "$logs\input" `
                -RedirectStandardOutput "$logs\$number.out" -RedirectStandardError "$logs\$number.err" `
                -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -Command "& ''' + $PSCommandPath + ''' -Part ' + $number + '"')
            [void]$process.Handle
            $process
        })
        $names = @(); $failures = @()
        foreach ($number in 1..4) {
            $parts[$number - 1].WaitForExit()
            $output = [IO.File]::ReadAllText("$logs\$number.out")
            Write-Host $output.TrimEnd()
            $count = [regex]::Match($output, 'Administrative closure part ' + $number + ': PASS=([0-9]+) FAIL=0')
            if ($parts[$number - 1].ExitCode -ne 0 -or -not $count.Success) { $failures += "part ${number}: " + [IO.File]::ReadAllText("$logs\$number.err") }
            else { $names += @([regex]::Matches($output, '(?m)^PASS (\S+)') | ForEach-Object { $_.Groups[1].Value }) }
        }
        if ($failures.Count) { throw ('Administrative closure tests failed. ' + ($failures -join ' ')) }
        # The first cases build up the fixture and run in every part.
        Write-Host "Administrative closure: PASS=$(@($names | Sort-Object -Unique).Count) FAIL=0"
    }
    finally { Remove-Item -LiteralPath $logs -Recurse -Force }
    return
}
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
. (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
. (Join-Path $PSScriptRoot 'RuntimeAdministrativeClosure.ps1')

# Disposable folders only. The operating system's answers (processes, game
# path, registry, display) and the interruption are supplied by the fixture;
# records, manifests, digests, recovery, assessment, closure, admission and
# the runtime transaction are the production functions.
$originalMove = (Get-Command Move-KbpClosureRecord).ScriptBlock
$processCheck = (Get-Command Assert-KbpNotRunning).ScriptBlock
$displayRead = (Get-Command Compare-KbpPhysicalDisplaySnapshot).ScriptBlock
function Assert-KbpNotRunning { & $processCheck -KnownProcessIds $script:processIds }
function Get-KbpGamePath { $game }
function Get-KbpRegistryValueSnapshot($KeyPath) {
    $values = [ordered]@{}
    foreach ($name in $script:registry.Keys) {
        $values[$name] = [pscustomobject]@{ kind = 'String'; value = $script:registry[$name]; canonical = Get-KbpRegistryCanonical 'String' $script:registry[$name] }
    }
    return $values
}
function Get-KbpSessionDisplaySnapshot { return $script:currentDisplay }
function Move-KbpClosureRecord($Temporary, $Path) {
    if ($script:stopAt -ceq 'before') { throw 'injected interruption' }
    & $originalMove $Temporary $Path
    if ($script:stopAt -ceq 'after') { throw 'injected interruption' }
}
function Assert-Result($Condition, $Message) { if (-not $Condition) { throw $Message } }
function Get-Failure([scriptblock]$Action) {
    try { & $Action | Out-Null } catch { return $_.Exception.Message }
    return ''
}
function Assert-Refuses([scriptblock]$Action, [string]$Pattern) {
    $failure = Get-Failure $Action
    if ($failure -notlike $Pattern) { throw "Expected '$Pattern', got '$failure'." }
}
function Admit { Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot -FixtureLockPath $fixtureLock }
function Preview { Get-KbpClosureAssessment $id }
function Close([string]$Digest = (Preview).previewSha256) {
    Invoke-KbpAdministrativeClosure -RunId $id -PreviewSha256 $Digest -ReviewedBy 'fixture, not a person' -Note 'illustrative fixture' -Confirm:$false
}
function Edit-Json($Path, [scriptblock]$Change) { $value = Read-KbpJson $Path; & $Change $value; Write-KbpJsonAtomic $Path $value }
# A record edited by someone who also knows how to recompute its digest.
function Edit-Record([scriptblock]$Edit) {
    Edit-Json $record { param($v) & $Edit $v; $v.contentSha256 = Get-KbpClosureContentSha256 $v }
}
function Reset-Fixture {
    if (Test-Path -LiteralPath $lab) { Remove-Item -LiteralPath $lab -Recurse -Force }
    Copy-Item -LiteralPath $master -Destination $lab -Recurse -Force
    $script:processIds = @(); $script:stopAt = ''; $script:currentDisplay = $changed
    $script:registry = [ordered]@{ 'Language_h11' = 'enGB'; 'unity.player_session_count_h22' = '8' }
}

$harnessTests = Join-Path (Get-KbpRepositoryRoot) 'artifacts\runtime-harness-tests'
$boundary = Join-Path $harnessTests ('closure-' + [Guid]::NewGuid().ToString('N'))
$lab = Join-Path $boundary 'lab'
$master = Join-Path $boundary 'master'
$script:KbpLabRoot = $lab
$script:KbpRuntimeStateRoot = Join-Path $lab 'runtime-state'
$script:KbpRuntimeEvidenceRoot = Join-Path $lab 'runtime-evidence'
$script:KbpRuntimeBackupRoot = Join-Path $lab 'runtime-backups'
$script:KbpRuntimeStagingRoot = Join-Path $lab 'runtime-staging'
$foreign = Join-Path $lab 'foreign.lock'
$fixtureLock = Join-Path $lab 'runtime-fixture-state\fixture.lock'
$script:KbpForeignRuntimeLeases = @($foreign)
$id = 'closure-test-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
$token = [Guid]::NewGuid().ToString('N')
$dir = Join-Path $script:KbpRuntimeStateRoot "transactions\$id"
$ev = Join-Path $script:KbpRuntimeEvidenceRoot $id
$backupRoot = Join-Path $script:KbpRuntimeBackupRoot $id
$stage = Join-Path $script:KbpRuntimeStagingRoot $id
$game = Join-Path $lab 'game'
$live = Join-Path $game 'Mods'
$lock = Join-Path $script:KbpRuntimeStateRoot 'deployment.lock'
$statePath = Join-Path $dir 'transaction.json'
$physical = Join-Path $dir 'display-physical.json'
$registryFile = Join-Path $dir 'display-registry.json'
$baselineFile = Join-Path $dir 'protected-saves-before.json'
$saveRoot = Join-Path $lab 'saves'
$record = Join-Path $script:KbpRuntimeStateRoot "administrative-closures\$id.json"
$original = [pscustomobject]@{ primarySize = '1920x1080'; primaryWidth = 1920; primaryHeight = 1080
    virtualLeft = 0; virtualTop = 0; virtualWidth = 1920; virtualHeight = 1080; monitorCount = 1 }
$changed = [pscustomobject]@{ primarySize = '1920x1200'; primaryWidth = 1920; primaryHeight = 1200
    virtualLeft = 0; virtualTop = 0; virtualWidth = 1920; virtualHeight = 1200; monitorCount = 1 }

function New-RecoveredRun {
    foreach ($path in @($dir, $ev, "$backupRoot\Mods.original\SomeMod", $live, $stage, $saveRoot, (Split-Path -Parent $fixtureLock))) { [void][IO.Directory]::CreateDirectory($path) }
    New-KbpOwnedLock $lock $id $token
    $now = [DateTime]::UtcNow.ToString('o')
    [IO.File]::WriteAllText("$game\Kingmaker.exe", 'fixture')
    foreach ($name in @('some.dll', 'Settings.xml', 'loaded_blueprints.txt')) { [IO.File]::WriteAllText("$backupRoot\Mods.original\SomeMod\$name", "original $name") }
    [IO.File]::WriteAllText("$saveRoot\Manual_1_own.zks", 'save')
    Write-KbpJsonAtomic "$live\.kbp-runtime-sentinel.json" @{ schemaVersion = 1; runId = $id; token = $token; statePath = $statePath }
    Write-KbpJsonAtomic $statePath ([ordered]@{ schemaVersion = 1; runId = $id; token = $token; createdAtUtc = $now; activatedAtUtc = $now
        status = 'Active'; restorationVerified = $false; restoredAtUtc = $null; lockPath = $lock; gameRoot = $game; modsPath = $live
        originalExisted = $true; originalBackup = "$backupRoot\Mods.original"; stagedQuarantine = "$backupRoot\Mods.staged"; stagingRunRoot = $stage
        originalManifest = @(Get-KbpDirectoryManifest "$backupRoot\Mods.original"); stagedManifest = @(Get-KbpDirectoryManifest $live)
        stagedMutationObserved = $false; observedStagedManifest = @(); packageSha256 = ('a' * 64); externallyStagedModsRestored = $true })
    [IO.File]::WriteAllText("$live\changed.cfg", 'written by the run')
    Save-KbpPhysicalDisplaySnapshotFile $physical $original $id '1280x720'
    $now = [DateTime]::UtcNow.ToString('o')
    Write-KbpJsonAtomic $registryFile ([ordered]@{ schemaVersion = 1; runId = $id; keyPath = 'HKCU:\fixture'; restored = $true; savedAtUtc = $now; restoredAtUtc = $now
        values = [ordered]@{ 'Language_h11' = @{ kind = 'String'; data = 'enGB' }; 'unity.player_session_count_h22' = @{ kind = 'String'; data = '7' } } })
    $script:registry = [ordered]@{ 'Language_h11' = 'enGB'; 'unity.player_session_count_h22' = '7' }
    Write-KbpJsonAtomic $baselineFile ([ordered]@{ schemaVersion = 1; runId = $id; scenario = 'live-workspace-native-ui'; fixtureFamily = 'Automation'; workingFileName = 'working'
        saveRoot = $saveRoot; files = @(@{ name = 'Manual_1_own.zks'; length = 4; sha256 = Get-KbpSha256 "$saveRoot\Manual_1_own.zks" }); compared = $true; blocking = @(); comparedAtUtc = $now })
    Write-KbpJsonAtomic "$ev\protected-saves.json" @{ runId = $id; fixtureFamily = 'Automation'; violations = @(); blocking = @() }
    $detail = "Physical display state changed during run ${id}: primaryHeight:1080->1200. Refusing to overwrite a potentially newer user change; the pending snapshot must be reviewed before another run."
    Write-KbpJsonAtomic "$ev\run-completion.json" @{ runId = $id; scenario = 'live-workspace-native-ui'; fixtureFamily = 'Automation'; fixture = @{ workingFileName = 'working' }
        kingmakerExited = $true; complete = $false; restorationVerified = $false; protectedSavesApplicable = $true; protectedSavesCompared = $true; protectedSavesClean = $true
        restorationFailure = "Mods restoration failed for $id (Restore-Local.ps1 -RunId $id recovers it once the cause is fixed): $detail | Display/game-settings restoration verification failed after the windowed run (Restore-Local.ps1 -RunId $id retries or preserves it for review): $detail"
        completedAtUtc = $now }
    [void](Invoke-KbpDisplayRecovery $id $script:KbpRuntimeStateRoot $script:KbpRuntimeEvidenceRoot -ModsOnly)
}

$passed = 0
$cases = 0
function Complete-Case([string]$Name) { Write-Host "PASS closure-$Name"; $script:passed++ }
# Every case that must be refused: nothing may change, before or after.
function Test-Refusal([string]$Name, [string]$Pattern, [scriptblock]$Prepare, [scriptblock]$Action = { Close }) {
    $script:cases++
    if ($script:cases % 4 -ne $Part - 1) { return }
    Reset-Fixture
    & $Prepare
    $before = @(Get-KbpDirectoryManifest $lab)
    Assert-Refuses $Action $Pattern
    Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) "$Name changed the fixture."
    Complete-Case $Name
}

try {
    [void][IO.Directory]::CreateDirectory($lab)
    $script:processIds = @(); $script:stopAt = ''; $script:currentDisplay = $changed
    New-RecoveredRun
    # 1: with its lock and receipts the ordinary way still finishes the run.
    Copy-Item -LiteralPath $lab -Destination $master -Recurse
    $script:currentDisplay = $original
    Assert-Refuses { Admit } '*deployment lock*'
    $finished = Invoke-KbpDisplayRecovery $id $script:KbpRuntimeStateRoot $script:KbpRuntimeEvidenceRoot
    Admit
    Assert-Result ($finished.status -ceq 'Restored' -and $finished.restorationVerified -and -not (Test-Path -LiteralPath $record)) 'Ordinary restoration.'
    Complete-Case 'ordinary-restoration'

    # What the lab lost. The recorded values are taken while it was whole.
    Remove-Item -LiteralPath $lab -Recurse -Force
    Copy-Item -LiteralPath $master -Destination $lab -Recurse
    $state = Read-KbpJson $statePath
    $pin = @{ status = 'ModsRestoredPendingDisplay'; packageSha256 = $state.packageSha256; completionSha256 = Get-KbpSha256 "$ev\run-completion.json"
        recoveryReceiptSha256 = Get-KbpSha256 "$ev\mods-recovery.json"; displaySha256 = Get-KbpSha256 $physical
        originalManifestSha256 = Get-KbpRecoveryManifestDigest $state.originalManifest; originalEntries = @($state.originalManifest).Count
        candidateManifestSha256 = Get-KbpRecoveryManifestDigest $state.observedStagedManifest; candidateEntries = @($state.observedStagedManifest).Count; protectedSaves = 1 }
    $production = $script:KbpClosableTransactions
    $script:KbpClosableTransactions = @{ $id = $pin }
    $receipts = Join-Path $boundary 'receipts'
    Move-Item -LiteralPath $ev -Destination $receipts
    $kept = Join-Path $boundary 'kept'
    Move-Item -LiteralPath "$backupRoot\Mods.staged" -Destination $kept
    Remove-Item -LiteralPath $backupRoot -Recurse
    Remove-Item -LiteralPath $lock
    # The game was used since: settings rewritten, sessions counted.
    Start-Sleep -Milliseconds 30
    [IO.File]::WriteAllText("$live\SomeMod\Settings.xml", 'original Settings.xml')
    [IO.File]::WriteAllText("$live\SomeMod\loaded_blueprints.txt", 'later start')
    Remove-Item -LiteralPath $master -Recurse -Force
    Copy-Item -LiteralPath $lab -Destination $master -Recurse

    # 2: a preview that checks and writes nothing.
    Reset-Fixture
    $before = @(Get-KbpDirectoryManifest $lab)
    $preview = Preview
    Write-KbpClosurePreview $preview *> $null
    Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) 'The preview wrote something.'
    Assert-Result ($preview.eligible -and $preview.closureRecord -ceq 'none' -and $preview.missingEvidence.Count -eq 5 -and
        $preview.differences.Count -eq 6 -and $preview.previewSha256 -ceq (Preview).previewSha256) ("Preview: " + ($preview | ConvertTo-Json -Depth 6))
    Assert-Refuses { Admit } "Unresolved runtime transaction exists: $id status=ModsRestoredPendingDisplay"
    [void](Invoke-KbpAdministrativeClosure -RunId $id -PreviewSha256 $preview.previewSha256 -ReviewedBy 'fixture' -Note 'fixture' -WhatIf)
    Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) 'WhatIf wrote something.'
    Complete-Case 'preview-writes-nothing'

    # 3 and 4: closed by an explicit acknowledgement, admitted, still failed.
    $closed = Close $preview.previewSha256
    $after = @(Get-KbpDirectoryManifest $lab)
    $added = @($after | ForEach-Object { $_['path'] } | Where-Object { @($before | ForEach-Object { $_['path'] }) -cnotcontains $_ })
    Assert-Result (($added -join '|') -ceq "runtime-state\administrative-closures|runtime-state\administrative-closures\$id.json" -and
        (Test-KbpManifestEqual $before @($after | Where-Object { $added -cnotcontains $_['path'] }))) ('Written: ' + ($added -join ', '))
    $state = Read-KbpJson $statePath
    Assert-Result ($closed.disposition -ceq 'ClosedUnverifiable' -and -not $closed.testPassed -and -not $closed.restorationVerified -and
        -not $closed.physicalDisplayVerified -and -not $state.restorationVerified -and $state.status -ceq 'ModsRestoredPendingDisplay' -and
        -not (Read-KbpJson $physical).restored) 'The closure claims a restoration.'
    Complete-Case 'record-created'
    Admit
    # A complete run on the closed lab: entered, restored, the closure intact.
    $packageRoot = Join-Path $boundary 'package'
    [void][IO.Directory]::CreateDirectory("$packageRoot\KingmakerBuffPlanner")
    foreach ($name in @('Info.json', 'KingmakerBuffPlanner.dll')) { [IO.File]::WriteAllText("$packageRoot\KingmakerBuffPlanner\$name", '{}') }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $package = Join-Path $boundary 'package.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($packageRoot, $package)
    $next = @{ PackagePath = $package; KingmakerInstallDir = $game; StateRoot = $script:KbpRuntimeStateRoot; StagingRoot = $script:KbpRuntimeStagingRoot
        BackupRoot = $script:KbpRuntimeBackupRoot; RunId = 'next-run' }
    [void](Enter-KbpRuntimeTransaction @next)
    Assert-Refuses { Admit } '*deployment lock*'
    Assert-Result ((Restore-KbpRuntimeTransaction -RunId 'next-run' -StateRoot $script:KbpRuntimeStateRoot).restorationVerified) 'The next run.'
    Admit
    Complete-Case 'admitted-with-clean-guards'

    # 5: again and again the same record.
    Reset-Fixture
    [void](Close)
    $before = @(Get-KbpDirectoryManifest $lab)
    [void](Close)
    [void](Close 'any digest')
    Assert-Result ((Preview).closureRecord -ceq 'accepted' -and (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab))) 'A repetition changed the record.'
    Complete-Case 'repeat-is-harmless'

    # 6: interrupted before and after the rename.
    foreach ($point in @('before', 'after')) {
        Reset-Fixture
        $script:stopAt = $point
        Assert-Refuses { Close } '*injected interruption*'
        Assert-Result ((Test-Path -LiteralPath $record) -eq ($point -ceq 'after') -and
            @(Get-ChildItem -LiteralPath (Split-Path -Parent $record) -Force | Where-Object Name -cne "$id.json").Count -eq 0) 'An interruption left a partial record.'
        if ($point -ceq 'before') { Assert-Refuses { Admit } '*Unresolved runtime transaction*' } else { Admit }
        $script:stopAt = ''
        [void](Close)
        Admit
        Complete-Case "interrupted-$point-rename"
    }
    # A crash (not an error) can leave the half-written neighbour.
    Reset-Fixture
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $record))
    [IO.File]::WriteAllText((Join-Path (Split-Path -Parent $record) '.0.closure.tmp'), '{"schemaVersion":1,')
    Assert-Refuses { Admit } '*Unresolved runtime transaction*'
    [void](Close)
    Admit
    Complete-Case 'crash-leftover'

    $admit = { Admit }
    $closing = { [void](Close) }
    $notAccepted = '*its administrative closure is not accepted: *'
    # The record: absent, unacknowledged, incomplete, corrupt, foreign.
    Test-Refusal 'no-record' "Unresolved runtime transaction exists: $id status=ModsRestoredPendingDisplay" {} $admit
    foreach ($blank in @(@('', 'note', '*ReviewedBy*'), @('owner', ' ', 'Name the owner who reviewed it*'))) {
        Test-Refusal "no-acknowledgement-$($blank[0].Length)" $blank[2] {} { Invoke-KbpAdministrativeClosure -RunId $id -PreviewSha256 (Preview).previewSha256 -ReviewedBy $blank[0] -Note $blank[1] -Confirm:$false }
    }
    Test-Refusal 'typed-confirmation' '*keyboard*' {} {
        # Anywhere but a harness fixture the owner types it; input here is redirected.
        function Test-KbpHarnessTestPath { return $false }
        if (-not [Console]::IsInputRedirected) { throw 'Run this part with redirected input.' }
        Close
    }
    foreach ($field in @('acknowledgement', 'evidence', 'missingEvidence', 'harnessCommit', 'disposition', 'statement', 'contentSha256')) {
        Test-Refusal "record-lacks-$field" $notAccepted { & $closing; Edit-Json $record { param($v) $v.PSObject.Properties.Remove($field) } } $admit
    }
    Test-Refusal 'acknowledgement-blank' $notAccepted { & $closing; Edit-Record { param($v) $v.acknowledgement.reviewedBy = ' ' } } $admit
    Test-Refusal 'record-claims-restoration' $notAccepted { & $closing; Edit-Record { param($v) $v.restorationVerified = $true } } $admit
    Test-Refusal 'record-altered' $notAccepted { & $closing; Edit-Json $record { param($v) $v.acknowledgement.note = 'another note' } } $admit
    Test-Refusal 'record-corrupt' $notAccepted { & $closing; [IO.File]::WriteAllText($record, 'not json') } $admit
    Test-Refusal 'record-incomplete' $notAccepted { & $closing; $text = [IO.File]::ReadAllText($record); [IO.File]::WriteAllText($record, $text.Substring(0, 400)) } $admit
    Test-Refusal 'record-of-another-run' $notAccepted { & $closing; Edit-Record { param($v) $v.runId = 'other'; $v.acknowledgement.runId = 'other' } } $admit
    Test-Refusal 'record-copied-from-other-evidence' $notAccepted { & $closing; Edit-Record { param($v) $v.evidence.'transaction.json' = 'b' * 64 } } $admit
    Test-Refusal 'conflicting-record' '*already exists and is not accepted*' { & $closing; Edit-Json $record { param($v) $v.closedAtUtc = 'other' } }

    # The transaction: another run, place, phase or evidence.
    $copy = { param($name)
        Copy-Item -LiteralPath $dir -Destination (Join-Path (Split-Path -Parent $dir) $name) -Recurse
        foreach ($file in $script:KbpClosureEvidenceFiles) { Edit-Json (Join-Path (Split-Path -Parent $dir) "$name\$file") { param($v) $v.runId = $name } }
    }
    Test-Refusal 'wrong-run-id' '*not a named closable transaction*' {} { Invoke-KbpAdministrativeClosure -RunId $id.ToUpperInvariant() -PreviewSha256 'x' -ReviewedBy 'a' -Note 'b' -Confirm:$false }
    Test-Refusal 'arbitrary-newer-run' '*newer-run is not a named closable transaction*' { & $copy 'newer-run' } { Invoke-KbpAdministrativeClosure -RunId 'newer-run' -PreviewSha256 'x' -ReviewedBy 'a' -Note 'b' -Confirm:$false }
    Test-Refusal 'arbitrary-newer-run-with-a-record' 'Unresolved runtime transaction exists: newer-run*' {
        & $closing; & $copy 'newer-run'
        Copy-Item -LiteralPath $record -Destination (Join-Path (Split-Path -Parent $record) 'newer-run.json') } $admit
    Test-Refusal 'wrong-root' '*not the lab root*' {
        & $closing; Copy-Item -LiteralPath $script:KbpRuntimeStateRoot -Destination "$lab\elsewhere" -Recurse
    } { Assert-KbpNoUnresolvedTransaction "$lab\elsewhere" -FixtureLockPath '' }
    Test-Refusal 'wrong-directory' 'Unresolved runtime transaction exists*' { & $closing; Copy-Item -LiteralPath $dir -Destination "$dir-copy" -Recurse } $admit
    Test-Refusal 'wrong-directory-while-closing' '*cannot be closed*' { Copy-Item -LiteralPath $dir -Destination "$dir-copy" -Recurse }
    foreach ($phase in @('Active', 'RecoveringMods')) {
        Test-Refusal "wrong-phase-$phase" '*transaction field status*' { Edit-Json $statePath { param($v) $v.status = $phase } }
    }
    Test-Refusal 'changed-transaction' $notAccepted { & $closing; Edit-Json $statePath { param($v) $v | Add-Member note 'later' } } $admit
    Test-Refusal 'changed-manifest-entry' '*original Mods manifest is not the recorded one*' { Edit-Json $statePath { param($v) $v.originalManifest[1].path = 'Renamed' } }
    Test-Refusal 'changed-physical-snapshot' '*not the recorded physical snapshot*' { Edit-Json $physical { param($v) $v.original.monitorCount = 2 } }
    Test-Refusal 'changed-physical-snapshot-after-closure' $notAccepted { & $closing; Edit-Json $physical { param($v) $v.original.monitorCount = 2 } } $admit
    Test-Refusal 'snapshot-marked-verified' '*not the recorded physical snapshot*' { Edit-Json $physical { param($v) $v.restored = $true } }
    Test-Refusal 'missing-snapshot' '*surviving evidence is missing*' { Remove-Item -LiteralPath $physical }
    Test-Refusal 'changed-registry-snapshot' '*not the file the recovery was proved with*' { Edit-Json $registryFile { param($v) $v.savedAtUtc = 'x' } }
    Test-Refusal 'conflicting-proof' '*modsRecovery.proof.completion differs*' { Edit-Json $statePath { param($v) $v.modsRecovery.proof.completion = 'c' * 64 } }
    Test-Refusal 'conflicting-receipt' '*run-completion.json contradicts*' { [void][IO.Directory]::CreateDirectory($ev); [IO.File]::WriteAllText("$ev\run-completion.json", '{}') }
    Test-Refusal 'conflicting-candidate' '*kept candidate contradicts*' { [void][IO.Directory]::CreateDirectory("$backupRoot\Mods.staged") }
    Test-Refusal 'original-backup-present' '*still waits to be put back*' { [void][IO.Directory]::CreateDirectory("$backupRoot\Mods.original") }
    Test-Refusal 'staged-files-present' '*still has staged files*' { [IO.File]::WriteAllText("$stage\left.dll", 'x') }
    # Evidence that turns up again unchanged is checked, not refused.
    Reset-Fixture
    Copy-Item -LiteralPath $receipts -Destination $ev -Recurse
    Copy-Item -LiteralPath $kept -Destination "$backupRoot\Mods.staged" -Recurse
    $preview = Preview
    Assert-Result ($preview.eligible -and $preview.missingEvidence.Count -eq 1) ('Returned evidence: ' + ($preview.blockers -join '|'))
    Complete-Case 'returned-evidence'

    # Everything else that keeps a run out, before and after the closure.
    $sentinel = { Write-KbpJsonAtomic "$live\.kbp-runtime-sentinel.json" @{ schemaVersion = 1; runId = 'another' } }
    $others = [ordered]@{
        'deployment-lock' = @('*deployment lock*', { New-KbpOwnedLock $lock 'another' $token })
        'fixture-lock' = @('*fixture lock*', { [IO.File]::WriteAllText($fixtureLock, '{"runId":"another"}') })
        'candidate-sentinel' = @('*candidate is active in the live Mods*', $sentinel)
        'pending-save-comparison' = @('*protected-save comparison of run*pending*', {
            [void][IO.Directory]::CreateDirectory("$dir-other"); Write-KbpJsonAtomic "$dir-other\protected-saves-before.json" @{ runId = 'another'; compared = $false } })
        'unrelated-transaction' = @('*Unresolved runtime transaction exists: another*', {
            [void][IO.Directory]::CreateDirectory("$dir-other"); Write-KbpJsonAtomic "$dir-other\transaction.json" @{ runId = 'another'; status = 'ModsRestoredPendingDisplay' } })
        'unrelated-display' = @('*Unverified physical display snapshot exists*', {
            [void][IO.Directory]::CreateDirectory("$dir-other"); Save-KbpPhysicalDisplaySnapshotFile "$dir-other\display-physical.json" $original 'another' '1280x720' })
        'unrelated-registry' = @('*Unrestored game registry snapshot exists*', {
            [void][IO.Directory]::CreateDirectory("$dir-other"); Write-KbpJsonAtomic "$dir-other\display-registry.json" @{ runId = 'another'; restored = $false } })
        'install-rollback' = @('*Unresolved install rollback exists*', {
            [void][IO.Directory]::CreateDirectory("$lab\runtime-state\installations\i"); Write-KbpJsonAtomic "$lab\runtime-state\installations\i\install.json" @{ status = 'RollingBack' } })
    }
    foreach ($guard in $others.Keys) {
        $appear = $others[$guard][1]
        Test-Refusal "$guard-blocks-closing" $others[$guard][0] $appear
        Test-Refusal "$guard-blocks-after-closure" $others[$guard][0] { & $closing; & $appear } $admit
    }
    # These two are asked by the entry itself, not by the transaction check.
    Test-Refusal 'active-game-blocks-closing' '*Kingmaker is running*' { $script:processIds = @(1234) }
    Test-Refusal 'active-game-blocks-after-closure' '*Kingmaker is running*' { & $closing; $script:processIds = @(1234) } { Enter-KbpRuntimeTransaction @next }
    Test-Refusal 'foreign-lease-blocks-closing' '*foreign.lock*' { [IO.File]::WriteAllText($foreign, 'x') }
    Test-Refusal 'foreign-lease-blocks-after-closure' '*foreign.lock*' { & $closing; [IO.File]::WriteAllText($foreign, 'x') } { Enter-KbpRuntimeTransaction @next }
    Test-Refusal 'save-violation-blocks-closing' '*changed protected saves*' {
        [void][IO.Directory]::CreateDirectory("$lab\runtime-state\protected-save-violations")
        Write-KbpJsonAtomic "$lab\runtime-state\protected-save-violations\another.json" @{ runId = 'another'; blocking = @('changed:x') } }

    # The lab now: ordinary use is reported, anything else refuses.
    Test-Refusal 'changed-save' '*protected save is unresolved*' { [IO.File]::WriteAllText("$saveRoot\Manual_1_own.zks", 'evil') }
    Test-Refusal 'removed-save' '*protected save is unresolved*' { Remove-Item -LiteralPath "$saveRoot\Manual_1_own.zks" }
    Test-Refusal 'save-from-before-the-comparison' '*protected save is unresolved*' {
        [IO.File]::WriteAllText("$saveRoot\Auto_1.zks", 'x'); (Get-Item -LiteralPath "$saveRoot\Auto_1.zks").LastWriteTimeUtc = [DateTime]::UtcNow.AddDays(-1) }
    Test-Refusal 'changed-mod' '*unexplained change: SomeMod\some.dll*' { [IO.File]::WriteAllText("$live\SomeMod\some.dll", 'other') }
    Test-Refusal 'added-mod' '*unrecorded SomeMod\new.dll*' { [IO.File]::WriteAllText("$live\SomeMod\new.dll", 'other') }
    Test-Refusal 'removed-mod' '*lacks SomeMod\some.dll*' { Remove-Item -LiteralPath "$live\SomeMod\some.dll" }
    Test-Refusal 'settings-older-than-the-recovery' '*unexplained change: SomeMod\Settings.xml*' { (Get-Item -LiteralPath "$live\SomeMod\Settings.xml").LastWriteTimeUtc = [DateTime]::UtcNow.AddDays(-1) }
    Test-Refusal 'changed-registry' '*registry has an unexplained change: Language*' { $script:registry['Language_h11'] = 'zhCN' }
    Reset-Fixture
    [IO.File]::WriteAllText("$saveRoot\Auto_1.zks", 'a later save')
    Assert-Result ((Preview).eligible) 'A later save.'
    Complete-Case 'later-save-is-ordinary'

    # The preview authorizes only what it showed.
    Test-Refusal 'changed-between-preview-and-closing' '*not the one that was previewed*' { $script:shown = (Preview).previewSha256; $script:currentDisplay = $original } { Close $script:shown }
    Test-Refusal 'changed-during-confirmation' '*changed during the confirmation*' {} {
        function Assert-KbpClosureTyped { $script:currentDisplay = $original }
        Close
    }
    $mutex = [Threading.Mutex]::new($false, "Global\KbpRestore-$id")
    $holder = [PowerShell]::Create().AddScript({ param($m) [void]$m.WaitOne(0); Start-Sleep -Seconds 60 }).AddArgument($mutex)
    try {
        [void]$holder.BeginInvoke()
        while ($mutex.WaitOne(0)) { $mutex.ReleaseMutex(); Start-Sleep -Milliseconds 20 }
        Test-Refusal 'concurrent-recovery' '*Another restore or closure is active*' {}
    }
    finally { $holder.Stop(); $holder.Dispose(); $mutex.Dispose() }

    # What production names, and the values its recovery was reported with.
    $documented = [IO.File]::ReadAllText((Join-Path (Get-KbpRepositoryRoot) 'docs\LOCALIZATION.md'))
    Assert-Result ((@($production.Keys) -join '|') -ceq 'zhcn19-zh-auto-01') 'Another run can be closed.'
    foreach ($value in $production['zhcn19-zh-auto-01'].Values) {
        $text = if ($value -is [int]) { $value.ToString('N0', [Globalization.CultureInfo]::InvariantCulture) } else { $value }
        Assert-Result ($documented.Contains([string]$text)) "Not in the November record: $value"
    }
    Complete-Case 'names-one-recorded-run'
    Write-Host "Administrative closure part ${Part}: PASS=$passed FAIL=0"
}
finally {
    if ((Split-Path -Parent $boundary) -cne $harnessTests -or (Split-Path -Leaf $boundary) -cnotmatch '^closure-[0-9a-f]{32}$') { throw 'Unsafe fixture cleanup path.' }
    if (Test-Path -LiteralPath $boundary) { Remove-Item -LiteralPath $boundary -Recurse -Force }
}
