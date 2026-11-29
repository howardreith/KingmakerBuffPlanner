[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [ValidateSet('mod-load-smoke', 'native-buff-catalog', 'ui-root-smoke', 'live-ui-bootstrap', 'ui-native-contract-probe', 'final-no-save-core', 'performance-probe', 'launch-render-diagnostic', 'menu-input-diagnostic', 'live-workspace-qual', 'live-workspace-reload', 'live-workspace-import', 'live-workspace-manual', 'live-cast-probe-select', 'live-cast-probe', 'live-advanced-inspect', 'live-cast-qual-select', 'live-cast-qual', 'live-classic-select', 'live-classic-cast', 'live-workspace-physical', 'live-workspace-removal', 'live-workspace-native-ui', 'live-heroism-fixture-prepare')][string]$Scenario = 'mod-load-smoke',
    [ValidateSet('native-only', 'call-of-the-wild', 'human-reproduction', 'full-user', 'advanced-gunslinger-0136')][string]$CompatibilityProfileId = 'native-only',
    # The measured loader row the run expects (compatibility/loaders), independent of the optional-mod profile.
    [ValidateSet('0.31.1', '0.32.4', 'owner-0.33.0', '0.33.4')][string]$LoaderId = 'owner-0.33.0',
    [ValidateRange(5, 1800)][int]$TimeoutSeconds = 180,
    [ValidateRange(5, 300)][int]$LaunchTimeoutSeconds = 60,
    [ValidateSet('animated', 'instant')][string]$ExecutionMode = 'instant',
    [ValidateRange(5, 60)][int]$PerformanceDurationSeconds = 20,
    [ValidateRange(0, 240)][double]$MinimumFramesPerSecond = 0,
    [switch]$DiagnosticDisableHudDiscovery,
    [bool]$ExitAfterCompletion = $true,
    [string]$SteamPath = 'C:\Program Files (x86)\Steam\steam.exe',
    [ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
    # Supervised manual-inspection hold (live-workspace-manual only): the
    # harness performs NO synthetic input; the host acknowledges
    # manual-ready and holds for the operator until manual-done.json /
    # manual-stop.json appears in the evidence directory or this deadline
    # passes (a deadline is never acceptance). RehearseDone exercises the
    # done path without an operator by writing the done marker 20 seconds
    # after manual-ready, clearly labeled as a rehearsal.
    [ValidateRange(30, 1200)][int]$ManualHoldSeconds = 300,
    [switch]$ManualRehearseDone,
    # Single-cast probe (live-cast-probe only): the OWNER's run-bound,
    # one-shot allowance file, kept outside the repository under the lab's
    # approvals directory. Without it the casting probe cannot be launched;
    # live-cast-probe-select never takes one and never constructs a
    # dispatch boundary.
    [string]$ProbeAllowancePath,
    # Guarded casting qualification (live-cast-qual only): the run-bound
    # schema-3 allowance under the lab approvals directory naming the exact
    # forecast projections (from a live-cast-qual-select run) and a 1..24
    # submission budget.
    [string]$QualificationAllowancePath,
    # Qualification recipe (qualification scenarios only): the selection
    # run defaults to zero-cost-mixed; a casting run takes its recipe from
    # the allowance, and when this is given as well it must name the same.
    [ValidateSet('zero-cost-mixed', 'finite-direct-mixed', 'group-mixed', 'enhanced-direct', 'ability-pool-direct', 'rod-extend-direct', 'shared-personal', 'shared-powerful', 'policy-shared-powerful', 'sticky-touch-direct', 'heroism-successor')][string]$QualificationRecipe,
    # Classic cast (live-classic-cast only): the run-bound kbp-classic-cast
    # allowance under the lab approvals directory naming the exact classic
    # plan digest (from a live-classic-select run), the casting mode and a
    # 1..24 submission budget.
    [string]$ClassicAllowancePath,
    # Physical cold-moon cast (live-workspace-physical only): the run-bound
    # kbp-cf-physical-cast allowance under the lab approvals directory,
    # naming the exact casting-first plan digest (from a physical select
    # run's cf-plan-digest.json), the casting mode and a 1..24 submission
    # budget. Without it the physical run is a selection run: the moon press
    # must be refused by the session lock.
    [string]$CfAllowancePath,
    # What the physical scenario expects of the moon press: 'select' (no
    # allowance; the press is refused by the lock and the plan digest is
    # published) or 'cast' (the allowance arms a single-use grant and the
    # press runs Long once), or 'problems' (a late-Draft fixture refuses
    # before dispatch and physically reveals/navigates the blockers).
    # Problems never takes or arms a casting allowance. 'spellbook' opens
    # the native spellbook with the game's own key binding, clicks the owned
    # Buff Planner button and closes the planner with Escape (three cycles
    # and one simulated recovery); it never takes a casting allowance.
    # 'combat' (0.4.0, WP4) is a selection run whose first moon press happens
    # while the host holds a party member in the game's combat state: it
    # must be refused for combat before dispatch, then the ordinary press is
    # refused by the lock. 'authoring' (0.4.0, WP3) is a selection run that
    # then performs the direct graph gestures (add, same-portrait remove,
    # retarget, provider change, Undo, nested Escape) through the OS
    # pointer. Neither takes a casting allowance. 'removal' (0.4.2, B) is a
    # selection run that, before the cold press, removes one spontaneous
    # spell from its caster's book through the game's own RemoveSpell and
    # spends every slot of another spell's level through the game's own
    # spend (in memory; nothing is saved to the game): the press must
    # retire exactly the removed spell's castings and keep the spent one's.
    # Only valid with -Scenario live-workspace-physical.
    [ValidateSet('cast', 'select', 'problems', 'spellbook', 'combat', 'authoring', 'removal')][string]$PhysicalExpectation = 'cast',
    # Fixture family: the approved automation pair (default) or the
    # owner-designated advanced copy. The advanced copy is loaded only by
    # non-casting scenarios and only when it matches its guarded bootstrap
    # manifest exactly.
    [ValidateSet('Automation', 'Advanced')][string]$FixtureFamily = 'Automation',
    # Game window mode for live-workspace-physical, live-workspace-qual and live-workspace-native-ui
    # (mission batch 3, section 10): the owner's own settings, or a borderless window of an
    # exact size through Unity's launch arguments. A size larger than this
    # session's display is refused before anything changes; the game's
    # registry key (Unity PlayerPrefs) is restored byte-exact after exit.
    # 0.5.1: the owner's 1920x1200 layout is an explicit windowed request,
    # not an inference from the mutable owner game setting.
    [ValidateSet('owner', 'windowed-1920x1200', 'windowed-1920x1080', 'windowed-2560x1440', 'windowed-1600x900', 'windowed-1280x720')][string]$DisplayMode = 'owner',
    # Native UI finish (live-workspace-native-ui only, required there): 'facts'
    # records the native contracts and the frames; 'qualify' also judges the
    # planner's native integration. Neither takes a casting allowance and
    # neither sends OS input.
    [ValidateSet('facts', 'qualify')][string]$NativeUiStage,
    [ValidateSet('enGB', 'zhCN')][string]$AcceptanceGameLocale,
    [ValidateSet('enGB', 'zhCN')][string]$AcceptancePlannerLanguage,
    [ValidateSet('absent', 'present')][string]$HeroismCondition
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (($AcceptanceGameLocale -or $AcceptancePlannerLanguage) -and ($Scenario -ine 'live-workspace-native-ui' -or $DisplayMode -ieq 'owner')) {
    $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
        [ArgumentException]::new('Language fixtures require the windowed native UI scenario and its registry rollback.'),
        'KBP_LOCALE_SCENARIO', [System.Management.Automation.ErrorCategory]::InvalidArgument, $Scenario))
}
if ($Scenario -ieq 'live-heroism-fixture-prepare') {
    if ($FixtureFamily -ine 'Automation' -or $CompatibilityProfileId -ine 'full-user' -or
        [string]::IsNullOrWhiteSpace($HeroismCondition) -or $TimeoutSeconds -lt 900) {
        throw 'KBP_HEROISM_FIXTURE_SCOPE: preparation requires Automation, full-user, an explicit HeroismCondition, and timeout >=900.'
    }
} elseif (-not [string]::IsNullOrWhiteSpace($HeroismCondition)) {
    throw 'KBP_HEROISM_FIXTURE_SCENARIO: HeroismCondition is only valid for live-heroism-fixture-prepare.'
}
if ($DisplayMode -ine 'owner' -and $Scenario -ine 'live-workspace-physical' -and
    $Scenario -ine 'live-workspace-qual' -and $Scenario -ine 'live-workspace-native-ui') {
    $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
        [ArgumentException]::new('-DisplayMode requires live-workspace-physical, live-workspace-qual or live-workspace-native-ui.'),
        'KBP_DISPLAY_MODE_SCENARIO', [System.Management.Automation.ErrorCategory]::InvalidArgument, $Scenario))
}
# Pure native-UI argument checks precede imports, package/source validation
# and live purity. ValidateSet accepts casing variants; use insensitive checks
# here, then retain the canonicalization below for the rest of the launcher.
if ($Scenario -ieq 'live-workspace-native-ui') {
    if ([string]::IsNullOrWhiteSpace($NativeUiStage)) {
        $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
            [ArgumentException]::new('live-workspace-native-ui requires an explicit -NativeUiStage (facts or qualify).'),
            'KBP_NATIVE_UI_STAGE_REQUIRED', [System.Management.Automation.ErrorCategory]::InvalidArgument, $Scenario))
    }
    if ($FixtureFamily -ieq 'Advanced' -or $CompatibilityProfileId -ieq 'advanced-gunslinger-0136') {
        $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
            [ArgumentException]::new('The advanced copy may only be loaded by its approved scenarios; refused: live-workspace-native-ui. Its profile is also restricted to that copy.'),
            'KBP_NATIVE_UI_FIXTURE', [System.Management.Automation.ErrorCategory]::InvalidArgument, $FixtureFamily))
    }
    if ($TimeoutSeconds -lt 600) {
        $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
            [ArgumentException]::new('TimeoutSeconds must be at least 600 for live-workspace-native-ui (boot/load plus the probe deadline).'),
            'KBP_NATIVE_UI_TIMEOUT', [System.Management.Automation.ErrorCategory]::InvalidArgument, $TimeoutSeconds))
    }
}
elseif (-not [string]::IsNullOrWhiteSpace($NativeUiStage)) {
    $PSCmdlet.ThrowTerminatingError([System.Management.Automation.ErrorRecord]::new(
        [ArgumentException]::new('-NativeUiStage is only valid with -Scenario live-workspace-native-ui.'),
        'KBP_NATIVE_UI_STAGE_SCENARIO', [System.Management.Automation.ErrorCategory]::InvalidArgument, $Scenario))
}
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
. (Join-Path $PSScriptRoot 'compatibility\CompatibilityProfile.Common.ps1')

$requestedWhatIf = [bool]$WhatIfPreference
$WhatIfPreference = $false
# Kingmaker native-test reservation (docs/NATIVE-RESERVATION.md): a real run
# reserves before any mutable read (session display, installed loader, saves,
# Steam safety, run-ID availability) and holds it for the whole process; the
# in-process deployment and restoration borrow it for exactly this run. It is
# released last, after the final process observation and only when the run's
# restoration is verified; a refusal before any shared change releases it;
# anything else keeps it for the owner. WhatIf never reserves.
# An allowance-bound scenario needs the explicit run ID its allowance names
# (an argument check, before anything is reserved or read).
if (@('live-cast-probe', 'live-cast-qual', 'live-classic-cast', 'live-workspace-physical') -contains $Scenario -and [string]::IsNullOrWhiteSpace($RunId)) {
    throw "$($Scenario.ToLowerInvariant()) requires an explicit -RunId matching the allowance."
}
$launchRunId = if ([string]::IsNullOrWhiteSpace($RunId)) {
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ') + '-' + $Scenario
} else { $RunId }
$launchLease = $null
$launchLeaseSettled = $false
# What the transaction this run enters creates; nothing shared changes
# before it, so it decides whether a stop leaves work of this run.
$launchProvenance = @{ created = $false }
# Configuration only (GamePath.props), never an installation probe, before the reservation.
$launchTargets = @($script:KbpRuntimeStateRoot, $script:KbpRuntimeStagingRoot, $script:KbpRuntimeBackupRoot,
    $script:KbpRuntimeEvidenceRoot, (Get-KbpConfiguredGamePath))
if (-not $requestedWhatIf) {
    $launchLease = Enter-KbpNativeReservation -RunId $launchRunId -Purpose 'runtime-launch' -StateRoot $script:KbpRuntimeStateRoot -Targets $launchTargets -Installation ([string]$launchTargets[-1])
}
$launchLeaseLost = $null
$launchLatch = $null
# A fresh ownership check (never cached) before each shared action, through
# one latch: the first loss - this process's, or one a borrowed helper (the
# deployment, the restoration) recorded as the run's incident - is terminal
# for every later shared action of this run.
function Test-KbpLaunchLease([string]$Progress = 'launcher') {
    if ($null -eq $launchLease) { return $true }
    $owned = Test-KbpLeaseLatch $launchLatch $Progress
    if (-not $owned -and $null -eq $script:launchLeaseLost) { $script:launchLeaseLost = $launchLatch.Lost }
    return $owned
}
try {
# The latch begins inside the cleanup protection of the reservation.
if ($null -ne $launchLease) { Invoke-KbpTestPause 'launch-initialization' }
if ($null -ne $launchLease) { $launchLatch = New-KbpLeaseLatch $launchRunId ([string]$launchLease.token) $script:KbpRuntimeStateRoot $launchTargets }
if ($null -ne $launchLease) { Invoke-KbpTestPause 'launch-reserved' }
# Offline tests only: a launcher under private test lab roots stops here,
# before any installation, save, display, registry or Steam access.
if ($null -ne $script:KbpTestGamePath) { throw 'Stopped at the private test boundary (no installation, save, display, registry or Steam access).' }
# The installation the run accesses is the one it reserved.
if ($null -ne $launchLease -and [IO.Path]::GetFullPath((Get-KbpGamePath)).TrimEnd('\') -ine [string]$launchTargets[-1]) {
    throw "The configured Kingmaker folder resolves elsewhere than the reserved one ($($launchTargets[-1])); nothing was read."
}
# Review of f7726c9..1332ed8, P3-J: ValidateSet binds case-insensitively,
# but every later comparison is case-sensitive; continue with the
# canonical spelling of each value (for example -Scenario LIVE-CAST-QUAL).
foreach ($canonicalName in @('Scenario', 'CompatibilityProfileId', 'ExecutionMode', 'FixtureFamily', 'QualificationRecipe', 'DisplayMode', 'NativeUiStage', 'HeroismCondition', 'AcceptanceGameLocale', 'AcceptancePlannerLanguage')) {
    $bound = Get-Variable -Name $canonicalName -ValueOnly -ErrorAction SilentlyContinue
    if ([string]::IsNullOrEmpty([string]$bound)) { continue }
    $validSet = @((Get-Command -Name $PSCommandPath).Parameters[$canonicalName].Attributes |
        Where-Object { $_ -is [System.Management.Automation.ValidateSetAttribute] } |
        ForEach-Object { $_.ValidValues })
    $canonical = @($validSet | Where-Object { [string]$_ -ieq [string]$bound })
    if ($canonical.Count -eq 1) { Set-Variable -Name $canonicalName -Value ([string]$canonical[0]) }
}
$root = Get-KbpRepositoryRoot
$version = Get-KbpVersion
$package = (Resolve-Path -LiteralPath (Join-Path $root "artifacts\local-runtime\$version\KingmakerBuffPlanner-$version-local-runtime.zip")).Path
& (Join-Path $PSScriptRoot 'Validate-Source.ps1')
& (Join-Path $PSScriptRoot 'validate-package.ps1') -PackagePath $package
$gitStatus = @(& git -C $root status --porcelain)
if ($LASTEXITCODE -ne 0 -or @($gitStatus).Count -ne 0) { throw 'Runtime qualification requires a clean Git worktree.' }
$buildManifest = Read-KbpBuildManifest $package
$probeAllowanceJson = $null
if ($Scenario -ceq 'live-cast-probe') {
    if ([string]::IsNullOrWhiteSpace($ProbeAllowancePath)) {
        throw "live-cast-probe requires -ProbeAllowancePath (the owner's run-bound one-shot allowance)."
    }
    if ([string]::IsNullOrWhiteSpace($RunId)) { throw 'live-cast-probe requires an explicit -RunId matching the allowance.' }
    if ($ExecutionMode -cne 'instant') { throw 'live-cast-probe runs in instant mode only.' }
    $approvalsRoot = [IO.Path]::GetFullPath((Join-Path $root '..\..\approvals')).TrimEnd('\') + '\'
    $allowanceFull = [IO.Path]::GetFullPath($ProbeAllowancePath)
    if (-not $allowanceFull.StartsWith($approvalsRoot, [StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $allowanceFull -PathType Leaf)) {
        throw "The probe allowance must be an existing file under $approvalsRoot"
    }
    $probeAllowanceJson = [IO.File]::ReadAllText($allowanceFull)
    # Review N1: run id, commit, one submission AND the frozen package/DLL/
    # MVID must all match this build before anything is deployed; the host
    # re-measures the loaded DLL and MVID before any submission.
    $allowanceRefusal = Get-KbpProbeAllowanceBuildRefusal -AllowanceJson $probeAllowanceJson `
        -RunId $RunId -BuildManifest $buildManifest
    if ($null -ne $allowanceRefusal) { throw "The probe allowance was refused: $allowanceRefusal" }
}
elseif (-not [string]::IsNullOrWhiteSpace($ProbeAllowancePath)) {
    throw '-ProbeAllowancePath is only valid with -Scenario live-cast-probe.'
}
$qualificationAllowanceJson = $null
if ($Scenario -ceq 'live-cast-qual') {
    if ([string]::IsNullOrWhiteSpace($QualificationAllowancePath)) {
        throw 'live-cast-qual requires -QualificationAllowancePath (the run-bound qualification allowance).'
    }
    if ([string]::IsNullOrWhiteSpace($RunId)) { throw 'live-cast-qual requires an explicit -RunId matching the allowance.' }
    # The casting run executes in the mode its allowance approves (the
    # selection run is mode-independent: projections do not sign it).
    $qualificationApprovals = [IO.Path]::GetFullPath((Join-Path $root '..\..\approvals')).TrimEnd('\') + '\'
    $qualificationFull = [IO.Path]::GetFullPath($QualificationAllowancePath)
    if (-not $qualificationFull.StartsWith($qualificationApprovals, [StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $qualificationFull -PathType Leaf)) {
        throw "The qualification allowance must be an existing file under $qualificationApprovals"
    }
    $qualificationAllowanceJson = [IO.File]::ReadAllText($qualificationFull)
    $qualificationRefusal = Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $qualificationAllowanceJson `
        -RunId $RunId -BuildManifest $buildManifest -Recipe $QualificationRecipe -ExecutionMode $ExecutionMode
    if ($null -ne $qualificationRefusal) { throw "The qualification allowance was refused: $qualificationRefusal" }
}
elseif (-not [string]::IsNullOrWhiteSpace($QualificationAllowancePath)) {
    throw '-QualificationAllowancePath is only valid with -Scenario live-cast-qual.'
}
if ($Scenario -ceq 'live-workspace-physical' -and $TimeoutSeconds -lt 900) {
    throw "TimeoutSeconds must be at least 900 for $Scenario (boot/load plus the physical sequence); got $TimeoutSeconds."
}
$classicAllowanceJson = $null
if ($Scenario -ceq 'live-classic-cast') {
    if ([string]::IsNullOrWhiteSpace($ClassicAllowancePath)) {
        throw 'live-classic-cast requires -ClassicAllowancePath (the run-bound classic allowance).'
    }
    if ([string]::IsNullOrWhiteSpace($RunId)) { throw 'live-classic-cast requires an explicit -RunId matching the allowance.' }
    $classicApprovals = [IO.Path]::GetFullPath((Join-Path $root '..\..\approvals')).TrimEnd('\') + '\'
    $classicFull = [IO.Path]::GetFullPath($ClassicAllowancePath)
    if (-not $classicFull.StartsWith($classicApprovals, [StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $classicFull -PathType Leaf)) {
        throw "The classic allowance must be an existing file under $classicApprovals"
    }
    $classicAllowanceJson = [IO.File]::ReadAllText($classicFull)
    $classicRefusal = Get-KbpClassicAllowanceBuildRefusal -AllowanceJson $classicAllowanceJson `
        -RunId $RunId -BuildManifest $buildManifest -ExecutionMode $ExecutionMode
    if ($null -ne $classicRefusal) { throw "The classic allowance was refused: $classicRefusal" }
}
elseif (-not [string]::IsNullOrWhiteSpace($ClassicAllowancePath)) {
    throw '-ClassicAllowancePath is only valid with -Scenario live-classic-cast.'
}
$cfAllowanceJson = $null
if ($Scenario -ceq 'live-workspace-physical') {
    if ($PhysicalExpectation -ceq 'cast') {
        if ([string]::IsNullOrWhiteSpace($CfAllowancePath)) {
            throw 'live-workspace-physical requires -CfAllowancePath when -PhysicalExpectation is cast (the run-bound allowance).'
        }
        if ([string]::IsNullOrWhiteSpace($RunId)) { throw 'live-workspace-physical requires an explicit -RunId matching the allowance.' }
        $cfApprovals = [IO.Path]::GetFullPath((Join-Path $root '..\..\approvals')).TrimEnd('\') + '\'
        $cfFull = [IO.Path]::GetFullPath($CfAllowancePath)
        if (-not $cfFull.StartsWith($cfApprovals, [StringComparison]::OrdinalIgnoreCase) -or
            -not (Test-Path -LiteralPath $cfFull -PathType Leaf)) {
            throw "The casting-first allowance must be an existing file under $cfApprovals"
        }
        $cfAllowanceJson = [IO.File]::ReadAllText($cfFull)
        $cfRefusal = Get-KbpCfAllowanceBuildRefusal -AllowanceJson $cfAllowanceJson `
            -RunId $RunId -BuildManifest $buildManifest -ExecutionMode $ExecutionMode
        if ($null -ne $cfRefusal) { throw "The casting-first allowance was refused: $cfRefusal" }
    }
    elseif (-not [string]::IsNullOrWhiteSpace($CfAllowancePath)) {
        throw '-CfAllowancePath is only valid with -PhysicalExpectation cast.'
    }
}
else {
    if (-not [string]::IsNullOrWhiteSpace($CfAllowancePath)) {
        throw '-CfAllowancePath is only valid with -Scenario live-workspace-physical.'
    }
    if ($PhysicalExpectation -cne 'cast') {
        throw '-PhysicalExpectation is only valid with -Scenario live-workspace-physical.'
    }
}
$displaySize = $null
$admissionDisplaySnapshot = $null
if ($DisplayMode -cne 'owner') {
    $displaySize = $DisplayMode.Substring('windowed-'.Length)
    $admissionDisplaySnapshot = Get-KbpSessionDisplaySnapshot
    $sessionDisplay = [string]$admissionDisplaySnapshot.primarySize
    if (-not (Test-KbpDisplayModeSupported -Size $displaySize -DisplaySize $sessionDisplay)) {
        throw "DisplayMode $DisplayMode is unsupported on this session's display ($sessionDisplay); nothing was changed."
    }
}
if (($Scenario -ceq 'live-classic-cast' -or $Scenario -ceq 'live-classic-select') -and
    $TimeoutSeconds -lt 900) {
    throw "TimeoutSeconds must be at least 900 for $Scenario (boot/load plus the classic run deadline); got $TimeoutSeconds."
}
if (-not [string]::IsNullOrWhiteSpace($QualificationRecipe) -and
    $Scenario -cne 'live-cast-qual' -and $Scenario -cne 'live-cast-qual-select') {
    throw '-QualificationRecipe is only valid with -Scenario live-cast-qual-select or live-cast-qual.'
}
# Re-review (harness): the rehearsal of the manual session is that session's.
if ($ManualRehearseDone -and $Scenario -cne 'live-workspace-manual') {
    throw '-ManualRehearseDone is only valid with -Scenario live-workspace-manual.'
}
# Review P2-2: a qualification run needs the boot/load budget (600 s) plus
# its own deadline (240 s) inside the harness wait, or the harness would
# abandon a live run with the Mods folder unrestored.
if (($Scenario -ceq 'live-cast-qual' -or $Scenario -ceq 'live-cast-qual-select') -and
    $TimeoutSeconds -lt 900) {
    throw "TimeoutSeconds must be at least 900 for $Scenario (boot/load plus the qualification deadline); got $TimeoutSeconds."
}
# Review of f7726c9..1332ed8, P3-H: a probe waits up to 30 s for the world
# and has a 60 s run deadline after boot and load; the harness wait must
# cover them, or it would abandon a live run with the Mods folder
# unrestored.
# 0.4.2: live-workspace-removal (no synthetic input) needs the same boot/load
# budget plus its short press, open and close sequence; the native UI
# scenario likewise (its HUD, spellbook, popup and window sequence).
if (($Scenario -ceq 'live-cast-probe' -or $Scenario -ceq 'live-cast-probe-select' -or
        $Scenario -ceq 'live-workspace-reload' -or $Scenario -ceq 'live-workspace-removal' -or
        $Scenario -ceq 'live-workspace-native-ui') -and
    $TimeoutSeconds -lt 600) {
    throw "TimeoutSeconds must be at least 600 for $Scenario (boot/load plus the probe's world wait and deadline); got $TimeoutSeconds."
}
if ($Scenario -ceq 'live-cast-qual-select' -and $ExecutionMode -cne 'instant') {
    throw 'live-cast-qual-select runs in instant mode only.'
}
# The advanced copy: the non-casting scenarios, plus the allowance-bound
# casting qualification once a non-casting inspection of the same bound
# pair has passed (checked below, before anything is deployed).
$advancedScenarios = @('live-advanced-inspect', 'live-workspace-qual', 'live-workspace-manual', 'live-cast-qual-select')
if ($FixtureFamily -ceq 'Advanced' -and $advancedScenarios -cnotcontains $Scenario -and
    $Scenario -cne 'live-cast-qual') {
    throw ("The advanced copy may only be loaded by the non-casting scenarios (" +
        ($advancedScenarios -join ', ') + ") or an allowance-bound live-cast-qual; refused: $Scenario.")
}
# The advanced copy runs only under its own compatibility profile (the
# Gunslinger 0.0.136 installation its seed was created under), and that
# profile only with the advanced copy (mission batch 3, section 5): the
# automation configuration never runs that seed to make a guard pass.
if (($FixtureFamily -ceq 'Advanced') -ne ($CompatibilityProfileId -ceq 'advanced-gunslinger-0136')) {
    throw ("The advanced copy runs only with -CompatibilityProfileId advanced-gunslinger-0136, and that " +
        "profile only with -FixtureFamily Advanced; refused: $FixtureFamily with $CompatibilityProfileId.")
}
$compatibilityProfile = Get-KbpCompatibilityProfile $CompatibilityProfileId
# Preflight, before anything is deployed: the profile's optional-mod fixtures and the selected loader row.
$loaderIdentity = Get-KbpLoaderIdentity $LoaderId
$installedLoader = Assert-KbpInstallationPreflight -Profile $compatibilityProfile -Loader $loaderIdentity -KingmakerInstallDir ([string]$launchTargets[-1])
$expectedOptionalMods = @($compatibilityProfile.mods | ForEach-Object {
    [ordered]@{
        ummId = $_.ummId
        version = $_.version
        assemblyName = $_.assemblyName
        assemblySha256 = if ($_.PSObject.Properties.Name -contains 'loadedAssemblySha256') {
            $_.loadedAssemblySha256
        } else { $_.assemblySha256 }
    }
})
$savePair = if ($Scenario -ceq 'live-ui-bootstrap' -or $Scenario -ceq 'live-workspace-qual' -or
    $Scenario -ceq 'live-workspace-reload' -or $Scenario -ceq 'live-workspace-import' -or
    $Scenario -ceq 'live-workspace-manual' -or
    $Scenario -ceq 'live-cast-probe-select' -or $Scenario -ceq 'live-cast-probe' -or
    $Scenario -ceq 'live-advanced-inspect' -or $Scenario -ceq 'live-cast-qual-select' -or
    $Scenario -ceq 'live-cast-qual' -or $Scenario -ceq 'live-classic-select' -or
    $Scenario -ceq 'live-classic-cast' -or $Scenario -ceq 'live-workspace-physical' -or
    $Scenario -ceq 'live-workspace-removal' -or $Scenario -ceq 'live-workspace-native-ui' -or
    $Scenario -ceq 'live-heroism-fixture-prepare') {
    Get-KbpDisposableSavePair -Family $FixtureFamily } else { $null }
$advancedBinding = if ($FixtureFamily -ceq 'Advanced') { Assert-KbpAdvancedFixtureBinding -Pair $savePair } else { $null }
$advancedInspectionRunId = if ($FixtureFamily -ceq 'Advanced' -and $Scenario -ceq 'live-cast-qual') {
    Assert-KbpAdvancedInspectionPassed -Binding $advancedBinding -Pair $savePair `
        -ProfileId $CompatibilityProfileId `
        -CompatibilityIdentity (Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity)
} else { $null }
# Review C5: a casting allowance must name this profile, its exact identity
# and this WORKING save; anything else is refused before any deployment.
$allowanceWorkingSha256 = if ($null -eq $savePair) { $null } else { [string]$savePair.working.sha256 }
$allowanceGameId = if ($null -eq $savePair) { $null } else { [string]$savePair.working.gameId }
if ($null -ne $qualificationAllowanceJson) {
    $bindingRefusal = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $qualificationAllowanceJson `
        -ProfileId $CompatibilityProfileId -CompatibilityIdentity (Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity) `
        -WorkingSaveSha256 $allowanceWorkingSha256 -FixtureGameId $allowanceGameId
    if ($null -ne $bindingRefusal) { throw "The qualification allowance was refused: $bindingRefusal" }
}
if ($null -ne $probeAllowanceJson) {
    $bindingRefusal = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $probeAllowanceJson `
        -ProfileId $CompatibilityProfileId -CompatibilityIdentity (Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity) `
        -WorkingSaveSha256 $allowanceWorkingSha256
    if ($null -ne $bindingRefusal) { throw "The probe allowance was refused: $bindingRefusal" }
}
if ($null -ne $classicAllowanceJson) {
    $bindingRefusal = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $classicAllowanceJson `
        -ProfileId $CompatibilityProfileId -CompatibilityIdentity (Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity) `
        -WorkingSaveSha256 $allowanceWorkingSha256 -FixtureGameId $allowanceGameId
    if ($null -ne $bindingRefusal) { throw "The classic allowance was refused: $bindingRefusal" }
}
if ($null -ne $cfAllowanceJson) {
    $bindingRefusal = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $cfAllowanceJson `
        -ProfileId $CompatibilityProfileId -CompatibilityIdentity (Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity) `
        -WorkingSaveSha256 $allowanceWorkingSha256 -FixtureGameId $allowanceGameId
    if ($null -ne $bindingRefusal) { throw "The casting-first allowance was refused: $bindingRefusal" }
}
$steamSafety = Assert-KbpSteamSafety -SteamPath $SteamPath
& (Join-Path $PSScriptRoot 'Deploy-Local.ps1') -PackagePath $package -ExpectedPackageSha256 $buildManifest.packageSha256 `
    -RunId 'runtime-whatif-preflight' -CompatibilityProfileId $CompatibilityProfileId -LoaderId $LoaderId `
    -KingmakerInstallDir ([string]$launchTargets[-1]) -WhatIf -Confirm:$false
$WhatIfPreference = $requestedWhatIf
$shouldProceed = $false
$decisionFailure = $null
try {
    $shouldProceed = $PSCmdlet.ShouldProcess(
        'Steam App ID 640820 and exact live Mods transaction',
        "run guarded $Scenario for version $version")
}
catch [NullReferenceException] {
    # powershell.exe -File cannot evaluate a confirmation decision in a
    # top-level script (NullReferenceException; -Command/direct
    # invocations work). A decision that cannot be evaluated is a
    # REFUSED decision for real runs. A -WhatIf request is exempt only
    # because its outcome is deterministically negative: honoring it can
    # never create permission to stage, deploy, or launch.
    if ([bool]$WhatIfPreference) {
        $shouldProceed = $false
    }
    else {
        $decisionFailure = $_.Exception
    }
}
if ($null -ne $decisionFailure) {
    throw ("Runtime launch decision could not be evaluated under powershell.exe -File (" +
        $decisionFailure.Message + "). Invoke the launcher from PowerShell directly, e.g. " +
        "& 'scripts/Invoke-KingmakerRuntimeTest.ps1' -Scenario <scenario>, so the guarded " +
        "confirmation decision is honored. Nothing was staged, deployed, launched, or modified.")
}
if (-not $shouldProceed) {
    Write-Host 'Runtime WhatIf preflight PASS; no evidence, deployment, process, game, mod, or save mutation occurred.'
    return
}

if ($Scenario -ceq 'live-workspace-manual' -and
    $TimeoutSeconds -lt ($ManualHoldSeconds + 420)) {
    throw "TimeoutSeconds must be at least ManualHoldSeconds + 420 (boot/load budget); got $TimeoutSeconds for hold $ManualHoldSeconds."
}
$ConfirmPreference = 'None'
$WhatIfPreference = $false
$runId = $launchRunId
$evidence = Join-Path $script:KbpRuntimeEvidenceRoot $runId
$transactionRecord = Join-Path $script:KbpRuntimeStateRoot "transactions\$runId"
if ((Test-Path -LiteralPath $evidence) -or (Test-Path -LiteralPath $transactionRecord)) {
    throw "Runtime run ID is already present and cannot be reused: $runId"
}
$transactionEntered = $false
$process = $null
# Final review C1: no run starts while an earlier run's protected-save
# violation waits for the owner's review.
Assert-KbpNoUnacknowledgedSaveViolation
New-Item -ItemType Directory -Path $evidence | Out-Null
# Protected-save comparison: every save-folder file once this run holds its
# deployment lock (below), compared before the lock is released. Only the
# run WORKING copy may change; a changed or removed file always fails the
# run, and a new file (for example an autosave) fails an advanced-copy run
# and is recorded otherwise.
$protectedSaveRoot = Join-Path $env:USERPROFILE 'AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\Saved Games'
$protectedBefore = $null
$completionRecord = $null
$protectedSaveFailure = $null
$protectedSavesCompared = $false
$protectedBaselinePath = $null
$completionFailure = $null
# A display mode changes the game's registry settings for this run only; the
# key is recorded once this run holds the lock (below) and kept beside its
# transaction.
$displayRegistryPath = $null
$displayPhysicalPath = $null
$displayPhysicalBefore = $null
$screenEvidence = $null
$screenEvidenceFailure = $null
$displayFailure = $null
$restoreFailure = $null
$reservationFailure = $null
$runFailure = $null
$runSucceeded = $false
$result = $null
try {
    # Pure checks under the reservation, before any shared change (a refusal
    # here releases it): the WORKING save still has its bound bytes and the
    # display mode still fits the session.
    if ($null -ne $savePair -and (Get-KbpSha256 ([string]$savePair.working.path)) -cne [string]$savePair.working.sha256) {
        throw "The WORKING save no longer has its bound bytes: $($savePair.working.fileName)"
    }
    if ($null -ne $displaySize -and -not (Test-KbpDisplayModeSupported -Size $displaySize -DisplaySize ([string](Get-KbpSessionDisplaySnapshot).primarySize))) {
        throw "DisplayMode $DisplayMode no longer fits the session display; nothing was launched."
    }
    # The run's restoration obligations, journaled with the transaction's
    # first state (before any is incurred), so release requires their typed
    # completion evidence.
    $runObligations = [ordered]@{}
    if ($null -ne $savePair) { $runObligations.protectedSaves = Join-Path $transactionRecord 'protected-saves-before.json' }
    if ($Scenario -ceq 'live-heroism-fixture-prepare' -and $null -ne $savePair) { $runObligations.heroismPreparation = Join-Path $evidence 'heroism-preparation-transaction.json' }
    if ($null -ne $displaySize) {
        $runObligations.displayPhysical = Join-Path $transactionRecord 'display-physical.json'
        $runObligations.displayRegistry = Join-Path $transactionRecord 'display-registry.json'
    }
    # Final review C2 and its re-reviews: every restoration baseline is taken
    # by the transaction once this run holds its deployment lock (the other
    # lab checks it) and before anything is staged, and is durable before it
    # returns: the saves (the WORKING save, bound above and by any allowance,
    # re-read as bytes), the Heroism preimage, the session display and the
    # game registry key, each observed there.
    $launchCapture = @{}
    $launchRegistryKey = $script:KbpGameRegistryKey
    $launchBaselines = {
        param([string]$TransactionDirectory)
        if ($null -ne $displaySize) {
            $displayLocked = Get-KbpSessionDisplaySnapshot
            if (-not (Test-KbpDisplayModeSupported -Size $displaySize -DisplaySize ([string]$displayLocked.primarySize))) {
                throw "DisplayMode $DisplayMode no longer fits the session display $($displayLocked.primarySize); nothing was launched."
            }
            $registryLocked = Get-KbpRegistryValueSnapshot -KeyPath $launchRegistryKey
        }
        if ($null -ne $savePair) {
            $savesLocked = Get-KbpSaveFolderSnapshot -SaveRoot $protectedSaveRoot
            $workingLocked = $savesLocked[[string]$savePair.working.fileName]
            if ($null -eq $workingLocked -or [string]$workingLocked.sha256 -cne [string]$savePair.working.sha256) {
                throw "The WORKING save changed after it was bound: $($savePair.working.fileName)"
            }
            $launchCapture.protectedBaselinePath = Save-KbpProtectedSaveBaseline -TransactionDirectory $TransactionDirectory `
                -RunId $runId -Scenario $Scenario -FixtureFamily $FixtureFamily `
                -WorkingFileName ([string]$savePair.working.fileName) -SaveRoot $protectedSaveRoot -Snapshot $savesLocked
            $launchCapture.protectedBaselineSha256 = $script:KbpLastWrittenJsonSha256
            $launchCapture.protectedBefore = $savesLocked
            if ($Scenario -ceq 'live-heroism-fixture-prepare') {
                Save-KbpHeroismWorkingBackup -WorkingPath $savePair.working.path -EvidenceDirectory $evidence `
                    -ExpectedSha256 $savePair.working.sha256 -RunId $runId
            }
        }
        if ($null -ne $displaySize) {
            # The physical state the run owns for verification, observed under
            # the lock; a pre-lock user change is not misattributed to the run.
            Save-KbpPhysicalDisplaySnapshotFile -Path (Join-Path $TransactionDirectory 'display-physical.json') `
                -Snapshot $displayLocked -RunId $runId -ExpectedWindowSize $displaySize
            $launchCapture.displayPhysicalBefore = $displayLocked
            $launchCapture.displayPhysicalPath = Join-Path $TransactionDirectory 'display-physical.json'
            $launchCapture.displayPhysicalSha256 = $script:KbpLastWrittenJsonSha256
            Save-KbpRegistrySnapshotFile -Path (Join-Path $TransactionDirectory 'display-registry.json') -KeyPath $launchRegistryKey `
                -Snapshot $registryLocked -RunId $runId
            $launchCapture.displayRegistryPath = Join-Path $TransactionDirectory 'display-registry.json'
            $launchCapture.displayRegistrySha256 = $script:KbpLastWrittenJsonSha256
        }
    }
    try {
        $statePath = & (Join-Path $PSScriptRoot 'Deploy-Local.ps1') -PackagePath $package -ExpectedPackageSha256 $buildManifest.packageSha256 `
            -RunId $runId -CompatibilityProfileId $CompatibilityProfileId -LoaderId $LoaderId -ReservationToken $launchLease.token `
            -Obligations $runObligations -BeforeStaging $launchBaselines -Provenance $launchProvenance -KingmakerInstallDir ([string]$launchTargets[-1]) `
            -Confirm:$false | Select-Object -Last 1
        $transactionEntered = $true
    }
    finally {
        # The baselines the transaction took are this run's. A transaction
        # that failed after its baseline step keeps this run's lock (it does
        # not roll back): the cleanup below settles it under that lock.
        $protectedBaselinePath = $launchCapture['protectedBaselinePath']
        $protectedBefore = $launchCapture['protectedBefore']
        $displayPhysicalBefore = $launchCapture['displayPhysicalBefore']
        $displayPhysicalPath = $launchCapture['displayPhysicalPath']
        $displayRegistryPath = $launchCapture['displayRegistryPath']
        if (-not $transactionEntered -and $launchProvenance.created -and
            (Test-Path -LiteralPath (Join-Path $transactionRecord 'transaction.json') -PathType Leaf)) {
            try { $transactionEntered = Test-KbpRunLockHeld -State (Read-KbpJson (Join-Path $transactionRecord 'transaction.json')) -RunId $runId } catch { }
        }
    }
    if ($null -ne $displaySize) {
        # The baselines above are the owner's exact state; the windowed values
        # apply to this run only and are restored by it (the game's saved
        # options otherwise override Unity's command-line screen flags).
        if (-not (Test-KbpLaunchLease 'before the windowed game settings')) { throw $launchLeaseLost }
        # Exactly the values written before the game starts are journaled
        # first (cleanup restores only those, while they still hold them).
        $plannedWrites = Get-KbpWindowedScreenWrites $displaySize
        $localeBytes = $null
        if ($AcceptanceGameLocale) {
            # The complete registry preimage is already durable under the transaction lock.
            $localeBytes = if ($AcceptanceGameLocale -ieq 'zhCN') { [Text.Encoding]::ASCII.GetBytes("zhCN`0") }
                else { [Text.Encoding]::ASCII.GetBytes("enGB`0") }
            $plannedWrites['LocalePref_h3990592140'] = Get-KbpRegistryCanonical 'Binary' ([byte[]]$localeBytes)
        }
        # The write-ahead intent, then the writes, then their completion.
        # Each value is journaled as attempted before and completed after its
        # write: cleanup restores only values the run wrote (or was writing).
        Set-KbpRunProgress $statePath 'registryWrite' -Values $plannedWrites
        $recordValue = New-KbpValueRecorder $statePath { param([string]$Name) if (-not (Test-KbpLaunchLease "before the game setting $Name")) { throw $script:launchLeaseLost } }
        Set-KbpWindowedScreenValues -KeyPath $script:KbpGameRegistryKey -Size $displaySize -OnValue $recordValue
        if ($AcceptanceGameLocale) {
            & $recordValue 'LocalePref_h3990592140' 'attempted'
            Set-ItemProperty -LiteralPath $script:KbpGameRegistryKey -Name 'LocalePref_h3990592140' -Type Binary -Value $localeBytes -ErrorAction Stop
            & $recordValue 'LocalePref_h3990592140' 'completed'
        }
        Set-KbpRunProgress $statePath 'registryWriteCompleted'
    }
    if ($AcceptancePlannerLanguage) {
        # Seed the same UMM preference a player saves. Only the freshly staged candidate may receive it.
        $mods = Join-Path ([string]$launchTargets[-1]) 'Mods'
        $sentinel = Get-Content -LiteralPath (Join-Path $mods '.kbp-runtime-sentinel.json') -Raw | ConvertFrom-Json
        if ($sentinel.runId -cne $runId -or $sentinel.statePath -cne $statePath) { throw 'Locale fixture requires the active candidate transaction.' }
        $settings = Join-Path $mods 'KingmakerBuffPlanner/Settings.xml'
        $preference = if ($AcceptancePlannerLanguage -ieq 'zhCN') { 'zhCN' } else { 'enGB' }
        if (-not (Test-KbpLaunchLease 'before the planner language setting')) { throw $launchLeaseLost }
        $file = [IO.File]::Open($settings, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try {
            $bytes = [Text.Encoding]::UTF8.GetBytes("<PlannerLanguageSettings><Language>$preference</Language></PlannerLanguageSettings>")
            $file.Write($bytes, 0, $bytes.Length)
        } finally { $file.Dispose() }
    }
    $scenarioParameters = if ($null -ne $savePair) { @{
        workingSaveName = $savePair.working.name; workingFileName = $savePair.working.fileName
        workingSha256 = $savePair.working.sha256; baselineSaveName = $savePair.baseline.name
        baselineFileName = $savePair.baseline.fileName; baselineSha256 = $savePair.baseline.sha256
        expectedGameName = $savePair.working.gameName; expectedGameId = $savePair.working.gameId
        executionMode = $ExecutionMode
    } } elseif ($Scenario -ceq 'performance-probe') { @{
        durationSeconds = $PerformanceDurationSeconds
        disableHudDiscovery = [bool]$DiagnosticDisableHudDiscovery
        minimumFramesPerSecond = $MinimumFramesPerSecond
    } } else { @{} }
    if ($Scenario -ceq 'live-workspace-manual') {
        # The manual scenario always stages the WORKING save pair; its hold
        # parameter merges into that parameter set (never replaces it).
        $scenarioParameters.manualHoldSeconds = $ManualHoldSeconds
        # Final review C5: a rehearsal is labelled in its own request.
        if ($ManualRehearseDone) { $scenarioParameters.manualRehearsal = $true }
    }
    if ($null -ne $probeAllowanceJson) {
        # The host re-parses the allowance strictly against this run id.
        $scenarioParameters.probeAllowance = $probeAllowanceJson
    }
    if ($null -ne $classicAllowanceJson) {
        # The host re-parses the classic allowance strictly against this run.
        $scenarioParameters.classicAllowance = $classicAllowanceJson
    }
    if ($null -ne $cfAllowanceJson) {
        # The host re-parses the casting-first allowance strictly against this run.
        $scenarioParameters.cfAllowance = $cfAllowanceJson
    }
    if ($Scenario -ceq 'live-workspace-physical') {
        # What the physical scenario expects of the moon press (see
        # -PhysicalExpectation): the host judges accordingly.
        $scenarioParameters.physicalExpectation = $PhysicalExpectation
        if ($PhysicalExpectation -ceq 'select') { $scenarioParameters.physicalSearchSchema = 2 }
        if ($PhysicalExpectation -ceq 'spellbook') { $scenarioParameters.physicalSpellbookSchema = 2 }
    }
    if ($null -ne $displaySize) {
        # The host judges the screen it actually got against this size.
        $scenarioParameters.expectedScreen = $displaySize
    }
    if ($Scenario -ceq 'live-workspace-native-ui') {
        # Which native UI stage the host records and judges.
        $scenarioParameters.nativeUiStage = $NativeUiStage
        if ($AcceptanceGameLocale) { $scenarioParameters.acceptanceGameLocale = $AcceptanceGameLocale }
        if ($AcceptancePlannerLanguage) { $scenarioParameters.acceptancePlannerLanguage = $AcceptancePlannerLanguage }
    }
    if ($Scenario -ceq 'live-heroism-fixture-prepare') { $scenarioParameters.heroismCondition = $HeroismCondition }
    if ($null -ne $qualificationAllowanceJson) {
        $scenarioParameters.qualificationAllowance = $qualificationAllowanceJson
    }
    if (-not [string]::IsNullOrWhiteSpace($QualificationRecipe)) {
        $scenarioParameters.qualificationRecipe = $QualificationRecipe
    }
    $request = New-KbpRuntimeRequest -RunId $runId -EvidenceDirectory $evidence -ExpectedLoader $loaderIdentity `
        -BuildManifest $buildManifest -TimeoutSeconds $TimeoutSeconds `
        -ExitAfterCompletion $ExitAfterCompletion -Scenario $Scenario `
        -ProfileId $CompatibilityProfileId -ExpectedOptionalMods $expectedOptionalMods `
        -ExpectedBlueprintGuids @($compatibilityProfile.expectedBlueprints) `
        -Parameters $scenarioParameters
    $requestPath = Join-Path $evidence 'runtime-request.json'
    # The decoded request retained before launch is the expectation the result is checked against (never re-read).
    $requestSnapshot = Save-KbpRuntimeRequest $requestPath $request
    $orchestration = [ordered]@{
        schemaVersion = 1; runId = $runId; scenario = $Scenario; profileId = $CompatibilityProfileId
        fixtureFamily = $FixtureFamily
        advancedBindingManifest = if ($null -eq $advancedBinding) { $null } else { $advancedBinding.manifestPath }
        advancedInspectionRunId = $advancedInspectionRunId
        status = 'IN PROGRESS'; stage = 'request-written'; steamSafety = $steamSafety
        manualRehearsal = [bool]$ManualRehearseDone
        packagePath = $package; packageSha256 = $buildManifest.packageSha256
        loaderIdentity = $loaderIdentity; installedLoaderObserved = $installedLoader
        transactionStatePath = $statePath; startedAtUtc = [DateTime]::UtcNow.ToString('o')
    }
    Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
    $preexisting = @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue | ForEach-Object Id)
    $arguments = @('-applaunch', '640820') + @(Get-KbpDisplayModeArguments -Size $displaySize) +
        @('-kbpRuntimeTestRequest', ('"' + $requestPath + '"'))
    if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }
    # The launch intent; a dispatch that definitely failed, or a game process
    # observed, is journaled as such; anything else stays indeterminate (the
    # game may still start) and keeps the launch receipts pending.
    Set-KbpRunProgress $statePath 'gameLaunch'
    if (-not (Test-KbpLaunchLease 'at the game launch dispatch')) { throw $launchLeaseLost }
    try { [void](Start-Process -FilePath $SteamPath -ArgumentList $arguments -PassThru) }
    catch { Set-KbpRunProgress $statePath 'gameLaunchFailed'; throw }
    $process = Wait-KbpNewKingmakerProcess -PreexistingIds $preexisting -TimeoutSeconds $LaunchTimeoutSeconds
    Set-KbpRunProgress $statePath 'gameLaunchObserved'
    $orchestration.stage = 'waiting-for-result'
    $orchestration.kingmakerProcessId = $process.Id
    $orchestration.kingmakerStartedAtUtc = $process.StartTime.ToUniversalTime().ToString('o')
    $processInfo = Get-CimInstance Win32_Process -Filter ("ProcessId = " + $process.Id) -ErrorAction SilentlyContinue
    if ($null -ne $processInfo) {
        $orchestration.kingmakerCommandLine = [string]$processInfo.CommandLine
        $orchestration.kingmakerSessionId = [int]$processInfo.SessionId
    }
    Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
    $resultPath = Join-Path $evidence 'runtime-result.json'
    # The reload scenario is the workspace scenario plus an in-game reload:
    # the same launcher input sequence (UMM dismiss, planner hotkey).
    $workspaceInputScenario = ($Scenario -ceq 'live-workspace-qual') -or ($Scenario -ceq 'live-workspace-reload') -or
        ($Scenario -ceq 'live-workspace-physical')
    $physicalInputScenario = ($Scenario -ceq 'live-ui-bootstrap') -or $workspaceInputScenario -or
        ($Scenario -ceq 'menu-input-diagnostic')
    $plannerHotkeySent = $false
    $ummDismissSent = $false
    $ummDismissRecoverySent = $false
    $ummDismissAttempts = 0
    $ummDismissSentAtUtc = [DateTime]::MinValue
    try {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class KbpPhysicalInput {
  // The game window is DPI-aware; this helper must see the same physical
  // pixel space or every windowed-mode client-rect/coordinate conversion
  // drifts by the DPI scale (the 1080-windowed run aimed up to ~53 px off
  // while fullscreen stayed within 2 px). Declaring awareness once, before
  // any coordinate math, makes GetClientRect/ClientToScreen/SetCursorPos
  // operate in physical pixels for the whole process.
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  static KbpPhysicalInput() { try { SetProcessDPIAware(); } catch { } }
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
  [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out Rect rect);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
  [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hWnd, ref Point point);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int command);
  [StructLayout(LayoutKind.Sequential)] public struct Point { public int X; public int Y; }
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left; public int Top; public int Right; public int Bottom; }
  public static void KeyDown(IntPtr window, byte key) {
    if (window == IntPtr.Zero || !Activate(window)) throw new InvalidOperationException("Kingmaker foreground activation failed.");
    if (GetForegroundWindow() != window) throw new InvalidOperationException("Kingmaker is not the verified foreground target; refusing blind input.");
    keybd_event(key, 0, 0, UIntPtr.Zero);
    lock (HeldKeys) { if (!HeldKeys.Contains(key)) HeldKeys.Add(key); }
  }
  public static void KeyUp(byte key) {
    keybd_event(key, 0, 2, UIntPtr.Zero);
    lock (HeldKeys) { HeldKeys.Remove(key); }
  }
  // Only keys THIS harness injected are tracked; release is idempotent and
  // never touches unrelated user-owned state.
  private static readonly System.Collections.Generic.List<byte> HeldKeys = new System.Collections.Generic.List<byte>();
  public static void ReleaseTrackedKeys() {
    byte[] keys;
    lock (HeldKeys) { keys = HeldKeys.ToArray(); HeldKeys.Clear(); }
    foreach (byte key in keys) { keybd_event(key, 0, 2, UIntPtr.Zero); }
  }
  public static string Move(IntPtr window, double x, double y, int unityWidth, int unityHeight) {
    if (window == IntPtr.Zero || !Activate(window)) throw new InvalidOperationException("Kingmaker foreground activation failed.");
    Rect rect;
    if (!GetClientRect(window, out rect)) throw new InvalidOperationException("Kingmaker client bounds lookup failed.");
    Point point = MapToClient(x, y, unityWidth, unityHeight, rect.Right, rect.Bottom);
    string mapping = DescribeMapping(unityWidth, unityHeight, rect.Right, rect.Bottom) +
      ";client=" + point.X + "," + point.Y;
    if (!ClientToScreen(window, ref point) || !SetCursorPos(point.X, point.Y)) throw new InvalidOperationException("Kingmaker cursor movement failed.");
    return mapping;
  }
  // Unity presents its surface aspect-preserved and centred in the client:
  // when the client's aspect differs (a 1920x1080 fullscreen surface on a
  // 1920x1200 desktop) the surface is letterboxed, not stretched -
  // beta-3c1c5d4ar13-w1080-01 saw Unity's cursor exactly the 60 px bar away
  // from a stretched mapping. Unity's y axis is bottom-up. Equal sizes and
  // uniform scales map exactly as before.
  public static Point MapToClient(double x, double y, int unityWidth, int unityHeight, int clientWidth, int clientHeight) {
    if (unityWidth <= 0 || unityHeight <= 0) throw new InvalidOperationException("Unity screen bounds are invalid.");
    if (clientWidth <= 0 || clientHeight <= 0) throw new InvalidOperationException("Kingmaker client bounds are invalid.");
    double scale = Math.Min((double)clientWidth / unityWidth, (double)clientHeight / unityHeight);
    double left = (clientWidth - unityWidth * scale) / 2.0;
    double top = (clientHeight - unityHeight * scale) / 2.0;
    int clientX = (int)Math.Round(left + x * scale);
    int clientY = (int)Math.Round(top + (unityHeight - y) * scale);
    return new Point {
      X = Math.Max(0, Math.Min(clientWidth - 1, clientX)),
      Y = Math.Max(0, Math.Min(clientHeight - 1, clientY))
    };
  }
  public static string DescribeMapping(int unityWidth, int unityHeight, int clientWidth, int clientHeight) {
    double scale = Math.Min((double)clientWidth / unityWidth, (double)clientHeight / unityHeight);
    int left = (int)Math.Round((clientWidth - unityWidth * scale) / 2.0);
    int top = (int)Math.Round((clientHeight - unityHeight * scale) / 2.0);
    return "surface=" + unityWidth + "x" + unityHeight + ";clientSize=" + clientWidth + "x" + clientHeight +
      ";scale=" + scale.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) +
      ";bars=" + left + "," + top;
  }
  private static bool Activate(IntPtr window) {
    if (GetForegroundWindow() == window) return true;
    // Foreground activation ONLY: no synthetic shell input of any kind.
    // If the OS foreground lock refuses, delivery fails closed rather than
    // injecting keys into whichever window currently owns focus.
    if (SetForegroundWindow(window)) return true;
    // Owner-authorized (2026-10-02) activation under an RDP-attached
    // session: the plain call is denied by the OS foreground lock even
    // when the owner is input-idle. Attaching this thread to the
    // foreground and target threads' input queues is the legitimate
    // activation route - still no synthetic shell input, and every
    // caller still verifies the foreground target before delivering.
    IntPtr foreground = GetForegroundWindow();
    if (foreground == IntPtr.Zero) return false;
    uint pid;
    uint foregroundThread = GetWindowThreadProcessId(foreground, out pid);
    uint targetThread = GetWindowThreadProcessId(window, out pid);
    uint ownThread = GetCurrentThreadId();
    if (foregroundThread == 0 || targetThread == 0 || ownThread == 0) return false;
    bool attachedForeground = AttachThreadInput(ownThread, foregroundThread, true);
    bool attachedTarget = AttachThreadInput(ownThread, targetThread, true);
    try {
      if (IsIconic(window)) ShowWindow(window, 9);
      return SetForegroundWindow(window);
    } finally {
      if (attachedForeground) AttachThreadInput(ownThread, foregroundThread, false);
      if (attachedTarget) AttachThreadInput(ownThread, targetThread, false);
    }
  }
  public static string RightClickAt(IntPtr window, double x, double y, int unityWidth, int unityHeight) {
    return ClickAt(window, x, y, unityWidth, unityHeight, 0x0008, 0x0010, "right-click");
  }
  public static string ClickAt(IntPtr window, double x, double y, int unityWidth, int unityHeight) {
    return ClickAt(window, x, y, unityWidth, unityHeight, 0x0002, 0x0004, "click");
  }
  private static string ClickAt(IntPtr window, double x, double y, int unityWidth, int unityHeight,
      uint down, uint up, string label) {
    // Kingmaker can warp the OS pointer while paused. The earlier hover move
    // therefore cannot authorize a later click: re-aim, verify the exact
    // client point, and inject immediately while the game owns foreground.
    if (window == IntPtr.Zero || !Activate(window) || GetForegroundWindow() != window)
      throw new InvalidOperationException("Kingmaker lost foreground before " + label + "; refusing blind click.");
    Rect client;
    if (!GetClientRect(window, out client))
      throw new InvalidOperationException("Kingmaker client bounds lookup failed before " + label + ".");
    Point target = MapToClient(x, y, unityWidth, unityHeight, client.Right, client.Bottom);
    string mapping = DescribeMapping(unityWidth, unityHeight, client.Right, client.Bottom) +
      ";client=" + target.X + "," + target.Y;
    Point screen = target;
    if (!ClientToScreen(window, ref screen) || !SetCursorPos(screen.X, screen.Y))
      throw new InvalidOperationException("Kingmaker cursor re-aim failed before " + label + ".");
    Point cursor;
    if (!GetCursorPos(out cursor) || !ScreenToClient(window, ref cursor))
      throw new InvalidOperationException("Kingmaker " + label + "-position verification failed.");
    if (Math.Abs(cursor.X - target.X) > 1 || Math.Abs(cursor.Y - target.Y) > 1)
      throw new InvalidOperationException("Cursor moved away from the requested Kingmaker target; refusing blind " + label + ".");
    mouse_event(down, 0, 0, 0, UIntPtr.Zero);
    mouse_event(up, 0, 0, 0, UIntPtr.Zero);
    return mapping + ";verifiedClient=" + cursor.X + "," + cursor.Y;
  }
  // Lowercase letters and digits only, each a verified foreground key press
  // (KeyDown refuses when the game is not the foreground window).
  public static void TypeText(IntPtr window, string text) {
    if (string.IsNullOrEmpty(text) || text.Length > 32) throw new InvalidOperationException("Physical typing needs 1..32 characters.");
    foreach (char c in text) {
      byte key;
      if (c >= 'a' && c <= 'z') key = (byte)('A' + (c - 'a'));
      else if (c >= '0' && c <= '9') key = (byte)c;
      else throw new InvalidOperationException("Physical typing accepts lowercase letters and digits only.");
      KeyDown(window, key);
      System.Threading.Thread.Sleep(30);
      KeyUp(key);
      System.Threading.Thread.Sleep(70);
    }
  }
  public static void Wheel(IntPtr window, int delta) {
    // The same ownership revalidation as a click.
    if (window == IntPtr.Zero || GetForegroundWindow() != window)
      throw new InvalidOperationException("Kingmaker lost foreground before the wheel; refusing blind input.");
    Point cursor;
    Rect client;
    if (!GetCursorPos(out cursor) || !GetClientRect(window, out client) || !ScreenToClient(window, ref cursor))
      throw new InvalidOperationException("Kingmaker wheel-position verification failed.");
    if (cursor.X < 0 || cursor.Y < 0 || cursor.X > client.Right || cursor.Y > client.Bottom)
      throw new InvalidOperationException("Cursor drifted outside Kingmaker client; refusing blind wheel.");
    mouse_event(0x0800, 0, 0, unchecked((uint)delta), UIntPtr.Zero);
  }
  // The game window's own focus loss: minimized, then restored and
  // activated again. The harness activates no other window; while the game
  // is minimized the OS gives the foreground to the next window in its
  // order, as it does for a player.
  public static string FocusCycle(IntPtr window) {
    if (window == IntPtr.Zero) throw new InvalidOperationException("No Kingmaker window.");
    ShowWindow(window, 6);
    System.Threading.Thread.Sleep(1500);
    bool minimized = IsIconic(window);
    bool lostForeground = GetForegroundWindow() != window;
    ShowWindow(window, 9);
    System.Threading.Thread.Sleep(750);
    bool active = Activate(window);
    return "minimized=" + minimized + ";lostForeground=" + lostForeground + ";restored=" + !IsIconic(window) +
      ";foreground=" + active;
  }
  public static string ClientCursor(IntPtr window) {
    Point point;
    if (!GetCursorPos(out point) || !ScreenToClient(window, ref point)) return "unavailable";
    return point.X.ToString() + "," + point.Y.ToString();
  }
  public static string WindowState(IntPtr window) {
    if (window == IntPtr.Zero) return "no-window";
    return "minimized=" + IsIconic(window) + ";foreground=" + (GetForegroundWindow() == window);
  }
}
'@
    $windowObservations = New-Object System.Collections.Generic.List[object]
    $physicalDeliveryAttempts = @{}
    $nextWindowSampleUtc = [DateTime]::UtcNow
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds + 15)
    # Final review C3: at the deadline the host is told to stop (abort.json;
    # it takes no further native submission and publishes a FAIL result),
    # and the launcher waits a bounded grace for that result.
    $abortWrittenUtc = $null
    }
    catch {
        # Preserve the exact pre-loop failure with its position and stack so
        # the finally's own Write-Error can never displace the diagnosis.
        $detail = $_.Exception.ToString() + [Environment]::NewLine +
            $_.InvocationInfo.PositionMessage + [Environment]::NewLine +
            (Get-PSCallStack | Out-String)
        [IO.File]::WriteAllText((Join-Path $evidence 'harness-preloop-error.txt'), $detail)
        throw
    }
    try {
    $manualReadySeen = $false
    $manualRehearsalDoneWritten = $false
    while (-not (Test-Path -LiteralPath $resultPath -PathType Leaf)) {
        $process.Refresh()
        if ($Scenario -ceq 'live-workspace-manual') {
            $manualReadyPath = Join-Path $evidence 'manual-ready.json'
            if (-not $manualReadySeen -and
                (Test-Path -LiteralPath $manualReadyPath -PathType Leaf)) {
                $manualReadySeen = $true
                Write-Host ("MANUAL-READY acknowledged; evidence: " + $manualReadyPath)
                if ($ManualRehearseDone) {
                    Write-Host "REHEARSAL: manual-done.json will be written 20s after manual-ready (labeled rehearsal)."
                }
            }
            if ($manualReadySeen -and $ManualRehearseDone -and
                -not $manualRehearsalDoneWritten) {
                $readyAt = (Get-Item -LiteralPath $manualReadyPath).LastWriteTimeUtc
                if ([DateTime]::UtcNow -ge $readyAt.AddSeconds(20)) {
                    $manualRehearsalDoneWritten = $true
                    [IO.File]::WriteAllText(
                        (Join-Path $evidence 'manual-done.json'),
                        '{"stage":"manual-done","by":"rehearsal"}' + [Environment]::NewLine)
                    Write-Host "REHEARSAL: manual-done.json written."
                }
            }
        }
        if ($process.HasExited) { throw 'Kingmaker exited before committing the atomic runtime result.' }
        if ([DateTime]::UtcNow -ge $deadline) {
            if ($null -eq $abortWrittenUtc) {
                $abortWrittenUtc = [DateTime]::UtcNow
                try {
                    [IO.File]::WriteAllText((Join-Path $evidence 'abort.json'),
                        ('{"stage":"abort","by":"launcher-deadline","atUtc":"' + $abortWrittenUtc.ToString('o') + '"}' +
                            [Environment]::NewLine))
                }
                catch { Write-Warning "Abort marker not written: $($_.Exception.Message)" }
                Write-Warning 'Runtime deadline reached: abort marker written; waiting up to 120 s for the game to stop the run.'
            }
            elseif ([DateTime]::UtcNow -ge $abortWrittenUtc.AddSeconds(120)) {
                throw 'Runtime result timed out and the abort marker was not honoured within 120 s; launched Kingmaker was left running and restoration is blocked.'
            }
        }
        if ([DateTime]::UtcNow -ge $nextWindowSampleUtc) {
            $nextWindowSampleUtc = [DateTime]::UtcNow.AddSeconds(5)
            # Passive observation only: a sampler failure must never abort the
            # guarded run or block the result/restore paths.
            try {
                $sample = [ordered]@{
                    atUtc = [DateTime]::UtcNow.ToString('o')
                    windowState = [KbpPhysicalInput]::WindowState($process.MainWindowHandle)
                    mainWindowTitle = $process.MainWindowTitle
                    responding = $process.Responding
                }
            } catch {
                $sample = [ordered]@{
                    atUtc = [DateTime]::UtcNow.ToString('o')
                    observationError = $_.Exception.Message
                }
            }
            $windowObservations.Add($sample)
            if ($windowObservations.Count -gt 60) { $windowObservations.RemoveAt(0) }
            # Do NOT wrap the generic List in @(); PowerShell 5.1's array-
            # subexpression binder fails on List[object] with
            # "Argument types do not match" (captured in menuinput-3 evidence).
            $orchestration['windowObservations'] = $windowObservations.ToArray()
            try { Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration } catch { }
        }
        $ummMarker = Join-Path $evidence 'umm-overlay-ready.json'
        # The programmatic-umm-closed marker is a TERMINAL state for every
        # pending UMM dismissal input, not only the planner chord: a stale
        # Escape could close the candidate or open another menu after the
        # host already dismissed the overlay itself (review F7).
        if (($Scenario -ceq 'live-ui-bootstrap' -or $workspaceInputScenario) -and -not $ummDismissSent -and
            (Test-Path -LiteralPath $ummMarker -PathType Leaf) -and
            -not (Test-Path -LiteralPath (Join-Path $evidence 'programmatic-umm-closed.json') -PathType Leaf)) {
            $process.Refresh()
            if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }
            try {
                [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x1B)
                Start-Sleep -Milliseconds 100
                [KbpPhysicalInput]::KeyUp([byte]0x1B)
                $ummDismissSent = $true
                $ummDismissSentAtUtc = [DateTime]::UtcNow
                $orchestration.stage = 'physical-umm-dismiss-sent'
                $orchestration.ummDismissSentAtUtc = $ummDismissSentAtUtc.ToString('o')
                Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
            }
            catch {
                # Foreground-lock delivery failures retry on later polls and
                # must never abort the guarded run.
                $ummDismissAttempts++
                $orchestration.lastUmmDismissError = $_.Exception.Message
                if (($ummDismissAttempts % 10) -eq 1) {
                    Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
                }
            }
        }
        $hotkeyMarker = Join-Path $evidence 'hotkey-ready.json'
        if (($Scenario -ceq 'live-ui-bootstrap' -or $workspaceInputScenario) -and $ummDismissSent -and
            -not $ummDismissRecoverySent -and -not (Test-Path -LiteralPath $hotkeyMarker -PathType Leaf) -and
            [DateTime]::UtcNow -ge $ummDismissSentAtUtc.AddSeconds(2) -and
            -not (Test-Path -LiteralPath (Join-Path $evidence 'programmatic-umm-closed.json') -PathType Leaf)) {
            # Depending on the active UMM overlay layer, the physical dismissal can also
            # open Kingmaker's Escape menu. One bounded follow-up closes that native veil;
            # production HUD ownership and input suppression remain unchanged.
            $process.Refresh()
            if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }
            try {
                [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x1B)
                Start-Sleep -Milliseconds 100
                [KbpPhysicalInput]::KeyUp([byte]0x1B)
                $ummDismissRecoverySent = $true
                $orchestration.stage = 'physical-umm-dismiss-recovery-sent'
                $orchestration.ummDismissRecoverySentAtUtc = [DateTime]::UtcNow.ToString('o')
                Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
            }
            catch {
                [KbpPhysicalInput]::ReleaseTrackedKeys()
                $orchestration.lastUmmRecoveryError = $_.Exception.Message
            }
        }
        if (($Scenario -ceq 'live-ui-bootstrap' -or $workspaceInputScenario) -and -not $plannerHotkeySent -and
            (Test-Path -LiteralPath $hotkeyMarker -PathType Leaf) -and
            -not (Test-Path -LiteralPath (Join-Path $evidence 'programmatic-open.json') -PathType Leaf)) {
            $process.Refresh()
            if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }
            try {
                [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x11)
                [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x10)
                [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x42)
                Start-Sleep -Milliseconds 100
                [KbpPhysicalInput]::KeyUp([byte]0x42)
                [KbpPhysicalInput]::KeyUp([byte]0x10)
                [KbpPhysicalInput]::KeyUp([byte]0x11)
                $plannerHotkeySent = $true
                $orchestration.stage = 'physical-planner-hotkey-sent'
                $orchestration.plannerHotkeySentAtUtc = [DateTime]::UtcNow.ToString('o')
                Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
            }
            catch {
                # Any key this harness still holds is released before the
                # retry; all-or-nothing is an effect, never a leaked hold.
                [KbpPhysicalInput]::ReleaseTrackedKeys()
                $orchestration.lastHotkeyError = $_.Exception.Message
            }
        }
        if ($physicalInputScenario) {
            if ($null -eq $physicalDeliveryAttempts) { $physicalDeliveryAttempts = @{} }
            $physicalRequests = @(Get-ChildItem -LiteralPath $evidence -Filter 'physical-input-*.json' `
                -File -ErrorAction SilentlyContinue | Where-Object Name -NotLike '*.ack.json' |
                Sort-Object Name)
            foreach ($physicalFile in $physicalRequests) {
                $physical = Read-KbpJson $physicalFile.FullName
                $ackPath = Join-Path $evidence ("physical-input-{0}.ack.json" -f $physical.actionId)
                if (Test-Path -LiteralPath $ackPath -PathType Leaf) { continue }
                $process.Refresh()
                $actionId = [string]$physical.actionId
                if (-not $physicalDeliveryAttempts.ContainsKey($actionId)) { $physicalDeliveryAttempts[$actionId] = 0 }
                $delivered = $false
                $deliveryError = $null
                $deliveryDetail = $null
                # Typing and the focus cycle are never repeated: a retry
                # after a partial delivery would change what was delivered.
                $singleShot = @('type', 'focus-cycle', 'hotkey', 'key') -ccontains [string]$physical.action
                $maxAttempts = if ($singleShot) { 1 } else { 3 }
                for ($attempt = 1; $attempt -le $maxAttempts -and -not $delivered; $attempt++) {
                    if (-not (Test-KbpLaunchLease)) { throw $launchLeaseLost }
                    try {
                        if ([string]$physical.action -eq 'hotkey') {
                            [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x11)
                            [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x10)
                            [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x42)
                            Start-Sleep -Milliseconds 100
                            [KbpPhysicalInput]::KeyUp([byte]0x42)
                            [KbpPhysicalInput]::KeyUp([byte]0x10)
                            [KbpPhysicalInput]::KeyUp([byte]0x11)
                        } elseif ([string]$physical.action -eq 'key') {
                            # One unmodified letter key (the game's own
                            # binding, e.g. the spellbook): A-Z only.
                            $virtualKey = [int]$physical.vk
                            if ($virtualKey -lt 0x41 -or $virtualKey -gt 0x5A) {
                                throw "Physical key requests accept only A-Z: $virtualKey"
                            }
                            [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]$virtualKey)
                            Start-Sleep -Milliseconds 100
                            [KbpPhysicalInput]::KeyUp([byte]$virtualKey)
                        } elseif ([string]$physical.action -eq 'key-escape') {
                            [KbpPhysicalInput]::KeyDown($process.MainWindowHandle, [byte]0x1B)
                            Start-Sleep -Milliseconds 100
                            [KbpPhysicalInput]::KeyUp([byte]0x1B)
                        } elseif ([string]$physical.action -eq 'type') {
                            [KbpPhysicalInput]::TypeText($process.MainWindowHandle, [string]$physical.text)
                        } elseif ([string]$physical.action -eq 'focus-cycle') {
                            $deliveryDetail = [KbpPhysicalInput]::FocusCycle($process.MainWindowHandle)
                        } else {
                            $deliveryDetail = [KbpPhysicalInput]::Move($process.MainWindowHandle,
                                [double]$physical.x, [double]$physical.y,
                                [int]$physical.unityScreenWidth, [int]$physical.unityScreenHeight)
                            Start-Sleep -Milliseconds 250
                            if ([string]$physical.action -ne 'hover' -and -not (Test-KbpLaunchLease 'physical input; after the hover, before the dispatch')) {
                                throw $launchLeaseLost
                            }
                            if ([string]$physical.action -eq 'click') {
                                $deliveryDetail = [KbpPhysicalInput]::ClickAt($process.MainWindowHandle,
                                    [double]$physical.x, [double]$physical.y,
                                    [int]$physical.unityScreenWidth, [int]$physical.unityScreenHeight)
                            } elseif ([string]$physical.action -eq 'rightclick') {
                                $deliveryDetail = [KbpPhysicalInput]::RightClickAt($process.MainWindowHandle,
                                    [double]$physical.x, [double]$physical.y,
                                    [int]$physical.unityScreenWidth, [int]$physical.unityScreenHeight)
                            } elseif ([string]$physical.action -eq 'wheel') {
                                [KbpPhysicalInput]::Wheel($process.MainWindowHandle, [int]$physical.delta)
                            } elseif ([string]$physical.action -ne 'hover') {
                                throw "Unknown physical input action: $($physical.action)"
                            }
                        }
                        $delivered = $true
                    }
                    catch {
                        [KbpPhysicalInput]::ReleaseTrackedKeys()
                        # A lost reservation ends all input, never a retry.
                        if ($null -ne $launchLeaseLost) { throw $launchLeaseLost }
                        $deliveryError = $_.Exception.Message
                        $physicalDeliveryAttempts[$actionId]++
                        Start-Sleep -Milliseconds 250
                    }
                }
                if (-not $delivered -and ($singleShot -or [int]$physicalDeliveryAttempts[$actionId] -ge 20)) {
                    # The in-game waiter must not hang forever: after bounded
                    # retries, acknowledge the failure explicitly so the
                    # scenario can fail honestly with evidence.
                    Write-KbpJsonAtomic $ackPath ([ordered]@{
                        schemaVersion = 1; runId = $runId; actionId = $actionId
                        action = [string]$physical.action; sentAtUtc = [DateTime]::UtcNow.ToString('o')
                        processId = $process.Id; deliveryFailed = $true
                        error = [string]$deliveryError
                    })
                    $orchestration.lastPhysicalDeliveryError = [string]$deliveryError
                    continue
                }
                if (-not $delivered) { continue }
                Write-KbpJsonAtomic $ackPath ([ordered]@{
                    schemaVersion = 1; runId = $runId; actionId = $actionId
                    action = [string]$physical.action; sentAtUtc = [DateTime]::UtcNow.ToString('o')
                    processId = $process.Id
                    text = if ([string]$physical.action -eq 'type') { [string]$physical.text } else { $null }
                    windowsClientCursor = [KbpPhysicalInput]::ClientCursor($process.MainWindowHandle)
                    detail = $deliveryDetail
                })
                $orchestration.stage = "physical-$actionId-sent"
                Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
            }
        }
        Start-Sleep -Milliseconds 250
    }
    }
    catch {
        $detail = $_.Exception.ToString() + [Environment]::NewLine +
            $_.InvocationInfo.PositionMessage + [Environment]::NewLine +
            (Get-PSCallStack | Out-String)
        [IO.File]::WriteAllText((Join-Path $evidence 'harness-loop-error.txt'), $detail)
        throw
    }
    $result = Read-KbpJson $resultPath
    Assert-KbpRuntimeResult -Result $result -Request $requestSnapshot -BuildManifest $buildManifest
    # Re-review (harness): a result published after the deadline's abort
    # marker is never a pass.
    if ($null -ne $abortWrittenUtc -and [string]$result.status -ceq 'PASS') {
        throw 'The game reported PASS after the launcher''s deadline abort; the run is treated as failed.'
    }
    if (-not $process.WaitForExit(30000)) { throw 'Kingmaker did not exit after committing its result; restoration is blocked.' }
    $orchestration.status = $result.status
    $orchestration.stage = 'result-validated'
    $orchestration.completedAtUtc = [DateTime]::UtcNow.ToString('o')
    Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
    # Requested dimensions are a separate observation from the scenario's
    # behavioural verdict. Preserve a valid size/PNG correlation even when
    # another native-UI assertion fails, and preserve both errors when size
    # evidence is bad too.
    try { $screenEvidence = Assert-KbpExpectedScreenEvidence -Request $request -Result $result }
    catch { $screenEvidenceFailure = $_.Exception.Message }
    if ($result.status -cne 'PASS') {
        $failure = "Runtime scenario returned $($result.status)."
        if ($null -ne $screenEvidenceFailure) { $failure += ' Screen evidence: ' + $screenEvidenceFailure }
        throw $failure
    }
    if ($null -ne $screenEvidenceFailure) { throw $screenEvidenceFailure }
    # Review C6: the launcher reads the scenario's own evidence itself.
    Assert-KbpScenarioOutcome -Request $request
    if ($Scenario -ceq 'live-heroism-fixture-prepare') {
        $prepared = Read-KbpJson (Join-Path $evidence 'heroism-fixture-preparation.json')
        if ((Get-KbpSha256 $savePair.working.path) -cne [string]$prepared.workingSha256After) {
            throw 'Prepared working save does not match the native preparation receipt.'
        }
        $preparationRecordPath = Join-Path $evidence 'heroism-preparation-transaction.json'
        $preparationRecord = Read-KbpJson $preparationRecordPath
        $preparationRecord.status = 'Prepared'
        $preparationRecord | Add-Member -NotePropertyName preparedSha256 -NotePropertyValue $prepared.workingSha256After
        Write-KbpJsonAtomic $preparationRecordPath $preparationRecord
    }
    if ($Scenario -ceq 'live-ui-bootstrap') {
        $afterPair = Get-KbpDisposableSavePair
        if ($afterPair.baseline.sha256 -cne $savePair.baseline.sha256) {
            throw 'Immutable KBP_AUTOMATION_BASELINE changed during the live scenario.'
        }
        $orchestration.workingSaveSha256Before = $savePair.working.sha256
        $orchestration.workingSaveSha256After = $afterPair.working.sha256
        $orchestration.baselineSaveSha256 = $afterPair.baseline.sha256
        Write-KbpJsonAtomic (Join-Path $evidence 'orchestration.json') $orchestration
    }
    Write-Host "Runtime game result PASS (restoration and the completion record follow): $resultPath"
    $runSucceeded = $true
}
catch {
    # Held until the restoration and records below are done, then rethrown
    # (with any restoration failure folded in).
    $runFailure = $_
}
finally {
    # Final review C8: a key held by an interrupted chord is always released.
    try {
        if ($null -ne ('KbpPhysicalInput' -as [type])) { [KbpPhysicalInput]::ReleaseTrackedKeys() }
    }
    catch { Write-Warning "Held keys not released: $($_.Exception.Message)" }
    try {
        # In non-interactive hosts the finally's own Write-Error can displace
        # the original terminating error from the output stream; persist the
        # pending errors first so no failure cause is ever lost.
        if (-not $runSucceeded -and @($Error).Count -gt 0 -and
            $null -ne (Get-Variable -Name evidence -ErrorAction SilentlyContinue)) {
            $lines = foreach ($entry in @($Error | Select-Object -First 5)) { $entry.ToString() }
            [IO.File]::WriteAllLines((Join-Path $evidence 'harness-error.txt'), [string[]]$lines)
        }
    }
    catch { }
    # A lost reservation stops every shared cleanup step below (the owner resolves the run).
    if ($transactionEntered -and -not (Test-KbpLaunchLease)) {
        $transactionEntered = $false
        $restoreFailure = "Kingmaker native-test reservation lost; shared cleanup was not attempted: $launchLeaseLost"
    }
    if ($transactionEntered) {
        if ($null -ne $process) {
            try { [void]$process.WaitForExit(30000) }
            catch { Write-Warning "Unable to wait for launched Kingmaker exit: $($_.Exception.Message)" }
        }
        # The game settings and physical-display verification complete while
        # this run still holds its lock (the Mods restoration below releases
        # it). A blocked verification keeps both durable snapshots for
        # Restore-Local.ps1 -RunId and prevents a later runtime operation.
        if (($null -ne $displayRegistryPath -and (Test-Path -LiteralPath $displayRegistryPath)) -or
            ($null -ne $displayPhysicalPath -and (Test-Path -LiteralPath $displayPhysicalPath))) {
            # One latched cleanup step: a loss stops it and every later step.
            $displayStep = Invoke-KbpCleanupStep $launchLatch 'after the game exit wait; before the game registry restoration' {
                if (@(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue).Count -ne 0) { return 'running' }
                # Only a mutation this run started is restored or verified (its
                # journaled progress; before the launch only the values it wrote);
                # a receipt whose mutation never started is closed without
                # replay; a journal without valid progress leaves them pending.
                $cleanupProgress = Get-KbpRunProgress (Read-KbpJson (Join-Path $transactionRecord 'transaction.json'))
                if ($null -eq $cleanupProgress) { throw "the run's journal has no valid progress record; the receipts are kept for Restore-Local.ps1" }
                if ($cleanupProgress.Launch -ceq 'indeterminate') { throw "the game launch has no known outcome; the receipts are kept for Restore-Local.ps1" }
                # The registry receipt is replayed only as the declared obligation at its own place (no map, no replay).
                $cleanupJournal = Read-KbpJson (Join-Path $transactionRecord 'transaction.json')
                $cleanupObligations = if ($null -ne $cleanupJournal.PSObject.Properties['obligations'] -and $cleanupJournal.obligations -is [pscustomobject]) { $cleanupJournal.obligations } else { $null }
                if ($null -ne $displayRegistryPath -and -not ($null -ne $cleanupObligations -and $null -ne $cleanupObligations.PSObject.Properties['displayRegistry'] -and
                    $cleanupObligations.displayRegistry -is [string] -and [IO.Path]::GetFullPath([string]$cleanupObligations.displayRegistry) -ieq [IO.Path]::GetFullPath($displayRegistryPath))) {
                    throw "the game registry receipt is not the run's declared obligation; it is kept for the owner"
                }
                # Only the receipts this run captured, with their exact bytes.
                $displayDifferences = if ($null -ne $displayRegistryPath -and $null -ne $launchCapture['displayRegistrySha256']) {
                    if ($cleanupProgress.RegistryWrite -or $cleanupProgress.Launch -ceq 'observed') {
                        @(Restore-KbpRunRegistryReceipt -Path $displayRegistryPath -RunId $runId -KeyPath $script:KbpGameRegistryKey -ExpectedSha256 $launchCapture['displayRegistrySha256'] `
                            -Progress $cleanupProgress -OwnershipCheck { if (-not (Test-KbpLaunchLease 'at the game registry write')) { throw $launchLeaseLost } })
                    } else { Close-KbpUnincurredReceipt $displayRegistryPath -ExpectedSha256 $launchCapture['displayRegistrySha256']; @() }
                    $launchCapture['displayRegistrySha256'] = $script:KbpLastWrittenReceiptSha256
                } else { @() }
                $physicalDisplay = if ($null -ne $displayPhysicalPath -and $null -ne $launchCapture['displayPhysicalSha256'] -and $cleanupProgress.Launch -ceq 'observed') {
                    Confirm-KbpPhysicalDisplaySnapshotFile -Path $displayPhysicalPath -CurrentSnapshot (Get-KbpSessionDisplaySnapshot) -ExpectedSha256 $launchCapture['displayPhysicalSha256']
                } else { if ($null -ne $displayPhysicalPath -and $null -ne $launchCapture['displayPhysicalSha256']) { Close-KbpUnincurredReceipt $displayPhysicalPath -ExpectedSha256 $launchCapture['displayPhysicalSha256'] }; $null }
                if ($null -ne $displayPhysicalPath -and $null -ne $launchCapture['displayPhysicalSha256']) { $launchCapture['displayPhysicalSha256'] = $script:KbpLastWrittenReceiptSha256 }
                Write-KbpJsonAtomic (Join-Path $evidence 'display-mode.json') ([ordered]@{
                    schemaVersion = 1; runId = $runId; displayMode = $DisplayMode; size = $displaySize
                    modeKind = 'windowed'; restoredValues = @($displayDifferences)
                    gameSettingsRestorationVerified = $true
                    physicalDisplayBefore = if ($null -eq $physicalDisplay) { $null } else { $physicalDisplay.original }
                    physicalDisplayAfter = if ($null -eq $physicalDisplay) { $null } else { $physicalDisplay.observedAfter }
                    physicalDisplayRestorationVerified = $null -ne $physicalDisplay -and [bool]$physicalDisplay.restored
                    renderedContent = $screenEvidence
                    restorationVerified = $true
                })
                return 'done'
            }
            if ($null -ne $displayStep.Lost) {
                $displayFailure = "Kingmaker native-test reservation lost; the game settings were not restored: $($displayStep.Lost)"
                # The loss stops every later cleanup step (saves, Mods).
                $transactionEntered = $false
                $restoreFailure = "Kingmaker native-test reservation lost; shared cleanup was not attempted: $($displayStep.Lost)"
            }
            elseif ($null -ne $displayStep.Error) { $displayFailure = 'Display/game-settings restoration verification failed after the windowed run (Restore-Local.ps1 -RunId ' + $runId + ' retries or preserves it for review): ' + $displayStep.Error }
            elseif ($displayStep.Output -ceq 'running') { $displayFailure = 'Kingmaker remains running; display/game-settings restoration is blocked (Restore-Local.ps1 -RunId ' + $runId + ' finishes it).' }
        }
    }
    # Final review C2: the protected saves are compared before the Mods
    # restoration releases this run's lock, so the other lab (which checks
    # that lock) cannot have run in between. A comparison that cannot run
    # is a failure, not a silence (review C10): it stays pending beside the
    # transaction for Restore-Local.ps1 -RunId and blocks later runs.
    if ($transactionEntered -and $null -ne $protectedBefore) {
        if (@(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue).Count -ne 0) {
            $protectedSaveFailure = 'Protected-save comparison skipped: Kingmaker is still running (Restore-Local.ps1 -RunId ' +
                $runId + ' finishes it once the game has exited).'
        }
        elseif ($null -ne ($comparisonHold = Get-KbpComparisonHold $(try { Read-KbpJson (Join-Path $transactionRecord 'transaction.json') } catch { $null }))) {
            # The comparison stays pending (nothing is published as clean).
            $protectedSaveFailure = "Protected-save comparison withheld for ${runId}: $comparisonHold (the owner resolves it)."
        }
        elseif (-not (Test-KbpLaunchLease 'before the protected-save comparison')) {
            # A loss stops the comparison and every later step.
            $transactionEntered = $false
            $restoreFailure = "Kingmaker native-test reservation lost; shared cleanup was not attempted: $launchLeaseLost"
        }
        else {
            try {
                $comparisonJournal = $null
                try { $comparisonJournal = Read-KbpJson (Join-Path $transactionRecord 'transaction.json') } catch { }
                # The WORKING save is rolled back only after this run launched the game (which may change it).
                if ($Scenario -ceq 'live-heroism-fixture-prepare' -and -not $runSucceeded -and $null -ne (Get-KbpRunProgress $comparisonJournal) -and (Get-KbpRunProgress $comparisonJournal).Launch -ceq 'observed' -and
                    (Test-Path -LiteralPath (Join-Path $evidence 'heroism-preparation-transaction.json'))) {
                    if (-not (Test-KbpLaunchLease 'before the WORKING save rollback')) { throw $launchLeaseLost }
                    Restore-KbpHeroismWorkingBackup -WorkingPath $savePair.working.path -EvidenceDirectory $evidence `
                        -ExpectedSha256 $savePair.working.sha256 -RunId $runId -BeforeSnapshot $protectedBefore
                }
                $comparison = if ($null -ne $protectedBaselinePath) {
                    # Only the baseline this run captured (its exact bytes) is compared.
                    if ((Get-KbpSha256 $protectedBaselinePath) -cne $launchCapture['protectedBaselineSha256']) { throw "the protected-save baseline changed after it was captured; it is preserved for Restore-Local.ps1" }
                    Complete-KbpProtectedSaveComparison -BaselinePath $protectedBaselinePath -EvidenceDirectory $evidence
                } else {
                    Invoke-KbpProtectedSaveComparison -Before $protectedBefore -RunId $runId -Scenario $Scenario `
                        -FixtureFamily $FixtureFamily -WorkingFileName ([string]$savePair.working.fileName) `
                        -SaveRoot $protectedSaveRoot -EvidenceDirectory $evidence
                }
                $protectedSavesCompared = $true
                if ($null -ne $protectedBaselinePath) { $launchCapture['protectedBaselineSha256'] = Get-KbpSha256 $protectedBaselinePath }
                if (@($comparison.blocking).Count -ne 0) {
                    $protectedSaveFailure = 'Protected saves changed during the run: ' + (@($comparison.blocking) -join ', ')
                }
            }
            catch { $protectedSaveFailure = 'Protected-save comparison failed: ' + $_.Exception.Message }
        }
        if ($null -ne $protectedSaveFailure) { Write-Warning $protectedSaveFailure }
    }
    if ($transactionEntered) {
        $running = @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue)
        # Review of e7c5207..f7726c9, P3-3: a failed or blocked restoration
        # must not skip the protected-save comparison or the completion
        # record; it is reported after both are written.
        # Re-review (harness): an unfinished protected-save comparison keeps
        # this run's lock, so nothing can change the saves between the run
        # and the comparison that finishes it (one tested rule).
        $restoreDecision = Get-KbpRestorationDecision -TransactionEntered $true -KingmakerRunning ($running.Count -ne 0) `
            -BaselineKept ($null -ne $protectedBaselinePath) -SavesCompared $protectedSavesCompared
        if ($restoreDecision -ceq 'blocked-running') {
            $restoreFailure = "Kingmaker remains running; exact Mods restoration is intentionally blocked. Transaction: $runId"
        }
        elseif ($restoreDecision -ceq 'withheld-pending') {
            $restoreFailure = "Mods restoration withheld until the protected saves of $runId are compared (Restore-Local.ps1 -RunId $runId compares, then restores)."
        }
        elseif ($null -ne ($heldProgress = $(try { Get-KbpRunProgress (Read-KbpJson (Join-Path $transactionRecord 'transaction.json')) } catch { $null })) -and $heldProgress.Launch -ceq 'indeterminate') {
            # The game may still start: the staged tree, lock and reservation stay for the owner.
            $restoreFailure = "The game launch of $runId has no known outcome; the Mods restoration is withheld and its lock and reservation are kept for the owner."
        }
        else {
            # The borrowed recovery admits each sidecar only with the bytes this run holds for it.
            $callerReceipts = @{}
            foreach ($receipt in @(@('display-registry.json', 'displayRegistrySha256'), @('display-physical.json', 'displayPhysicalSha256'), @('protected-saves-before.json', 'protectedBaselineSha256'))) {
                $callerReceipts[$receipt[0]] = if ($null -ne $launchCapture -and $null -ne $launchCapture[$receipt[1]]) { [string]$launchCapture[$receipt[1]] } else { '' }
            }
            $modsStep = Invoke-KbpCleanupStep $launchLatch 'before the Mods restoration' {
                & (Join-Path $PSScriptRoot 'Restore-Local.ps1') -RunId $runId -SkipProtectedSaveComparison -ReservationToken $launchLease.token -CallerReceipts $callerReceipts -Confirm:$false | Out-Null
            }
            if ($null -ne $modsStep.Lost) { $restoreFailure = "Kingmaker native-test reservation lost; shared cleanup was not attempted: $($modsStep.Lost)" }
            elseif ($null -ne $modsStep.Error) {
                $restoreFailure = "Mods restoration failed for $runId (Restore-Local.ps1 -RunId $runId recovers it once the cause is fixed): " + $modsStep.Error
            }
        }
        if ($null -ne $restoreFailure) {
            Write-Warning $restoreFailure
            # Review of f7726c9..1332ed8, P3-A: the reason is kept beside
            # the run's evidence, not only on the console.
            try {
                if ($null -ne (Get-Variable -Name evidence -ErrorAction SilentlyContinue) -and
                    -not [string]::IsNullOrWhiteSpace([string]$evidence) -and (Test-Path -LiteralPath $evidence)) {
                    [IO.File]::WriteAllText((Join-Path $evidence 'restoration-failure.txt'), $restoreFailure + [Environment]::NewLine)
                }
            }
            catch { Write-Warning "Restoration failure not recorded: $($_.Exception.Message)" }
        }
    }
    # A display-mode restoration failure is folded into the restoration
    # failure (never a throw here: the save comparison and the completion
    # record still follow).
    if ($null -ne $displayFailure) {
        Write-Warning $displayFailure
        $restoreFailure = if ($null -eq $restoreFailure) { $displayFailure } else { $restoreFailure + ' | ' + $displayFailure }
        try { [IO.File]::WriteAllText((Join-Path $evidence 'display-restoration-failure.txt'), $displayFailure + [Environment]::NewLine) }
        catch { Write-Warning "Display restoration failure not recorded: $($_.Exception.Message)" }
    }
    # The final shared-state observation, under the reservation, then its
    # release - before the completion record, so that record reflects it.
    $finalKingmakerExited = @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue).Count -eq 0
    if ($null -ne $launchLease) {
        # The disposition is kept in its own field (the completion record's
        # reservationFailure), apart from the restoration diagnoses.
        try {
            $unsettled = New-Object System.Collections.Generic.List[string]
            # Only an entered transaction (its provenance) leaves work of this
            # run; a refused deployment's process observation is not its own.
            if ($launchProvenance.created) {
                foreach ($reason in (Get-KbpRunUnsettledReasons $script:KbpRuntimeStateRoot $launchRunId $script:KbpRuntimeStagingRoot $script:KbpRuntimeBackupRoot $launchProvenance -AdmittedEvidenceRoot $script:KbpRuntimeEvidenceRoot)) { $unsettled.Add($reason) }
                if (-not $finalKingmakerExited) { $unsettled.Add('a Kingmaker process is running at the final observation') }
                foreach ($failure in @($restoreFailure, $displayFailure, $protectedSaveFailure)) { if ($null -ne $failure) { $unsettled.Add($failure) } }
            }
            if (-not $launchProvenance.created) {
                # Nothing of this run was created: the claim is released directly.
                Exit-KbpNativeReservation -RunId $launchRunId -Token $launchLease.token -StateRoot $script:KbpRuntimeStateRoot -Targets $launchTargets
            }
            elseif ($unsettled.Count -eq 0) {
                $script:KbpRetirementJournalFailure = $null
                Complete-KbpRunReservation -StateRoot $script:KbpRuntimeStateRoot -RunId $launchRunId -Token $launchLease.token -Targets $launchTargets
                # Retired, but not journaled: reported as such (the next recovery journals it).
                if ($null -ne $script:KbpRetirementJournalFailure) { $reservationFailure = $script:KbpRetirementJournalFailure }
            }
            else {
                $reservationFailure = "Kingmaker native-test reservation kept for the owner (run $launchRunId is not verified restored: " + ($unsettled -join '; ') + ')'
            }
        }
        catch { $reservationFailure = 'Kingmaker native-test reservation kept for the owner (its settlement or release failed): ' + $_.Exception.Message }
        $launchLeaseSettled = $true
        Write-Warning $(if ($null -eq $reservationFailure) { "Kingmaker native-test reservation released: $launchRunId" } else { $reservationFailure })
    }
    # Review RC3: the whole-run terminal record, written last. Game-level
    # success (runtime-result.json) is kept separate: a run is complete
    # only when the harness itself succeeded, Kingmaker exited, the Mods
    # transaction was restored and verified, and the protected saves were
    # compared clean. Later gates (advanced casting) read only this record.
    if ($null -ne (Get-Variable -Name evidence -ErrorAction SilentlyContinue) -and
        -not [string]::IsNullOrWhiteSpace([string]$evidence) -and (Test-Path -LiteralPath $evidence)) {
        # A compatibility identity that cannot be computed is recorded and
        # prevents completion (both records are still written).
        $completionIdentity = $null; $identityError = $null
        try { if ($null -ne $compatibilityProfile) { $completionIdentity = Get-KbpCompatibilityIdentityDigest $compatibilityProfile -Loader $loaderIdentity } }
        catch { $identityError = $_.Exception.Message }
        $createdJournal = Join-Path $script:KbpRuntimeStateRoot "transactions\$runId\transaction.json"
        $completionArguments = @{
            RunId = $runId; Scenario = $Scenario; FixtureFamily = $FixtureFamily; ProfileId = $CompatibilityProfileId
            CompatibilityIdentity = $completionIdentity; CompatibilityIdentityError = $identityError
            AdvancedBindingManifest = $(if ($null -eq $advancedBinding) { $null } else { [string]$advancedBinding.manifestPath })
            SavePair = $savePair; GameResultStatus = $(if ($null -ne $result) { [string]$result.status } else { $null }); HarnessSucceeded = $runSucceeded
            KingmakerExited = $finalKingmakerExited
            TransactionStatePath = $(if ($transactionEntered -or ($launchProvenance.created -and (Test-Path -LiteralPath $createdJournal -PathType Leaf))) { $createdJournal } else { $null })
            RestoreFailure = $restoreFailure; ProtectedSavesCompared = $protectedSavesCompared; ProtectedSaveFailure = $protectedSaveFailure
            ManualRehearsal = [bool]$ManualRehearseDone; ProtectedSavesApplicable = ($null -ne $savePair); ReservationFailure = $reservationFailure }
        $terminal = Write-KbpRunTerminalRecords -EvidenceDirectory $evidence -CompletionArguments $completionArguments `
            -Orchestration $(if ($null -ne (Get-Variable -Name orchestration -ErrorAction SilentlyContinue)) { $orchestration } else { $null }) `
            -GameStatus $(if ($null -ne $result) { [string]$result.status } else { 'none' })
        $completionRecord = $terminal.Record
        $completionFailure = $terminal.Failure
    }
}
# Final review C1: every failure is reported together - the run's own, the
# restoration's, the protected saves' and a missing completion record - so a
# save violation is never hidden behind a failed run.
$failureParts = New-Object System.Collections.Generic.List[string]
if ($null -ne $runFailure) { $failureParts.Add($runFailure.Exception.Message) }
if ($null -ne $restoreFailure) { $failureParts.Add('Restoration: ' + $restoreFailure) }
if ($null -ne $protectedSaveFailure) { $failureParts.Add('Protected saves: ' + $protectedSaveFailure) }
if ($null -ne $reservationFailure) { $failureParts.Add('Reservation: ' + $reservationFailure) }
if ($null -ne $completionFailure) { $failureParts.Add($completionFailure) }
if ($failureParts.Count -eq 1 -and $null -ne $runFailure) { throw $runFailure }
if ($failureParts.Count -ne 0) { throw ($failureParts -join ' | ') }
# Re-review (harness): an incomplete run never exits as a success, even when
# no single step reported a failure.
if ($null -ne $completionRecord -and -not [bool]$completionRecord.complete) {
    throw ("Run $runId is not complete: game=$($completionRecord.gameResultStatus) harness=$($completionRecord.harnessSucceeded) " +
        "kingmakerExited=$($completionRecord.kingmakerExited) restored=$($completionRecord.restorationVerified) " +
        "protectedSavesClean=$($completionRecord.protectedSavesClean)")
}
}
finally {
    # An early refusal or failure before any shared change releases the
    # reservation; after a shared change it was settled above (or stays for
    # the owner).
    if ($null -ne $launchLease -and -not $launchLeaseSettled) {
        if (-not $launchProvenance.created) {
            Exit-KbpNativeReservation -RunId $launchRunId -Token $launchLease.token -StateRoot $script:KbpRuntimeStateRoot -Targets $launchTargets
        }
        else { Write-Warning "Kingmaker native-test reservation kept for the owner: run $launchRunId stopped after a shared change." }
    }
}
