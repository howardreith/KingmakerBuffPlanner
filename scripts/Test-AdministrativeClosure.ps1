[CmdletBinding()]
param(
    # Every case has its own fresh fixture, so by default eight processes
    # share them; one of them alone: -Part 1..8.
    [ValidateRange(0, 8)][int]$Part = 0)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Part -eq 0) {
    $logs = Join-Path ([IO.Path]::GetTempPath()) ('kbp-closure-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($logs)
    try {
        # Input is redirected on purpose: nobody can type a confirmation here.
        [IO.File]::WriteAllText("$logs\input", '')
        $parts = @(foreach ($number in 1..8) {
            $process = Start-Process powershell.exe -NoNewWindow -PassThru -RedirectStandardInput "$logs\input" `
                -RedirectStandardOutput "$logs\$number.out" -RedirectStandardError "$logs\$number.err" `
                -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -Command "& ''' + $PSCommandPath + ''' -Part ' + $number + '"')
            [void]$process.Handle
            $process
        })
        $names = @(); $failures = @()
        foreach ($number in 1..8) {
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
function Get-KbpGamePath { if (-not $script:configured) { throw 'GamePath.props is missing.' }; $script:configured }
$signature = (Get-Command Get-KbpForeignActivitySignature).ScriptBlock
function Get-KbpForeignActivitySignature { & $signature -GameCount { @($script:processIds).Count } }
function Get-KbpRegistryValueSnapshot($KeyPath) {
    $values = [ordered]@{}
    foreach ($name in $script:registry.Keys) {
        $values[$name] = [pscustomobject]@{ kind = 'String'; value = $script:registry[$name]; canonical = Get-KbpRegistryCanonical 'String' $script:registry[$name] }
    }
    return $values
}
# Every reading of the display is a moment at which something can happen.
function Get-KbpSessionDisplaySnapshot {
    if (++$script:displayReads -eq $script:injectAt) {
        $script:unfinished = @(Get-ChildItem -LiteralPath (Split-Path -Parent $script:record) -Filter '*.closure.tmp' -Force -ErrorAction SilentlyContinue).Count
        [void](& $script:injection)
        $script:injected = $true
    }
    return $script:currentDisplay
}
# So is every search of the lab's history, just after it.
$history = (Get-Command Get-KbpUnresolvedTransactions).ScriptBlock
function Get-KbpUnresolvedTransactions($StateRoot) {
    & $history $StateRoot
    if (++$script:searches -eq $script:searchedAt) { [void](& $script:injection); $script:injected = $true }
}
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
    $script:configured = $game; $script:displayReads = 0; $script:injectAt = 0; $script:injection = {}
    $script:searches = 0; $script:searchedAt = 0; $script:injected = $false; $script:unfinished = 0
    $script:registry = [ordered]@{ 'Language_h11' = 'enGB'; 'unity.player_session_count_h22' = '8' }
}

$harnessTests = Join-Path (Get-KbpRepositoryRoot) 'artifacts\runtime-harness-tests'
$boundary = Join-Path $harnessTests ('closure-' + [Guid]::NewGuid().ToString('N'))
$lab = Join-Path $boundary 'lab'
$master = Join-Path $boundary 'master'
$script:KbpLabRoot = $lab
$script:KbpGameRegistryKey = 'HKCU:\fixture'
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
    Start-Sleep -Milliseconds 30
    [void](Invoke-KbpDisplayRecovery $id $script:KbpRuntimeStateRoot $script:KbpRuntimeEvidenceRoot -ModsOnly)
    $script:recovered = [DateTime]::UtcNow
}

$passed = 0
$cases = 0
function Complete-Case([string]$Name) { Write-Host "PASS closure-$Name"; $script:passed++ }
# Every case that must be refused: nothing may change, before or after.
function Test-Refusal([string]$Name, [string]$Pattern, [scriptblock]$Prepare, [scriptblock]$Action = { Close }) {
    $script:cases++
    if ($script:cases % 8 -ne $Part - 1) { return }
    Reset-Fixture
    & $Prepare
    $before = @(Get-KbpDirectoryManifest $lab)
    Assert-Refuses $Action $Pattern
    Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) "$Name changed the fixture."
    Complete-Case $Name
}

# A refusal in the middle of a closing that also changes the fixture itself:
# no record, and no folder for one.
function Assert-NothingClosed([string]$Failure, [string]$Pattern, [string]$Name) {
    if ($Failure -notlike $Pattern) { throw "$Name`: expected '$Pattern', got '$Failure'." }
    Assert-Result (-not (Test-Path -LiteralPath (Split-Path -Parent $record))) "$Name wrote something."
}
# The state moves on, with nothing in its summary to show for it: after the
# preview, and again while the owner types.
function Test-Stale([string]$Name, [scriptblock]$Prepare, [scriptblock]$Change) {
    $script:cases++
    if ($script:cases % 8 -ne $Part - 1) { return }
    Reset-Fixture
    & $Prepare
    $shown = Preview
    Assert-Result ($shown.eligible -and $shown.previewSha256 -ceq (Preview).previewSha256) "$Name`: the preview is not repeatable."
    & $Change
    $now = Preview
    Assert-Result ($now.eligible -and ($now.differences -join '|') -ceq ($shown.differences -join '|') -and
        ($now.comparisons | ConvertTo-Json) -ceq ($shown.comparisons | ConvertTo-Json)) "$Name is not a change of the same kind."
    $before = @(Get-KbpDirectoryManifest $lab)
    Assert-NothingClosed (Get-Failure { Close $shown.previewSha256 }) '*not the one that was previewed*' $Name
    Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) "$Name`: the refusal changed the fixture."
    Reset-Fixture
    & $Prepare
    Assert-NothingClosed (Get-Failure {
        function Assert-KbpClosureTyped { & $Change }
        Close
    }) '*changed during the confirmation*' "$Name while typing"
    Complete-Case "stale-$Name"
}

try {
    [void][IO.Directory]::CreateDirectory($lab)
    $script:processIds = @(); $script:stopAt = ''; $script:currentDisplay = $changed
    $script:configured = $game; $script:displayReads = 0; $script:injectAt = 0; $script:injection = {}
    $script:searches = 0; $script:searchedAt = 0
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
        candidateManifestSha256 = Get-KbpRecoveryManifestDigest $state.observedStagedManifest; candidateEntries = @($state.observedStagedManifest).Count; protectedSaves = 1
        modsRestoredBeforeUtc = $script:recovered.ToString('o') }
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
    Assert-Result (@($preview.observed.Keys).Count -eq 11 -and @($preview.observed.Values | Where-Object { $_ -cnotmatch '^([0-9a-f]{40}|[0-9a-f]{64}|missing)$' }).Count -eq 0) 'The preview binds something else than digests.'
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
            @(Get-ChildItem -LiteralPath (Split-Path -Parent $record) -Force -ErrorAction SilentlyContinue | Where-Object Name -cne "$id.json").Count -eq 0) 'An interruption left a partial record.'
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

    # Whoever acknowledges has a name of their own, in any script.
    Reset-Fixture
    $who = 'Ren' + [char]0xE9 + ' ' + [char]0x5F20; $what = 'read twice ' + [char]0x2014 + ' twice'
    $written = Invoke-KbpAdministrativeClosure -RunId $id -PreviewSha256 (Preview).previewSha256 -ReviewedBy $who -Note $what -Confirm:$false
    Admit
    Assert-Result ((Test-KbpSameText $written.acknowledgement.reviewedBy $who) -and (Test-KbpSameText $written.acknowledgement.note $what)) 'The acknowledgement was read back differently.'
    Complete-Case 'acknowledged-in-any-script'

    # The digest is of the state, not of the language Windows speaks.
    Reset-Fixture
    foreach ($name in @(([char]0xE4 + '.zks'), 'Z.zks', 'a-b.zks', 'ab.zks')) { [IO.File]::WriteAllText("$saveRoot\$name", $name) }
    $culture = [Threading.Thread]::CurrentThread.CurrentCulture
    try {
        $digests = @(foreach ($language in @('en-US', 'sv-SE', 'tr-TR')) {
            [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::GetCultureInfo($language)
            (Preview).previewSha256 })
    }
    finally { [Threading.Thread]::CurrentThread.CurrentCulture = $culture }
    Assert-Result (@($digests | Sort-Object -Unique).Count -eq 1) ('The language changes the digest: ' + ($digests -join ', '))
    Complete-Case 'same-digest-in-any-language'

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
    foreach ($forged in @(@('true', $true), @('empty-list', @()), @('short', 'abc'))) {
        Test-Refusal "record-digest-$($forged[0])" $notAccepted { & $closing
            Edit-Json $record { param($v) $v.acknowledgement.note = 'another note'; $v.contentSha256 = $forged[1] } } $admit
    }
    foreach ($field in @('differences', 'observed', 'closedAtUtc', 'previewSha256')) {
        Test-Refusal "record-$field-of-another-type" $notAccepted { & $closing; Edit-Record { param($v) $v.$field = $true } } $admit
    }
    Test-Refusal 'record-corrupt' $notAccepted { & $closing; [IO.File]::WriteAllText($record, 'not json') } $admit
    Test-Refusal 'record-incomplete' $notAccepted { & $closing; $text = [IO.File]::ReadAllText($record); [IO.File]::WriteAllText($record, $text.Substring(0, 400)) } $admit
    Test-Refusal 'record-of-another-run' $notAccepted { & $closing; Edit-Record { param($v) $v.runId = 'other'; $v.acknowledgement.runId = 'other' } } $admit
    Test-Refusal 'record-copied-from-other-evidence' $notAccepted { & $closing; Edit-Record { param($v) $v.evidence.'transaction.json' = 'b' * 64 } } $admit
    Test-Refusal 'conflicting-record' '*already exists and is not accepted*' { & $closing; Edit-Json $record { param($v) $v.closedAtUtc = 'other' } }

    # The record binds what it closed, whether or not anything is still
    # listed as unresolved. Asked of the check and of the deployment entry.
    $enter = { Enter-KbpRuntimeTransaction @next }
    $gone = [ordered]@{
        'transaction-folder-removed' = { Remove-Item -LiteralPath $dir -Recurse }
        'transaction-folder-moved-away' = { Move-Item -LiteralPath $dir -Destination "$lab\moved" }
        'both-listed-files-removed' = { Remove-Item -LiteralPath $statePath, $physical }
        'said-to-be-restored' = { Edit-Json $statePath { param($v) $v.status = 'Restored' }; Edit-Json $physical { param($v) $v.restored = $true } }
    }
    foreach ($name in $gone.Keys) {
        $lose = $gone[$name]
        Test-Refusal "closed-$name" $notAccepted { & $closing; & $lose } $admit
        Test-Refusal "closed-$name-deployment" $notAccepted { & $closing; & $lose } $enter
    }
    foreach ($file in $script:KbpClosureEvidenceFiles) {
        Test-Refusal "closed-without-$file" $notAccepted { & $closing; Remove-Item -LiteralPath (Join-Path $dir $file) } $admit
        Test-Refusal "closed-with-another-$file" $notAccepted { & $closing; Edit-Json (Join-Path $dir $file) { param($v) $v | Add-Member note 'later' } } $admit
    }
    Test-Refusal 'orphaned-record' $notAccepted { & $closing
        foreach ($path in @($dir, $ev, $backupRoot, $stage)) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse } } } $admit
    # The same record before the preview, after it, and while the owner types.
    $unknown = { [void][IO.Directory]::CreateDirectory((Split-Path -Parent $script:record))
        Write-KbpJsonAtomic (Join-Path (Split-Path -Parent $script:record) 'another.json') @{ runId = 'another' } }
    $unknownTold = '*closure record names no closable run: another.json*'
    Test-Refusal 'unknown-record-before-the-preview' $unknownTold $unknown {
        $shown = Preview
        Assert-Result (-not $shown.eligible -and ($shown.blockers -join '|') -clike $unknownTold) 'The preview offers a closure beside an unknown record.'
        Close $shown.previewSha256 }
    $script:cases++
    if ($script:cases % 8 -eq $Part - 1) {
        foreach ($typing in @($false, $true)) {
            Reset-Fixture
            $digest = (Preview).previewSha256
            if (-not $typing) { & $unknown }
            $refusal = Get-Failure { if ($typing) { function Assert-KbpClosureTyped { & $unknown } }; Close $digest }
            Assert-Result ($refusal -like $unknownTold) "typing=$typing`: $refusal"
            Assert-Result ((@(Get-ChildItem -LiteralPath (Split-Path -Parent $record) -Force).Name -join '|') -ceq 'another.json') "typing=$typing`: something was published."
        }
        Complete-Case 'unknown-record-before-the-confirmation'
    }
    Test-Refusal 'orphaned-record-of-an-unknown-run' '*closure record*names no closable run*' {
        & $closing; Write-KbpJsonAtomic (Join-Path (Split-Path -Parent $record) 'another.json') @{ runId = 'another' } } $admit

    # Another installation than the one the run changed.
    $gameB = Join-Path $lab 'game-b'
    $install = { [void][IO.Directory]::CreateDirectory("$gameB\Mods"); [IO.File]::WriteAllText("$gameB\Kingmaker.exe", 'fixture') }
    $occupied = { & $install; Write-KbpJsonAtomic "$gameB\Mods\.kbp-runtime-sentinel.json" @{ schemaVersion = 1; runId = 'another' } }
    $elsewhere = '*another game installation*'
    Test-Refusal 'configured-elsewhere' $elsewhere { & $install; $script:configured = $gameB }
    Test-Refusal 'configured-elsewhere-with-a-candidate' $elsewhere { & $occupied; $script:configured = $gameB }
    Test-Refusal 'configured-elsewhere-after-closure' $elsewhere { & $closing; & $occupied; $script:configured = $gameB } $admit
    Test-Refusal 'configured-elsewhere-deployment' $elsewhere { & $closing; & $install; $script:configured = $gameB } $enter
    # Windows PowerShell's operators overlook a soft hyphen; Windows does not.
    $shy = [string][char]0xAD
    $twin = $game + $shy
    $installTwin = { [void][IO.Directory]::CreateDirectory("$twin\Mods"); [IO.File]::WriteAllText("$twin\Kingmaker.exe", 'fixture') }
    Test-Refusal 'configured-at-a-lookalike' $elsewhere { & $installTwin; $script:configured = $twin }
    Test-Refusal 'install-to-a-lookalike' $elsewhere { & $closing; & $installTwin } {
        Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot -FixtureLockPath $fixtureLock -GameRoot $twin }
    Test-Refusal 'lookalike-transaction' 'Unresolved runtime transaction exists*' { & $closing; Copy-Item -LiteralPath $dir -Destination ($dir + $shy) -Recurse
        # Its save baseline would refuse even before that.
        Remove-Item -LiteralPath (Join-Path ($dir + $shy) 'protected-saves-before.json') } $admit
    Test-Refusal 'lookalike-run-id' '*not a named closable transaction*' {} {
        $failure = Get-KbpClosureIdentityProblems $script:KbpRuntimeStateRoot ($id + $shy); if ($failure) { throw $failure } }
    Test-Refusal 'lookalike-preview-digest' '*not the one that was previewed*' {} { Close ((Preview).previewSha256 + $shy) }
    foreach ($proof in @('registry', 'saveBaseline')) {
        Test-Refusal "lookalike-proof-$proof" '*is not the file the recovery was proved with*' { Edit-Json $statePath { param($v) $v.modsRecovery.proof.$proof += $shy } }
    }
    Test-Refusal 'lookalike-registry-value' '*registry has an unexplained change: Language.*' { $script:registry['Language_h11'] = "en${shy}GB" }
    # A symbolic link to a file needs an administrator; so only whether these
    # files are looked at.
    foreach ($file in $script:KbpClosureEvidenceFiles) {
        Test-Refusal "linked-evidence-$file" "*ambiguous link in a lab path: *$file*" {} {
            function Find-KbpLinkedPath([string[]]$Paths) { $Paths | Where-Object { $_ -ceq "$script:dir\$file" } }
            Close }
    }
    Test-Refusal 'no-configured-installation' '*configured game installation*' { $script:configured = $null }
    Test-Refusal 'no-configured-installation-after-closure' '*configured game installation*' { & $closing; $script:configured = $null } $admit
    Test-Refusal 'deployment-to-another-target' $elsewhere { & $closing; & $install } {
        $other = $next.Clone(); $other.KingmakerInstallDir = $gameB; Enter-KbpRuntimeTransaction @other }
    Test-Refusal 'install-to-another-target' $elsewhere { & $closing; & $install } {
        Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot -FixtureLockPath $fixtureLock -GameRoot $gameB }
    Reset-Fixture
    [void](Close)
    Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot -FixtureLockPath $fixtureLock -GameRoot ($game.ToUpperInvariant() + '\')
    foreach ($entry in @('Deploy-Local.ps1', 'Install-Local.ps1', 'Restore-InstallLocal.ps1', 'RuntimeHarness.Common.ps1')) {
        Assert-Result ([IO.File]::ReadAllText((Join-Path $PSScriptRoot $entry)) -cmatch '(?m)^\s*Assert-KbpNoUnresolvedTransaction \S+ -GameRoot ') "$entry does not say which installation it changes."
    }
    Complete-Case 'matching-installation'

    # The kept candidate turns up again after the closure.
    $staged = "$backupRoot\Mods.staged"
    $returned = { & $closing; [void][IO.Directory]::CreateDirectory($backupRoot); Copy-Item -LiteralPath $kept -Destination $staged -Recurse }
    $contradicts = '*kept candidate contradicts*'
    Test-Refusal 'status-is-not-a-text' '*Unresolved runtime transaction exists: another*' { & $closing
        [void][IO.Directory]::CreateDirectory("$dir-other"); Write-KbpJsonAtomic "$dir-other\transaction.json" @{ runId = 'another'; status = $true } } $admit
    Test-Refusal 'candidate-returned-empty' $contradicts { & $closing; [void][IO.Directory]::CreateDirectory($staged) } $admit
    Test-Refusal 'candidate-returned-changed' $contradicts { & $returned; [IO.File]::WriteAllText("$staged\changed.cfg", 'written by the RUN') } $admit
    Test-Refusal 'candidate-returned-changed-deployment' $contradicts { & $returned; [IO.File]::WriteAllText("$staged\changed.cfg", 'written by the RUN') } $enter
    Test-Refusal 'candidate-returned-of-another-run' $contradicts { & $returned; Edit-Json "$staged\.kbp-runtime-sentinel.json" { param($v) $v.runId = 'another' } } $admit
    Test-Refusal 'candidate-returned-with-a-lookalike' $contradicts { & $returned
        Rename-Item -LiteralPath "$staged\.kbp-runtime-sentinel.json" -NewName ".kbp-runtime$shy-sentinel.json" } $admit
    Test-Refusal 'candidate-returned-as-a-file' $contradicts { & $closing; [void][IO.Directory]::CreateDirectory($backupRoot); [IO.File]::WriteAllText($staged, 'x') } $admit
    Reset-Fixture
    & $returned
    Admit
    Complete-Case 'candidate-returned-unchanged'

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
    Test-Refusal 'wrong-directory' 'Unresolved runtime transaction exists*' { & $closing; Copy-Item -LiteralPath $dir -Destination "$dir-copy" -Recurse
        Remove-Item -LiteralPath "$dir-copy\protected-saves-before.json" } $admit
    Test-Refusal 'wrong-directory-while-closing' '*cannot be closed*' { Copy-Item -LiteralPath $dir -Destination "$dir-copy" -Recurse }
    foreach ($phase in @('Active', 'RecoveringMods')) {
        Test-Refusal "wrong-phase-$phase" '*transaction field status*' { Edit-Json $statePath { param($v) $v.status = $phase } }
    }
    Test-Refusal 'changed-transaction' $notAccepted { & $closing; Edit-Json $statePath { param($v) $v | Add-Member note 'later' } } $admit
    Test-Refusal 'changed-manifest-entry' '*original Mods manifest is not the recorded one*' { Edit-Json $statePath { param($v) $v.originalManifest[1].path = 'Renamed' } }
    Test-Refusal 'changed-physical-snapshot' '*not the recorded physical snapshot*' { Edit-Json $physical { param($v) $v.original.monitorCount = 2 } }
    Test-Refusal 'changed-physical-snapshot-after-closure' $notAccepted { & $closing; Edit-Json $physical { param($v) $v.original.monitorCount = 2 } } $admit
    Test-Refusal 'snapshot-marked-verified' '*not the recorded physical snapshot*' { Edit-Json $physical { param($v) $v.restored = $true } }
    Test-Refusal 'save-comparison-not-named' '*does not name its save comparison*' { Edit-Json $statePath { param($v) $v.modsRecovery.proof.PSObject.Properties.Remove('saveComparison') } }
    Test-Refusal 'save-comparison-is-a-list' '*does not name its save comparison*' { Edit-Json $statePath { param($v) $v.modsRecovery.proof.saveComparison = @() } }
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
    # The same, where an ordinary listing does not show it.
    foreach ($pair in @(@('unrelated-transaction', 'transaction.json'), @('unrelated-display', 'display-physical.json'),
            @('unrelated-registry', 'display-registry.json'), @('pending-save-comparison', 'protected-saves-before.json'))) {
        $appear = $others[$pair[0]][1]; $hidden = "$dir-other\$($pair[1])"
        if ($pair[1] -cne 'transaction.json') {
            # The word is not the value.
            $flag = if ($pair[1] -ceq 'protected-saves-before.json') { 'compared' } else { 'restored' }
            $told = if ($pair[1] -ceq 'display-physical.json') { '*Physical display snapshot file is invalid*' } else { $others[$pair[0]][0] }
            Test-Refusal "$($pair[0])-only-says-so" $told { & $closing; & $appear
                Edit-Json $hidden { param($v) $v | Add-Member -NotePropertyName $flag -NotePropertyValue 'false' -Force } } $admit
        }
        Test-Refusal "hidden-$($pair[0])" $others[$pair[0]][0] { & $closing; & $appear; (Get-Item -LiteralPath $hidden -Force).Attributes = 'Hidden' } $admit
    }
    $script:cases++
    if ($script:cases % 8 -eq $Part - 1) {
        Reset-Fixture
        [void](Close)
        & $others['unrelated-transaction'][1]
        $before = @(Get-KbpDirectoryManifest $lab)
        $closedFolder = [IO.DirectoryInfo]"$dir-other"
        $rule = [Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.WindowsIdentity]::GetCurrent().User, 'ListDirectory', 'Deny')
        $rules = $closedFolder.GetAccessControl(); $rules.AddAccessRule($rule); $closedFolder.SetAccessControl($rules)
        try {
            Assert-Refuses { Admit } '*denied*'
            Assert-Refuses { Get-KbpUnresolvedTransactions $script:KbpRuntimeStateRoot } '*denied*'
        }
        finally { $rules = $closedFolder.GetAccessControl(); [void]$rules.RemoveAccessRule($rule); $closedFolder.SetAccessControl($rules) }
        Assert-Result (Test-KbpManifestEqual $before @(Get-KbpDirectoryManifest $lab)) 'A refusal over a closed folder changed something.'
        Assert-Refuses { Admit } '*Unresolved runtime transaction exists: another*'
        Complete-Case 'unreadable-folder-blocks'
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
    # The registry was put back at the end of the run, the Mods folder later.
    Test-Refusal 'settings-from-between-run-and-recovery' '*unexplained change: SomeMod\Settings.xml*' {
        (Get-Item -LiteralPath "$live\SomeMod\Settings.xml").LastWriteTimeUtc = ([DateTimeOffset](Read-KbpJson $registryFile).restoredAtUtc).UtcDateTime.AddMilliseconds(5) }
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
    $later = { [IO.File]::WriteAllText("$saveRoot\Auto_1.zks", 'a later save') }
    Test-Stale 'settings-changed-again' {} { [IO.File]::WriteAllText("$live\SomeMod\loaded_blueprints.txt", 'other start') }
    Test-Stale 'settings-rewritten-again' {} { Start-Sleep -Milliseconds 30; [IO.File]::WriteAllText("$live\SomeMod\Settings.xml", 'original Settings.xml') }
    Test-Stale 'registry-counted-on' {} { $script:registry['unity.player_session_count_h22'] = '9' }
    Test-Stale 'later-save-replaced' $later { Remove-Item -LiteralPath "$saveRoot\Auto_1.zks"; [IO.File]::WriteAllText("$saveRoot\Auto_2.zks", 'a later save') }
    Test-Stale 'later-save-rewritten' $later { [IO.File]::WriteAllText("$saveRoot\Auto_1.zks", 'a LATER save') }
    Test-Stale 'later-save-touched' $later { Start-Sleep -Milliseconds 30; & $later }
    $lookalikes = @("$saveRoot\Strasse.zks", ("$saveRoot\Stra" + [char]0xDF + 'e.zks'))
    foreach ($at in 0, 1) {
        Test-Stale "one-of-two-lookalike-saves-$at" { foreach ($path in $lookalikes) { [IO.File]::WriteAllText($path, 'one') } } {
            $time = (Get-Item -LiteralPath $lookalikes[$at]).LastWriteTimeUtc; [IO.File]::WriteAllText($lookalikes[$at], 'two'); (Get-Item -LiteralPath $lookalikes[$at]).LastWriteTimeUtc = $time }
    }

    # Somebody starts while the last comparisons run. The moments are the
    # readings of the display: the first of the closing, the last comparison
    # itself, the look after it, and the look just before the record.
    Reset-Fixture
    $digest = (Preview).previewSha256
    $script:displayReads = 0
    [void](Close $digest)
    $moments = $script:displayReads
    # By their own scope: they run inside the functions they disturb, whose
    # variables have the same names.
    $anotherRun = { [void][IO.Directory]::CreateDirectory("$script:dir-other"); Write-KbpJsonAtomic "$script:dir-other\transaction.json" @{ runId = 'another'; status = 'Active' } }
    # Each: what it is called when it is found, and how it starts.
    $starts = [ordered]@{
        'foreign-lease' = @('*runtime lease is active*', { [IO.File]::WriteAllText($script:foreign, 'x') })
        'game' = @('*Kingmaker is running*', { $script:processIds = @(1234) })
        'deployment' = @('*deployment lock exists*', { New-KbpOwnedLock $script:lock 'another' $script:token })
        'fixture-change' = @('*fixture lock*', { [IO.File]::WriteAllText($script:fixtureLock, '{"runId":"another"}') })
        'unrelated-transaction' = @('*Unresolved runtime transaction exists: another*', $anotherRun)
    }
    # Over before the closing ends: seen by what it left behind.
    $changedMeanwhile = '*Something changed during the check: {0}.*'
    $passing = [ordered]@{
        'foreign-run' = @(($changedMeanwhile -f 'another project'), { [IO.File]::WriteAllText($script:foreign, 'x'); [void][IO.Directory]::CreateDirectory("$script:lab\foreign-run-7"); Remove-Item -LiteralPath $script:foreign })
        'own-run' = @(($changedMeanwhile -f 'runtime state'), { [void][IO.Directory]::CreateDirectory("$script:dir-other"); Write-KbpJsonAtomic "$script:dir-other\transaction.json" @{ runId = 'another'; status = 'Restored' } })
        'mods-written' = @(($changedMeanwhile -f 'live Mods'), { [IO.File]::WriteAllText("$script:live\SomeMod\loaded_blueprints.txt", 'a start in between') })
        'save-written' = @(($changedMeanwhile -f 'saves'), { [IO.File]::WriteAllText("$script:saveRoot\Auto_9.zks", 'x') })
        'candidate-returned' = @(($changedMeanwhile -f 'backups'), { [void][IO.Directory]::CreateDirectory($script:backupRoot); Copy-Item -LiteralPath $script:kept -Destination $script:staged -Recurse })
        'another-candidate' = @('*kept candidate contradicts*', { [void][IO.Directory]::CreateDirectory($script:staged) })
        'receipts-returned' = @(($changedMeanwhile -f 'receipts'), { Copy-Item -LiteralPath $script:receipts -Destination $script:ev -Recurse })
        'another-receipt' = @('*run-completion.json contradicts*', { [void][IO.Directory]::CreateDirectory($script:ev); [IO.File]::WriteAllText("$script:ev\run-completion.json", '{}') })
        'files-staged' = @('*still has staged files*', { [IO.File]::WriteAllText("$script:stage\left.dll", 'x') })
    }
    foreach ($name in @($starts.Keys) + @($passing.Keys)) {
        $script:cases++
        if ($script:cases % 8 -ne $Part - 1) { continue }
        $told, $happens = if ($starts.Contains($name)) { $starts[$name] } else { $passing[$name] }
        foreach ($moment in @(@(1 | Where-Object { $starts.Contains($name) }) + @([Math]::Max(1, $moments - 2)..$moments) | Sort-Object -Unique)) {
            Reset-Fixture
            $digest = (Preview).previewSha256
            # After the last search of the history, its folder is still seen.
            $pattern = if ($name -ceq 'unrelated-transaction' -and $moment -gt 1) { $changedMeanwhile -f 'runtime state' } else { $told }
            $script:displayReads = 0; $script:injectAt = $moment; $script:injection = $happens
            $when = "$name at moment $moment of $moments"
            Assert-NothingClosed (Get-Failure { Close $digest }) $pattern $when
            Assert-Result ($script:injected -and ($script:unfinished -eq 1) -eq ($moment -eq $moments)) "$when`: did not happen then."
        }
        Complete-Case "raced-by-$name"
    }
    # The history takes longest to search. Whatever happens while the last
    # search runs is still seen.
    Reset-Fixture
    $digest = (Preview).previewSha256
    $script:searches = 0
    [void](Close $digest)
    # The accepted record is not searched for.
    $lastSearch = $script:searches
    foreach ($name in @($starts.Keys) + @($passing.Keys)) {
        $script:cases++
        if ($script:cases % 8 -ne $Part - 1) { continue }
        Reset-Fixture
        $digest = (Preview).previewSha256
        $told, $happens = if ($starts.Contains($name)) { $starts[$name] } else { $passing[$name] }
        if ($name -ceq 'unrelated-transaction') { $told = $changedMeanwhile -f 'runtime state' }
        $script:searches = 0; $script:searchedAt = $lastSearch; $script:injection = $happens
        Assert-NothingClosed (Get-Failure { Close $digest }) ('*during the last check*' + $told.Substring(1)) "$name during the last search"
        Assert-Result $script:injected "$name`: did not happen then."
        Complete-Case "raced-during-the-last-search-by-$name"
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
    foreach ($entry in $production['zhcn19-zh-auto-01'].GetEnumerator()) {
        $text = if ($entry.Value -is [int]) { $entry.Value.ToString('N0', [Globalization.CultureInfo]::InvariantCulture) }
            # The end of the minute that was reported.
            elseif ($entry.Key -ceq 'modsRestoredBeforeUtc') { [DateTimeOffset]::Parse($entry.Value, [Globalization.CultureInfo]::InvariantCulture).UtcDateTime.AddMinutes(-1).ToString("HH:mm 'UTC on' MMMM d", [Globalization.CultureInfo]::InvariantCulture) }
            else { $entry.Value }
        Assert-Result ($documented.Contains([string]$text)) "Not in the November record: $($entry.Value)"
    }
    # Two other suites give a game folder of their own and expect to be
    # stopped here, whatever the lab's transaction is by then.
    Reset-Fixture
    $refusals = @(Get-Failure { Admit })
    [void](Close)
    $refusals += Get-Failure { Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot -FixtureLockPath $fixtureLock -GameRoot "$lab\elsewhere" }
    foreach ($suite in @('Test-LoaderBaseline.ps1', 'Test-RuntimeLoaderIdentity.ps1')) {
        $expected = [regex]::Matches([IO.File]::ReadAllText((Join-Path $PSScriptRoot $suite)), "-match '(Unresolved runtime transaction [^']+)'")
        Assert-Result ($expected.Count -ne 0) "$suite expects no such refusal."
        foreach ($match in $expected) { foreach ($refusal in $refusals) { Assert-Result ($refusal -match $match.Groups[1].Value) "$suite does not know: $refusal" } }
    }
    Complete-Case 'names-one-recorded-run'
    Write-Host "Administrative closure part ${Part}: PASS=$passed FAIL=0"
}
finally {
    if ((Split-Path -Parent $boundary) -cne $harnessTests -or (Split-Path -Leaf $boundary) -cnotmatch '^closure-[0-9a-f]{32}$') { throw 'Unsafe fixture cleanup path.' }
    if (Test-Path -LiteralPath $boundary) { Remove-Item -LiteralPath $boundary -Recurse -Force }
}
