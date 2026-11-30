[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
    # Recover the original Mods under the held lock after an isolated display mismatch.
    [switch]$RestoreModsOnly,
    # The launcher compares the protected saves itself (before calling this).
    [switch]$SkipProtectedSaveComparison,
    # Focused re-review: for a comparison that can never be made (its
    # baseline or a save cannot be read), this records it as an unverifiable
    # change - so no later run or fixture change starts until the owner has
    # reviewed it - then restores the Mods folder and releases the lock.
    [switch]$CloseUnverifiableComparison,
    # Test seams: the lab's own roots unless a test names others.
    [string]$StateRoot,
    [string]$EvidenceRoot,
    # The Kingmaker native-test reservation the public launcher holds for this
    # run (it keeps and releases it); standalone recovery takes its own.
    [ValidatePattern('^([0-9a-f]{32})?$')][string]$ReservationToken,
    # Borrowed only: the launcher's own receipt decisions (sidecar file name
    # -> SHA-256 of the bytes it holds, or '' when it holds none). A sidecar
    # whose bytes differ (one it rejected, replaced, or one that appeared) is
    # preserved and the recovery admits nothing.
    [hashtable]$CallerReceipts)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
if ([string]::IsNullOrEmpty($StateRoot)) { $StateRoot = $script:KbpRuntimeStateRoot }
if ([string]::IsNullOrEmpty($EvidenceRoot)) { $EvidenceRoot = $script:KbpRuntimeEvidenceRoot }

$statePath = Join-Path $StateRoot ('transactions\' + $RunId + '\transaction.json')
if (-not (Test-Path -LiteralPath $statePath -PathType Leaf)) { throw "Runtime transaction state is missing: $statePath" }
$baselinePath = Join-Path (Split-Path -Parent $statePath) 'protected-saves-before.json'
if (-not $PSCmdlet.ShouldProcess($RunId, 'restore and hash-verify the exact pre-run Mods state')) { return }

function Get-KbpRecordValue($Record, [string]$Name) {
    if ($null -eq $Record -or $null -eq $Record.PSObject.Properties[$Name]) { return $null }
    return $Record.$Name
}

# The run's journal, validated: schema, run, a phase this lab writes, a
# well-formed reservation token, a verified Restored journal, and a retirement
# marker only as a time on a verified Restored journal with its token.
function Get-KbpRecoveryJournal {
    $journal = Read-KbpJson $statePath
    $status = [string](Get-KbpRecordValue $journal 'status')
    if ($journal.schemaVersion -isnot [int] -or [int]$journal.schemaVersion -ne 1 -or [string]$journal.runId -cne $RunId -or
        @('Preparing', 'Prepared', 'OriginalMoved', 'Active', 'RestorationFailed', 'RecoveringMods', 'ModsRestoredPendingDisplay', 'Restored') -cnotcontains $status) {
        throw "Runtime transaction state identity is invalid; recovery admits nothing: $statePath"
    }
    $hasToken = $null -ne $journal.PSObject.Properties['reservationToken']
    if ($hasToken -and (Get-KbpStateReservationToken $journal) -cnotmatch '^[0-9a-f]{32}$') { throw "Run $RunId's journaled reservation token is invalid; recovery admits nothing." }
    $verified = Test-KbpTrue (Get-KbpRecordValue $journal 'restorationVerified')
    if ($status -ceq 'Restored' -and -not $verified) { throw "Run $RunId is marked Restored without verification; recovery admits nothing." }
    if ($null -ne $journal.PSObject.Properties['reservationReleasedAtUtc'] -and
        (-not (Test-KbpRecordTime $journal.reservationReleasedAtUtc) -or $status -cne 'Restored' -or -not $hasToken)) {
        throw "Run $RunId's journal records a reservation retirement inconsistently; recovery admits nothing."
    }
    return $journal
}

# Recovery in protocol order (docs/NATIVE-RESERVATION.md):
# 1. The reservation, chosen from the journal's token and retirement marker
#    only: the launcher's for exactly this run and process (-ReservationToken,
#    an in-process helper); or the journaled one, continued only by a separate
#    process after its writer exited (re-registered to this process); or, for
#    a run whose retirement is journaled or a transaction recorded before this
#    lab took part, a free one taken now (Fresh), bound to the journal before
#    any work that could need continuing. Anything else refuses.
# 2. This lab's per-run restore mutex (below).
# 3. Only then, under both guards, the admission (Get-KbpLocalRecoveryAdmission).
# The destinations a journal names: the per-run folders, the run's evidence
# and violation folders, and each recorded transaction path (each a value of
# its own kind: the lock inside this state root; Mods; this run's
# Mods.original and Mods.staged; this run's staging folder). Used for the
# claim and rebuilt from the reread journal under both guards.
function Get-KbpJournalTargets($Journal) {
    $directory = Split-Path -Parent $statePath
    return @($StateRoot, $directory, (Join-Path $StateRoot 'protected-save-violations'), $EvidenceRoot, (Join-Path $EvidenceRoot $RunId),
        [string](Get-KbpRecordValue $Journal 'modsPath'), [string](Get-KbpRecordValue $Journal 'originalBackup'),
        [string](Get-KbpRecordValue $Journal 'stagedQuarantine'), [string](Get-KbpRecordValue $Journal 'stagingRunRoot'),
        [string](Get-KbpRecordValue $Journal 'lockPath'), [string](Get-KbpRecordValue $Journal 'gameRoot')) | Where-Object { -not [string]::IsNullOrEmpty($_) }
}

# The installation a reservation without its own record of one is bound to:
# the configured game folder for the lab's state root; otherwise the state
# root's sibling game folder.
function Get-KbpDerivedInstallation {
    $stateFull = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    if ($stateFull -ieq [IO.Path]::GetFullPath($script:KbpRuntimeStateRoot).TrimEnd('\')) { return Get-KbpConfiguredGamePath }
    return Join-Path (Split-Path -Parent $stateFull) 'game'
}

function Enter-KbpLocalRecoveryLease {
    # A retirement journaled as pending whose record is already gone is
    # completed first (Repair-KbpRetirementJournal).
    Repair-KbpRetirementJournal $statePath $StateRoot $RunId @((Join-Path $EvidenceRoot $RunId))
    $journal = Get-KbpRecoveryJournal
    $directory = Split-Path -Parent $statePath
    $journaled = Get-KbpStateReservationToken $journal
    $released = $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']
    $targets = Get-KbpJournalTargets $journal
    $lease = [pscustomobject]@{ Token = $null; Own = $true; Fresh = $false; Released = $released; Targets = $targets }
    if (-not [string]::IsNullOrEmpty($ReservationToken)) {
        if ($journaled -cne $ReservationToken) { throw "Run $RunId's journal does not name the launcher's reservation; nothing was changed." }
        Assert-KbpNativeReservation -RunId $RunId -Token $ReservationToken -StateRoot $StateRoot -Targets $targets -IncidentDirectory $directory -Progress 'launcher restoration'
        $lease.Token = $ReservationToken; $lease.Own = $false
        return $lease
    }
    if ($null -ne $journaled -and -not $released) {
        Resume-KbpNativeReservation -RunId $RunId -Token $journaled -StateRoot $StateRoot -Targets $targets -IncidentDirectory $directory
        $lease.Token = $journaled
        return $lease
    }
    $fresh = Enter-KbpNativeReservation -RunId $RunId -Purpose 'restore-local' -StateRoot $StateRoot -Targets $targets -Installation (Get-KbpDerivedInstallation)
    $lease.Token = [string]$fresh.token; $lease.Fresh = $true
    return $lease
}

# Under the reservation and the run mutex, from the journal, sidecars, actual
# destinations and local lock as they are now (the destinations returned are
# rebuilt from this read and checked against the private boundary): the
# journal still names this reservation (or still has none, or a journaled
# retirement, for a fresh one); every transaction path has a value of its own
# kind; every sidecar names this run; a game registry snapshot names the
# game's key and, for a Restored run, is the exact receipt its obligation
# names; a private test reservation never restores a registry key. Shared
# writes are authorized while the run holds its own lock; for a Restored run
# only that outstanding registry receipt, and never once its retirement is
# journaled.
function Get-KbpLocalRecoveryAdmission {
    Invoke-KbpTestPause 'recovery-claimed'
    $journal = Get-KbpRecoveryJournal
    $status = [string]$journal.status
    $journaled = Get-KbpStateReservationToken $journal
    $released = $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']
    if ((-not $recoveryLease.Fresh -and $journaled -cne $recoveryLease.Token) -or
        ($recoveryLease.Fresh -and ($released -ne $recoveryLease.Released -or ($null -ne $journaled -and -not $released)))) {
        throw "Run $RunId's journal changed its reservation before recovery was admitted; nothing was changed."
    }
    $directory = Split-Path -Parent $statePath
    # Only absolute, normalized destinations are admitted (a relative one would
    # resolve differently for .NET and PowerShell); the admitted values are the
    # ones used from here on.
    $value = { param([string]$Name) $v = Get-KbpRecordValue $journal $Name
        if ($v -is [string] -and -not [string]::IsNullOrWhiteSpace($v) -and [IO.Path]::IsPathRooted($v) -and $v -match '^[A-Za-z]:\\' -and
            [IO.Path]::GetFullPath($v).TrimEnd('\') -ieq $v.TrimEnd('\')) { [IO.Path]::GetFullPath($v).TrimEnd('\') } else { $null } }
    $stateFull = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    $lockValue = & $value 'lockPath'; $modsValue = & $value 'modsPath'; $originalValue = & $value 'originalBackup'
    $stagedValue = & $value 'stagedQuarantine'; $stagingValue = & $value 'stagingRunRoot'
    $kinds = [ordered]@{
        token = (Get-KbpRecordValue $journal 'token') -is [string] -and -not [string]::IsNullOrEmpty([string](Get-KbpRecordValue $journal 'token'))
        lockPath = $null -ne $lockValue -and (Split-Path -Parent $lockValue) -ieq $stateFull -and $lockValue -like '*.lock'
        modsPath = $null -ne $modsValue -and (Split-Path -Leaf $modsValue) -ceq 'Mods'
        originalExisted = (Get-KbpRecordValue $journal 'originalExisted') -is [bool]
        originalBackup = $null -ne $originalValue -and (Split-Path -Leaf $originalValue) -ceq 'Mods.original' -and (Split-Path -Leaf (Split-Path -Parent $originalValue)) -ceq $RunId
        stagedQuarantine = $null -ne $stagedValue -and $null -ne $originalValue -and (Split-Path -Leaf $stagedValue) -ceq 'Mods.staged' -and (Split-Path -Parent $stagedValue) -ieq (Split-Path -Parent $originalValue)
        stagingRunRoot = $null -ne $stagingValue -and (Split-Path -Leaf $stagingValue) -ceq $RunId }
    foreach ($field in @($kinds.Keys)) {
        if (-not $kinds[$field]) { throw "Runtime transaction state identity is invalid (no valid $field); recovery admits nothing." }
    }
    # The run's evidence root is the one its journal names: a journal
    # recorded before it was journaled uses the caller's; a present but
    # invalid (relative or malformed) value refuses.
    $journalEvidence = & $value 'evidenceRoot'
    if ($null -eq $journalEvidence -and $null -ne $journal.PSObject.Properties['evidenceRoot']) {
        throw "Run $RunId's journal names an invalid evidence root ($($journal.evidenceRoot)); recovery admits nothing."
    }
    if ($null -ne $journalEvidence -and $journalEvidence -ine [IO.Path]::GetFullPath($EvidenceRoot).TrimEnd('\')) {
        throw "Run $RunId's journal names the evidence root $journalEvidence, not $EvidenceRoot; recovery admits nothing."
    }
    $admittedEvidence = if ($null -ne $journalEvidence) { $journalEvidence } else { [IO.Path]::GetFullPath($EvidenceRoot).TrimEnd('\') }
    # Each destination is bound to its installation and lab roots, and no two
    # roles alias: Mods in the recorded game folder (with its executable); the
    # staging and backup run folders in the lab's own staging and backup roots
    # (the production roots for the production state root; otherwise siblings
    # of the state root), distinct from each other and from the state root.
    $gameValue = & $value 'gameRoot'
    $stagingParent = Split-Path -Parent $stagingValue
    $backupRunValue = Split-Path -Parent $originalValue
    $backupParent = Split-Path -Parent $backupRunValue
    $labParent = Split-Path -Parent $stateFull
    $rootsBound = if ($stateFull -ieq [IO.Path]::GetFullPath($script:KbpRuntimeStateRoot).TrimEnd('\')) {
        $stagingParent -ieq [IO.Path]::GetFullPath($script:KbpRuntimeStagingRoot).TrimEnd('\') -and $backupParent -ieq [IO.Path]::GetFullPath($script:KbpRuntimeBackupRoot).TrimEnd('\')
    } else { (Split-Path -Parent $stagingParent) -ieq $labParent -and (Split-Path -Parent $backupParent) -ieq $labParent }
    $roles = @($stateFull, $stagingParent, $backupParent, $gameValue)
    $distinct = $null -ne $gameValue -and @($roles | Sort-Object -Unique).Count -eq 4 -and
        -not @(foreach ($first in $roles) { foreach ($second in $roles) { if ($first -ine $second -and $first.StartsWith($second + '\', [StringComparison]::OrdinalIgnoreCase)) { $first } } }).Count
    if (-not $rootsBound -or -not $distinct -or (Split-Path -Parent $modsValue) -ine $gameValue -or
        -not (Test-Path -LiteralPath (Join-Path $gameValue 'Kingmaker.exe') -PathType Leaf)) {
        throw "Runtime transaction destinations are not bound to their installation and lab roots, or alias each other; recovery admits nothing."
    }
    $targets = Get-KbpJournalTargets $journal
    $convention = Get-KbpRunReservationConvention $StateRoot $RunId $targets $directory
    # The installation is the one the reservation was admitted for (its record
    # names it, an explicitly selected deployment target included), else the
    # derived one; a journal naming another installation refuses.
    # Read only as this recovery's own verified reservation (a missing,
    # replaced or unreadable record is a loss, recorded as the run's incident).
    $record = Assert-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $targets -IncidentDirectory $directory `
        -Progress 'installation admission' -PassThru
    $recordInstallation = if ($null -ne $record -and $null -ne $record.PSObject.Properties['installation'] -and $record.installation -is [string]) { [IO.Path]::GetFullPath([string]$record.installation).TrimEnd('\') } else { $null }
    $journalInstallation = & $value 'admittedInstallation'
    if ($null -ne $journalInstallation -and $null -ne $recordInstallation -and $journalInstallation -ine $recordInstallation -and -not $recoveryLease.Fresh) {
        throw "Run $RunId's journal and its reservation name different installations; recovery admits nothing."
    }
    $bound = if ($null -ne $journalInstallation) { $journalInstallation } elseif ($null -ne $recordInstallation) { $recordInstallation } else { Get-KbpDerivedInstallation }
    if ($gameValue -ine [IO.Path]::GetFullPath($bound).TrimEnd('\')) {
        throw "Run $RunId's journal names the installation $gameValue, not the one its reservation was admitted for ($bound); recovery admits nothing."
    }
    foreach ($sidecar in @('display-registry.json', 'display-physical.json', 'protected-saves-before.json')) {
        $sidecarPath = Join-Path $directory $sidecar
        if (Test-Path -LiteralPath $sidecarPath -PathType Leaf) {
            $sidecarRun = $null
            try { $sidecarRun = [string](Get-KbpRecordValue (Read-KbpJson $sidecarPath) 'runId') } catch { $sidecarRun = $null }
            # An unreadable baseline stays the existing unverifiable-comparison case.
            if ($null -ne $sidecarRun -and $sidecarRun -cne $RunId) { throw "The sidecar $sidecar does not belong to run $RunId; recovery admits nothing." }
        }
    }
    foreach ($sidecar in @('display-registry.json', 'display-physical.json', 'protected-saves-before.json')) { Resolve-KbpReceiptUpdate (Join-Path $directory $sidecar) }
    $registryPath = Join-Path $directory 'display-registry.json'
    $registryPresent = Test-Path -LiteralPath $registryPath -PathType Leaf
    # A private test reservation restores only a test lab's own inert key (KBP_TEST_LAB_ROOT).
    if ($registryPresent -and $convention.Private -and $null -eq $script:KbpTestGamePath) { throw 'A private test reservation is refused for a run that restores a game registry key.' }
    $registryRestored = $true
    $registrySha = $null
    # Each receipt's presence and exact bytes, as admitted: only these are ever replayed or closed.
    $physicalPath = Join-Path $directory 'display-physical.json'
    $physicalSha = if (Test-Path -LiteralPath $physicalPath -PathType Leaf) { Get-KbpSha256 $physicalPath } else { $null }
    # The baseline's pending state comes from the same bytes its digest admits.
    $baselineSha = $null; $baselinePending = $false
    if (Test-Path -LiteralPath $baselinePath -PathType Leaf) {
        $baselineBytes = [IO.File]::ReadAllBytes($baselinePath)
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $baselineSha = -join ($sha.ComputeHash($baselineBytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
        try { $baselinePending = -not (Test-KbpTrue ([Text.Encoding]::UTF8.GetString($baselineBytes) | ConvertFrom-Json).compared) } catch { $baselinePending = $true }
    }
    if ($registryPresent) {
        # One read: the receipt the registry writer later consumes must be these bytes.
        $receiptBytes = [IO.File]::ReadAllBytes($registryPath)
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $registrySha = -join ($sha.ComputeHash($receiptBytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
        $receipt = [Text.Encoding]::UTF8.GetString($receiptBytes) | ConvertFrom-Json
        if ([string](Get-KbpRecordValue $receipt 'keyPath') -cne [string]$script:KbpGameRegistryKey -or [string](Get-KbpRecordValue $receipt 'runId') -cne $RunId) {
            throw "Run $RunId's game registry snapshot names another key or run; recovery admits nothing."
        }
        $registryRestored = Test-KbpTrue (Get-KbpRecordValue $receipt 'restored')
    }
    # The launcher's decisions are compared with the very buffers admitted here.
    if ($null -ne $CallerReceipts) {
        if ([string]::IsNullOrEmpty($ReservationToken)) { throw 'Caller receipt decisions are accepted only from the launcher that holds the reservation.' }
        $admittedDigests = @{ 'display-registry.json' = [string]$registrySha; 'display-physical.json' = [string]$physicalSha; 'protected-saves-before.json' = [string]$baselineSha }
        foreach ($name in @($CallerReceipts.Keys)) {
            if (-not $admittedDigests.ContainsKey([string]$name)) { throw "Unknown caller receipt: $name" }
            if ($admittedDigests[[string]$name] -cne [string]$CallerReceipts[$name]) {
                throw "Run $RunId's $name is not the one its launcher holds (rejected, replaced or appeared); it is preserved and recovery admits nothing."
            }
        }
    }
    $sharedWrites = if ($status -ceq 'Restored') { -not $released } else { Test-KbpRunLockHeld -State $journal -RunId $RunId }
    if ($status -ceq 'Restored' -and -not $registryRestored) {
        $obligations = Get-KbpRecordValue $journal 'obligations'
        $declared = if ($null -ne $obligations -and $null -ne $obligations.PSObject.Properties['displayRegistry'] -and $obligations.displayRegistry -is [string]) { [string]$obligations.displayRegistry } else { '' }
        if ($released -or [string]::IsNullOrWhiteSpace($declared) -or [IO.Path]::GetFullPath($declared) -ine [IO.Path]::GetFullPath($registryPath)) {
            throw "Run $RunId is Restored but its game registry snapshot is not restored, and its journal does not establish that exact receipt for recovery; the owner resolves it."
        }
    }
    return [pscustomobject]@{ SharedWrites = $sharedWrites; Targets = $targets; LockPath = $lockValue; Token = [string]$journal.token; GameRoot = $gameValue
        RegistrySha256 = $registrySha; RegistryPresent = $registryPresent; PhysicalSha256 = $physicalSha; BaselineSha256 = $baselineSha; BaselinePending = $baselinePending
        Status = $status
        EvidenceRoot = $admittedEvidence; Journal = $journal
        Destinations = @{ lockPath = $lockValue; modsPath = $modsValue; originalBackup = $originalValue; stagedQuarantine = $stagedValue; stagingRunRoot = $stagingValue; token = [string]$journal.token } }
}

function Get-KbpPendingComparison {
    if (-not (Test-Path -LiteralPath $baselinePath -PathType Leaf)) { return $false }
    # An unreadable baseline is a pending comparison that cannot be made.
    try { return -not (Test-KbpTrue (Read-KbpJson $baselinePath).compared) }
    catch { return $true }
}

# A sidecar is used only as admitted: absent then, it must still be absent
# (one that appeared is preserved); present, its bytes must be the admitted ones.
function Assert-KbpAdmittedReceipt([string]$Path, [string]$Sha256) {
    if ([string]::IsNullOrEmpty($Sha256)) {
        if (Test-Path -LiteralPath $Path) { throw "Run $RunId's $(Split-Path -Leaf $Path) appeared after admission; it is preserved." }
        return
    }
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf) -or (Get-KbpSha256 $Path) -cne $Sha256) {
        throw "Run $RunId's $(Split-Path -Leaf $Path) changed after admission; it is preserved."
    }
}

function Invoke-LocalRecovery {
$admission = Get-KbpLocalRecoveryAdmission
$script:admittedEvidenceRoot = $admission.EvidenceRoot
# The receipt bytes admitted, then those this recovery itself verified and wrote: settlement is decided over them.
$script:verifiedReceipts = @{ protectedSaves = [string]$admission.BaselineSha256; displayRegistry = [string]$admission.RegistrySha256; displayPhysical = [string]$admission.PhysicalSha256 }
Invoke-KbpTestPause 'recovery-admitted'
$script:recoveryTargets = $admission.Targets
$script:admittedLockPath = $admission.LockPath
$script:admittedToken = $admission.Token
if ($recoveryLease.Released) {
    # A run whose retirement is journaled is only verified: nothing is
    # rebound or changed, and outstanding work refuses (the fresh
    # reservation is released).
    if ($RestoreModsOnly -or $SkipProtectedSaveComparison -or $CloseUnverifiableComparison) { throw "Run $RunId's retirement is journaled; it has no recovery to perform." }
    $unsettled = Get-KbpRunUnsettledReasons $StateRoot $RunId -AdmittedEvidenceRoot $script:admittedEvidenceRoot -VerifiedReceipts $script:verifiedReceipts
    if ($unsettled.Count -ne 0) {
        throw ("Run $RunId's retirement is journaled but it is not settled (" + ($unsettled -join '; ') + '); nothing was changed; the owner resolves it.')
    }
    Write-Host "Runtime restoration: run $RunId is restored, settled and retired; nothing to do."
    return
}
# A launch dispatched without a known outcome holds every unsafe cleanup
# step (the game may still start): nothing is restored and the reservation
# and lock are kept for the owner, whatever sidecars exist.
$heldProgress = Get-KbpRunProgress $admission.Journal
if ($null -ne $heldProgress -and $heldProgress.Launch -ceq 'indeterminate') {
    throw "Run $RunId's game launch has no known outcome (the game may still start); nothing was restored and its lock and reservation are kept for the owner."
}
# Re-review (harness): the launcher skips the comparison only after making
# it; while it is pending, it is never skipped. Decided only now, under the
# reservation and the run mutex, from the sidecars as they are.
# Every admitted sidecar is still exactly as admitted (absent, or the same
# bytes) before anything is decided from it; the pending comparison is the
# admitted baseline's own state.
Assert-KbpAdmittedReceipt $baselinePath $admission.BaselineSha256
Assert-KbpAdmittedReceipt (Join-Path (Split-Path -Parent $statePath) 'display-physical.json') $admission.PhysicalSha256
$pending = $admission.BaselinePending
if ($SkipProtectedSaveComparison -and $pending) {
    throw "Refusing -SkipProtectedSaveComparison: the protected-save comparison of run $RunId is pending (run Restore-Local.ps1 -RunId $RunId without it)."
}
if ($CloseUnverifiableComparison -and -not $pending) {
    throw "Refusing -CloseUnverifiableComparison: no protected-save comparison of run $RunId is pending."
}
    # A fresh reservation (a transaction recorded before this lab took part)
    # is bound to the journal in one atomic write before any work that could
    # need continuing: an interrupted or refused recovery from here on keeps
    # it, and the next one continues it.
    if ($recoveryLease.Fresh) {
        $journal = Read-KbpJson $statePath
        $journal | Add-Member -NotePropertyName reservationToken -NotePropertyValue $recoveryLease.Token -Force
        Write-KbpJsonAtomic $statePath $journal
    }
    $script:recoveryBound = $true
    $transaction = Read-KbpJson $statePath
    $currentFormat = @('progress', 'obligations', 'evidenceRoot', 'admittedInstallation' | Where-Object { $null -ne $transaction.PSObject.Properties[$_] }).Count -ne 0
    if ($currentFormat -and $null -eq (Get-KbpRunProgress $transaction) -and [string]$transaction.status -cne 'Restored') {
        throw "Run $RunId's journal is current but its progress record is missing or invalid; the transaction, its lock and reservation are kept for the owner."
    }
    if ($RestoreModsOnly -or $null -ne $transaction.PSObject.Properties['modsRecovery']) {
        if ($SkipProtectedSaveComparison -or $CloseUnverifiableComparison) { throw 'Display recovery requires clean save evidence.' }
        # A current-format journal (it journals progress, obligations or its
        # evidence root) must establish the display run: valid progress, both
        # display obligations declared at their places and the game launch
        # observed; a damaged one refuses. Only an established legacy journal
        # (none of those fields) keeps the display recovery's own chronology.
        if ($currentFormat) {
            $displayProgress = Get-KbpRunProgress $transaction
            $displayObligations = if ($null -ne $transaction.PSObject.Properties['obligations'] -and $transaction.obligations -is [pscustomobject]) { $transaction.obligations } else { $null }
            $declares = { param([string]$Name, [string]$Leaf) $null -ne $displayObligations -and $null -ne $displayObligations.PSObject.Properties[$Name] -and
                $displayObligations.$Name -is [string] -and [IO.Path]::GetFullPath([string]$displayObligations.$Name) -ieq (Join-Path (Split-Path -Parent $statePath) $Leaf) }
            if ($null -eq $displayProgress -or $displayProgress.Launch -cne 'observed' -or -not (& $declares 'displayRegistry' 'display-registry.json') -or -not (& $declares 'displayPhysical' 'display-physical.json')) {
                throw "Run $RunId's journal does not establish a launched display run; display recovery admits nothing."
            }
        }
        if (-not $admission.SharedWrites) { throw "Run $RunId no longer holds its deployment lock; display recovery refuses." }
        . (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
        $script:KbpRecoveryLease = [pscustomobject]@{ RunId = $RunId; Token = $recoveryLease.Token; StateRoot = $StateRoot; Targets = $script:recoveryTargets
            IncidentDirectory = (Split-Path -Parent $statePath) }
        $recovered = Invoke-KbpDisplayRecovery $RunId $StateRoot $EvidenceRoot -ModsOnly:$RestoreModsOnly -GameRoot $admission.GameRoot `
            -Admitted $admission.Destinations -AdmittedReceipts @{ 'display-physical.json' = $admission.PhysicalSha256; 'display-registry.json' = $admission.RegistrySha256
                'protected-saves-before.json' = $admission.BaselineSha256 }
        Write-Host "Mods recovery: run=$RunId phase=$($recovered.status) restorationVerified=$($recovered.restorationVerified)"
        $script:modsOnlyIntermediate = [string]$recovered.status -ceq 'ModsRestoredPendingDisplay'
        # The display recovery binds its own sidecars (admitted bytes and its verified update).
        $script:verifiedReceipts = $null
        return
    }
# A display-mode run's saved game registry comes back first (the game must
# not run); an already restored snapshot is left as it is.
$registryPath = Join-Path (Split-Path -Parent $statePath) 'display-registry.json'
# Only a mutation the run started (its journaled progress) is restored or
# verified; a receipt whose mutation never started is closed without replay
# (an intervening change is not the run's and is preserved).
# A journal that cannot establish its progress leaves pending receipts as
# they are (its settlement then keeps the reservation).
# An indeterminate launch (dispatched, outcome unknown) keeps both receipts
# pending as well. Only the receipts present at admission, with their exact
# bytes, are ever replayed or closed.
$progress = Get-KbpRunProgress (Read-KbpJson $statePath)
$receiptsDecidable = $null -ne $progress -and $progress.Launch -cne 'indeterminate'
$registryLatch = New-KbpLeaseLatch $RunId $recoveryLease.Token $StateRoot $script:recoveryTargets
# At the write dispatch: the reservation, and for an active transaction the
# admitted local lock (exact token) as well.
$registryCheck = {
    if (-not (Test-KbpLeaseLatch $registryLatch 'at the game registry write')) { throw $registryLatch.Lost }
    # A phase change after admission changes the required authority: a fresh, complete admission is needed.
    if ([string](Read-KbpJson $statePath).status -cne [string]$admission.Status) { throw "Run $RunId's journal changed its phase after admission; nothing was written." }
    if ([string]$admission.Status -cne 'Restored') { Assert-KbpOwnedLock $admission.LockPath $RunId $admission.Token }
}
# A receipt is replayed only as the declared obligation at its own place.
$registryDeclared = Test-KbpDeclaredReceipt $admission.Journal 'displayRegistry' $registryPath
if ($admission.SharedWrites -and $admission.RegistryPresent -and $receiptsDecidable -and $registryDeclared) {
    $script:KbpLastWrittenReceiptSha256 = $admission.RegistrySha256
    & $registryCheck
    if ($progress.RegistryWrite -or $progress.Launch -ceq 'observed') {
        # The receipt admitted under both guards (its exact bytes, run and key);
        # ownership is checked again at the write dispatch.
        Invoke-KbpTestPause 'registry-dispatch'
        $registryRestored = @(Restore-KbpRunRegistryReceipt -Path $registryPath -RunId $RunId -KeyPath $script:KbpGameRegistryKey -ExpectedSha256 $admission.RegistrySha256 -Progress $progress -OwnershipCheck $registryCheck)
        Write-Host "Game registry restoration: verified=True run=$RunId values=$($registryRestored.Count)"
    }
    else { Close-KbpUnincurredReceipt $registryPath -ExpectedSha256 $admission.RegistrySha256; Write-Host "Game registry: run $RunId never wrote it; nothing replayed." }
    $script:verifiedReceipts.displayRegistry = [string]$script:KbpLastWrittenReceiptSha256
}
$physicalDisplayPath = Join-Path (Split-Path -Parent $statePath) 'display-physical.json'
if ($null -eq $admission.PhysicalSha256 -or -not $receiptsDecidable) { }
elseif ($progress.Launch -cne 'observed') {
    Close-KbpUnincurredReceipt $physicalDisplayPath -ExpectedSha256 $admission.PhysicalSha256
    $script:verifiedReceipts.displayPhysical = [string]$script:KbpLastWrittenReceiptSha256
}
elseif (Test-Path -LiteralPath $physicalDisplayPath -PathType Leaf) {
    $displayTransactionActive = [string](Read-KbpJson $statePath).status -cne 'Restored'
    # Verified from the admitted bytes, certified only over them.
    $physicalDisplay = Confirm-KbpPhysicalDisplaySnapshotFile -Path $physicalDisplayPath `
        -CurrentSnapshot (Get-KbpSessionDisplaySnapshot) -Reverify:$displayTransactionActive -ExpectedSha256 $admission.PhysicalSha256
    $script:verifiedReceipts.displayPhysical = [string]$script:KbpLastWrittenReceiptSha256
    Write-Host ("Physical display restoration: verified=" + [bool]$physicalDisplay.restored +
        " run=$RunId size=" + [string]$physicalDisplay.original.primarySize)
}
# Final review C2: a protected-save comparison the launcher could not make
# is finished here, before the Mods restoration releases this run's lock
# (the other lab checks that lock, so it cannot have run in between). A
# violation is reported after the Mods folder is restored. Re-review
# (harness): a comparison that cannot be made keeps the lock (nothing is
# restored), and one whose lock was already released is recorded as
# unverifiable for the owner's review instead of being compared.
$saveFailure = $null
$evidenceDirectory = Join-Path $admission.EvidenceRoot $RunId
# The save dispatch uses the admitted phase, local lock and token and the
# admitted baseline bytes; unavailable or undecidable progress holds it.
$assertAdmittedPhase = { if ([string](Read-KbpJson $statePath).status -cne [string]$admission.Status) { throw "Run $RunId's journal changed its phase after admission; a fresh recovery admits it." } }
if ($pending) {
    & $assertAdmittedPhase
    $comparisonHold = Get-KbpComparisonHold (Read-KbpJson $statePath)
    if ($null -ne $comparisonHold) { throw "The protected-save comparison of run $RunId is held: $comparisonHold; its baseline, lock and reservation are kept." }
    Assert-KbpAdmittedReceipt $baselinePath $admission.BaselineSha256
}
if ($pending) {
    # Focused re-review: compared only while this run still holds its lock
    # (a lock removed by hand, or already released, means another operation
    # may have changed the saves since); otherwise it is recorded as
    # unverifiable for the owner's review instead.
    $state = Read-KbpJson $statePath
    $admittedLockHeld = $true
    try { Assert-KbpOwnedLock $admission.LockPath $RunId $admission.Token } catch { $admittedLockHeld = $false }
    if ([string]$admission.Status -cne 'Restored' -and -not $admittedLockHeld -and (Test-Path -LiteralPath $admission.LockPath)) {
        throw "Run $RunId's local lock is no longer the admitted one; the baseline, lock and reservation are kept for the owner."
    }
    $unverifiableReason = if ([string]$admission.Status -ceq 'Restored') { 'lock-released-before-comparison' }
        elseif (-not $admittedLockHeld) { 'lock-not-held' }
        else { $null }
    if ($null -ne $unverifiableReason) {
        $script:KbpBaselineWrittenSha256 = $script:verifiedReceipts.protectedSaves
        $unverifiable = Close-KbpUnverifiableProtectedSaveComparison -BaselinePath $baselinePath -ExpectedSha256 $script:verifiedReceipts.protectedSaves `
            -Reason $unverifiableReason -EvidenceDirectory $evidenceDirectory -StateRoot $StateRoot -RunId $RunId
        $recorded = "recorded as $(@($unverifiable) -join ', ') for the owner's review"
        if ($unverifiableReason -ceq 'lock-not-held') {
            throw ("The protected saves of run $RunId can no longer be compared under its lock; $recorded. Its " +
                "deployment lock ($([string]$state.lockPath)) is missing or not its own, so no script can restore the " +
                "Mods folder either: the owner compares the Mods folder with the run's backup under runtime-backups " +
                "and resolves the transaction by hand.")
        }
        throw "The protected saves of run $RunId can no longer be compared under its lock; $recorded."
    }
}
if ($pending) {
    $comparison = $null
    Assert-KbpAdmittedReceipt $baselinePath $admission.BaselineSha256
    try {
        $script:KbpBaselineWrittenSha256 = $script:verifiedReceipts.protectedSaves
        $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -ExpectedSha256 $script:verifiedReceipts.protectedSaves -EvidenceDirectory $evidenceDirectory `
            -StateRoot $StateRoot
    }
    catch {
        $compareError = $_.Exception.Message
        if (-not $CloseUnverifiableComparison) {
            throw ("The protected-save comparison of run $RunId failed; the Mods folder was not restored and the run's lock " +
                "is kept. Fix the cause and run Restore-Local.ps1 -RunId $RunId again; if it can never be made, " +
                "Restore-Local.ps1 -RunId $RunId -CloseUnverifiableComparison records it for the owner's review and " +
                "restores: " + $compareError)
        }
        # Targeted review: closed only after the comparison was tried and
        # failed, never while the game runs (a passing cause), and with why;
        # last review: tried once more once the game is known to be closed.
        Assert-KbpNotRunning
        try {
            $script:KbpBaselineWrittenSha256 = $script:verifiedReceipts.protectedSaves
            $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -ExpectedSha256 $script:verifiedReceipts.protectedSaves -EvidenceDirectory $evidenceDirectory `
                -StateRoot $StateRoot
        }
        catch {
            $compareError = $_.Exception.Message
            $script:KbpBaselineWrittenSha256 = $script:verifiedReceipts.protectedSaves
            $unverifiable = Close-KbpUnverifiableProtectedSaveComparison -BaselinePath $baselinePath -ExpectedSha256 $script:verifiedReceipts.protectedSaves `
                -Reason 'comparison-failed' -Detail $compareError -EvidenceDirectory $evidenceDirectory `
                -StateRoot $StateRoot -RunId $RunId
            $saveFailure = "The protected saves of run $RunId could not be compared ($compareError); recorded as " +
                "$(@($unverifiable) -join ', ') for the owner's review."
        }
    }
    $script:verifiedReceipts.protectedSaves = [string]$script:KbpBaselineWrittenSha256
    if ($null -ne $comparison) {
        if (@($comparison.blocking).Count -ne 0) {
            $saveFailure = "Protected saves changed during run ${RunId}: " + (@($comparison.blocking) -join ', ')
        }
        else { Write-Host "Protected saves: clean run=$RunId" }
    }
}
# Re-review (harness): a restoration failure never hides a save violation.
try {
    $restoreBorrow = @{}
    & $assertAdmittedPhase
    if ([string]$admission.Status -cne 'Restored') { $restoreBorrow.BorrowedToken = $recoveryLease.Token }
    $state = Restore-KbpRuntimeTransaction -RunId $RunId -StateRoot $StateRoot @restoreBorrow -Admitted $admission.Destinations
}
catch {
    if ($null -ne $saveFailure) { throw ($saveFailure + ' | Restoration: ' + $_.Exception.Message) }
    throw
}
Write-Host "Runtime restoration: verified=$($state.restorationVerified) run=$RunId"
if ($null -ne $saveFailure) { throw $saveFailure }
# The owner's resolution of an earlier blocking change (acknowledged with
# Confirm-KbpProtectedSaveReview.ps1, the saves restored by hand) is recorded
# beside the first comparison, which stays as it was.
if ($recoveryLease.Own -and -not $pending -and (Test-Path -LiteralPath $baselinePath -PathType Leaf)) {
    $resolutionGap = $null
    $script:KbpBaselineWrittenSha256 = $script:verifiedReceipts.protectedSaves
    try { $resolutionGap = Resolve-KbpProtectedSaveViolation -BaselinePath $baselinePath -StateRoot $StateRoot -ExpectedSha256 $script:verifiedReceipts.protectedSaves; $script:verifiedReceipts.protectedSaves = [string]$script:KbpBaselineWrittenSha256 }
    catch { $resolutionGap = $_.Exception.Message }
    if ($null -ne $resolutionGap) { Write-Warning "The protected-save change of run $RunId is not resolved: $resolutionGap" }
}
}

# The guards in protocol order: the Kingmaker native-test reservation first,
# then this lab's per-run restore mutex (it serializes retries, including
# ordinary restoration racing an explicit recovery, and keeps a restore off a
# run whose entry is still running). A process interruption abandons the
# mutex but keeps the durable deployment lock and the reservation.
$recoveryLease = Enter-KbpLocalRecoveryLease
$script:recoveryTargets = $recoveryLease.Targets
$script:admittedLockPath = $null
$script:recoveryBound = $false
$script:modsOnlyIntermediate = $false
$recoveryCompleted = $false
$mutex = $null
$held = $false
try {
    try {
        # Constructed inside the cleanup protection of the claim above.
        $mutex = [Threading.Mutex]::new($false, ('Global\KbpRestore-' + $RunId.ToLowerInvariant()))
        try { $held = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held = $true }
        if (-not $held) { throw "Another restore is active for $RunId." }
        Invoke-LocalRecovery
        # A cleanup interrupted after the Restored write: this run's own lock is
        # reconciled under its reservation before that is retired.
        $finished = Read-KbpJson $statePath
        if (-not $recoveryLease.Released -and [string]$finished.status -ceq 'Restored' -and (Test-Path -LiteralPath ([string]$finished.lockPath))) {
            # The terminal phase and its restoration proof first: an unverified one keeps its lock.
            if (-not (Test-KbpTrue (Get-KbpRecordValue $finished 'restorationVerified')) -or -not (Test-KbpRecordTime (Get-KbpRecordValue $finished 'restoredAtUtc'))) {
                throw "Run $RunId is Restored without its restoration proof; its lock is kept for the owner."
            }
            Assert-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $script:recoveryTargets `
                -IncidentDirectory (Split-Path -Parent $statePath) -Progress 'reconciling the lock of a Restored run'
            # Only the lock path admitted under both guards.
            if ([IO.Path]::GetFullPath([string]$finished.lockPath).TrimEnd('\') -ine $script:admittedLockPath) { throw "Run $RunId's journal changed its lock path after admission; nothing was removed." }
            Remove-KbpOwnedLock $script:admittedLockPath $RunId $script:admittedToken
        }
        $recoveryCompleted = $true
    } finally {
        # The local guard goes first.
        if ($held) { $mutex.ReleaseMutex() }
        if ($null -ne $mutex) { $mutex.Dispose() }
    }
}
catch {
    # A reservation this invocation took fresh, refused before it was bound to
    # the journal (before any change), is released.
    if ($recoveryLease.Fresh -and -not $script:recoveryBound) {
        Exit-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $script:recoveryTargets
    }
    throw
}
# Retired last, only after the verified recovery left the run settled (every
# journaled obligation included). Otherwise the reservation stays and the
# command fails, except for the intentional Mods-only intermediate result
# (the display recovery still to finish keeps it). The launcher retires its own.
if ($recoveryLease.Own -and $recoveryCompleted) {
    $unsettled = Get-KbpRunUnsettledReasons $StateRoot $RunId -AdmittedEvidenceRoot $script:admittedEvidenceRoot -VerifiedReceipts $script:verifiedReceipts
    if ($unsettled.Count -eq 0 -and $recoveryLease.Released) {
        # A verification-only claim of a run already retired is unbound.
        Exit-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $script:recoveryTargets
    }
    elseif ($unsettled.Count -eq 0) {
        Complete-KbpRunReservation -StateRoot $StateRoot -RunId $RunId -Token $recoveryLease.Token -Targets $script:recoveryTargets
    }
    elseif ($script:modsOnlyIntermediate) {
        Write-Warning ("Run $RunId keeps its Kingmaker native-test reservation until its display recovery finishes: " + ($unsettled -join '; '))
    }
    else { throw ("Run $RunId is not settled; its Kingmaker native-test reservation stays for the owner: " + ($unsettled -join '; ')) }
}
