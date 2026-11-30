[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    # The SHA-256 of the reservation record exactly as the owner inspected it
    # (Get-FileHash -Algorithm SHA256).
    [Parameter(Mandatory = $true)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$RecordSha256
)

# The owner's exceptional retirement of a Kingmaker native-test reservation
# record (docs/VALIDATION-POLICY.md, "Owner procedure for a kept
# reservation"): only after the owner has resolved what the record reserved.
# Under the reservation mutex the record is opened without any sharing, the
# bytes read from that handle are hashed, and the same handle is deleted -
# only while they have exactly the SHA-256 named here and the record is
# unreadable (ambiguous) or this lab's own with an exited writer. A replaced,
# peer or live record is kept. No tool calls this; it never launches anything.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1')

$convention = Get-KbpReservationConvention
if (-not $PSCmdlet.ShouldProcess($convention.RecordPath, "remove the reservation record with SHA-256 $RecordSha256")) { return }
Remove-KbpReservationRecordIfUnchanged $convention $RecordSha256
Write-Host "Kingmaker native-test reservation record removed: $($convention.RecordPath)"
