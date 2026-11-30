[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)][string]$PackagePath,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
    [ValidatePattern('^[a-z0-9-]{1,100}$')][string]$CompatibilityProfileId = 'native-only',
    [ValidateSet('0.31.1', '0.32.4', 'owner-0.33.0', '0.33.4')][string]$LoaderId = 'owner-0.33.0',
    [string]$KingmakerInstallDir,
    # The digest the caller admitted (the launcher passes its receipt's package digest).
    [ValidatePattern('^([0-9a-f]{64})?$')][string]$ExpectedPackageSha256,
    # The Kingmaker native-test reservation the public launcher holds for this
    # run (it keeps it); a real standalone deployment acquires its own first.
    [ValidatePattern('^([0-9a-f]{32})?$')][string]$ReservationToken,
    # The launcher's restoration obligations and its baseline step, run by the
    # transaction under its lock before staging (Enter-KbpRuntimeTransaction).
    [System.Collections.IDictionary]$Obligations,
    [scriptblock]$BeforeStaging,
    # What the entry created for this run (the launcher's settlement reads it).
    [hashtable]$Provenance
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1')
. (Join-Path $PSScriptRoot 'compatibility\CompatibilityProfile.Common.ps1')

$requestedWhatIf = [bool]$WhatIfPreference
$WhatIfPreference = $false
# A real standalone deployment reserves before any mutable read and keeps the
# reservation with the transaction it enters; a refusal before that releases.
$deployLease = $null
if ($null -eq $Provenance) { $Provenance = @{ created = $false } }
# Configuration only before the reservation; the installation is inspected under it.
$gameForLease = if ($KingmakerInstallDir) { [IO.Path]::GetFullPath($KingmakerInstallDir) } else { Get-KbpConfiguredGamePath }
$deployTargets = @($script:KbpRuntimeStagingRoot, $script:KbpRuntimeBackupRoot, $gameForLease)
if (-not [string]::IsNullOrEmpty($ReservationToken)) {
    # A forwarded reservation is validated first: exactly this run, state root and writer process.
    $deployIncident = Join-Path $script:KbpRuntimeStateRoot ('transactions\' + $RunId)
    # Before the journal exists, the run's evidence folder holds the incident.
    if (-not (Test-Path -LiteralPath $deployIncident) -and (Test-Path -LiteralPath (Join-Path $script:KbpRuntimeEvidenceRoot $RunId))) { $deployIncident = Join-Path $script:KbpRuntimeEvidenceRoot $RunId }
    # The borrowed reservation's pinned installation is the one deployed, read
    # from the same record read that verifies the holder.
    $forwarded = Assert-KbpNativeReservation -RunId $RunId -Token $ReservationToken -StateRoot $script:KbpRuntimeStateRoot -Targets $deployTargets `
        -IncidentDirectory $(if (Test-Path -LiteralPath $deployIncident) { $deployIncident } else { $null }) -Progress 'deployment admission' -PassThru
    if ($null -eq $forwarded -or ($null -ne $forwarded.PSObject.Properties['installation'] -and [string]$forwarded.installation -ine $gameForLease.TrimEnd('\'))) {
        throw "Run $RunId's reservation pins the installation $($forwarded.installation), not $gameForLease; nothing was deployed."
    }
}
elseif (-not $requestedWhatIf) {
    $deployLease = Enter-KbpNativeReservation -RunId $RunId -Purpose 'deploy-local' -StateRoot $script:KbpRuntimeStateRoot -Targets $deployTargets -Installation $gameForLease
    $ReservationToken = [string]$deployLease.token
}
try {
# The installation deployed is the one reserved (never another configuration read).
$KingmakerInstallDir = $gameForLease
if (-not (Test-Path -LiteralPath (Join-Path $KingmakerInstallDir 'Kingmaker.exe') -PathType Leaf)) {
    throw "The reserved Kingmaker folder does not contain Kingmaker.exe: $KingmakerInstallDir"
}
$deployValidation = Join-Path ([IO.Path]::GetTempPath()) ('kbp-deploy-validation-' + [Guid]::NewGuid().ToString('N') + '.json')
try {
    & (Join-Path $PSScriptRoot 'validate-package.ps1') -PackagePath $PackagePath -ReportPath $deployValidation
    $validatedPackageSha256 = [string](Get-Content -LiteralPath $deployValidation -Raw | ConvertFrom-Json).package_sha256
}
finally { Remove-Item -LiteralPath $deployValidation -Force -ErrorAction SilentlyContinue }
if ($ExpectedPackageSha256 -and $validatedPackageSha256 -cne $ExpectedPackageSha256) {
    throw "The package does not match the admitted digest $ExpectedPackageSha256."
}
if (-not $ExpectedPackageSha256) { $ExpectedPackageSha256 = $validatedPackageSha256 }
$compatibilityProfile = Get-KbpCompatibilityProfile $CompatibilityProfileId
[void](Assert-KbpInstallationPreflight -Profile $compatibilityProfile -Loader (Get-KbpLoaderIdentity $LoaderId) `
    -KingmakerInstallDir $gameForLease)
Assert-KbpNotRunning
Assert-KbpNoUnresolvedTransaction $script:KbpRuntimeStateRoot
$WhatIfPreference = $requestedWhatIf
if (-not $PSCmdlet.ShouldProcess(
    (Join-Path $KingmakerInstallDir 'Mods'),
    "transactionally stage Kingmaker Buff Planner for run $RunId")) {
    Write-Host 'Deployment preflight PASS; WhatIf made no runtime-state, staging, backup, game, or save mutation.'
    return
}

Enter-KbpRuntimeTransaction -PackagePath $PackagePath -KingmakerInstallDir $KingmakerInstallDir `
    -StateRoot $script:KbpRuntimeStateRoot -StagingRoot $script:KbpRuntimeStagingRoot `
    -BackupRoot $script:KbpRuntimeBackupRoot -RunId $RunId `
    -CompatibilityProfile $compatibilityProfile -ExpectedPackageSha256 $ExpectedPackageSha256 -ReservationToken $ReservationToken `
    -Obligations $Obligations -BeforeStaging $BeforeStaging -Provenance $Provenance -EvidenceRoot $script:KbpRuntimeEvidenceRoot
}
finally {
    # An own reservation stays with an entered (active) transaction; it is
    # released only when nothing of the run remains unresolved: the entry
    # created nothing (a pre-existing path of the run is not its residue), or
    # rolled back and verified what it created.
    if ($null -ne $deployLease) {
        if (-not $Provenance.created) { Exit-KbpNativeReservation -RunId $RunId -Token $deployLease.token -StateRoot $script:KbpRuntimeStateRoot -Targets $deployTargets }
        elseif (Test-KbpRunSettled $script:KbpRuntimeStateRoot $RunId $script:KbpRuntimeStagingRoot $script:KbpRuntimeBackupRoot $Provenance) {
            Complete-KbpRunReservation -StateRoot $script:KbpRuntimeStateRoot -RunId $RunId -Token $deployLease.token -Targets $deployTargets
        }
    }
}
