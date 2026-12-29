[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
    # Without it this is a read-only preview.
    [switch]$Close,
    [string]$PreviewSha256,
    [string]$ReviewedBy,
    [string]$Note
)

# Owner-only (docs/LAB-ADMINISTRATIVE-CLOSURE.md): closes one named
# transaction whose original state can no longer be verified. The default is
# a preview that checks everything and writes nothing. -Close needs the
# digest of a preview the owner has read, who reviewed it and what, and the
# run id typed at the keyboard; it checks everything again and writes one
# record. It restores, verifies and deletes nothing.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
. (Join-Path $PSScriptRoot 'RuntimeDisplayRecovery.ps1')
. (Join-Path $PSScriptRoot 'RuntimeAdministrativeClosure.ps1')

if (-not $Close) {
    Write-KbpClosurePreview (Get-KbpClosureAssessment $RunId)
    return
}
$record = Invoke-KbpAdministrativeClosure -RunId $RunId -PreviewSha256 $PreviewSha256 -ReviewedBy $ReviewedBy -Note $Note
if ($null -ne $record) { Write-Host "Closed as $($record.disposition), restorationVerified=$($record.restorationVerified): run=$RunId" }
