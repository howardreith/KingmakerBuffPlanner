[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('\A[A-Za-z0-9._-]{0,99}[A-Za-z0-9_-]\z', Options = 'None')][string]$RunId,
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
    [string]$StagingRoot,
    [string]$BackupRoot,
    [string]$RegistryKeyPath,
    # The installation the run was deployed to, unless it is that of GamePath.props.
    [string]$KingmakerInstallDir)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
$namedRegistryKey = -not [string]::IsNullOrEmpty($RegistryKeyPath)
if ([string]::IsNullOrEmpty($StateRoot)) { $StateRoot = $script:KbpRuntimeStateRoot }
if ([string]::IsNullOrEmpty($EvidenceRoot)) { $EvidenceRoot = $script:KbpRuntimeEvidenceRoot }

if ([string]::IsNullOrEmpty($StagingRoot)) { $StagingRoot = $script:KbpRuntimeStagingRoot }
if ([string]::IsNullOrEmpty($BackupRoot)) { $BackupRoot = $script:KbpRuntimeBackupRoot }
if ([string]::IsNullOrEmpty($KingmakerInstallDir)) { $KingmakerInstallDir = Get-KbpGamePath }
# Each is one folder from here on, wherever .NET or PowerShell would start.
$StateRoot = Get-KbpAbsolutePath $StateRoot; $EvidenceRoot = Get-KbpAbsolutePath $EvidenceRoot
$StagingRoot = Get-KbpAbsolutePath $StagingRoot; $BackupRoot = Get-KbpAbsolutePath $BackupRoot
$KingmakerInstallDir = Get-KbpAbsolutePath $KingmakerInstallDir
# Another state, staging, backup or evidence folder is a harness test's, and
# then all of them are, the game included: what is there may be deleted.
if (-not ((Test-KbpSamePath $StateRoot $script:KbpRuntimeStateRoot) -and (Test-KbpSamePath $StagingRoot $script:KbpRuntimeStagingRoot) -and
        (Test-KbpSamePath $BackupRoot $script:KbpRuntimeBackupRoot) -and (Test-KbpSamePath $EvidenceRoot $script:KbpRuntimeEvidenceRoot))) {
    foreach ($named in @($StateRoot, $StagingRoot, $BackupRoot, $EvidenceRoot, $KingmakerInstallDir)) {
        if (-not (Test-KbpHarnessTestPath $named)) { throw "Only a harness test names other roots, all of them its own: $named" }
    }
    # Never the game's own key: without one of its own, a test has none.
    if ($namedRegistryKey -and $RegistryKeyPath -cnotmatch '\AHKCU:\\Software\\KbpRecoveryOwnership-[0-9a-f]{32}\z') {
        throw "A harness test names only a registry key of its own: $RegistryKeyPath"
    }
}
elseif ($namedRegistryKey) { throw 'Only a harness test names another registry key.' }
else { $RegistryKeyPath = $script:KbpGameRegistryKey }
$roots = @{ StateRoot = $StateRoot; StagingRoot = $StagingRoot; BackupRoot = $BackupRoot; KingmakerInstallDir = $KingmakerInstallDir }

$statePath = Join-Path $StateRoot ('transactions\' + $RunId + '\transaction.json')
if (-not (Test-Path -LiteralPath $statePath -PathType Leaf)) { throw "Runtime transaction state is missing: $statePath" }
$baselinePath = Join-Path (Split-Path -Parent $statePath) 'protected-saves-before.json'
$pending = $false
if (Test-Path -LiteralPath $baselinePath -PathType Leaf) {
    # An unreadable baseline is a pending comparison that cannot be made;
    # another run's is refused.
    $baseline = Get-KbpProtectedSaveBaseline $baselinePath $RunId
    $pending = $null -eq $baseline -or -not (Test-KbpTrue $baseline.compared)
}
# Re-review (harness): the launcher skips the comparison only after making
# it; while it is pending, it is never skipped.
if ($SkipProtectedSaveComparison -and $pending) {
    throw "Refusing -SkipProtectedSaveComparison: the protected-save comparison of run $RunId is pending (run Restore-Local.ps1 -RunId $RunId without it)."
}
if ($CloseUnverifiableComparison -and -not $pending) {
    throw "Refusing -CloseUnverifiableComparison: no protected-save comparison of run $RunId is pending."
}
if (-not $PSCmdlet.ShouldProcess($RunId, 'restore and hash-verify the exact pre-run Mods state')) { return }
function Invoke-LocalRecovery {
    $transaction = Read-KbpJson $statePath
    # Nothing is compared, recorded or put back for a damaged one, or another run's.
    Assert-KbpTransactionIdentity $transaction $RunId
    if ($RestoreModsOnly -or $null -ne $transaction.PSObject.Properties['modsRecovery']) {
        if ($SkipProtectedSaveComparison -or $CloseUnverifiableComparison) { throw 'Display recovery requires clean save evidence.' }
        . (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
        $recovered = Invoke-KbpDisplayRecovery $RunId $StateRoot $EvidenceRoot -ModsOnly:$RestoreModsOnly -KingmakerInstallDir $KingmakerInstallDir
        Write-Host "Mods recovery: run=$RunId phase=$($recovered.status) restorationVerified=$($recovered.restorationVerified)"
        return
    }
# A display-mode run's saved game registry comes back first (the game must
# not run); an already restored snapshot is left as it is. Every record of the
# run is checked before that, as in the launcher's own cleanup.
$settings = Restore-KbpRunSettings -RunId $RunId -RegistryKeyPath $RegistryKeyPath -EvidenceRoot $EvidenceRoot @roots
if ($settings.registry) {
    Write-Host "Game registry restoration: verified=True run=$RunId values=$($settings.restoredValues.Count)"
}
if ($null -ne $settings.physicalDisplay) {
    Write-Host ("Physical display restoration: verified=" + [bool]$settings.physicalDisplay.restored +
        " run=$RunId size=" + [string]$settings.physicalDisplay.original.primarySize)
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
        Restore-KbpPendingFixturePreparation $baselinePath $RunId $evidenceDirectory $StateRoot
        $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -RunId $RunId -EvidenceDirectory $evidenceDirectory `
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
            Restore-KbpPendingFixturePreparation $baselinePath $RunId $evidenceDirectory $StateRoot
            $comparison = Complete-KbpProtectedSaveComparison -BaselinePath $baselinePath -RunId $RunId -EvidenceDirectory $evidenceDirectory `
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
    $state = Restore-KbpRuntimeTransaction -RunId $RunId -FixtureMode:(Test-KbpHarnessTestPath $StateRoot) @roots
}
catch {
    if ($null -ne $saveFailure) { throw ($saveFailure + ' | Restoration: ' + $_.Exception.Message) }
    throw
}
Write-Host "Runtime restoration: verified=$($state.restorationVerified) run=$RunId"
if ($null -ne $saveFailure) { throw $saveFailure }
}

# Serializes retries, including ordinary restoration racing an explicit recovery.
# A process interruption abandons the mutex but keeps the durable deployment lock.
$mutex = [Threading.Mutex]::new($false, ('Global\KbpRestore-' + $RunId.ToLowerInvariant()))
$held = $false
try {
    try { $held = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held = $true }
    if (-not $held) { throw "Another restore is active for $RunId." }
    Invoke-LocalRecovery
} finally {
    if ($held) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
