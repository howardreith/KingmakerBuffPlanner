[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
    # Fixture family. 'Automation' is the approved WORKING/BASELINE pair from
    # KBP_AUTOMATION_SEED. 'Advanced' is the separately approved advanced-
    # party copy from an owner-saved KBP_ADVANCED_SEED (see
    # docs/ADVANCED-SAVE-COPY-INSPECTION-REQUEST.md); it shares every
    # safeguard and never touches the automation pair or ordinary saves.
    [ValidateSet('Automation', 'Advanced')][string]$Family = 'Automation',
    # -SaveRoot/-ArchiveRoot/-StateRoot/-ProcessName exist for the source-test
    # harness and for narrowly controlled process boundaries; defaults are the
    # exact production locations and the exact production process name.
    [string]$SaveRoot = (Join-Path $env:USERPROFILE 'AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\Saved Games'),
    [string]$ArchiveRoot,
    [string]$StateRoot,
    [string]$ProcessName = 'Kingmaker',
    [switch]$Teardown,
    [string]$ManifestPath,
    [switch]$Recover,
    # Test-only failure injection. Never pass in production.
    [ValidateSet('', 'SeedValidated', 'Staged', 'Archived', 'ManifestWritten', 'Published')]
    [string]$FailAfterStage = '',
    # Test-only: interrupt immediately after a final publication move.
    [ValidateSet('', 'baseline', 'working')]
    [string]$FailAfterMove = '',
    # Test-only: interrupt immediately after the write-ahead journal entry
    # but BEFORE the corresponding move.
    [ValidateSet('', 'baseline', 'working')]
    [string]$FailAfterJournal = '',
    # Test-only: make the rollback itself fail (foreign content in staging).
    [switch]$FailRollback
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Guarded bootstrap for the disposable automation fixture pair.
#
# Safety contract:
#   - Real running-game discovery every time (Assert-KbpNotRunning without a
#     supplied id list), re-checked immediately before publishing any save.
#     -ProcessName exists only so tests can exercise THIS script against a
#     fake process name; production always uses the default.
#   - One writer through the shared owned lock; interrupted transactions are
#     detected and only recovered through -Recover using the ownership record.
#   - Everything is staged and verified outside SaveRoot first; publication
#     happens only after the archive and manifest exist. Failures roll back
#     exactly the owned published/staged paths and never touch anything else.
#   - Teardown deletes only the exact paths recorded in the bootstrap
#     manifest (baseline additionally hash-verified; the working fixture is
#     legitimately mutable so it is verified by exact path + header name).
#     Unknown or matching-but-unrecorded files are never deleted.
#
# Seed contract (the only accepted input): exactly one
# Manual_<n>_KBP_AUTOMATION_SEED.zks whose header.json Name is exactly
# KBP_AUTOMATION_SEED — a deliberately disposable campaign saved by the
# human through the ordinary in-game dialog.

$fixturePrefix = if ($Family -ceq 'Advanced') { 'KBP_ADVANCED' } else { 'KBP_AUTOMATION' }
$seedLabel = $fixturePrefix + '_SEED'
$baselineLabel = $fixturePrefix + '_BASELINE'
$workingLabel = $fixturePrefix + '_WORKING'
if ([string]::IsNullOrWhiteSpace($RunId)) {
    $RunId = if ($Family -ceq 'Advanced') { 'bootstrap-advanced-fixture' } else { 'bootstrap-automation-fixture' }
}
$repo = Get-KbpRepositoryRoot
# Focused re-review: the lab root the runtime harness uses, wherever this
# checkout lives, so both sides always check the same locks.
$lab = $script:KbpLabRoot
if ([string]::IsNullOrWhiteSpace($ArchiveRoot)) {
    $ArchiveRoot = Join-Path $lab ("runtime-backups\" + $(if ($Family -ceq 'Advanced') {
        'advanced-fixture' } else { 'automation-fixture' }) + "\" + $RunId)
}
if ([string]::IsNullOrWhiteSpace($StateRoot)) {
    # Fixture lifecycle state lives in its OWN root, distinct from the
    # deployment transaction state root the runtime harness guards: a
    # completed fixture transaction must never appear in (or block) a
    # deployment scan, and a deployment lock must never be mistaken for
    # fixture activity.
    $StateRoot = Join-Path $lab 'runtime-fixture-state'
}
# Each root resolved once to its effective absolute path (PowerShell's
# location, not the process directory): identity checks, enumeration and
# destinations all use these.
$SaveRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($SaveRoot).TrimEnd('\')
$StateRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StateRoot).TrimEnd('\')
$ArchiveRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ArchiveRoot).TrimEnd('\')
if (-not [string]::IsNullOrWhiteSpace($ManifestPath)) { $ManifestPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ManifestPath) }
$lockPath = Join-Path $StateRoot 'fixture.lock'
$runRoot = Join-Path $StateRoot $RunId
$stagingRoot = Join-Path $runRoot 'staging'
$transactionPath = Join-Path $runRoot 'transaction.json'

# Kingmaker native-test reservation (docs/NATIVE-RESERVATION.md): a real
# (non-WhatIf) invocation reserves before any mutable read and holds it for
# the whole process; it is released last, only after this script's own
# verification succeeded (and its fixture lock is gone), or when it stopped
# before changing the save folder. Anything else keeps it for the owner.
# -Recover continues the reservation the run's journal (an unfinished
# teardown's first, else the bootstrap's) names, only once that writer has
# exited (a separate recovery); its journal is the only state read before
# admission. An adopted reservation is retired only by an affirmatively
# verified recovery, never by a refusal.
$teardownPath = Join-Path $runRoot 'teardown.json'
$fixtureLease = $null
$leaseAdopted = $false
# The journal naming this invocation's reservation, once it has one (a bound
# retirement needs it; without it the claim is released unbound).
$fixtureJournalPath = $null
# This invocation's own fixture lock (taken, and later removed by it),
# its first save-folder change, its verified success, and a settled end
# (its lock removed after a verified rollback, teardown or recovery) are
# tracked apart; retirement follows the actual results.
$fixtureLockTaken = $false
$fixtureMutated = $false
$fixtureVerified = $false
$fixtureSettled = $false
$fixtureTargets = if ($Recover -or $Teardown) { @($StateRoot, $SaveRoot) } else { @($StateRoot, $SaveRoot, $ArchiveRoot) }
if (-not [bool]$WhatIfPreference) {
    $recoverToken = $null
    $recoverJournalPath = $null
    foreach ($journalPath in @($(if ($Recover) { $teardownPath; $transactionPath }))) {
        if ($null -ne $recoverToken -or -not (Test-Path -LiteralPath $journalPath -PathType Leaf)) { continue }
        # A retirement journaled as pending whose record is gone was completed.
        Repair-KbpRetirementJournal $journalPath $StateRoot $RunId $fixtureTargets
        $recoverJournal = Read-KbpJson $journalPath
        $hasToken = $null -ne $recoverJournal.PSObject.Properties['reservationToken'] -and $null -ne $recoverJournal.reservationToken
        $released = $null -ne $recoverJournal.PSObject.Properties['reservationReleasedAtUtc']
        if ($released -and (-not $hasToken -or -not (Test-KbpRecordTime $recoverJournal.reservationReleasedAtUtc))) {
            throw "Run $RunId's journal records a reservation retirement inconsistently; recovery admits nothing: $journalPath"
        }
        if ($hasToken -and -not $released) {
            $recoverJournalPath = $journalPath
            $recoverToken = [string]$recoverJournal.reservationToken
            if ($recoverToken -cnotmatch '^[0-9a-f]{32}$') { throw "Run $RunId's journaled reservation token is invalid; recovery admits nothing." }
        }
    }
    if ($recoverToken) {
        Resume-KbpNativeReservation -RunId $RunId -Token $recoverToken -StateRoot $StateRoot -Targets $fixtureTargets `
            -IncidentDirectory $(if (Test-Path -LiteralPath $runRoot) { $runRoot } else { $null })
        $fixtureLease = [pscustomobject]@{ token = $recoverToken }
        $leaseAdopted = $true
        $fixtureJournalPath = $recoverJournalPath
    }
    else { $fixtureLease = Enter-KbpNativeReservation -RunId $RunId -Purpose 'fixture' -StateRoot $StateRoot -Targets $fixtureTargets }
}
# A fresh ownership check at each shared boundary (never a cached result); a
# loss keeps the first incident beside the run and stops there.
# The incidents recorded before this invocation (computed first thing inside
# the cleanup protection below).
$script:fixtureEarlierIncidents = @()
$script:fixtureLeaseLost = $null
function Assert-KbpFixtureLease([string]$Progress) {
    if ($null -eq $fixtureLease) { return }
    # One latch: a loss seen once, or recorded for the run since this
    # invocation began, stops every later shared step (rollback included).
    if ($null -ne $script:fixtureLeaseLost) { throw $script:fixtureLeaseLost }
    $recorded = @(Get-KbpIncidentNames $runRoot | Where-Object { $script:fixtureEarlierIncidents -notcontains $_ })
    if ($recorded.Count -ne 0) { $script:fixtureLeaseLost = "Run $RunId's reservation loss is recorded ($(Join-Path $runRoot $recorded[0])); no further shared step is taken."; throw $script:fixtureLeaseLost }
    try {
        Assert-KbpNativeReservation -RunId $RunId -Token $fixtureLease.token -StateRoot $StateRoot -Targets $fixtureTargets `
            -IncidentDirectory $(if (Test-Path -LiteralPath $runRoot) { $runRoot } else { $null }) -Progress $Progress
    }
    catch { $script:fixtureLeaseLost = $_.Exception.Message; throw }
}
# The protected saves as they are now: name -> SHA-256, the fixture pair excluded.
function Get-KbpProtectedSaveMap([string[]]$ExcludeNames) {
    $map = [ordered]@{}
    foreach ($file in @(Get-ChildItem -LiteralPath $SaveRoot -Filter '*.zks' -File | Sort-Object Name)) {
        if ($ExcludeNames -notcontains $file.Name) { $map[$file.Name] = Get-KbpSha256 $file.FullName }
    }
    return $map
}
function Compare-KbpProtectedSaveMap($Before, $After) {
    $changes = @()
    foreach ($name in @($Before.Keys)) {
        if (-not $After.Contains($name)) { $changes += "removed:$name" }
        elseif ([string]$After[$name] -cne [string]$Before[$name]) { $changes += "changed:$name" }
    }
    foreach ($name in @($After.Keys)) { if (-not $Before.Contains($name)) { $changes += "added:$name" } }
    return ,$changes
}
# The caller's save root must be the journaled one: the same canonical path
# and the same folder (volume and file identity), never a copy.
function Assert-KbpJournaledSaveRoot([System.Collections.IDictionary]$Journal) {
    $root = [IO.Path]::GetFullPath($SaveRoot).TrimEnd('\')
    if (-not $Journal.Contains('saveRoot') -or [string]$Journal['saveRoot'] -ine $root) {
        throw "The journal of run $RunId names save root $($Journal['saveRoot']), not $root; nothing was changed."
    }
    if (-not $Journal.Contains('saveRootIdentity') -or [string]$Journal['saveRootIdentity'] -cne (Get-KbpDirectoryIdentity $root)) {
        throw "The save root $root is not the folder the journal of run $RunId recorded; nothing was changed."
    }
}
# A journal read back (PSCustomObject) or live (dictionary) as an ordered dictionary.
function ConvertTo-KbpOrderedRecord($Record) {
    if ($Record -is [System.Collections.IDictionary]) { return $Record }
    $ordered = [ordered]@{}
    foreach ($property in $Record.PSObject.Properties) { $ordered[$property.Name] = $property.Value }
    return $ordered
}
# The protected saves compared with the inventory a journal recorded (the
# fixture pair excluded); the result is journaled either way: a verification
# time, or the drift (which refuses, keeping the lock and reservation).
function Get-KbpInventoryDigest($Inventory) {
    $map = ConvertTo-KbpOrderedRecord $Inventory
    $text = (@($map.Keys | Sort-Object { [string]$_ } | ForEach-Object { [string]$_ + '=' + [string]$map[$_] }) -join "`n")
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text)) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
}
# Whether a journal's inventory verification is bound to its own inventory.
function Test-KbpInventoryVerified([System.Collections.IDictionary]$Journal) {
    return $Journal.Contains('protectedInventory') -and $null -ne $Journal['protectedInventory'] -and $Journal.Contains('inventoryVerifiedSha256') -and
        [string]$Journal['inventoryVerifiedSha256'] -ceq (Get-KbpInventoryDigest $Journal['protectedInventory'])
}
# The protected saves compared with the inventory a journal recorded (the
# fixture pair excluded), every time it is called (a journal without its
# inventory refuses). A match is journaled bound to that inventory's digest
# (an earlier verification time is kept); drift is journaled and refuses,
# keeping the lock and reservation.
function Confirm-KbpJournaledInventory([System.Collections.IDictionary]$Journal, [string]$JournalPath, [string[]]$ExcludeNames) {
    if ($Journal.Contains('saveRoot')) { Assert-KbpJournaledSaveRoot $Journal }
    if (-not $Journal.Contains('protectedInventory') -or $null -eq $Journal['protectedInventory']) {
        throw "Run $RunId journaled no protected-save inventory; its lock and reservation stay for the owner."
    }
    $before = ConvertTo-KbpOrderedRecord $Journal['protectedInventory']
    $changes = Compare-KbpProtectedSaveMap $before (Get-KbpProtectedSaveMap $ExcludeNames)
    if ($changes.Count -ne 0) {
        $Journal['protectedSaveDrift'] = $changes
        Write-KbpJsonAtomic $JournalPath $Journal
        throw "Protected saves differ from the journaled inventory ($($changes -join ', ')); the lock and reservation stay for the owner."
    }
    if (-not $Journal.Contains('inventoryVerifiedAtUtc') -or $null -eq $Journal['inventoryVerifiedAtUtc']) { $Journal['inventoryVerifiedAtUtc'] = [DateTime]::UtcNow.ToString('o') }
    $Journal['inventoryVerifiedSha256'] = Get-KbpInventoryDigest $before
    Write-KbpJsonAtomic $JournalPath $Journal
}
try {
Invoke-KbpTestPause 'fixture-initialization'
$script:fixtureEarlierIncidents = @(Get-KbpIncidentNames $runRoot)

function Read-KbpSaveHeader {
    param([string]$Path)
    $archive = $null; $reader = $null
    try {
        $archive = [IO.Compression.ZipFile]::OpenRead($Path)
        $entry = $archive.GetEntry('header.json')
        if ($null -eq $entry) { throw "Save has no header.json: $(Split-Path -Leaf $Path)" }
        $reader = [IO.StreamReader]::new($entry.Open())
        return ($reader.ReadToEnd() | ConvertFrom-Json)
    }
    finally {
        if ($null -ne $reader) { $reader.Dispose() }
        if ($null -ne $archive) { $archive.Dispose() }
    }
}

function Copy-KbpSaveWithHeaderName {
    param([string]$SourcePath, [string]$DestinationPath, [string]$NewName)
    if (Test-Path -LiteralPath $DestinationPath) {
        throw "Refusing to overwrite an existing artifact: $DestinationPath"
    }
    # The temporary name is unique per call; unknown pre-existing files are
    # never deleted, and the staged file is created with CreateNew semantics.
    $temporary = $DestinationPath + '.' + [Guid]::NewGuid().ToString('N') + '.partial'
    $source = $null; $target = $null; $reader = $null; $writer = $null
    try {
        $source = [IO.Compression.ZipFile]::OpenRead($SourcePath)
        $target = [IO.Compression.ZipFile]::Open($temporary,
            [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
        foreach ($entry in $source.Entries) {
            $newEntry = $target.CreateEntry($entry.FullName,
                [IO.Compression.CompressionLevel]::Optimal)
            if ($entry.FullName -ceq 'header.json') {
                $reader = [IO.StreamReader]::new($entry.Open())
                $header = $reader.ReadToEnd()
                $reader.Dispose(); $reader = $null
                $pattern = '"Name"\s*:\s*"' + $seedLabel + '"'
                if ([regex]::Matches($header, $pattern).Count -ne 1) {
                    throw 'Seed header.json does not contain exactly one Name field to rewrite.'
                }
                $header = [regex]::Replace($header, $pattern, ('"Name":"' + $NewName + '"'))
                $writer = [IO.StreamWriter]::new($newEntry.Open(), [Text.Encoding]::UTF8)
                $writer.Write($header)
                $writer.Dispose(); $writer = $null
            }
            else {
                $inStream = $entry.Open()
                $outStream = $newEntry.Open()
                try { $inStream.CopyTo($outStream) }
                finally { $inStream.Dispose(); $outStream.Dispose() }
            }
        }
    }
    finally {
        if ($null -ne $reader) { $reader.Dispose() }
        if ($null -ne $writer) { $writer.Dispose() }
        if ($null -ne $source) { $source.Dispose() }
        if ($null -ne $target) { $target.Dispose() }
        if (Test-Path -LiteralPath $temporary) {
            try { [IO.File]::Move($temporary, $DestinationPath) }
            catch { Remove-Item -LiteralPath $temporary -Force; throw }
        }
    }
}

function Get-KbpProtectedInventory {
    param([string]$Root, [string[]]$ExcludeNames)
    @(Get-ChildItem -LiteralPath $Root -Filter '*.zks' -File |
        Where-Object { $ExcludeNames -notcontains $_.Name } |
        Sort-Object Name | ForEach-Object { "$($_.Name):$(Get-KbpSha256 $_.FullName)" })
}

# Real running-game discovery. Never supply KnownProcessIds here: supplying
# it (even $null) would replace live discovery with an empty list.
function Assert-KbpFixtureGameClosed {
    Assert-KbpNotRunning
    if ($ProcessName -cne 'Kingmaker') {
        # Test-only boundary: the seam must still observe a real process of
        # the injected name through the same code path.
        $ids = @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | ForEach-Object Id)
        if (@($ids).Count -ne 0) {
            throw "$ProcessName is running (PID(s): $($ids -join ', ')); fixture bootstrap refused."
        }
    }
}

function Get-KbpTransaction {
    if (-not (Test-Path -LiteralPath $transactionPath)) { return $null }
    return (Read-KbpJson $transactionPath)
}

# Every public mode mutates only under this single gate. WhatIf performs
# read-only validation and returns before any direct I/O — locks,
# transaction JSON, staging directories, archives, and recovery records
# included, because those helpers use direct .NET I/O that WhatIf
# preferences never suppress.
function Assert-KbpFixtureDeploymentIdle {
    $deploymentLock = Join-Path $script:KbpRuntimeStateRoot 'deployment.lock'
    if (Test-Path -LiteralPath $deploymentLock -PathType Leaf) {
        throw "A runtime deployment transaction is active: $deploymentLock. Coordinate before fixture mutation."
    }
}

# Journal-first publication: the destination enters publishedPaths and is
# persisted before the file moves, closing the move/journal interruption
# window. The post-move existence check turns a silent partial into a
# recoverable failure.
function Publish-KbpStagedFixture {
    param([string]$StagedPath, [string]$DestinationPath)
    $list = @($transaction.publishedPaths) + @($DestinationPath)
    $transaction.publishedPaths = $list
    Write-KbpJsonAtomic $transactionPath $transaction
    # Test-only: interrupt AFTER the journal write but BEFORE the move —
    # the journaled destination does not exist yet, and recovery must
    # reconcile that as an unperformed operation.
    if ($script:failAfterJournal -ceq 'baseline' -and
        $DestinationPath -cmatch $baselineLabel) {
        throw "Injected failure after journaling baseline."
    }
    if ($script:failAfterJournal -ceq 'working' -and
        $DestinationPath -cmatch $workingLabel) {
        throw "Injected failure after journaling working."
    }
    Assert-KbpOwnedLock $lockPath $RunId ([string]$transaction.token)
    Assert-KbpJournaledSaveRoot $transaction
    Invoke-KbpTestPause 'bootstrap-before-publish'
    Assert-KbpFixtureLease "bootstrap; publishing $(Split-Path -Leaf $DestinationPath)"
    [IO.File]::Move($StagedPath, $DestinationPath)
    if (-not (Test-Path -LiteralPath $DestinationPath -PathType Leaf)) {
        throw "Publication verification failed: $DestinationPath"
    }
}

# Final review C8: the other lab's lease is checked with the deployment lock,
# at the start and again right before the save folder is touched. A test
# save root is not the game's and is not shared with that lab.
function Assert-KbpFixtureForeignLeaseIdle {
    # Focused re-review: every save root but a harness test root is treated
    # as the game's own (a junction or another drive letter included).
    if (-not (Test-KbpHarnessTestPath $SaveRoot)) { Assert-KbpNoForeignRuntimeLease }
}

function Assert-KbpFixturePreconditions {
    Assert-KbpFixtureGameClosed
    Assert-KbpFixtureDeploymentIdle
    Assert-KbpFixtureForeignLeaseIdle
    Assert-KbpFixtureSavesSettled
}

# Re-review (harness): the game's save folder is not changed while a runtime
# run's protected-save comparison is pending or an unexpected save change
# waits for the owner's review.
function Assert-KbpFixtureSavesSettled {
    if (-not (Test-KbpHarnessTestPath $SaveRoot)) {
        Assert-KbpNoPendingProtectedSaveComparison $script:KbpRuntimeStateRoot
        Assert-KbpNoUnacknowledgedSaveViolation -StateRoot $script:KbpRuntimeStateRoot
    }
}

# Containment + identity validation for any path about to be removed by
# rollback or recovery. Records are JSON on disk; nothing in them is
# trusted until the path is proven to be our owned artifact.
function Assert-KbpOwnedArtifactPath {
    param([string]$Path, [string]$Role, [string]$GameId, [switch]$AllowAbsent)
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'Owned artifact path is empty.' }
    $fullSave = [IO.Path]::GetFullPath($SaveRoot).TrimEnd('\')
    $fullState = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    $full = [IO.Path]::GetFullPath($Path)
    $inSave = $full.StartsWith($fullSave + '\', [StringComparison]::OrdinalIgnoreCase)
    $inState = $full.StartsWith($fullState + '\', [StringComparison]::OrdinalIgnoreCase)
    if (-not $inSave -and -not $inState) {
        throw "Recorded artifact escapes the owned roots: $Path"
    }
    if ($inSave) {
        if ($full -cnotmatch ('\\Manual_[0-9]+_' + $fixturePrefix + '_' + $Role + '\.zks$')) {
            throw "Recorded artifact does not match its role filename contract: $Path"
        }
        if ($Path -cmatch '(\.\.[\\/]|[\\/]\.\.)') {
            throw "Recorded artifact path is escaped: $Path"
        }
        if ($AllowAbsent -and -not (Test-Path -LiteralPath $full -PathType Leaf)) {
            # Journaled-but-never-created destination: the write-ahead
            # intent recorded the move before it happened, so absence means
            # the operation never performed. Reconcile as unperformed; never
            # treat as an error and never delete anything unverified.
            return
        }
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
            throw "Recorded artifact is absent: $Path"
        }
        $header = Read-KbpSaveHeader -Path $full
        if ([string]$header.Name -cne ($fixturePrefix + '_' + $Role)) {
            throw "Artifact header does not match its role: $Path"
        }
        # Provenance: the stable campaign identity recorded for the run, not
        # a display name. A substituted or foreign file at the same pathname
        # is refused.
        if (-not [string]::IsNullOrWhiteSpace($GameId) -and
            [string]$header.GameId -cne $GameId) {
            throw "Artifact campaign identity drifted from the run record: $Path"
        }
    }
    if ($inState -and -not (Test-Path -LiteralPath $full -PathType Container)) {
        throw "Recorded state path is absent: $Path"
    }
}

# StrictMode-safe record field read: absent fields are $null, and callers
# decide whether absence is acceptable for that field.
function Get-KbpRecordField {
    param($Record, [string]$Name)
    if ($null -eq $Record) { return $null }
    if ($Record -is [System.Collections.IDictionary]) {
        if ($Record.Contains($Name)) { return $Record[$Name] }
        return $null
    }
    $property = $Record.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

# The sealed identity (SHA-256) a published fixture file must still have to
# be this run's: journaled before publication; $null for an older journal.
function Get-KbpSealedSha256($Transaction, [string]$Role) {
    $sealed = Get-KbpRecordField $Transaction 'sealedSha256'
    if ($null -ne $sealed) { return [string](Get-KbpRecordField $sealed $Role.ToLowerInvariant()) }
    # An older journal: the seal of the manifest it names, only when that
    # manifest is bound to this transaction (run, campaign, file names).
    $manifestFile = [string](Get-KbpRecordField $Transaction 'manifestPath')
    $archive = [string](Get-KbpRecordField $Transaction 'archiveRoot')
    if ([string]::IsNullOrWhiteSpace($manifestFile) -or [string]::IsNullOrWhiteSpace($archive) -or -not (Test-Path -LiteralPath $manifestFile -PathType Leaf) -or
        [IO.Path]::GetFullPath($manifestFile) -ine [IO.Path]::GetFullPath((Join-Path $archive 'fixture-manifest.json'))) { return $null }
    $bound = $null
    try { $bound = Read-KbpJson $manifestFile } catch { return $null }
    $part = Get-KbpRecordField $bound $Role.ToLowerInvariant()
    $expectedName = if ($Role -ceq 'BASELINE') { [string](Get-KbpRecordField $Transaction 'baselineName') } else { [string](Get-KbpRecordField $Transaction 'workingName') }
    if ([string](Get-KbpRecordField $bound 'runId') -cne [string](Get-KbpRecordField $Transaction 'runId') -or
        [string](Get-KbpRecordField $bound 'gameId') -cne [string](Get-KbpRecordField $Transaction 'gameId') -or
        $null -eq $part -or [string](Get-KbpRecordField $part 'fileName') -cne $expectedName -or
        [string](Get-KbpRecordField $part 'sha256') -cnotmatch '^[0-9a-f]{64}$') { return $null }
    # The archived baseline copy is the manifest's provenance: it must still match.
    $archivedBaseline = Join-Path $archive ([string](Get-KbpRecordField $Transaction 'baselineName'))
    if (-not (Test-Path -LiteralPath $archivedBaseline -PathType Leaf) -or (Get-KbpSha256 $archivedBaseline) -cne [string](Get-KbpRecordField $bound 'baselineBackupSha256')) { return $null }
    return [string](Get-KbpRecordField $part 'sha256')
}
# A finished (Completed) bootstrap settles only with both published files in
# place with their sealed identities; a mismatch is kept with its guards.
function Assert-KbpSealedPair($Transaction) {
    foreach ($role in @('BASELINE', 'WORKING')) {
        $name = if ($role -ceq 'BASELINE') { [string](Get-KbpRecordField $Transaction 'baselineName') } else { [string](Get-KbpRecordField $Transaction 'workingName') }
        $path = Join-Path ([string](Get-KbpRecordField $Transaction 'saveRoot')) $name
        $sealed = Get-KbpSealedSha256 $Transaction $role
        if ([string]::IsNullOrEmpty($sealed) -or -not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-KbpSha256 $path) -cne $sealed) {
            throw "The completed fixture's $role file is missing or no longer has its sealed identity ($path); it is kept with the run's guards for the owner."
        }
    }
}

function Invoke-KbpOwnedRollback {
    param($Transaction)
    $gameId = [string](Get-KbpRecordField $Transaction 'gameId')
    if ([string]::IsNullOrWhiteSpace($gameId)) {
        throw 'Recovery record lacks campaign provenance; refusing to act on it. Re-run bootstrap after tearing down this state manually.'
    }
    foreach ($owned in @($Transaction.publishedPaths)) {
        if (-not $owned) { continue }
        $role = if ($owned -cmatch $baselineLabel) { 'BASELINE' } else { 'WORKING' }
        # Validates containment, filename contract, header role, and campaign
        # provenance before any removal. A journaled-but-absent destination
        # (write-ahead intent never performed, or cleanup already completed
        # by an earlier recovery attempt) reconciles as unperformed; anything
        # present must prove identity or the whole rollback refuses.
        Assert-KbpOwnedArtifactPath -Path $owned -Role $role -GameId $gameId -AllowAbsent
        if (Test-Path -LiteralPath $owned -PathType Leaf) {
            # Only the file with its sealed identity is the run's; any other bytes are kept with both guards.
            $sealed = Get-KbpSealedSha256 $Transaction $role
            if ([string]::IsNullOrEmpty($sealed) -or (Get-KbpSha256 $owned) -cne $sealed) {
                if ($Transaction -is [System.Collections.IDictionary]) { $Transaction['sealMismatch'] = [string]$owned }
                else { $Transaction | Add-Member -NotePropertyName sealMismatch -NotePropertyValue ([string]$owned) -Force }
                Write-KbpJsonAtomic $transactionPath $Transaction
                throw "The published fixture file $owned has no established sealed identity, or no longer has it; it is kept with the lock and reservation for the owner."
            }
            Assert-KbpOwnedLock $lockPath ([string]$Transaction.runId) ([string]$Transaction.token)
            if ($null -ne (Get-KbpRecordField $Transaction 'saveRootIdentity')) { Assert-KbpJournaledSaveRoot (ConvertTo-KbpOrderedRecord $Transaction) }
            Assert-KbpFixtureLease "rollback; before deleting $owned"
            [IO.File]::Delete($owned)
            if (Test-Path -LiteralPath $owned) { throw "Rollback could not delete $owned." }
            Invoke-KbpTestPause 'rollback-deleted'
        }
    }
    if ($Transaction.stagingRoot) {
        # Staging cleanup is bound to THIS run's exact staging directory,
        # not merely any directory beneath the shared state root.
        $expectedStaging = Join-Path (Join-Path $StateRoot ([string]$Transaction.runId)) 'staging'
        if ([IO.Path]::GetFullPath([string]$Transaction.stagingRoot) -cne
            [IO.Path]::GetFullPath($expectedStaging)) {
            throw "Recorded staging root is not this run's staging directory: $($Transaction.stagingRoot)"
        }
        # An earlier attempt may already have removed this run's staging.
        if (Test-Path -LiteralPath $Transaction.stagingRoot) {
        Assert-KbpOwnedArtifactPath -Path $Transaction.stagingRoot -Role 'WORKING' -GameId $null -AllowAbsent
        # Staging lives under StateRoot and was created empty by this run:
        # refuse to recurse through foreign content.
        $allowed = @(('Manual_[0-9]+_' + $baselineLabel + '\.zks'),
            ('Manual_[0-9]+_' + $workingLabel + '\.zks'),
            '^[0-9a-f]{32}\.partial$')
        foreach ($item in @(Get-ChildItem -LiteralPath $Transaction.stagingRoot -Force -ErrorAction SilentlyContinue)) {
            $ok = $false
            foreach ($pattern in $allowed) {
                if ($item.Name -cmatch $pattern) { $ok = $true; break }
            }
            if (-not $ok) { throw "Unknown staging content refuses rollback: $($item.FullName)" }
        }
        if (Test-Path -LiteralPath $Transaction.stagingRoot -PathType Container) {
            Assert-KbpFixtureLease 'rollback; before removing the staging folder'
            Remove-Item -LiteralPath $Transaction.stagingRoot -Force -Recurse
        }
        }
    }
    # Every published path is verified absent together before the rollback is
    # settled; a file that is back is an incident that keeps both guards.
    foreach ($owned in @($Transaction.publishedPaths)) {
        if ($owned -and (Test-Path -LiteralPath $owned)) {
            if ($Transaction -is [System.Collections.IDictionary]) { $Transaction['reappeared'] = [string]$owned }
            else { $Transaction | Add-Member -NotePropertyName reappeared -NotePropertyValue ([string]$owned) -Force }
            Write-KbpJsonAtomic $transactionPath $Transaction
            throw "A fixture file the rollback of run $RunId deleted is back: $owned; the lock and reservation stay for the owner."
        }
    }
    # Live transactions are ordered dictionaries; recovery records read
    # back from JSON are PSCustomObjects. Support both shapes.
    if ($Transaction -is [System.Collections.IDictionary]) {
        $Transaction['status'] = 'RolledBack'
        $Transaction['rolledBackAtUtc'] = [DateTime]::UtcNow.ToString('o')
    }
    else {
        $Transaction | Add-Member -NotePropertyName status -NotePropertyValue 'RolledBack' -Force
        $Transaction | Add-Member -NotePropertyName rolledBackAtUtc `
            -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    }
    Write-KbpJsonAtomic $transactionPath $Transaction
    # The first journal carrying this invocation's reservation binds it (also when the rollback wrote it).
    if ($null -ne $fixtureLease -and [string](Get-KbpRecordField $Transaction 'reservationToken') -ceq [string]$fixtureLease.token) { $script:fixtureJournalPath = $transactionPath }
}

# Finishes the teardown its journal names, from the journaled save root and
# full pair paths only (the caller's save root must be that root): each
# remaining file is proven the run's own, ownership is checked afresh before
# its deletion, and its absence is verified and journaled; a journaled
# deletion whose file is back is an incident that keeps both guards. Both
# destinations are checked absent again immediately before completion, then
# the inventory journaled under the lock is verified. A completed teardown
# (-VerifyOnly) deletes nothing and only verifies. The teardown's own lock
# goes last.
function Complete-KbpTeardown([System.Collections.IDictionary]$Journal, [switch]$VerifyOnly) {
    Assert-KbpJournaledSaveRoot $Journal
    $root = [IO.Path]::GetFullPath($SaveRoot).TrimEnd('\')
    # An active teardown holds its own fixture lock (journaled token) at
    # every irreversible step; a lock that disappeared or changed is an
    # incident.
    $assertLock = {
        param([string]$Step)
        try { Assert-KbpOwnedLock $lockPath $RunId ([string]$Journal['token']) }
        catch {
            $Journal['lockLost'] = $Step
            Write-KbpJsonAtomic $teardownPath $Journal
            throw "The teardown of run $RunId no longer holds its fixture lock ($Step); the reservation stays for the owner."
        }
    }
    $pair = @(
        @{ Path = [string]$Journal['baselinePath']; Role = 'BASELINE'; Hash = [string]$Journal['baselineSha256'] },
        @{ Path = [string]$Journal['workingPath']; Role = 'WORKING'; Hash = $null })
    foreach ($fixture in $pair) {
        if ((Split-Path -Parent $fixture.Path) -ine $root) { throw "The teardown journal of run $RunId names a file outside its save root: $($fixture.Path)" }
    }
    $reappeared = {
        param([string]$Path)
        $Journal['reappeared'] = $Path
        Write-KbpJsonAtomic $teardownPath $Journal
        throw "A fixture file the teardown of run $RunId deleted is back: $Path; the lock and reservation stay for the owner."
    }
    if (-not $VerifyOnly) {
        foreach ($fixture in $pair) {
            if (Test-Path -LiteralPath $fixture.Path) {
                if (@($Journal['deleted']) -ccontains $fixture.Path) { & $reappeared $fixture.Path }
                Assert-KbpOwnedArtifactPath -Path $fixture.Path -Role $fixture.Role -GameId ([string]$Journal['gameId'])
                if ($null -ne $fixture.Hash -and (Get-KbpSha256 $fixture.Path) -cne $fixture.Hash) { throw "Sealed baseline hash drifted: $($fixture.Path)" }
                & $assertLock "before deleting $($fixture.Path)"
                Assert-KbpJournaledSaveRoot $Journal
                Assert-KbpFixtureLease "teardown; before deleting $($fixture.Path)"
                [IO.File]::Delete($fixture.Path)
            }
            if (Test-Path -LiteralPath $fixture.Path) { throw "Teardown could not delete $($fixture.Path); its lock and reservation stay for the owner." }
            if (@($Journal['deleted']) -cnotcontains $fixture.Path) {
                $Journal['deleted'] = @(@($Journal['deleted']) + $fixture.Path)
                Write-KbpJsonAtomic $teardownPath $Journal
            }
            if ($fixture.Role -ceq 'BASELINE') { Invoke-KbpTestPause 'teardown-between-deletions' }
        }
    }
    foreach ($fixture in $pair) { if (Test-Path -LiteralPath $fixture.Path) { & $reappeared $fixture.Path } }
    Confirm-KbpJournaledInventory $Journal $teardownPath @((Split-Path -Leaf $pair[0].Path), (Split-Path -Leaf $pair[1].Path))
    if (-not $VerifyOnly) {
        & $assertLock 'before completion'
        $Journal['status'] = 'Completed'
        $Journal['completedAtUtc'] = [DateTime]::UtcNow.ToString('o')
        Write-KbpJsonAtomic $teardownPath $Journal
    }
    if (Test-Path -LiteralPath $lockPath) {
        Assert-KbpFixtureLease 'teardown; before removing its lock'
        Remove-KbpOwnedLock $lockPath $RunId ([string]$Journal['token'])
    }
}

# --- Recover mode: roll back a specific interrupted run only. ---
if ($Recover) {
    # Real process state first — recovery mutates the save directory too.
    Assert-KbpFixturePreconditions
    if (Test-Path -LiteralPath $teardownPath -PathType Leaf) {
        # An interrupted teardown: finished from its journal (an already
        # completed first deletion included), never from a manifest.
        $teardownJournal = ConvertTo-KbpOrderedRecord (Read-KbpJson $teardownPath)
        if ([string]$teardownJournal['runId'] -cne $RunId) { throw "Teardown journal belongs to $($teardownJournal['runId']), not $RunId." }
        if ($teardownJournal.Contains('reservationReleasedAtUtc')) { throw "The teardown of run $RunId is finished and its reservation retired; nothing to recover." }
        if ($teardownJournal.Contains('protectedSaveDrift') -or $teardownJournal.Contains('reappeared') -or $teardownJournal.Contains('lockLost')) { throw "The teardown of run $RunId observed protected-save changes or a deleted file back; its lock and reservation stay for the owner." }
        if (Test-Path -LiteralPath $lockPath) {
            $lock = Read-KbpJson $lockPath
            if ([string](Get-KbpRecordField $lock 'runId') -cne $RunId -or [string](Get-KbpRecordField $lock 'token') -cne [string]$teardownJournal['token']) {
                throw "Fixture lock does not match the teardown journal of run $RunId; refusing to release a foreign lock."
            }
        }
        elseif ([string]$teardownJournal['status'] -cne 'Completed') {
            throw "The teardown lock of run $RunId is gone while its deletion was unfinished; the owner resolves it."
        }
        if (-not $PSCmdlet.ShouldProcess($runRoot, "finish the journaled teardown of run $RunId")) {
            Write-Host 'Recovery WhatIf PASS: no save, lock, or state changed.'
            return
        }
        $completed = [string]$teardownJournal['status'] -ceq 'Completed'
        if (-not $completed) { $fixtureMutated = $true }
        Complete-KbpTeardown $teardownJournal -VerifyOnly:$completed
        $fixtureVerified = $true
        $fixtureSettled = $true
        Write-Host "Recovery PASS: the teardown of $RunId is complete and verified; lock released."
        return
    }
    $existing = Get-KbpTransaction
    if ($null -eq $existing) { throw "No transaction record found for run $RunId." }
    if ($existing.runId -cne $RunId) { throw "Transaction belongs to $($existing.runId), not $RunId." }
    $drift = @(Get-KbpRecordField $existing 'protectedSaveDrift' | Where-Object { $_ })
    if ($drift.Count -ne 0) { throw "Run $RunId observed protected-save changes ($($drift -join ', ')); its lock and reservation stay for the owner." }
    if ($null -ne (Get-KbpRecordField $existing 'reappeared')) { throw "Run $RunId recorded a deleted fixture file back; its lock and reservation stay for the owner." }
    # Every recovery path compares the journaled save folder itself.
    Assert-KbpJournaledSaveRoot (ConvertTo-KbpOrderedRecord $existing)
    # A rolled-back run is only verified: every published file absent (one
    # that is back is recorded and kept), then its inventory.
    $assertRolledBackAbsent = {
        foreach ($owned in @($existing.publishedPaths)) {
            if ($owned -and (Test-Path -LiteralPath $owned)) {
                $existing | Add-Member -NotePropertyName reappeared -NotePropertyValue ([string]$owned) -Force
                Write-KbpJsonAtomic $transactionPath $existing
                throw "A fixture file the rollback of run $RunId deleted is back: $owned; the lock and reservation stay for the owner."
            }
        }
    }
    if (-not (Test-Path -LiteralPath $lockPath)) {
        # A completed or rolled-back run whose lock is already gone: only the
        # retirement of its own reservation remains (taken over above).
        if (@('Completed', 'RolledBack') -ccontains [string]$existing.status -and $null -ne $fixtureLease -and $recoverToken) {
            if (-not $PSCmdlet.ShouldProcess($runRoot, "retire the reservation of finished run $RunId")) { Write-Host 'Recovery WhatIf PASS.'; return }
            if ([string]$existing.status -ceq 'RolledBack') { & $assertRolledBackAbsent }
            else { Assert-KbpSealedPair $existing }
            # Retired only with the run's protected saves verified against its journaled inventory.
            Confirm-KbpJournaledInventory (ConvertTo-KbpOrderedRecord $existing) $transactionPath @([string]$existing.baselineName, [string]$existing.workingName)
            $fixtureVerified = $true
            $fixtureSettled = $true
            Write-Host "Recovery PASS: finished run $RunId; its reservation is retired."
            return
        }
        if (@('Completed', 'RolledBack') -ccontains [string]$existing.status -and $null -ne (Get-KbpRecordField $existing 'reservationReleasedAtUtc')) {
            throw "Run $RunId is finished ($($existing.status)) and its reservation is retired; nothing to recover."
        }
        throw "No fixture lock exists; nothing to recover at $StateRoot."
    }
    $lock = Read-KbpJson $lockPath
    # The lock must belong to THIS transaction's run and carry its token:
    # a foreign or ambiguous lock is preserved, never released.
    if ([string](Get-KbpRecordField $lock 'runId') -cne [string](Get-KbpRecordField $existing 'runId') -or
        [string](Get-KbpRecordField $lock 'token') -cne [string](Get-KbpRecordField $existing 'token')) {
        throw "Fixture lock does not match the transaction record (lock run $($lock.runId) vs transaction run $($existing.runId)); refusing to release a foreign lock."
    }
    if (-not $PSCmdlet.ShouldProcess($runRoot,
        "roll back owned partial artifacts of interrupted run $RunId")) {
        Write-Host "Recovery WhatIf PASS: would roll back run $RunId; no artifact, record, or lock changed."
        return
    }
    if ($null -eq (Get-KbpRecordField $existing 'protectedInventory')) {
        throw "Run $RunId journaled no protected-save inventory; its lock is kept for the owner."
    }
    if (-not $leaseAdopted -and $null -ne $fixtureLease) {
        # A fresh reservation for a journal that names none (or a retired
        # one) is bound to it in one atomic write before any rollback step:
        # an interrupted recovery from here on keeps it for the next.
        $existing | Add-Member -NotePropertyName reservationToken -NotePropertyValue ([string]$fixtureLease.token) -Force
        [void]$existing.PSObject.Properties.Remove('reservationReleasedAtUtc')
        Write-KbpJsonAtomic $transactionPath $existing
        $leaseAdopted = $true
        $fixtureJournalPath = $transactionPath
    }
    if ([string]$existing.status -ceq 'RolledBack') { & $assertRolledBackAbsent }
    elseif ([string]$existing.status -ceq 'Completed') { Assert-KbpSealedPair $existing }
    else {
        Assert-KbpFixtureLease "recovery of $($existing.status); before rollback"
        $fixtureMutated = $true
        Invoke-KbpOwnedRollback $existing
    }
    # The protected saves are verified against the inventory the run journaled
    # (required) before its lock goes.
    Confirm-KbpJournaledInventory (ConvertTo-KbpOrderedRecord (Read-KbpJson $transactionPath)) $transactionPath @([string]$existing.baselineName, [string]$existing.workingName)
    Assert-KbpFixtureLease "recovery of $($existing.status); before lock removal"
    Remove-KbpOwnedLock $lockPath $existing.runId $existing.token
    $fixtureVerified = $true
    $fixtureSettled = $true
    Write-Host "Recovery PASS: rolled back owned partial artifacts of $RunId; lock released."
    return
}

if ($Teardown) {
    if ([string]::IsNullOrWhiteSpace($ManifestPath)) {
        $candidates = @(Get-ChildItem -LiteralPath $ArchiveRoot -Filter 'fixture-manifest.json' -File -Recurse -ErrorAction SilentlyContinue)
        if ($candidates.Count -ne 1) {
            throw "Expected exactly one fixture manifest under $ArchiveRoot; found $($candidates.Count). Pass -ManifestPath explicitly."
        }
        $ManifestPath = $candidates[0].FullName
    }
    if (-not (Test-Path -LiteralPath $ManifestPath -PathType Leaf)) {
        throw "Fixture manifest is missing: $ManifestPath"
    }
    Assert-KbpFixturePreconditions
    $manifest = Read-KbpJson $ManifestPath
        if ($manifest.schemaVersion -ne 1 -or
            -not $manifest.baseline.fileName -or -not $manifest.baseline.sha256 -or
            -not $manifest.working.fileName) {
            throw 'Fixture manifest is not valid; refusing teardown.'
        }
        if ([string]::IsNullOrWhiteSpace([string]$manifest.gameId)) {
            throw 'Manifest lacks the stable campaign identity required for teardown provenance.'
        }
        $baselinePath = Join-Path $SaveRoot $manifest.baseline.fileName
        $workingPath = Join-Path $SaveRoot $manifest.working.fileName
        # Validate EVERYTHING (canonical containment, exact leaf filename,
        # role contract, mandatory campaign identity, sealed baseline hash)
        # before deleting anything: a partial teardown must never happen, and
        # an escaped/absolute/foreign manifest path is refused whole-set.
        foreach ($fixture in @(
                @{ Path = $baselinePath; Role = 'BASELINE'; Hash = [string]$manifest.baseline.sha256 },
                @{ Path = $workingPath; Role = 'WORKING'; Hash = $null })) {
            if ([string]::IsNullOrWhiteSpace($fixture.Hash)) { $fixture.Hash = $null }
            Assert-KbpOwnedArtifactPath -Path $fixture.Path -Role $fixture.Role `
                -GameId ([string]$manifest.gameId)
            if ($null -ne $fixture.Hash) {
                $actual = Get-KbpSha256 $fixture.Path
                if ($actual -cne $fixture.Hash) {
                    throw "Sealed baseline hash drifted: $($fixture.Path)"
                }
            }
        }
        if (-not $PSCmdlet.ShouldProcess("$baselinePath; $workingPath",
            'Remove the manifest-owned disposable fixture pair')) {
            Write-Host 'Fixture teardown WhatIf PASS; no save, lock, or state changed.'
            return
        }
        # Test-only: a confirmation that takes its time (the manifest may change meanwhile).
        Invoke-KbpTestPause 'teardown-confirmation'
        if (Test-Path -LiteralPath $teardownPath) {
            throw "A teardown journal already exists for run ${RunId}: $teardownPath (-Recover -RunId $RunId finishes an unfinished one; a new teardown needs a fresh -RunId)."
        }
        # The mutation gate is behind us: take the lock now (never during a
        # dry run) and hold it across the deletion.
        New-Item -ItemType Directory -Path $StateRoot -Force | Out-Null
        $teardownToken = [Guid]::NewGuid().ToString('N')
        New-KbpOwnedLock $lockPath $RunId $teardownToken
        $fixtureLockTaken = $true
        $deleting = $false
        try {
            # Re-review (harness): rechecked while this lock is held (a
            # runtime entry re-checks this lock once it holds its own), before
            # anything is deleted.
            Assert-KbpFixturePreconditions
            # The manifest and both destinations are read and verified again
            # under the lock; any change refuses the whole deletion.
            $manifestNow = Read-KbpJson $ManifestPath
            if ((ConvertTo-Json $manifestNow -Depth 8 -Compress) -cne (ConvertTo-Json $manifest -Depth 8 -Compress)) {
                throw 'The fixture manifest changed before the teardown held its lock; nothing was deleted.'
            }
            foreach ($fixture in @(
                    @{ Path = $baselinePath; Role = 'BASELINE'; Hash = [string]$manifest.baseline.sha256 },
                    @{ Path = $workingPath; Role = 'WORKING'; Hash = $null })) {
                Assert-KbpOwnedArtifactPath -Path $fixture.Path -Role $fixture.Role -GameId ([string]$manifest.gameId)
                if (-not [string]::IsNullOrWhiteSpace($fixture.Hash) -and (Get-KbpSha256 $fixture.Path) -cne $fixture.Hash) {
                    throw "Sealed baseline hash drifted: $($fixture.Path)"
                }
            }
            # The teardown's ownership, consented pair and protected-save
            # inventory (taken under the lock) are journaled before the first
            # deletion; -Recover finishes an interrupted teardown from it.
            $teardownJournal = [ordered]@{
                schemaVersion = 1; kind = 'teardown'; runId = $RunId; token = $teardownToken
                reservationToken = $(if ($null -ne $fixtureLease) { [string]$fixtureLease.token } else { $null })
                manifestPath = [IO.Path]::GetFullPath($ManifestPath); manifestSha256 = (Get-KbpSha256 $ManifestPath)
                gameId = [string]$manifest.gameId
                saveRoot = [IO.Path]::GetFullPath($SaveRoot).TrimEnd('\'); saveRootIdentity = (Get-KbpDirectoryIdentity $SaveRoot)
                baselinePath = [IO.Path]::GetFullPath($baselinePath); baselineSha256 = [string]$manifest.baseline.sha256
                workingPath = [IO.Path]::GetFullPath($workingPath)
                protectedInventory = (Get-KbpProtectedSaveMap @([string]$manifest.baseline.fileName, [string]$manifest.working.fileName))
                status = 'Deleting'; deleted = @(); createdAtUtc = [DateTime]::UtcNow.ToString('o')
            }
            Assert-KbpFixtureLease 'teardown; before journaling the deletion'
            New-Item -ItemType Directory -Path $runRoot -Force | Out-Null
            Write-KbpJsonAtomic $teardownPath $teardownJournal
            $fixtureJournalPath = $teardownPath
            $fixtureMutated = $true
            $deleting = $true
            Complete-KbpTeardown $teardownJournal
        }
        finally {
            # A refusal before the journal releases the lock; an interrupted
            # deletion keeps it (and the journal) for -Recover.
            if (-not $deleting) { Remove-KbpOwnedLock $lockPath $RunId $teardownToken; $fixtureSettled = $true }
        }
        $fixtureVerified = $true
        $fixtureSettled = $true
        Write-Host "Fixture teardown PASS: removed exactly the manifest-owned pair (both verified absent); $(@($teardownJournal.protectedInventory.Keys).Count) other save(s) byte-identical."
    return
}

# --- Bootstrap ---
if (Test-Path -LiteralPath $lockPath) {
    throw "A fixture lock exists: $lockPath. Another bootstrap/teardown is active, or an interrupted run awaits -Recover."
}
$interruptedTransactions = @()
if (Test-Path -LiteralPath $StateRoot -PathType Container) {
    $interruptedTransactions = @(Get-ChildItem -LiteralPath $StateRoot -Filter 'transaction.json' -File -Recurse -ErrorAction SilentlyContinue)
}
foreach ($interrupted in $interruptedTransactions) {
    $record = Read-KbpJson $interrupted.FullName
    # Completed and RolledBack runs are settled; anything else may still own
    # published artifacts and must be recovered explicitly.
    if ($record.status -cne 'Completed' -and $record.status -cne 'RolledBack') {
        throw "Unresolved fixture transaction '$($record.runId)' status=$($record.status). Recover it with -Recover -RunId '$($record.runId)' first."
    }
}
if (Test-Path -LiteralPath $runRoot) {
    # Review O1: an existing run directory is NEVER removed here - not even
    # for a RolledBack attempt. That removal used to happen before the
    # preconditions, the seed checks and the outer ShouldProcess decision,
    # so a refused retry destroyed the prior transaction and its evidence.
    # A previous attempt is kept as recovery history; a new attempt needs a
    # fresh RunId. This check mutates nothing.
    $prior = Get-KbpTransaction
    $priorStatus = if ($null -eq $prior) { 'no-transaction-record' } else { [string]$prior.status }
    throw ("Run paths already exist: $runRoot (status=$priorStatus). They are preserved as history; " +
        "use a fresh -RunId for a new attempt, or -Recover an interrupted one.")
}
if (-not (Test-Path -LiteralPath $SaveRoot -PathType Container)) {
    throw "The exact Kingmaker save root is unavailable: $SaveRoot"
}
Assert-KbpFixturePreconditions

$automationFiles = @(Get-ChildItem -LiteralPath $SaveRoot -Filter ('*' + $fixturePrefix + '*') -File |
    Where-Object { $_.Name -notmatch ('^Manual_[0-9]+_' + $seedLabel + '\.zks$') })
if ($automationFiles.Count -ne 0) {
    throw ("Existing $fixturePrefix artifact(s) present: " +
        (($automationFiles | Select-Object -ExpandProperty Name) -join ', ') +
        ". Tear down explicitly first.")
}
$seedFiles = @(Get-ChildItem -LiteralPath $SaveRoot -Filter ('*_' + $seedLabel + '.zks') -File)
if ($seedFiles.Count -ne 1) {
    throw "Expected exactly one $seedLabel save; found $($seedFiles.Count). Create one disposable campaign save named exactly $seedLabel, then rerun."
}
$seed = $seedFiles[0]
if ($seed.Name -notmatch ('^Manual_[0-9]+_' + $seedLabel + '\.zks$')) {
    throw "Seed file name is not the exact in-game shape: $($seed.Name)"
}
$seedHeader = Read-KbpSaveHeader -Path $seed.FullName
if ([string]$seedHeader.Name -cne $seedLabel) {
    throw "Seed header Name is not exactly ${seedLabel}: $($seedHeader.Name)"
}
# Every seed field the journal records is validated before anything is locked.
$seedGameId = [string](Get-KbpRecordField $seedHeader 'GameId')
$seedGameName = [string](Get-KbpRecordField $seedHeader 'GameName')
if ([string]::IsNullOrWhiteSpace($seedGameId) -or [string]::IsNullOrWhiteSpace($seedGameName)) {
    throw "Seed header lacks the campaign identity (GameId, GameName) the fixture journal records."
}

$allSaves = @(Get-ChildItem -LiteralPath $SaveRoot -Filter '*.zks' -File)
$maxIndex = 0
foreach ($file in $allSaves) {
    if ($file.Name -match '^Manual_([0-9]+)_') {
        $index = [int]$Matches[1]
        if ($index -gt $maxIndex) { $maxIndex = $index }
    }
}
$baselineName = 'Manual_' + ($maxIndex + 1) + '_' + $baselineLabel + '.zks'
$workingName = 'Manual_' + ($maxIndex + 2) + '_' + $workingLabel + '.zks'
$baselinePath = Join-Path $SaveRoot $baselineName
$workingPath = Join-Path $SaveRoot $workingName
if ((Test-Path -LiteralPath $baselinePath) -or (Test-Path -LiteralPath $workingPath)) {
    throw 'A computed fixture destination already exists; refusing.'
}
$protectedBefore = @{}
foreach ($file in $allSaves) { $protectedBefore[$file.Name] = Get-KbpSha256 $file.FullName }

if (-not $PSCmdlet.ShouldProcess($SaveRoot,
    "create the disposable fixture pair $baselineName and $workingName from the seed")) {
    Write-Host "Fixture bootstrap WhatIf PASS: would seal $baselineName and $workingName from $($seed.Name)."
    return
}

$token = [Guid]::NewGuid().ToString('N')
New-Item -ItemType Directory -Path $StateRoot -Force | Out-Null
$script:rollbackSucceeded = $false
$script:failAfterJournal = $FailAfterJournal
# Everything fallible about the journal is settled before the lock is taken.
$saveRootIdentity = Get-KbpDirectoryIdentity $SaveRoot
New-KbpOwnedLock $lockPath $RunId $token
$fixtureLockTaken = $true
$transaction = [ordered]@{
    schemaVersion = 1; runId = $RunId; token = $token
    reservationToken = $(if ($null -ne $fixtureLease) { [string]$fixtureLease.token } else { $null })
    protectedInventory = $protectedBefore
    status = 'Staging'; createdAtUtc = [DateTime]::UtcNow.ToString('o')
    saveRoot = $SaveRoot; saveRootIdentity = $saveRootIdentity; seedPath = $seed.FullName
    gameId = $seedGameId; gameName = $seedGameName
    baselineName = $baselineName; workingName = $workingName
    publishedPaths = @(); stagingRoot = $stagingRoot; archiveRoot = $ArchiveRoot
}
try {
    New-Item -ItemType Directory -Path $stagingRoot | Out-Null
    New-Item -ItemType Directory -Path $ArchiveRoot | Out-Null
    Write-KbpJsonAtomic $transactionPath $transaction
    $fixtureJournalPath = $transactionPath

    $stagedBaseline = Join-Path $stagingRoot $baselineName
    $stagedWorking = Join-Path $stagingRoot $workingName
    $seedHash = Get-KbpSha256 $seed.FullName
    Copy-KbpSaveWithHeaderName -SourcePath $seed.FullName -DestinationPath $stagedBaseline -NewName $baselineLabel
    Copy-KbpSaveWithHeaderName -SourcePath $seed.FullName -DestinationPath $stagedWorking -NewName $workingLabel
    foreach ($staged in @(
            @{ Path = $stagedBaseline; Expected = $baselineLabel },
            @{ Path = $stagedWorking; Expected = $workingLabel })) {
        $header = Read-KbpSaveHeader -Path $staged.Path
        if ([string]$header.Name -cne $staged.Expected -or
            [string]$header.GameName -cne [string]$seedHeader.GameName -or
            [string]$header.GameId -cne [string]$seedHeader.GameId) {
            throw "Staged fixture failed descriptor verification: $(Split-Path -Leaf $staged.Path)"
        }
    }
    $transaction.status = 'Staged'
    Write-KbpJsonAtomic $transactionPath $transaction
    if ($FailRollback) {
        Set-Content -LiteralPath (Join-Path $stagingRoot 'foreign-rollback-blocker.txt') `
            -Value 'not ours'
    }
    if ($FailAfterStage -ceq 'Staged') { throw "Injected failure after stage Staged." }

    $seedBackup = Join-Path $ArchiveRoot $seed.Name
    $baselineBackup = Join-Path $ArchiveRoot $baselineName
    if ((Test-Path -LiteralPath $seedBackup) -or (Test-Path -LiteralPath $baselineBackup)) {
        throw 'Archive destination already exists; refusing to overwrite preserved provenance.'
    }
    Copy-Item -LiteralPath $seed.FullName -Destination $seedBackup
    Copy-Item -LiteralPath $stagedBaseline -Destination $baselineBackup
    $transaction.status = 'Archived'
    Write-KbpJsonAtomic $transactionPath $transaction
    if ($FailAfterStage -ceq 'Archived') { throw "Injected failure after stage Archived." }

    $manifest = [ordered]@{
        schemaVersion = 1
        runId = $RunId
        createdAtUtc = [DateTime]::UtcNow.ToString('o')
        seed = @{ fileName = $seed.Name; sha256 = $seedHash }
        baseline = @{ fileName = $baselineName; sha256 = (Get-KbpSha256 $stagedBaseline) }
        working = @{ fileName = $workingName; sha256 = (Get-KbpSha256 $stagedWorking) }
        seedBackupSha256 = (Get-KbpSha256 $seedBackup)
        baselineBackupSha256 = (Get-KbpSha256 $baselineBackup)
        gameName = [string]$seedHeader.GameName
        gameId = [string]$seedHeader.GameId
    }
    if ([string]::IsNullOrWhiteSpace([string]$manifest.gameId)) {
        throw 'Manifest lacks the stable campaign identity required for teardown provenance.'
    }
    $manifestPath = Join-Path $ArchiveRoot 'fixture-manifest.json'
    if (Test-Path -LiteralPath $manifestPath) {
        throw 'A fixture manifest already exists for this archive; refusing to overwrite.'
    }
    Write-KbpJsonAtomic $manifestPath $manifest
    $transaction.status = 'ManifestWritten'
    $transaction.manifestPath = $manifestPath
    # The sealed identities decide later ownership of the published files.
    $transaction.sealedSha256 = [ordered]@{ baseline = [string]$manifest.baseline.sha256; working = [string]$manifest.working.sha256 }
    Write-KbpJsonAtomic $transactionPath $transaction
    if ($FailAfterStage -ceq 'ManifestWritten') { throw "Injected failure after stage ManifestWritten." }

    # Real running-game, deployment-lock and other-lab lease recheck
    # immediately before touching SaveRoot (final review C8).
    Assert-KbpFixturePreconditions
    # Write-ahead ownership journal: each destination is recorded BEFORE its
    # move, so an interruption at any point leaves the published file
    # represented in the recovery record. Recovery validates identity before
    # removing anything, so a bystander at the same pathname is refused.
    Assert-KbpFixtureLease 'bootstrap; before publishing the baseline'
    $fixtureMutated = $true
    Publish-KbpStagedFixture -StagedPath $stagedBaseline -DestinationPath $baselinePath
    if ($FailAfterMove -ceq 'baseline') { throw "Injected failure after publishing baseline." }
    Invoke-KbpTestPause 'bootstrap-published-baseline'
    Assert-KbpFixtureLease 'bootstrap; baseline published, working not yet'
    Publish-KbpStagedFixture -StagedPath $stagedWorking -DestinationPath $workingPath
    if ($FailAfterMove -ceq 'working') { throw "Injected failure after publishing working." }
    $transaction.status = 'Published'
    Write-KbpJsonAtomic $transactionPath $transaction
    if ($FailAfterStage -ceq 'Published') { throw "Injected failure after stage Published." }

    # The save folder is enumerated again: a changed, removed or added
    # protected save is drift, journaled before the failure.
    $protectedChanges = Compare-KbpProtectedSaveMap $protectedBefore (Get-KbpProtectedSaveMap @($baselineName, $workingName))
    if ($protectedChanges.Count -ne 0) {
        $transaction.protectedSaveDrift = $protectedChanges
        Write-KbpJsonAtomic $transactionPath $transaction
        throw "A protected save changed during bootstrap: $($protectedChanges -join ', ')"
    }
    if ((Test-Path -LiteralPath $stagedBaseline) -or (Test-Path -LiteralPath $stagedWorking)) {
        throw 'Staging residue after publication; rolling back.'
    }
    # Both published files together, at the journaled folder, with their sealed bytes.
    Assert-KbpJournaledSaveRoot $transaction
    if (-not (Test-Path -LiteralPath $baselinePath -PathType Leaf) -or -not (Test-Path -LiteralPath $workingPath -PathType Leaf) -or
        (Get-KbpSha256 $baselinePath) -cne [string]$manifest.baseline.sha256 -or (Get-KbpSha256 $workingPath) -cne [string]$manifest.working.sha256) {
        throw 'The published fixture pair is not complete at the journaled save folder; rolling back.'
    }
    $transaction.status = 'Completed'
    $transaction.completedAtUtc = [DateTime]::UtcNow.ToString('o')
    $transaction.inventoryVerifiedAtUtc = $transaction.completedAtUtc
    $transaction.inventoryVerifiedSha256 = Get-KbpInventoryDigest $protectedBefore
    Write-KbpJsonAtomic $transactionPath $transaction
    $script:rollbackSucceeded = $true
}
catch {
    # Roll back owned state; the ORIGINAL failure always repropagates so a
    # failed bootstrap is never reported as success. If the rollback itself
    # fails, the lock STAYS so -Recover can finish it with the transaction's
    # verified ownership; never release another operation's lock and never
    # claim successful restoration. Ownership is checked afresh first: a lost
    # reservation never rolls back under another holder, and the original
    # failure is kept with it.
    $bootstrapFailure = $_
    try { Assert-KbpFixtureLease 'bootstrap failed; before rollback' }
    catch { throw "$($bootstrapFailure.Exception.Message) | $($_.Exception.Message)" }
    try {
        Invoke-KbpOwnedRollback $transaction
        $script:rollbackSucceeded = $true
    }
    catch {
        throw
    }
    # The protected saves are verified apart from the artifact rollback (a
    # comparison that cannot be made stays incomplete in the journal).
    if ($fixtureMutated -and -not $transaction.Contains('protectedSaveDrift')) {
        try { Confirm-KbpJournaledInventory $transaction $transactionPath @($baselineName, $workingName) }
        catch {
            if (-not $transaction.Contains('protectedSaveDrift')) {
                $transaction.inventoryVerification = 'incomplete: ' + $_.Exception.Message
                Write-KbpJsonAtomic $transactionPath $transaction
            }
            throw "$($bootstrapFailure.Exception.Message) | $($_.Exception.Message)"
        }
    }
    throw $bootstrapFailure
}
finally {
    # Release the lock only on success or completed rollback, and only after
    # verifying it still belongs to this run.
    # Only the exact lock this bootstrap took (its own token) is removed; a
    # mismatch or a failed removal keeps both guards and fails the run.
    # After a save-folder change, only with the protected saves verified.
    if (($script:rollbackSucceeded -or $transaction.status -ceq 'Completed') -and -not $transaction.Contains('protectedSaveDrift') -and
        (-not $fixtureMutated -or (Test-KbpInventoryVerified $transaction)) -and
        (Test-Path -LiteralPath $lockPath)) {
        # Test-only: hold here (a test replaces the lock meanwhile).
        Invoke-KbpTestPause 'bootstrap-lock-release'
        Remove-KbpOwnedLock $lockPath $RunId $token
        $fixtureSettled = $true
    }
}

$fixtureVerified = $true
Write-Host "Fixture bootstrap PASS:"
Write-Host "  baseline $baselineName sha256=$($manifest.baseline.sha256) (sealed; offline copy archived)"
Write-Host "  working  $workingName sha256=$($manifest.working.sha256) (only mutable fixture)"
Write-Host "  seed     $($seed.Name) untouched; $($allSaves.Count) pre-existing save(s) byte-identical"
Write-Host "  archive  $ArchiveRoot"
}
finally {
    if ($null -ne $fixtureLease) {
        $ownLock = $false
        if (Test-Path -LiteralPath $lockPath) { try { $ownLock = [string](Read-KbpJson $lockPath).runId -ceq $RunId } catch { $ownLock = $true } }
        # Released when this invocation settled what it held (its own lock
        # removed after a verified rollback, teardown or recovery, with no
        # lock of the run left), or - for a fresh reservation that took no
        # fixture lock - when it stopped before any save-folder change. An
        # adopted reservation, or a lock this invocation could not remove,
        # keeps it for the owner.
        $release = if ($leaseAdopted -or $fixtureLockTaken) { $fixtureSettled -and -not $ownLock } else { -not $fixtureMutated }
        if ($release) {
            # A reservation this invocation bound to a journal is retired through
            # it (the journal must read and name it); an unbound claim is
            # released directly.
            if ($null -ne $fixtureJournalPath) {
                Complete-KbpRunReservation -StateRoot $StateRoot -RunId $RunId -Token $fixtureLease.token -Targets $fixtureTargets -JournalPath $fixtureJournalPath
            }
            else {
                Exit-KbpNativeReservation -RunId $RunId -Token $fixtureLease.token -StateRoot $StateRoot -Targets $fixtureTargets `
                    -IncidentDirectory $(if (Test-Path -LiteralPath $runRoot) { $runRoot } else { $null })
            }
        }
        else {
            Write-Warning "Kingmaker native-test reservation kept for the owner: fixture run $RunId is unresolved (docs/VALIDATION-POLICY.md)."
            if ($fixtureVerified) { throw "Fixture run $RunId reported success but its fixture lock remains; its reservation stays for the owner." }
        }
    }
}
