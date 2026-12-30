[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param([Parameter(Mandatory = $true)][ValidatePattern('\A[A-Za-z0-9._-]{0,99}[A-Za-z0-9_-]\z', Options = 'None')][string]$RunId,
    # As given to Enter-KingmakerCompatibilityProfile.ps1.
    [string]$KingmakerInstallDir)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$restore = Join-Path (Split-Path -Parent $PSScriptRoot) 'Restore-Local.ps1'
& $restore -RunId $RunId -KingmakerInstallDir $KingmakerInstallDir -WhatIf:$WhatIfPreference -Confirm:$false
