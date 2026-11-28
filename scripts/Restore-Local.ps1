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
    [ValidatePattern('^([0-9a-f]{32})?$')][string]$ReservationToken)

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
function Enter-KbpLocalRecoveryLease {
    $journal = Get-KbpRecoveryJournal
    $directory = Split-Path -Parent $statePath
    $journaled = Get-KbpStateReservationToken $journal
    $targets = @($StateRoot, $directory, (Join-Path $StateRoot 'protected-save-violations'), $EvidenceRoot, (Join-Path $EvidenceRoot $RunId),
        [string](Get-KbpRecordValue $journal 'modsPath'), [string](Get-KbpRecordValue $journal 'originalBackup'),
        [string](Get-KbpRecordValue $journal 'stagedQuarantine'), [string](Get-KbpRecordValue $journal 'stagingRunRoot'),
        [string](Get-KbpRecordValue $journal 'lockPath')) | Where-Object { -not [string]::IsNullOrEmpty($_) }
    $lease = [pscustomobject]@{ Token = $null; Own = $true; Fresh = $false; Targets = $targets }
    if (-not [string]::IsNullOrEmpty($ReservationToken)) {
        if ($journaled -cne $ReservationToken) { throw "Run $RunId's journal does not name the launcher's reservation; nothing was changed." }
        Assert-KbpNativeReservation -RunId $RunId -Token $ReservationToken -StateRoot $StateRoot -Targets $targets -IncidentDirectory $directory -Progress 'launcher restoration'
        $lease.Token = $ReservationToken; $lease.Own = $false
        return $lease
    }
    if ($null -ne $journaled -and $null -eq $journal.PSObject.Properties['reservationReleasedAtUtc']) {
        Resume-KbpNativeReservation -RunId $RunId -Token $journaled -StateRoot $StateRoot -Targets $targets -IncidentDirectory $directory
        $lease.Token = $journaled
        return $lease
    }
    $fresh = Enter-KbpNativeReservation -RunId $RunId -Purpose 'restore-local' -StateRoot $StateRoot -Targets $targets
    $lease.Token = [string]$fresh.token; $lease.Fresh = $true
    return $lease
}

# Under the reservation and the run mutex, from the journal, sidecars, actual
# destinations and local lock as they are now: the journal still names this
# reservation (or still has none for a fresh one); every transaction path the
# restoration uses is recorded; every sidecar names this run; a private test
# reservation never restores a registry key. Shared writes are authorized
# while the run holds its own lock; for a Restored run (whose verified
# restoration released it) only the outstanding work that journal established
# (a game registry snapshot it lists as an obligation), and never once its
# reservation's retirement is journaled.
function Get-KbpLocalRecoveryAdmission {
    $journal = Get-KbpRecoveryJournal
    $status = [string]$journal.status
    $journaled = Get-KbpStateReservationToken $journal
    $released = $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']
    if ((-not $recoveryLease.Fresh -and $journaled -cne $recoveryLease.Token) -or ($recoveryLease.Fresh -and $null -ne $journaled -and -not $released)) {
        throw "Run $RunId's journal changed its reservation before recovery was admitted; nothing was changed."
    }
    foreach ($field in @('token', 'lockPath', 'modsPath', 'originalExisted', 'originalBackup', 'stagedQuarantine', 'stagingRunRoot')) {
        if ($null -eq $journal.PSObject.Properties[$field]) { throw "Runtime transaction state identity is invalid (no $field); recovery admits nothing." }
    }
    $directory = Split-Path -Parent $statePath
    foreach ($sidecar in @('display-registry.json', 'display-physical.json', 'protected-saves-before.json')) {
        $sidecarPath = Join-Path $directory $sidecar
        if (Test-Path -LiteralPath $sidecarPath -PathType Leaf) {
            $sidecarRun = $null
            try { $sidecarRun = [string](Get-KbpRecordValue (Read-KbpJson $sidecarPath) 'runId') } catch { $sidecarRun = $null }
            # An unreadable baseline stays the existing unverifiable-comparison case.
            if ($null -ne $sidecarRun -and $sidecarRun -cne $RunId) { throw "The sidecar $sidecar does not belong to run $RunId; recovery admits nothing." }
        }
    }
    $registryPath = Join-Path $directory 'display-registry.json'
    $registryPresent = Test-Path -LiteralPath $registryPath -PathType Leaf
    if ($registryPresent -and (Get-KbpReservationConvention -Targets $recoveryLease.Targets).Private) {
        throw 'A private test reservation is refused for a run that restores a game registry key.'
    }
    $sharedWrites = if ($status -ceq 'Restored') { -not $released } else { Test-KbpRunLockHeld -State $journal -RunId $RunId }
    if ($status -ceq 'Restored' -and $registryPresent) {
        $registryRestored = $false
        try { $registryRestored = Test-KbpTrue (Get-KbpRecordValue (Read-KbpJson $registryPath) 'restored') } catch { }
        $obligations = Get-KbpRecordValue $journal 'obligations'
        if (-not $registryRestored -and ($released -or $null -eq $obligations -or $null -eq $obligations.PSObject.Properties['displayRegistry'])) {
            throw "Run $RunId is Restored but its game registry snapshot is not restored, and its journal does not establish that work for recovery; the owner resolves it."
        }
    }
    return [pscustomobject]@{ SharedWrites = $sharedWrites }
}

function Get-KbpPendingComparison {
    if (-not (Test-Path -LiteralPath $baselinePath -PathType Leaf)) { return $false }
    # An unreadable baseline is a pending comparison that cannot be made.
    try { return -not (Test-KbpTrue (Read-KbpJson $baselinePath).compared) }
    catch { return $true }
}

function Invoke-LocalRecovery {
$admission = Get-KbpLocalRecoveryAdmission
# Re-review (harness): the launcher skips the comparison only after making
# it; while it is pending, it is never skipped. Decided only now, under the
# reservation and the run mutex, from the sidecars as they are.
$pending = Get-KbpPendingComparison
if ($SkipProtectedSaveComparison -and $pending) {
    throw "Refusing -SkipProtectedSaveComparison: the protected-save comparison of run $RunId is pending (run Restore-Local.ps1 -RunId $RunId without it)."
}
if ($CloseUnverifiableComparison -and -not $pending) {
    throw "Refusing -CloseUnverifiableComparison: no protected-save comparison of run $RunId is pending."
}
    # A fresh reservation is bound to the journal before any work that could
    # need continuing: an interrupted or refused recovery from here on keeps
    # it, and the next one continues it.
    if ($recoveryLease.Fresh) {
        $journal = Read-KbpJson $statePath
        $journal | Add-Member -NotePropertyName reservationToken -NotePropertyValue $recoveryLease.Token -Force
        [void]$journal.PSObject.Properties.Remove('reservationReleasedAtUtc')
        Write-KbpJsonAtomic $statePath $journal
    }
    $script:recoveryBound = $true
    $transaction = Read-KbpJson $statePath
    if ($RestoreModsOnly -or $null -ne $transaction.PSObject.Properties['modsRecovery']) {
        if ($SkipProtectedSaveComparison -or $CloseUnverifiableComparison) { throw 'Display recovery requires clean save evidence.' }
        if (-not $admission.SharedWrites) { throw "Run $RunId no longer holds its deployment lock; display recovery refuses." }
        . (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
        $script:KbpRecoveryLease = [pscustomobject]@{ RunId = $RunId; Token = $recoveryLease.Token; StateRoot = $StateRoot; Targets = $recoveryLease.Targets }
        $recovered = Invoke-KbpDisplayRecovery $RunId $StateRoot $EvidenceRoot -ModsOnly:$RestoreModsOnly
        Write-Host "Mods recovery: run=$RunId phase=$($recovered.status) restorationVerified=$($recovered.restorationVerified)"
        $script:modsOnlyIntermediate = [string]$recovered.status -ceq 'ModsRestoredPendingDisplay'
        return
    }
# A display-mode run's saved game registry comes back first (the game must
# not run); an already restored snapshot is left as it is.
$registryPath = Join-Path (Split-Path -Parent $statePath) 'display-registry.json'
if ($admission.SharedWrites -and (Test-Path -LiteralPath $registryPath -PathType Leaf)) {
    Assert-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $recoveryLease.Targets `
        -IncidentDirectory (Split-Path -Parent $statePath) -Progress 'before the game registry restoration'
    $registryRestored = @(Restore-KbpRegistrySnapshotFile -Path $registryPath)
    Write-Host "Game registry restoration: verified=True run=$RunId values=$($registryRestored.Count)"
}
$physicalDisplayPath = Join-Path (Split-Path -Parent $statePath) 'display-physical.json'
if (Test-Path -LiteralPath $physicalDisplayPath -PathType Leaf) {
    $displayTransactionActive = [string](Read-KbpJson $statePath).status -cne 'Restored'
    $physicalDisplay = Confirm-KbpPhysicalDisplaySnapshotFile -Path $physicalDisplayPath `
        -CurrentSnapshot (Get-KbpSessionDisplaySnapshot) -Reverify:$displayTransactionActive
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
$evidenceDirectory = Join-Path $EvidenceRoot $RunId
if ($pending) {
    # Focused re-review: compared only while this run still holds its lock
    # (a lock removed by hand, or already released, means another operation
    # may have changed the saves since); otherwise it is recorded as
    # unverifiable for the owner's review instead.
    $state = Read-KbpJson $statePath
    $unverifiableReason = if ([string]$state.status -ceq 'Restored') { 'lock-released-before-comparison' }
        elseif (-not (Test-KbpRunLockHeld -State $state -RunId $RunId)) { 'lock-not-held' }
        else { $null }
    if ($null -ne $unverifiableReason) {
        $unverifiable = Close-KbpUnverifiableProtectedSaveComparison -BaselinePath $baselinePath `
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
    try {
        $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -EvidenceDirectory $evidenceDirectory `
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
            $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -EvidenceDirectory $evidenceDirectory `
                -StateRoot $StateRoot
        }
        catch {
            $compareError = $_.Exception.Message
            $unverifiable = Close-KbpUnverifiableProtectedSaveComparison -BaselinePath $baselinePath `
                -Reason 'comparison-failed' -Detail $compareError -EvidenceDirectory $evidenceDirectory `
                -StateRoot $StateRoot -RunId $RunId
            $saveFailure = "The protected saves of run $RunId could not be compared ($compareError); recorded as " +
                "$(@($unverifiable) -join ', ') for the owner's review."
        }
    }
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
    if ([string](Read-KbpJson $statePath).status -cne 'Restored') { $restoreBorrow.BorrowedToken = $recoveryLease.Token }
    $state = Restore-KbpRuntimeTransaction -RunId $RunId -StateRoot $StateRoot @restoreBorrow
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
    try { $resolutionGap = Resolve-KbpProtectedSaveViolation -BaselinePath $baselinePath -StateRoot $StateRoot }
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
$script:recoveryBound = $false
$script:modsOnlyIntermediate = $false
$recoveryCompleted = $false
$mutex = [Threading.Mutex]::new($false, ('Global\KbpRestore-' + $RunId.ToLowerInvariant()))
$held = $false
try {
    try {
        try { $held = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held = $true }
        if (-not $held) { throw "Another restore is active for $RunId." }
        Invoke-LocalRecovery
        # A cleanup interrupted after the Restored write: this run's own lock is
        # reconciled under its reservation before that is retired.
        $finished = Read-KbpJson $statePath
        if ([string]$finished.status -ceq 'Restored' -and (Test-Path -LiteralPath ([string]$finished.lockPath))) {
            Assert-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $recoveryLease.Targets `
                -IncidentDirectory (Split-Path -Parent $statePath) -Progress 'reconciling the lock of a Restored run'
            Remove-KbpOwnedLock ([string]$finished.lockPath) $RunId ([string]$finished.token)
        }
        $recoveryCompleted = $true
    } finally {
        # The local guard goes first.
        if ($held) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}
catch {
    # A reservation this invocation took fresh, refused before it was bound to
    # the journal (before any change), is released.
    if ($recoveryLease.Fresh -and -not $script:recoveryBound) {
        Exit-KbpNativeReservation -RunId $RunId -Token $recoveryLease.Token -StateRoot $StateRoot -Targets $recoveryLease.Targets
    }
    throw
}
# Retired last, only after the verified recovery left the run settled (every
# journaled obligation included). Otherwise the reservation stays and the
# command fails, except for the intentional Mods-only intermediate result
# (the display recovery still to finish keeps it). The launcher retires its own.
if ($recoveryLease.Own -and $recoveryCompleted) {
    $unsettled = Get-KbpRunUnsettledReasons $StateRoot $RunId
    if ($unsettled.Count -eq 0) {
        Complete-KbpRunReservation -StateRoot $StateRoot -RunId $RunId -Token $recoveryLease.Token -Targets $recoveryLease.Targets
    }
    elseif ($script:modsOnlyIntermediate) {
        Write-Warning ("Run $RunId keeps its Kingmaker native-test reservation until its display recovery finishes: " + ($unsettled -join '; '))
    }
    else { throw ("Run $RunId is not settled; its Kingmaker native-test reservation stays for the owner: " + ($unsettled -join '; ')) }
}
