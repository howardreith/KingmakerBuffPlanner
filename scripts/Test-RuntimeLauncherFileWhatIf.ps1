[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1')
& (Join-Path $PSScriptRoot 'Test-RuntimeLauncherArguments.ps1')
& (Join-Path $PSScriptRoot 'Test-RuntimeLauncherFileArguments.ps1')
. (Join-Path $PSScriptRoot 'RuntimeLauncherRefusalTest.Common.ps1')

# Regression for the powershell.exe -File defect class: a top-level
# script's $PSCmdlet cannot service ShouldProcess when confirmation must
# be evaluated (NullReferenceException; works under -Command). It crashed
# the runtime launcher after its read-only preflights. Safety contract:
# a decision that cannot be evaluated is a REFUSED decision — the
# launcher must abort with an error and mutate nothing.

# Layer 1: the defect class and the fail-closed repair pattern. A minimal
# top-level script using the launcher's exact guard must REFUSE (non-zero
# exit, refusal marker, never proceed) under -File.
$pattern = Join-Path $env:TEMP ('kbp-sp-pattern-' + [Guid]::NewGuid().ToString('N') + '.ps1')
@'
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param()
$ErrorActionPreference = 'Stop'
$shouldProceed = $false
$decisionFailure = $null
try {
    $shouldProceed = $PSCmdlet.ShouldProcess('pattern-target', 'pattern-action')
}
catch [NullReferenceException] {
    $decisionFailure = $_.Exception
}
if ($null -ne $decisionFailure) {
    throw ("Decision evaluation failed; refusing: " + $decisionFailure.Message)
}
if ($shouldProceed) { Write-Host 'PATTERN=proceeded' } else { Write-Host 'PATTERN=no-op' }
'@ | Set-Content -LiteralPath $pattern -Encoding ASCII
try {
    # The refused child writes its error to stderr; under Stop PS 5.1
    # turns the first redirected stderr line into a terminating error.
    $ErrorActionPreference = 'Continue'
    $patternOutput = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $pattern 2>&1) -join ' '
    $patternExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($patternExit -eq 0 -or $patternOutput -like '*PATTERN=proceeded*') {
        throw "ShouldProcess -File pattern check must refuse; got exit $patternExit.: $patternOutput"
    }
    if ($patternOutput -notlike '*refusing*') {
        throw "ShouldProcess -File pattern check lacks refusal propagation.: $patternOutput"
    }
}
finally {
    Remove-Item -LiteralPath $pattern -Force -ErrorAction SilentlyContinue
}

# Layer 2: the launcher carries the fail-closed guard (narrow catch +
# refusal with error propagation); neither a bare call nor a
# WhatIf-derived fallback is acceptable.
$launcherSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1') -Raw
if ($launcherSource -notmatch 'catch \[NullReferenceException\]' -or
    $launcherSource -notmatch 'decisionFailure' -or
    $launcherSource -match 'shouldProceed = -not') {
    throw 'Runtime launcher lost the fail-closed ShouldProcess decision guard.'
}

# Layer 3: the launcher completes its -WhatIf contract under -File and
# mutates nothing. The child writes WhatIf notices to stderr; under Stop
# PS 5.1 turns the first redirected stderr line into a terminating error.
$root = Get-KbpRepositoryRoot
$game = Get-KbpGamePath
$targets = @(
    $script:KbpRuntimeStateRoot,
    $script:KbpRuntimeStagingRoot,
    $script:KbpRuntimeBackupRoot,
    $script:KbpRuntimeEvidenceRoot,
    (Join-Path $game 'Mods'))
$launcher = Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'
Invoke-KbpLivePurityWindow -Label 'Runtime launcher -File -WhatIf' -Targets $targets -Action {
    $ErrorActionPreference = 'Continue'
    $output = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher `
            -Scenario 'mod-load-smoke' -WhatIf 2>&1)
    $childExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($childExit -ne 0) {
        throw "Runtime launcher -File -WhatIf failed with exit code $childExit.: $($output -join ' ')"
    }
    if (-not (@($output | Where-Object { "$_" -like '*Runtime WhatIf preflight PASS*' }).Count -ge 1)) {
        throw "Runtime launcher -File -WhatIf did not report the purity message.: $($output -join ' ')"
    }
    $ErrorActionPreference = 'Continue'
    $prepareOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher `
        -Scenario live-heroism-fixture-prepare -CompatibilityProfileId full-user -HeroismCondition present `
        -TimeoutSeconds 900 -WhatIf 2>&1)
    $prepareExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($prepareExit -ne 0 -or -not (@($prepareOutput | Where-Object { "$_" -like '*Runtime WhatIf preflight PASS*' }).Count -ge 1)) {
        throw "Heroism preparation WhatIf did not remain a successful no-op: $($prepareOutput -join ' ')"
    }
}

# Layer 4 (decision-evaluation failure sentinel): a REAL run under -File
# (no -WhatIf, so the confirmation decision must be evaluated) must be
# refused with a non-zero exit and must mutate nothing — the exact
# mutation path a naive fallback would have enabled.
Invoke-KbpLivePurityWindow -Label 'Runtime launcher -File refused run' -Targets $targets -Action {
    $ErrorActionPreference = 'Continue'
    $realOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher `
            -Scenario 'mod-load-smoke' 2>&1)
    $realExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($realExit -eq 0) {
        throw "Runtime launcher -File real run must refuse (decision cannot be evaluated); it exited 0.: $($realOutput -join ' ')"
    }
    if (-not (@($realOutput | Where-Object { "$_" -like '*decision could not be evaluated*' }).Count -ge 1)) {
        throw "Runtime launcher -File real run lacks the decision refusal message.: $($realOutput -join ' ')"
    }
}
# Layer 5 (single-cast probe gating, review L6/probe preparation): the
# casting probe cannot be launched without the owner's allowance file under
# the lab approvals directory; the selection-only probe never takes one;
# a selection-only -WhatIf is pure.
$outsideAllowance = Join-Path ([IO.Path]::GetTempPath()) ('kbp-probe-allowance-' + [Guid]::NewGuid().ToString('N') + '.json')
Set-Content -LiteralPath $outsideAllowance -Value '{}' -Encoding UTF8
try {
    $probeCases = @(
        @{ Name = 'casting-probe-without-allowance'; Expect = '*requires -ProbeAllowancePath*'
           Args = @('-Scenario', 'live-cast-probe', '-RunId', 'probe-gate-test', '-WhatIf') },
        @{ Name = 'casting-probe-allowance-outside-approvals'; Expect = '*must be an existing file under*'
           Args = @('-Scenario', 'live-cast-probe', '-RunId', 'probe-gate-test', '-ProbeAllowancePath', $outsideAllowance, '-WhatIf') },
        @{ Name = 'selection-probe-with-allowance'; Expect = '*only valid with -Scenario live-cast-probe*'
           Args = @('-Scenario', 'live-cast-probe-select', '-ProbeAllowancePath', $outsideAllowance, '-WhatIf') },
        # Review of f7726c9..1332ed8, P3-H: a probe needs the boot/load
        # budget plus its world wait and deadline.
        @{ Name = 'selection-probe-short-timeout'; Expect = '*TimeoutSeconds must be at least 600*'
           Args = @('-Scenario', 'live-cast-probe-select', '-TimeoutSeconds', '300', '-WhatIf') },
        # P3-J: a differently cased scenario binds as the canonical one, so
        # every case-sensitive check below still applies to it.
        @{ Name = 'uppercase-casting-qualification'; Expect = '*live-cast-qual requires -QualificationAllowancePath*'
           Args = @('-Scenario', 'LIVE-CAST-QUAL', '-RunId', 'qual-case-test', '-TimeoutSeconds', '900', '-WhatIf') }
    )
    foreach ($case in $probeCases) {
        $ErrorActionPreference = 'Continue'
        $caseArgs = $case.Args
        $caseOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher @caseArgs 2>&1)
        $caseExit = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        if ($caseExit -eq 0 -or -not (@($caseOutput | Where-Object { "$_" -like $case.Expect }).Count -ge 1)) {
            throw "Probe gate case $($case.Name) was not refused as expected.: $($caseOutput -join ' ')"
        }
    }
}
finally { Remove-Item -LiteralPath $outsideAllowance -Force -ErrorAction SilentlyContinue }
Invoke-KbpLivePurityWindow -Label 'Selection-only probe -WhatIf' -Targets $targets -Action {
    $ErrorActionPreference = 'Continue'
    $selectOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher `
            -Scenario 'live-cast-probe-select' -TimeoutSeconds 600 -WhatIf 2>&1)
    $selectExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($selectExit -ne 0 -or -not (@($selectOutput | Where-Object { "$_" -like '*Runtime WhatIf preflight PASS*' }).Count -ge 1)) {
        throw "Selection-only probe -WhatIf failed.: $($selectOutput -join ' ')"
    }
}
# Layer 6 (review N1): allowance-to-build binding. A same-commit
# replacement (different package, DLL or MVID) is refused before deploy.
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
$manifestFixture = [pscustomobject]@{ commit = ('c' * 40); packageSha256 = ('a' * 64)
    dllSha256 = ('b' * 64); assemblyMvid = '11111111-2222-3333-4444-555555555555' }
function New-AllowanceFixtureJson([hashtable]$Override) {
    $value = [ordered]@{ schemaVersion = 3; kind = 'kbp-single-cast-probe'; runId = 'probe-bind-test'
        sourceCommit = ('c' * 40); packageSha256 = ('a' * 64); dllSha256 = ('b' * 64)
        assemblyMvid = '11111111-2222-3333-4444-555555555555'; maximumNativeSubmissions = 1
        approvedProjectionId = ('f' * 64); casterUnitId = 'caster'; targetUnitId = 'target'; sourceId = 'source'
        approvedBy = 'Howie'
        compatibilityProfileId = 'full-user'; compatibilityIdentity = ('e' * 64); workingSaveSha256 = ('9' * 64)
        purpose = 'single-cast probe test' }
    foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
    return ($value | ConvertTo-Json -Compress)
}
if ($null -ne (Get-KbpProbeAllowanceBuildRefusal -AllowanceJson (New-AllowanceFixtureJson @{}) `
        -RunId 'probe-bind-test' -BuildManifest $manifestFixture)) {
    throw 'A matching allowance was refused by the build binding.'
}
$bindingCases = [ordered]@{
    'package' = @{ packageSha256 = ('d' * 64) }; 'dll' = @{ dllSha256 = ('e' * 64) }
    'mvid' = @{ assemblyMvid = '99999999-2222-3333-4444-555555555555' }
    'commit' = @{ sourceCommit = ('f' * 40) }; 'run-id' = @{ runId = 'other-run' }
    'submissions' = @{ maximumNativeSubmissions = 2 }; 'schema' = @{ schemaVersion = 2 }
    'purpose' = @{ purpose = '' }
}
foreach ($case in $bindingCases.Keys) {
    $refusal = Get-KbpProbeAllowanceBuildRefusal -AllowanceJson (New-AllowanceFixtureJson $bindingCases[$case]) `
        -RunId 'probe-bind-test' -BuildManifest $manifestFixture
    if ($refusal -cne $case) { throw "Allowance binding case $case returned '$refusal'." }
}
# Layer 7 (advanced copy): the advanced family is refused for every casting
# or legacy-execution scenario before any save lookup, deployment or
# launch; only the non-casting inspection and workspace scenarios may load
# it.
foreach ($case in @(Get-KbpRuntimeLauncherAdvancedFamilyCases)) {
    Invoke-KbpRuntimeLauncherFileRefusal -Launcher $launcher -Case $case | Out-Null
}
# Layer 7b (advanced profile, mission batch 3 section 5): the advanced copy
# runs only under its own profile, and that profile only with the advanced
# copy; both are refused before any save lookup, deployment or launch.
$profileCases = @(
    @{ Name = 'advanced-copy-full-user'; Args = @('-Scenario', 'live-advanced-inspect', '-FixtureFamily', 'Advanced', '-CompatibilityProfileId', 'full-user', '-WhatIf') },
    @{ Name = 'automation-copy-advanced-profile'; Args = @('-Scenario', 'live-advanced-inspect', '-CompatibilityProfileId', 'advanced-gunslinger-0136', '-WhatIf') },
    @{ Name = 'advanced-profile-smoke'; Args = @('-Scenario', 'mod-load-smoke', '-CompatibilityProfileId', 'advanced-gunslinger-0136', '-WhatIf') }
)
foreach ($case in $profileCases) {
    $ErrorActionPreference = 'Continue'
    $caseArgs = $case.Args
    $caseOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher @caseArgs 2>&1)
    $caseExit = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($caseExit -eq 0 -or -not (@($caseOutput | Where-Object {
            "$_" -like '*runs only with -CompatibilityProfileId advanced-gunslinger-0136*' }).Count -ge 1)) {
        throw "Advanced profile case $($case.Name) was not refused as expected.: $($caseOutput -join ' ')"
    }
}
# Layer 8 (casting qualification): the casting run needs the run-bound
# allowance under the lab approvals directory, the selection-only run never
# takes one, and the build binding refuses a replacement artifact, another
# recipe or an out-of-range budget before anything is deployed.
$outsideQualification = Join-Path ([IO.Path]::GetTempPath()) ('kbp-qual-allowance-' + [Guid]::NewGuid().ToString('N') + '.json')
Set-Content -LiteralPath $outsideQualification -Value '{}' -Encoding UTF8
try {
    $qualificationCases = @(
        @{ Name = 'qual-without-allowance'; Expect = '*requires -QualificationAllowancePath*'
           Args = @('-Scenario', 'live-cast-qual', '-RunId', 'qual-gate-test', '-WhatIf') },
        @{ Name = 'qual-allowance-outside-approvals'; Expect = '*qualification allowance must be an existing file under*'
           Args = @('-Scenario', 'live-cast-qual', '-RunId', 'qual-gate-test', '-QualificationAllowancePath', $outsideQualification, '-WhatIf') },
        @{ Name = 'qual-select-with-allowance'; Expect = '*only valid with -Scenario live-cast-qual*'
           Args = @('-Scenario', 'live-cast-qual-select', '-QualificationAllowancePath', $outsideQualification, '-WhatIf') },
        @{ Name = 'qual-select-animated'; Expect = '*instant mode only*'
           Args = @('-Scenario', 'live-cast-qual-select', '-ExecutionMode', 'animated', '-TimeoutSeconds', '900', '-WhatIf') },
        @{ Name = 'qual-select-short-timeout'; Expect = '*at least 900*'
           Args = @('-Scenario', 'live-cast-qual-select', '-WhatIf') },
        @{ Name = 'classic-without-allowance'; Expect = '*requires -ClassicAllowancePath*'
           Args = @('-Scenario', 'live-classic-cast', '-RunId', 'classic-gate-test', '-TimeoutSeconds', '900', '-WhatIf') },
        @{ Name = 'classic-allowance-outside-approvals'; Expect = '*classic allowance must be an existing file under*'
           Args = @('-Scenario', 'live-classic-cast', '-RunId', 'classic-gate-test', '-ClassicAllowancePath', $outsideQualification, '-TimeoutSeconds', '900', '-WhatIf') },
        @{ Name = 'classic-select-with-allowance'; Expect = '*only valid with -Scenario live-classic-cast*'
           Args = @('-Scenario', 'live-classic-select', '-ClassicAllowancePath', $outsideQualification, '-TimeoutSeconds', '900', '-WhatIf') },
        @{ Name = 'classic-select-short-timeout'; Expect = '*at least 900*'
           Args = @('-Scenario', 'live-classic-select', '-WhatIf') },
        @{ Name = 'physical-short-timeout'; Expect = '*at least 900*'
           Args = @('-Scenario', 'live-workspace-physical', '-WhatIf') }
    )
    $qualificationCases += @(Get-KbpRuntimeLauncherNativeUiParameterCases)
    foreach ($case in $qualificationCases) {
        Invoke-KbpRuntimeLauncherFileRefusal -Launcher $launcher -Case $case | Out-Null
    }
}
finally { Remove-Item -LiteralPath $outsideQualification -Force -ErrorAction SilentlyContinue }
function New-QualificationFixtureJson([hashtable]$Override) {
    $value = [ordered]@{ schemaVersion = 5; kind = 'kbp-casting-qualification'; runId = 'qual-bind-test'
        sourceCommit = ('c' * 40); packageSha256 = ('a' * 64); dllSha256 = ('b' * 64)
        assemblyMvid = '11111111-2222-3333-4444-555555555555'; fixtureGameId = 'game'
        recipe = 'zero-cost-mixed'; executionMode = 'instant'; approvedProjectionIds = @(('d' * 64)); maximumNativeSubmissions = 6
        approvedBy = 'Howie'; authority = 'owner mission 2026-09-23 section 4'
        compatibilityProfileId = 'full-user'; compatibilityIdentity = ('e' * 64); workingSaveSha256 = ('9' * 64)
        purpose = 'casting-first qualification test' }
    foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
    return ($value | ConvertTo-Json -Compress)
}
if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson (New-QualificationFixtureJson @{}) `
        -RunId 'qual-bind-test' -BuildManifest $manifestFixture)) {
    throw 'A matching qualification allowance was refused by the build binding.'
}
# Every recipe the host knows can be approved (the group recipe included).
foreach ($knownRecipe in @('finite-direct-mixed', 'group-mixed', 'enhanced-direct', 'ability-pool-direct', 'rod-extend-direct',
        'shared-personal', 'shared-powerful', 'policy-shared-powerful', 'sticky-touch-direct', 'heroism-successor')) {
    if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson (New-QualificationFixtureJson @{ recipe = $knownRecipe }) `
            -RunId 'qual-bind-test' -BuildManifest $manifestFixture -Recipe $knownRecipe)) {
        throw "A $knownRecipe qualification allowance was refused by the build binding."
    }
}
$qualificationBindingCases = [ordered]@{
    'package' = @{ packageSha256 = ('d' * 64) }; 'dll' = @{ dllSha256 = ('e' * 64) }
    'mvid' = @{ assemblyMvid = '99999999-2222-3333-4444-555555555555' }
    'commit' = @{ sourceCommit = ('f' * 40) }; 'run-id' = @{ runId = 'other-run' }
    'kind' = @{ kind = 'kbp-single-cast-probe' }; 'recipe' = @{ recipe = 'other' }
    'submissions' = @{ maximumNativeSubmissions = 25 }
    'schema' = @{ schemaVersion = 4 }; 'execution-mode' = @{ executionMode = 'hybrid' }
    'purpose' = @{ purpose = ' ' }
}
foreach ($case in $qualificationBindingCases.Keys) {
    $refusal = Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson (New-QualificationFixtureJson $qualificationBindingCases[$case]) `
        -RunId 'qual-bind-test' -BuildManifest $manifestFixture
    if ($refusal -cne $case) { throw "Qualification binding case $case returned '$refusal'." }
}
# Schema 4 names the casting mode: an allowance without it is refused, and
# the launcher's -ExecutionMode must be the approved one.
$modeless = (New-QualificationFixtureJson @{}) -replace ',"executionMode":"instant"', ''
if ((Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $modeless -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture) -cne 'missing:executionMode') {
    throw 'An allowance without a casting mode was not refused.'
}
$animatedJson = New-QualificationFixtureJson @{ executionMode = 'animated' }
if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $animatedJson -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture -ExecutionMode 'animated') -or
    (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $animatedJson -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture -ExecutionMode 'instant') -cne 'execution-mode-differs' -or
    (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson (New-QualificationFixtureJson @{}) -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture -ExecutionMode 'animated') -cne 'execution-mode-differs') {
    throw 'The qualification casting-mode binding is wrong.'
}
$launcherText = Get-Content -LiteralPath $launcher -Raw
if ($launcherText -notmatch '-Recipe \$QualificationRecipe -ExecutionMode \$ExecutionMode' -or
    $launcherText -match "live-cast-qual runs in instant mode only") {
    throw 'The launcher does not bind the casting run to its allowance mode.'
}
# The classic allowance binds the build, one casting mode and a budget.
function New-ClassicFixtureJson([hashtable]$Override) {
    $value = [ordered]@{ schemaVersion = 2; kind = 'kbp-classic-cast'; runId = 'classic-bind-test'
        sourceCommit = ('c' * 40); packageSha256 = ('a' * 64); dllSha256 = ('b' * 64)
        assemblyMvid = '11111111-2222-3333-4444-555555555555'; fixtureGameId = 'game'
        executionMode = 'animated'; routineId = 'long'; approvedPlanDigest = ('d' * 64); maximumNativeSubmissions = 3
        approvedBy = 'Howie'; authority = 'owner mission 2026-09-23 batch 3 section 6'
        compatibilityProfileId = 'full-user'; compatibilityIdentity = ('e' * 64); workingSaveSha256 = ('9' * 64)
        purpose = 'classic cast qualification test' }
    foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
    return ($value | ConvertTo-Json -Compress)
}
if ($null -ne (Get-KbpClassicAllowanceBuildRefusal -AllowanceJson (New-ClassicFixtureJson @{}) `
        -RunId 'classic-bind-test' -BuildManifest $manifestFixture -ExecutionMode 'animated')) {
    throw 'A matching classic allowance was refused by the build binding.'
}
$classicBindingCases = [ordered]@{
    'package' = @{ packageSha256 = ('d' * 64) }; 'dll' = @{ dllSha256 = ('e' * 64) }
    'mvid' = @{ assemblyMvid = '99999999-2222-3333-4444-555555555555' }
    'commit' = @{ sourceCommit = ('f' * 40) }; 'run-id' = @{ runId = 'other-run' }
    'kind' = @{ kind = 'kbp-casting-qualification' }; 'schema' = @{ schemaVersion = 1 }
    'execution-mode' = @{ executionMode = 'hybrid' }; 'routine' = @{ routineId = 'short' }
    'plan-digest' = @{ approvedPlanDigest = 'XYZ' }; 'submissions' = @{ maximumNativeSubmissions = 25 }
    'purpose' = @{ purpose = '' }
}
foreach ($case in $classicBindingCases.Keys) {
    $refusal = Get-KbpClassicAllowanceBuildRefusal -AllowanceJson (New-ClassicFixtureJson $classicBindingCases[$case]) `
        -RunId 'classic-bind-test' -BuildManifest $manifestFixture -ExecutionMode 'animated'
    if ($refusal -cne $case) { throw "Classic binding case $case returned '$refusal'." }
}
if ((Get-KbpClassicAllowanceBuildRefusal -AllowanceJson (New-ClassicFixtureJson @{}) -RunId 'classic-bind-test' `
        -BuildManifest $manifestFixture -ExecutionMode 'instant') -cne 'execution-mode-differs') {
    throw 'A classic allowance ran in another casting mode.'
}
# Final review C7: what the host's parsers refuse after launch is refused
# before anything is deployed.
$shapeCases = @(
    @('qualification', (New-QualificationFixtureJson @{ extra = 'x' }), 'unknown:extra'),
    @('qualification', (New-QualificationFixtureJson @{ approvedBy = '' }), 'approved-by'),
    @('qualification', (New-QualificationFixtureJson @{ authority = '' }), 'authority'),
    @('qualification', (New-QualificationFixtureJson @{ fixtureGameId = '' }), 'fixture-game-id'),
    @('qualification', (New-QualificationFixtureJson @{ approvedProjectionIds = @('NOTHEX') }), 'projection-ids'),
    @('qualification', (New-QualificationFixtureJson @{ approvedProjectionIds = @(1..9 | ForEach-Object { ('d' * 64) }) }), 'projection-ids'),
    @('classic', (New-ClassicFixtureJson @{ extra = 'x' }), 'unknown:extra'),
    @('classic', (New-ClassicFixtureJson @{ approvedBy = '' }), 'approved-by'),
    @('probe', (New-AllowanceFixtureJson @{ extra = 'x' }), 'unknown:extra'),
    @('probe', (New-AllowanceFixtureJson @{ approvedProjectionId = 'x' }), 'projection-id'),
    @('probe', (New-AllowanceFixtureJson @{ targetUnitId = 'caster' }), 'selection'),
    @('probe', (New-AllowanceFixtureJson @{ sourceId = '' }), 'selection'),
    @('probe', (New-AllowanceFixtureJson @{ approvedBy = '' }), 'approved-by'))
foreach ($shapeCase in $shapeCases) {
    $shapeRefusal = switch ($shapeCase[0]) {
        'qualification' { Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $shapeCase[1] -RunId 'qual-bind-test' -BuildManifest $manifestFixture }
        'classic' { Get-KbpClassicAllowanceBuildRefusal -AllowanceJson $shapeCase[1] -RunId 'classic-bind-test' -BuildManifest $manifestFixture }
        'probe' { Get-KbpProbeAllowanceBuildRefusal -AllowanceJson $shapeCase[1] -RunId 'probe-bind-test' -BuildManifest $manifestFixture }
    }
    if ($shapeRefusal -cne $shapeCase[2]) {
        throw "A malformed $($shapeCase[0]) allowance was not refused before launch as $($shapeCase[2]): $shapeRefusal"
    }
}
# Review C5: both allowance kinds bind the profile, its identity and the
# WORKING save; the launcher checks them against what it resolved before
# anything is deployed.
foreach ($fixtureJson in @((New-QualificationFixtureJson @{}), (New-ClassicFixtureJson @{}), (New-AllowanceFixtureJson @{}))) {
    $bindingCases = [ordered]@{
        'profile' = @('native-only', ('e' * 64), ('9' * 64))
        'compatibility-identity' = @('full-user', ('f' * 64), ('9' * 64))
        'working-save' = @('full-user', ('e' * 64), ('8' * 64))
    }
    if ($null -ne (Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $fixtureJson -ProfileId 'full-user' `
            -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'game')) {
        throw 'A matching allowance fixture binding was refused.'
    }
    # Final review C7: an allowance naming a fixture campaign names this one.
    $namesCampaign = @(($fixtureJson | ConvertFrom-Json).PSObject.Properties | ForEach-Object Name) -ccontains 'fixtureGameId'
    $otherCampaign = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $fixtureJson -ProfileId 'full-user' `
        -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'other-game'
    if (($namesCampaign -and $otherCampaign -cne 'fixture-game-id') -or (-not $namesCampaign -and $null -ne $otherCampaign)) {
        throw "An allowance for another fixture campaign was not refused: $otherCampaign"
    }
    foreach ($case in $bindingCases.Keys) {
        $values = $bindingCases[$case]
        $refusal = Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $fixtureJson -ProfileId $values[0] `
            -CompatibilityIdentity $values[1] -WorkingSaveSha256 $values[2] -FixtureGameId 'game'
        if ($refusal -cne $case) { throw "Allowance fixture binding case $case returned '$refusal'." }
    }
    if ((Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $fixtureJson -ProfileId 'full-user' `
            -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 $null -FixtureGameId 'game') -cne 'working-save') {
        throw 'An allowance without a resolved WORKING save was accepted.'
    }
}
# Re-review: the launcher refuses what the host's parser would refuse only
# after launch (JSON strings, a known profile, lowercase hashes, a purpose of
# at most 400 characters), for every allowance kind.
$formatCases = [ordered]@{
    'purpose' = @{ purpose = ('p' * 401) }
    'binding-format:compatibilityProfileId' = @{ compatibilityProfileId = @('full-user') }
    'binding-format:workingSaveSha256' = @{ workingSaveSha256 = ('A' * 64) }
    'binding-format:compatibilityIdentity' = @{ compatibilityIdentity = @(('e' * 64)) }
}
foreach ($case in $formatCases.Keys) {
    $override = $formatCases[$case]
    $refusals = @(
        (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson (New-QualificationFixtureJson $override) `
            -RunId 'qual-bind-test' -BuildManifest $manifestFixture),
        (Get-KbpClassicAllowanceBuildRefusal -AllowanceJson (New-ClassicFixtureJson $override) `
            -RunId 'classic-bind-test' -BuildManifest $manifestFixture -ExecutionMode 'animated'),
        (Get-KbpProbeAllowanceBuildRefusal -AllowanceJson (New-AllowanceFixtureJson $override) `
            -RunId 'probe-bind-test' -BuildManifest $manifestFixture))
    foreach ($refusal in $refusals) {
        if ($refusal -cne $case) { throw "Binding format case $case returned '$refusal'." }
    }
}
if ((Get-KbpClassicAllowanceBuildRefusal -AllowanceJson (New-ClassicFixtureJson @{ compatibilityProfileId = 'other-profile' }) `
        -RunId 'classic-bind-test' -BuildManifest $manifestFixture -ExecutionMode 'animated') -cne 'binding-format:compatibilityProfileId') {
    throw 'Binding format case: an unknown profile passed.'
}
# Re-review (harness): the WORKING save is re-checked with the protected
# snapshot, once the run holds its deployment lock (after Deploy-Local).
$probeBindingAt = $launcherText.IndexOf('Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $probeAllowanceJson')
$workingRecheckAt = $launcherText.IndexOf('throw "The WORKING save changed after it was bound: $($savePair.working.fileName)"')
$realDeployAt = $launcherText.IndexOf('$statePath = & (Join-Path $PSScriptRoot ''Deploy-Local.ps1'')')
$finalStatusAt = $launcherText.IndexOf('$orchestration.finalStatus = if ([bool]$completionRecord.complete)')
if ($probeBindingAt -lt 0 -or $workingRecheckAt -lt 0 -or $realDeployAt -lt 0 -or $finalStatusAt -lt 0 -or
    $workingRecheckAt -lt $realDeployAt -or $finalStatusAt -lt $realDeployAt) {
    throw 'The launcher does not bind the probe allowance, re-check the WORKING save under its lock, or record the final status.'
}
$bindingAt = $launcherText.IndexOf('Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $classicAllowanceJson')
$qualificationBindingAt = $launcherText.IndexOf('Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $qualificationAllowanceJson')
$deployAt = $launcherText.IndexOf("-RunId 'runtime-whatif-preflight'")
$pairAt = $launcherText.IndexOf('Get-KbpDisposableSavePair -Family $FixtureFamily')
if ($bindingAt -lt 0 -or $qualificationBindingAt -lt 0 -or $pairAt -lt 0 -or $deployAt -lt 0 -or
    $bindingAt -lt $pairAt -or $qualificationBindingAt -lt $pairAt -or $probeBindingAt -lt $pairAt -or
    $bindingAt -gt $deployAt -or $qualificationBindingAt -gt $deployAt -or $probeBindingAt -gt $deployAt) {
    throw 'The launcher does not bind allowances to the resolved profile and save before deploying.'
}
# Review C6: the launcher's own reading of Classic and physical evidence.
$outcomeRoot = Join-Path $env:TEMP ('kbp-outcome-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $outcomeRoot | Out-Null
try {
    $digest = 'd' * 64
    $classicAllowance = New-ClassicFixtureJson @{ approvedPlanDigest = $digest }
    function New-ClassicOutcomeCase([string]$Name, [string]$Scenario, [hashtable]$Override) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $cast = $Scenario -ceq 'live-classic-cast'
        $value = [ordered]@{
            schemaVersion = 2; runId = 'classic-bind-test'; scenario = $Scenario; castingScenario = $cast
            allowanceStatus = if ($cast) { 'valid' } else { 'not-read' }; executionMode = 'animated'
            planDigest = $digest; planSteps = 1; grant = 'consumed'; grantConsumed = $cast
            grantAttempts = if ($cast) { 1 } else { 0 }; quickDisposition = if ($cast) { 'Completed' } else { $null }
            castingFirstRuns = 0; grantArmedAtEnd = $false; classicRunSeen = $false
            steps = @(if ($cast) { [ordered]@{ index = 0; finalStatus = 'EffectConfirmed' } })
            failures = @(); violations = @()
        }
        foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
        Write-KbpJsonAtomic (Join-Path $directory 'classic-outcome.json') $value
        return [ordered]@{ runId = 'classic-bind-test'; scenario = $Scenario; evidenceDirectory = $directory
            parameters = @{ executionMode = 'animated'; classicAllowance = $classicAllowance } }
    }
    Assert-KbpScenarioOutcome -Request (New-ClassicOutcomeCase 'cast-good' 'live-classic-cast' @{})
    Assert-KbpScenarioOutcome -Request (New-ClassicOutcomeCase 'select-good' 'live-classic-select' @{})
    $classicOutcomeCases = [ordered]@{
        'other-digest' = @('live-classic-cast', @{ planDigest = ('e' * 64) })
        'grant-twice' = @('live-classic-cast', @{ grantAttempts = 2 })
        'grant-unused' = @('live-classic-cast', @{ grantConsumed = $false })
        'invalid-allowance' = @('live-classic-cast', @{ allowanceStatus = 'plan-differs-from-approval' })
        'over-budget' = @('live-classic-cast', @{ planSteps = 4 })
        'unconfirmed' = @('live-classic-cast', @{ steps = @([ordered]@{ index = 0; finalStatus = 'TimedOutUnconfirmed' }) })
        'violation' = @('live-classic-cast', @{ violations = @('step0:availability-unread') })
        'old-schema' = @('live-classic-cast', @{ schemaVersion = 1 })
        'other-mode' = @('live-classic-cast', @{ executionMode = 'instant' })
        'armed' = @('live-classic-cast', @{ grantArmedAtEnd = $true })
        'select-grant' = @('live-classic-select', @{ grantAttempts = 1 })
        'select-run' = @('live-classic-select', @{ classicRunSeen = $true })
    }
    foreach ($case in $classicOutcomeCases.Keys) {
        $caseRequest = New-ClassicOutcomeCase $case $classicOutcomeCases[$case][0] $classicOutcomeCases[$case][1]
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $caseRequest }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*Classic*') {
            throw "Classic outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
    # v1.2 casting-first physical contract: seven judged actions, the
    # conditional pre-steps allowed beside them, and the moon-run
    # expectation (select refused by the lock; cast run once under its
    # consumed grant).
    $physicalActions = @('cf-moon', 'cf-routine-short', 'cf-wheel', 'cf-right-click', 'cf-inspect-wheel', 'cf-long-wheel',
        'cf-escape-inspect', 'cf-escape-close')
    $physicalKinds = @{ 'cf-moon' = 'click'; 'cf-routine-short' = 'click'; 'cf-wheel' = 'wheel'
        'cf-right-click' = 'rightclick'; 'cf-inspect-wheel' = 'wheel'; 'cf-long-wheel' = 'wheel'
        'cf-escape-inspect' = 'key-escape'; 'cf-escape-close' = 'key-escape'; 'cf-moon-combat' = 'click'
        'auth-caster' = 'click'; 'auth-source' = 'click'; 'auth-add' = 'click'; 'auth-remove' = 'click'
        'auth-readd' = 'click'; 'auth-arm-retarget' = 'click'; 'auth-arm-provider' = 'click'; 'auth-retarget' = 'click'; 'auth-undo' = 'click'; 'auth-focus' = 'click'
        'auth-escape-focus' = 'key-escape' }
    $authoringActions = @('cf-moon', 'auth-caster', 'auth-source', 'auth-add', 'auth-remove', 'auth-readd',
        'auth-arm-retarget', 'auth-retarget', 'auth-undo', 'auth-focus', 'auth-escape-focus', 'cf-escape-close')
    # The removal evidence of a clean run (the physical "removal" expectation
    # and live-workspace-removal share it).
    $setRemovalGood = {
        param($record)
        $record.removalAuthored = @('rm-known-long', 'rm-known-important', 'rm-other-book', 'rm-spent-important',
            'rm-unrelated-draft')
        $record.removalKnownCaster = 'unit-linzi'; $record.removalSpentCaster = 'unit-tartuccio'
        $record.removalKnownBefore = $true; $record.removalKnownAfter = $false
        $record.removalSpentSlotsBefore = 4; $record.removalSpentSlotsAfter = 0; $record.removalSpentKnownAfter = $true
        $record.removalStatus = 'Unchanged'; $record.removalDurable = $true
        $record.removalRemoved = @(); $record.removalArchived = $false
        $record.removalStored = @(@($record.seedLongCastings) + @($record.seedImportantCastings) +
            @($record.seedShortCastings) + @('rm-known-long', 'rm-known-important', 'rm-other-book',
                'rm-spent-important', 'rm-unrelated-draft'))
        $record.removalNotice = ''; $record.removalFooter = ''; $record.removalNoticeShown = $false
        $record.removalForgottenAdmission = 'Blocked:spell-no-longer-known:unit-linzi'
        $record.removalForgottenReadiness = 'Blocked:spell-no-longer-known:unit-linzi'
        $record.removalForgottenImportantReadiness = 'Blocked:spell-no-longer-known:unit-linzi'
        $record.removalLongPlan = @('seed-long-1', 'rm-known-long'); $record.removalBlockerReadiness = 'Draft:caster-not-chosen'
        $record.removalIntentKept = $true; $record.removalIntentDiff = ''
        $record.removalPoolsBefore = 'unit-linzi|spontaneous|1=0'; $record.removalPoolsAfter = 'unit-linzi|spontaneous|1=0'
    }
    function New-PhysicalOutcomeCase([string]$Name, [string]$Expectation, [scriptblock]$Tamper,
        [string]$ExpectedScreen = '1920x1080') {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $runActions = if ($Expectation -ceq 'authoring') { $authoringActions }
            elseif ($Expectation -ceq 'combat') { @('cf-moon-combat') + $physicalActions }
            else { $physicalActions }
        foreach ($id in $runActions) {
            $sent = [ordered]@{ schemaVersion = 1; runId = 'physical-run'; actionId = $id; action = $physicalKinds[$id] }
            Write-KbpJsonAtomic (Join-Path $directory "physical-input-$id.json") $sent
            Write-KbpJsonAtomic (Join-Path $directory "physical-input-$id.ack.json") ([ordered]@{
                schemaVersion = 1; runId = 'physical-run'; actionId = $id; action = $physicalKinds[$id]
                processId = 4242; text = $null })
        }
        Write-KbpJsonAtomic (Join-Path $directory 'orchestration.json') ([ordered]@{
            runId = 'physical-run'; kingmakerProcessId = 4242; plannerHotkeySentAtUtc = '2026-09-24T00:00:00Z' })
        $record = [ordered]@{ schemaVersion = 1; runId = 'physical-run'; expectedScreen = '1920x1080'
            screen = '1920x1080'; openedPhysically = $true; castingFirst = $true
            moonExpectation = $Expectation; acknowledged = $runActions; failures = @(); violations = @()
            coldSessionBeforeMoon = $true; editorNeverOpenedBeforeMoon = $true
            seedLongCastings = @('seed-long-1'); seedImportantCastings = @('seed-important-1')
            moonWorkspaceStayedClosed = $true; escMenuOpenAfterClose = $false
            seedShortCastings = @(1..14 | ForEach-Object { "seed-short-$_" }); routineSelected = $true
            graphOverflow = $true; graphWheelEvidence = 'scrolled'; inspectTitleNative = $true
            inspectPanelWidth = 760; inspectPanelHeight = 520; inspectTitle = '#1 Resistance'
            inspectBodyChars = 180; inspectExpectedChars = 180; inspectBodyNative = $true
            inspectOverflow = -250; inspectScrollBefore = 1.0; inspectScrollAfter = 1.0
            longProbeChars = 6100; longProbeOverflow = 2400; longScrollBefore = 1.0; longScrollAfter = 0.92
            inspectOpenAfterWheels = $true; graphScrollUnderInspectBefore = 0.7; graphScrollUnderInspectAfter = 0.7 }
        if ($Expectation -ceq 'select' -or $Expectation -ceq 'combat' -or $Expectation -ceq 'authoring' -or
            $Expectation -ceq 'removal') {
            $record.moonRunStarted = $false
            $record.moonRefusal = 'native-submission-disabled:runtime-test-session:live-workspace-physical:cf-grant-absent;Refused'
        }
        if ($Expectation -ceq 'combat') {
            $record.combatInCombatBefore = $false; $record.combatAtPress = $true; $record.combatRunStarted = $false
            $record.combatEditorOpened = $false; $record.combatDispatchRefusals = 0
            $record.combatRefusal = 'Refused:Buff routines cannot run during combat.'
            $record.combatAvailability = '99>99'; $record.combatEffectAfter = $false
            $record.combatClearedBeforeMoon = $true
            $record.classicCombatRefusal = 'Refused:Buff routines cannot run during combat.'
            $record.classicCombatYielded = 0; $record.classicCombatRefreshes = 0; $record.classicCombatPreviews = 0
            $record.classicCombatReportChanged = $false; $record.classicCombatExecuting = $false
            $record.classicCombatProfileUnchanged = $true
        }
        if ($Expectation -ceq 'removal') { & $setRemovalGood $record }
        if ($Expectation -ceq 'authoring') {
            foreach ($flag in @('authoringBuffSelected', 'authoringAdded', 'authoringRemoved', 'authoringReadded',
                    'authoringRetargeted', 'authoringUndoRestored', 'authoringFocusedBeforeEscape',
                    'authoringEscapeClearedFocus', 'authoringOpenAfterFirstEscape', 'authoringDurable')) {
                $record[$flag] = $true
            }
            $record.authoringCountBefore = 16; $record.authoringCountAfter = 17
            $record.authoringProviderChanged = $null
        }
        if ($Expectation -ceq 'cast') {
            $record.moonRunStarted = $true
            $record.moonGrantConsumed = $true
            $record.moonGrantAttempts = 1
            $record.moonRunsStarted = 1
            $record.moonRunRoutine = 'long'
            $record.moonRunTerminal = 'completed'
            $record.longEffectAfter = $true
            $record.importantEffectAfter = $false
        }
        Write-KbpJsonAtomic (Join-Path $directory 'physical-workspace.json') $record
        if ($null -ne $Tamper) { & $Tamper $directory }
        # The launcher's own request shape: expectedScreen exists only for a
        # windowed -DisplayMode (an owner-display run has no such member).
        $parameters = [ordered]@{ physicalExpectation = $Expectation }
        if (-not [string]::IsNullOrEmpty($ExpectedScreen)) { $parameters.expectedScreen = $ExpectedScreen }
        return [ordered]@{ runId = 'physical-run'; scenario = 'live-workspace-physical'; evidenceDirectory = $directory
            parameters = $parameters }
    }
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-good' 'select' $null)
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-cast-good' 'cast' $null)
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-combat-good' 'combat' $null)
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-authoring-good' 'authoring' $null)
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-removal-good' 'removal' $null)
    # Owner display (no -DisplayMode): beta-3c1c5d4ar13-phys-sel-01 passed
    # in game and the judge threw reading the absent expectedScreen.
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-owner-select' 'select' $null '')
    Assert-KbpScenarioOutcome -Request (New-PhysicalOutcomeCase 'physical-owner-cast' 'cast' $null '')
    $physicalOutcomeCases = [ordered]@{
        'missing-ack' = @('select', { param($d) Remove-Item -LiteralPath (Join-Path $d 'physical-input-cf-wheel.ack.json') })
        # 0.4.0 (WP4/WP3).
        'combat-not-refused-for-combat' = @('combat', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.combatRefusal = 'Refused:Casting is locked.'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'combat-reached-dispatch' = @('combat', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.combatDispatchRefusals = 1; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'combat-spent' = @('combat', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.combatAvailability = '99>98'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'combat-not-in-combat' = @('combat', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.combatAtPress = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'combat-press-missing' = @('combat', { param($d) Remove-Item -LiteralPath (Join-Path $d 'physical-input-cf-moon-combat.ack.json') })
        # rc4 review finding 2: the Classic route prepared before refusing.
        'combat-classic-prepared' = @('combat', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.classicCombatRefreshes = 1; $r.classicCombatPreviews = 1; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-retarget-failed' = @('authoring', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.authoringRetargeted = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-retarget-arm-missing' = @('authoring', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.acknowledged = @($r.acknowledged | Where-Object { $_ -cne 'auth-arm-retarget' })
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-provider-not-undone' = @('authoring', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.authoringProviderChanged = $true; $r | Add-Member -NotePropertyName authoringProviderKeptTarget -NotePropertyValue $true -Force
            $r | Add-Member -NotePropertyName authoringProviderUndone -NotePropertyValue $false -Force
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-escape-closed-first' = @('authoring', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.authoringOpenAfterFirstEscape = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-count' = @('authoring', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.authoringCountAfter = 18; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        # 0.4.2 (B): the native removal run.
        'removal-spent-removed' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalRemoved = @('rm-other-book')
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-not-native' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalKnownAfter = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-not-spent' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalSpentSlotsAfter = 1; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-not-durable' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalDurable = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-seed-lost' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalStored = @($r.removalStored | Where-Object { $_ -cne 'seed-short-3' })
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-lost' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalStored = @($r.removalStored | Where-Object { $_ -cne 'rm-known-long' })
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-announced' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalNoticeShown = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-notice-not-read' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalFooter = $null; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-lookalike-caster' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenReadiness += [string][char]0xAD; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-archived' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalArchived = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-evidence-unread' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.PSObject.Properties.Remove('removalStored'); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-not-evaluated' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalLongPlan = @('seed-long-1'); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-blocker-waived' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalBlockerReadiness = 'Ready:'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-vague' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenReadiness = 'Blocked:caster-not-capable:unit-linzi'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-ready' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenReadiness = 'Ready:spell-no-longer-known:unit-linzi'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-wrong-caster' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenReadiness = 'Blocked:spell-no-longer-known:unit-tartuccio'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-not-admitted-so' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenAdmission = 'not-omitted'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-forgotten-important-ready' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalForgottenImportantReadiness = 'Ready:'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-same-caster' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalSpentCaster = $r.removalKnownCaster; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-intent-changed' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalIntentKept = $false; $r.removalIntentDiff = 'changed:seed-important-1'
            Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-resources-spent' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.removalPoolsAfter = 'unit-linzi|spontaneous|1=1'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'removal-lock-not-reached' = @('removal', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRefusal = 'persistence-failed:io'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'authoring-browse-request' = @('authoring', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-cf-wheel.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'cf-wheel'; action = 'wheel' }) })
        'failed-ack' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-cf-moon.ack.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'cf-moon'; action = 'click'; deliveryFailed = $true }) })
        'other-action' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-cf-right-click.ack.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'cf-right-click'; action = 'hover' }) })
        'unacknowledged' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.acknowledged = @('cf-moon'); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'not-casting-first' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.castingFirst = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'other-screen' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.screen = '1920x1200'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'programmatic-open' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.openedPhysically = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'select-ran-anyway' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRunStarted = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'select-wrong-refusal' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRefusal = 'no-dispatch-refusal;Refused:target unavailable'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-expectation-mismatch' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonExpectation = 'select'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-did-not-run' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRunStarted = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-grant-not-consumed' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonGrantConsumed = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        # E12 cold-start and run-shape contract.
        'not-cold-session' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.coldSessionBeforeMoon = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'editor-opened-before' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.editorNeverOpenedBeforeMoon = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'no-important-seed' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.seedImportantCastings = @(); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'editor-opened-by-moon' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonWorkspaceStayedClosed = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'esc-menu-after-close' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.escMenuOpenAfterClose = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-two-runs' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRunsStarted = 2; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-grant-twice' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonGrantAttempts = 2; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-other-routine' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.moonRunRoutine = 'important'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-important-ran' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.importantEffectAfter = $true; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'cast-long-missing' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.longEffectAfter = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        # E05/E06 description evidence (D11: the panel rendered at a
        # negative size while the old record still said 'opened').
        'inspect-invisible' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectPanelWidth = 0; $r.inspectPanelHeight = 0; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-unread' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.PSObject.Properties.Remove('longScrollAfter'); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-untitled' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectTitle = ''; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-not-native' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectBodyNative = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-body-length' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectBodyChars = 12; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-long-no-overflow' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.longProbeOverflow = 0; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-long-not-scrolled' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.longScrollAfter = 1.0; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-own-not-scrolled' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectOverflow = 40; $r.inspectScrollAfter = 1.0; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-closed-by-wheel' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectOpenAfterWheels = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'inspect-wheel-moved-graph' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.graphScrollUnderInspectAfter = 0.5; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        # D12/D13: the description is titled with the spell's name; the
        # Short tab was selected physically and the overflowing graph scrolled.
        'inspect-title-not-native' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.inspectTitleNative = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'graph-fitted' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.graphOverflow = $false; $r.graphWheelEvidence = 'not-applicable:no-overflow'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'graph-not-scrolled' = @('cast', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.graphWheelEvidence = 'no-scroll'; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'routine-not-selected' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.routineSelected = $false; Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'short-seed-missing' = @('select', { param($d) $r = Read-KbpJson (Join-Path $d 'physical-workspace.json')
            $r.seedShortCastings = @('seed-short-1'); Write-KbpJsonAtomic (Join-Path $d 'physical-workspace.json') $r })
        'extra-failed-ack' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-ws-other.ack.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'ws-other'; action = 'click'; deliveryFailed = $true }) })
        'extra-request' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-cf-extra.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'cf-extra'; action = 'click' }) })
        'host-fallback-open' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'programmatic-open.json') ([ordered]@{ opened = $true }) })
        'no-hotkey-sent' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'orchestration.json') ([ordered]@{
            runId = 'physical-run'; kingmakerProcessId = 4242 }) })
        'ack-other-process' = @('select', { param($d) Write-KbpJsonAtomic (Join-Path $d 'physical-input-cf-moon.ack.json') ([ordered]@{
            schemaVersion = 1; runId = 'physical-run'; actionId = 'cf-moon'; action = 'click'; processId = 7; text = $null }) })
    }
    # 0.4.2 (B): the no-input removal scenario's own record.
    function New-RemovalScenarioOutcomeCase([string]$Name, [scriptblock]$Tamper) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $record = [ordered]@{ schemaVersion = 1; runId = 'removal-run'
            press = 'BuffPlannerUiRoot.PressRoutineForRuntime(long)'
            coldSessionBeforeMoon = $true; editorNeverOpenedBeforeMoon = $true
            seedLongCastings = @('seed-long-1'); seedImportantCastings = @(); seedShortCastings = @()
            moonRunStarted = $false; moonRunsStarted = 0
            moonRefusal = 'native-submission-disabled:runtime-test-session:live-workspace-removal;Refused:Casting is locked.'
            moonWorkspaceStayedClosed = $true; removalWorkspaceClosed = $true
            notes = @(); failures = @(); violations = @() }
        & $setRemovalGood $record
        Write-KbpJsonAtomic (Join-Path $directory 'removal-reconcile.json') $record
        if ($null -ne $Tamper) { & $Tamper $directory }
        return [ordered]@{ runId = 'removal-run'; scenario = 'live-workspace-removal'; evidenceDirectory = $directory
            parameters = [ordered]@{} }
    }
    Assert-KbpScenarioOutcome -Request (New-RemovalScenarioOutcomeCase 'removal-scenario-good' $null)
    $removalScenarioCases = [ordered]@{
        'removal-scenario-missing' = { param($d) Remove-Item -LiteralPath (Join-Path $d 'removal-reconcile.json') }
        'removal-scenario-ran' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.moonRunStarted = $true; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-not-locked' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.moonRefusal = 'persistence-failed:io'; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-other-press' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.press = 'os-click'; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-not-cold' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.editorNeverOpenedBeforeMoon = $false; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-left-open' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.removalWorkspaceClosed = $false; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-other-book-removed' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.removalRemoved = @('rm-other-book')
            Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-resources-spent' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.removalPoolsAfter = 'unit-linzi|spontaneous|1=1'; Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
        'removal-scenario-violation' = { param($d) $r = Read-KbpJson (Join-Path $d 'removal-reconcile.json')
            $r.violations = @('removal:notice:none'); Write-KbpJsonAtomic (Join-Path $d 'removal-reconcile.json') $r }
    }
    # The party scenario's own record: the cases the C# judge is held to as
    # well, and those only a file can get wrong.
    $partyFile = Join-Path (Get-KbpRepositoryRoot) 'tests\KingmakerBuffPlanner.Tests\Fixtures\party-change-cases.json'
    function New-PartyOutcomeCase([string]$Name, $Case) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $record = (Read-KbpJson $partyFile).good
        foreach ($stage in @('full', 'away', 'saved-plan', 'back')) {
            [IO.File]::WriteAllBytes((Join-Path $directory "party-$stage.png"),
                [byte[]](@(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A) + [Text.Encoding]::ASCII.GetBytes($stage)))
        }
        $changes = @()
        if ($null -ne $Case -and $Case.PSObject.Properties['set']) { $changes = @($Case.set.PSObject.Properties) }
        $removals = @()
        if ($null -ne $Case -and $Case.PSObject.Properties['remove']) { $removals = @($Case.remove) }
        foreach ($path in @(@($changes | ForEach-Object Name) + $removals)) {
            $steps = $path.Split('.'); $owner = $record
            foreach ($step in @($steps | Select-Object -SkipLast 1)) {
                $owner = if ($step -match '^[0-9]+$') { $owner[[int]$step] } else { $owner.$step }
            }
            if ($removals -ccontains $path) { $owner.PSObject.Properties.Remove($steps[-1]) }
            else { $owner.($steps[-1]) = $Case.set.PSObject.Properties[$path].Value }
        }
        Write-KbpJsonAtomic (Join-Path $directory 'party-change.json') $record
        return [ordered]@{ runId = 'party-run'; scenario = 'live-workspace-party'; evidenceDirectory = $directory
            parameters = [ordered]@{} }
    }
    Assert-KbpScenarioOutcome -Request (New-PartyOutcomeCase 'party-good' $null)
    $partyCases = @(@((Read-KbpJson $partyFile).refusedByBoth.PSObject.Properties) +
        @((Read-KbpJson $partyFile).refusedByLauncher.PSObject.Properties))
    foreach ($case in $partyCases) {
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request (New-PartyOutcomeCase ('party-' + $case.Name) $case.Value) }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or
            -not $refusal.StartsWith('The party scenario run is inconsistent with a PASS (' + $case.Value.launcher, [StringComparison]::Ordinal)) {
            throw "Party scenario outcome case $($case.Name) was not refused for $($case.Value.launcher): $refusal"
        }
    }
    foreach ($spoil in @('missing', 'not-a-png')) {
        $request = New-PartyOutcomeCase "party-file-$spoil" $null
        $file = Join-Path $request.evidenceDirectory 'party-away.png'
        if ($spoil -ceq 'missing') { Remove-Item -LiteralPath $file }
        else {
            [IO.File]::WriteAllText($file, 'black')
            $path = Join-Path $request.evidenceDirectory 'party-change.json'
            $record = Read-KbpJson $path; $record.captures[1].sha256 = Get-KbpSha256 $file; Write-KbpJsonAtomic $path $record
        }
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $request } catch { $refusal = $_.Exception.Message }
        if ($refusal -notlike 'The party scenario run*(captures.away*') { throw "A party capture that is $spoil was accepted: $refusal" }
    }
    # Native UI finish: the no-input native UI scenario's own record, in
    # both stages; the launcher refuses every tampered one.
    function New-NativeUiOutcomeCase([string]$Name, [string]$Stage, [scriptblock]$Tamper) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $captures = @('nui-hud.png', 'nui-native-popup.png', 'nui-planner-casting.png', 'nui-planner-popup.png',
            'nui-gamelog.png', 'nui-resources.png', 'nui-resources-all.png',
            'nui-resources-selected-again.png', 'nui-resources-reopened.png')
        foreach ($capture in $captures) { [IO.File]::WriteAllBytes((Join-Path $directory $capture), [byte[]](1, 2, 3)) }
        $switch = [ordered]@{ Route = 'inventory'; PlannerOpenBefore = $true; PlannerOpenAfter = $false
            NativeShownAfter = $true; PlannerReopened = $true; SelectedSourceBefore = 'src-1'
            SelectedSourceAfterReopen = 'src-1' }
        $record = [ordered]@{ SchemaVersion = 6; RunId = 'native-ui-run'; Stage = $Stage
            Captures = $captures; MissingCaptures = @(); Failures = @(); RunsStarted = 0
            LeaseReleasedAtEnd = $true; FullScreenModeAtEnd = $false; NativePopupOpened = $true
            PlannerOpened = $true; Switches = @($switch, $switch, $switch)
            PlannerPopupPresenter = 'native-description-window'
            GameLogPlannerLines = @('Buff Planner: Long was not cast.'); RoutinePressRefused = $true
            violations = @() }
        Write-KbpJsonAtomic (Join-Path $directory 'native-ui.json') $record
        if ($null -ne $Tamper) { & $Tamper $directory }
        return [ordered]@{ runId = 'native-ui-run'; scenario = 'live-workspace-native-ui'; evidenceDirectory = $directory
            parameters = [ordered]@{ nativeUiStage = $Stage } }
    }
    Assert-KbpScenarioOutcome -Request (New-NativeUiOutcomeCase 'native-ui-facts-good' 'facts' $null)
    Assert-KbpScenarioOutcome -Request (New-NativeUiOutcomeCase 'native-ui-qualify-good' 'qualify' $null)
    $nativeUiCases = [ordered]@{
        'native-ui-missing' = @('facts', { param($d) Remove-Item -LiteralPath (Join-Path $d 'native-ui.json') })
        'native-ui-other-stage' = @('qualify', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.Stage = 'facts'; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-violation' = @('facts', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.violations = @('native-popup-not-opened'); Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-ran' = @('facts', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.RunsStarted = 1; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-left-open' = @('facts', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.LeaseReleasedAtEnd = $false; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-frame-missing' = @('facts', { param($d) Remove-Item -LiteralPath (Join-Path $d 'nui-planner-popup.png') })
        'native-ui-resources-frame-missing' = @('qualify', { param($d) Remove-Item -LiteralPath (Join-Path $d 'nui-resources.png') })
        'native-ui-planner-stayed' = @('qualify', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.Switches[1].PlannerOpenAfter = $true; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-selection-lost' = @('qualify', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.Switches[2].SelectedSourceAfterReopen = 'src-2'; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-planner-popup' = @('qualify', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.PlannerPopupPresenter = 'planner-scroll'; Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
        'native-ui-log-flood' = @('qualify', { param($d) $r = Read-KbpJson (Join-Path $d 'native-ui.json')
            $r.GameLogPlannerLines = @('a', 'b'); Write-KbpJsonAtomic (Join-Path $d 'native-ui.json') $r })
    }
    foreach ($case in $nativeUiCases.Keys) {
        $refusal = $null
        try {
            Assert-KbpScenarioOutcome -Request (New-NativeUiOutcomeCase $case $nativeUiCases[$case][0] $nativeUiCases[$case][1])
        }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*ative UI*') {
            throw "Native UI outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
    foreach ($case in $removalScenarioCases.Keys) {
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request (New-RemovalScenarioOutcomeCase $case $removalScenarioCases[$case]) }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*emoval*') {
            throw "Removal scenario outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
    foreach ($case in $physicalOutcomeCases.Keys) {
        $caseRequest = New-PhysicalOutcomeCase $case $physicalOutcomeCases[$case][0] $physicalOutcomeCases[$case][1]
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $caseRequest }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or ($refusal -notlike '*hysical*' -and $refusal -notlike '*physical run*')) {
            throw "Physical outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
    # The qualification's own evidence: exactly the approved projections,
    # the approved mode, within the budget, completed without violations.
    $qualAllowance = New-QualificationFixtureJson @{ approvedProjectionIds = @(('1' * 64), ('2' * 64)); executionMode = 'animated'
        maximumNativeSubmissions = 8 }
    function New-QualOutcomeCase([string]$Name, [string]$Scenario, [hashtable]$Override) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $cast = $Scenario -ceq 'live-cast-qual'
        $value = [ordered]@{
            schemaVersion = 1; runId = 'qual-bind-test'; scenario = $Scenario; castingScenario = $cast
            allowanceStatus = if ($cast) { 'valid' } else { 'not-required' }; terminalReason = 'completed'
            selection = [ordered]@{ selected = $true; recipe = 'zero-cost-mixed' }
            forecast = @([ordered]@{ name = 'stop'; projectionId = ('1' * 64) }, [ordered]@{ name = 'complete'; projectionId = ('2' * 64) })
            plannedSubmissions = 5; maximumSubmissions = if ($cast) { 8 } else { 0 }; executionMode = 'animated'
            failures = @(); violations = @()
        }
        foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
        Write-KbpJsonAtomic (Join-Path $directory 'qual-outcome.json') $value
        return [ordered]@{ runId = 'qual-bind-test'; scenario = $Scenario; evidenceDirectory = $directory
            parameters = @{ executionMode = 'animated'; qualificationAllowance = $qualAllowance } }
    }
    Assert-KbpScenarioOutcome -Request (New-QualOutcomeCase 'qual-cast-good' 'live-cast-qual' @{})
    Assert-KbpScenarioOutcome -Request (New-QualOutcomeCase 'qual-select-good' 'live-cast-qual-select' @{})
    $qualOutcomeCases = [ordered]@{
        'other-projections' = @('live-cast-qual', @{ forecast = @([ordered]@{ name = 'stop'; projectionId = ('3' * 64) }) })
        'over-budget' = @('live-cast-qual', @{ plannedSubmissions = 9 })
        'other-maximum' = @('live-cast-qual', @{ maximumSubmissions = 24 })
        'other-mode' = @('live-cast-qual', @{ executionMode = 'instant' })
        'invalid-allowance' = @('live-cast-qual', @{ allowanceStatus = 'identity-mismatch:dll' })
        'violation' = @('live-cast-qual', @{ violations = @('recover:missing') })
        'not-completed' = @('live-cast-qual', @{ terminalReason = 'failed:disable-wait' })
        'select-casting' = @('live-cast-qual-select', @{ castingScenario = $true })
        'select-unselected' = @('live-cast-qual-select', @{ selection = [ordered]@{ selected = $false } })
    }
    # The shared recipes' typed Share evidence (v1.2 E16-E20), re-read by
    # the launcher: the clean contract passes; every tampered reading is
    # refused even though the host reported no violation.
    function New-ShareEvidence([hashtable]$Override) {
        $share = [ordered]@{ expectedSpend = 2; independentDemand = 2; persisted = $true
            persistedIntent = 'load=Loaded;casting=cast-1'; draftDisarmKeptCasting = $true; shortageCastings = 3
            baselineArmed = $null; reservoirBeforeShared = 16; reservoirAfterShared = 14; reservoirBeforeWitness = 14
            reservoirAfterWitness = 14; reservoirBeforeShortage = 14; reservoirAfterShortage = 14
            previewBefore = 'resource=16'; previewAfter = 'resource=16' }
        foreach ($key in $Override.Keys) { $share[$key] = $Override[$key] }
        return $share
    }
    $sharedSteps = @([ordered]@{ name = 'shared' }, [ordered]@{ name = 'witness' }, [ordered]@{ name = 'shortage' })
    $sharedSelection = [ordered]@{ selected = $true; recipe = 'shared-powerful' }
    Assert-KbpScenarioOutcome -Request (New-QualOutcomeCase 'qual-share-cast-good' 'live-cast-qual' @{
        selection = $sharedSelection; share = (New-ShareEvidence @{}); steps = $sharedSteps })
    Assert-KbpScenarioOutcome -Request (New-QualOutcomeCase 'qual-share-select-good' 'live-cast-qual-select' @{
        selection = $sharedSelection; share = (New-ShareEvidence @{}) })
    $shareOutcomeCases = [ordered]@{
            'share-double-charge' = @('live-cast-qual', @{ reservoirAfterShared = 13; reservoirBeforeWitness = 13
                reservoirAfterWitness = 13; reservoirBeforeShortage = 13; reservoirAfterShortage = 13 })
            'share-demand-mismatch' = @('live-cast-qual', @{ independentDemand = 1 })
            'share-witness-spend' = @('live-cast-qual', @{ reservoirAfterWitness = 13; reservoirBeforeShortage = 13
                reservoirAfterShortage = 13 })
            'share-changed-between' = @('live-cast-qual', @{ reservoirBeforeWitness = 15 })
            'share-shortage-spend' = @('live-cast-qual', @{ reservoirAfterShortage = 12 })
            'share-unread' = @('live-cast-qual', @{ reservoirAfterShared = $null })
            'share-not-persisted' = @('live-cast-qual', @{ persisted = $false })
            'share-draft-changed' = @('live-cast-qual', @{ draftDisarmKeptCasting = $false })
            'share-baseline-armed' = @('live-cast-qual', @{ baselineArmed = 'share-toggle' })
            'share-no-shortage' = @('live-cast-qual', @{ shortageCastings = 0 })
            'share-select-not-persisted' = @('live-cast-qual-select', @{ persisted = $false })
        }
    foreach ($shareCase in $shareOutcomeCases.GetEnumerator()) {
        $override = @{ selection = $sharedSelection; share = (New-ShareEvidence $shareCase.Value[1]); steps = $sharedSteps }
        $caseRequest = New-QualOutcomeCase ('qual-' + $shareCase.Key) $shareCase.Value[0] $override
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $caseRequest }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*Share qualification evidence*') {
            throw "Share outcome case $($shareCase.Key) was not refused by the launcher's check: $refusal"
        }
    }
    $missingStep = New-QualOutcomeCase 'qual-share-missing-shortage' 'live-cast-qual' @{ selection = $sharedSelection
        share = (New-ShareEvidence @{}); steps = @([ordered]@{ name = 'shared' }, [ordered]@{ name = 'witness' }) }
    $refusal = $null
    try { Assert-KbpScenarioOutcome -Request $missingStep } catch { $refusal = $_.Exception.Message }
    if ($null -eq $refusal -or $refusal -notlike '*Share qualification evidence*') {
        throw "A Share outcome without its shortage step was not refused: $refusal"
    }
    # Final review C6: the launcher reads a probe PASS too.
    $probeAllowanceJson = New-AllowanceFixtureJson @{}
    function New-ProbeOutcomeCase([string]$Name, [string]$Scenario, [hashtable]$Override) {
        $directory = Join-Path $outcomeRoot $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        $cast = $Scenario -ceq 'live-cast-probe'
        $value = [ordered]@{
            schemaVersion = 2; runId = 'probe-bind-test'; castingScenario = $cast; terminalReason = 'completed'
            allowanceStatus = if ($cast) { 'valid' } else { 'not-read' }; submitted = $cast
            submitReason = if ($cast) { 'probe-submitted:' + ('f' * 64) } else { $null }
            measuredIdentity = 'commit=' + ('c' * 40) + ';package=' + ('a' * 64) + ';dll=' + ('b' * 64) +
                ';mvid=11111111-2222-3333-4444-555555555555'
            invocation = [ordered]@{ outcomeProjectionId = if ($cast) { ('f' * 64) } else { $null }
                entries = @(if ($cast) { [ordered]@{ castingId = 'probe-cast-1'; nativeSubmissionReported = $true } }) }
            cleanup = [ordered]@{ recorded = $true; failures = @() }; violations = @()
        }
        foreach ($key in $Override.Keys) { $value[$key] = $Override[$key] }
        Write-KbpJsonAtomic (Join-Path $directory 'probe-outcome.json') $value
        return [ordered]@{ runId = 'probe-bind-test'; scenario = $Scenario; evidenceDirectory = $directory
            expectedCommit = ('c' * 40); expectedPackageSha256 = ('a' * 64); expectedDllSha256 = ('b' * 64)
            parameters = @{ probeAllowance = $probeAllowanceJson } }
    }
    Assert-KbpScenarioOutcome -Request (New-ProbeOutcomeCase 'probe-cast-good' 'live-cast-probe' @{})
    Assert-KbpScenarioOutcome -Request (New-ProbeOutcomeCase 'probe-select-good' 'live-cast-probe-select' @{})
    $probeOutcomeCases = [ordered]@{
        'invalid-allowance' = @('live-cast-probe', @{ allowanceStatus = 'identity-mismatch:dll' })
        'not-submitted' = @('live-cast-probe', @{ submitted = $false })
        'other-projection' = @('live-cast-probe', @{ submitReason = 'probe-submitted:' + ('e' * 64) })
        'other-outcome-projection' = @('live-cast-probe', @{ invocation = [ordered]@{ outcomeProjectionId = ('e' * 64)
            entries = @([ordered]@{ castingId = 'probe-cast-1'; nativeSubmissionReported = $true }) } })
        'two-submissions' = @('live-cast-probe', @{ invocation = [ordered]@{ outcomeProjectionId = ('f' * 64)
            entries = @([ordered]@{ castingId = 'a'; nativeSubmissionReported = $true },
                [ordered]@{ castingId = 'b'; nativeSubmissionReported = $true }) } })
        'other-build' = @('live-cast-probe', @{ measuredIdentity = 'commit=' + ('0' * 40) })
        'cleanup-failed' = @('live-cast-probe', @{ cleanup = [ordered]@{ recorded = $true; failures = @('lease') } })
        'violation' = @('live-cast-probe', @{ violations = @('after:missing') })
        'select-submitted' = @('live-cast-probe-select', @{ submitted = $true })
    }
    foreach ($case in $probeOutcomeCases.Keys) {
        $caseRequest = New-ProbeOutcomeCase ('probe-' + $case) $probeOutcomeCases[$case][0] $probeOutcomeCases[$case][1]
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $caseRequest }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*robe*') {
            throw "Probe outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
    foreach ($case in $qualOutcomeCases.Keys) {
        $caseRequest = New-QualOutcomeCase ('qual-' + $case) $qualOutcomeCases[$case][0] $qualOutcomeCases[$case][1]
        $refusal = $null
        try { Assert-KbpScenarioOutcome -Request $caseRequest }
        catch { $refusal = $_.Exception.Message }
        if ($null -eq $refusal -or $refusal -notlike '*ualification*') {
            throw "Qualification outcome case $case was not refused by the launcher's check: $refusal"
        }
    }
}
finally { Remove-Item -LiteralPath $outcomeRoot -Recurse -Force -ErrorAction SilentlyContinue }
# Final review C5/C8: a rehearsal is labelled in the request, the
# orchestration record and the completion record; held keys are released in
# the launcher's final cleanup.
$launcherLf = $launcherText.Replace("`r`n", "`n")
if (-not $launcherLf.Contains('if ($ManualRehearseDone) { $scenarioParameters.manualRehearsal = $true }') -or
    -not $launcherLf.Contains('manualRehearsal = [bool]$ManualRehearseDone') -or
    -not $launcherLf.Contains('-ManualRehearsal ([bool]$ManualRehearseDone)') -or
    -not $launcherLf.Contains("finally {`n    # Final review C8: a key held by an interrupted chord is always released.`n" +
        "    try {`n        if (`$null -ne ('KbpPhysicalInput' -as [type])) { [KbpPhysicalInput]::ReleaseTrackedKeys() }")) {
    throw 'The rehearsal is not labelled in every record, or held keys are not released at the end.'
}
$rehearsalRecord = New-KbpRunCompletionRecord -RunId 'r' -Scenario 'live-workspace-manual' -FixtureFamily 'Automation' `
    -ProfileId 'full-user' -ManualRehearsal $true
if (-not [bool]$rehearsalRecord.manualRehearsal) { throw 'The completion record does not label a rehearsal.' }
$passAt = $launcherText.IndexOf('if ($result.status -cne ''PASS'') {')
$screenAt = $launcherText.IndexOf('Assert-KbpExpectedScreenEvidence -Request $request -Result $result')
$outcomeAt = $launcherText.IndexOf('Assert-KbpScenarioOutcome -Request $request')
$hostSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\src\KingmakerBuffPlanner\RuntimeTesting\RuntimeTestHost.cs') -Raw
if ($passAt -lt 0 -or $screenAt -lt 0 -or $screenAt -gt $passAt -or $outcomeAt -lt $passAt -or
    -not $hostSource.Contains('{ "grantConsumed", record.GrantConsumed },') -or
    -not $hostSource.Contains('{ "grantAttempts", record.GrantAttempts },')) {
    throw 'The launcher does not read the scenario evidence itself after a PASS.'
}
# Re-review: every key the launcher's outcome check reads is one the host
# writes, and the judged physical actions are the record's own list.
$pinnedKeys = @('"schemaVersion", 2', '"runId", _request.RunId', '"scenario", _request.Scenario',
    '"castingScenario", record.CastingScenario', '"allowanceStatus", record.AllowanceStatus',
    '"executionMode", record.ExecutionMode', '"planDigest", record.PlanDigest', '"planSteps", record.PlanSteps',
    '"quickDisposition", record.QuickDisposition', '"castingFirstRuns", record.CastingFirstRuns',
    '"grantArmedAtEnd", record.GrantArmedAtEnd', '"classicRunSeen", record.ClassicRunSeen',
    '"finalStatus", step.FinalStatus', '"openedPhysically", record.OpenedPhysically',
    '"screen", record.ScreenWidth + "x" + record.ScreenHeight', '"query", record.Query',
    '"querySuffix", record.QuerySuffix', '"acknowledged", new JArray(record.Acknowledged',
    '"terminalReason", record.TerminalReason', '"selected", selection.Selected',
    '"plannedSubmissions", record.PlannedSubmissions', '"maximumSubmissions", record.MaximumSubmissions',
    '"projectionId", step.ProjectionId', '"failures", new JArray(record.Failures',
    '"violations", new JArray(record.Violations()', '\"actionId\":', '\"action\":', '\"runId\":')
foreach ($key in $pinnedKeys) {
    if (-not $hostSource.Contains($key)) { throw "The host no longer writes a key the launcher reads: $key" }
}
$recordSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\src\KingmakerBuffPlanner\RuntimeTesting\PhysicalWorkspaceRecord.cs') -Raw
# v1.2: the judged gesture set is the record's CastingActions (the classic
# Actions array stays for the pre-v1.2 judgement path): the cold moon, the
# Short tab (D13), the graph wheel, the right-click, the wheel over the open
# description and over its long-text probe (D11), and the two Escapes -
# eight in order.
$actionsBlock = [regex]::Match($recordSource, 'public static readonly string\[\] CastingActions =\s*\{([^}]*)\}').Groups[1].Value
$recordActions = @([regex]::Matches($actionsBlock, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
$launcherActionsBlock = [regex]::Match((Get-Content -LiteralPath (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1') -Raw),
    "expected = @\(([^)]*)\)").Groups[1].Value
$launcherActions = @([regex]::Matches($launcherActionsBlock, "'([^']+)'") | ForEach-Object { $_.Groups[1].Value })
if ($recordActions.Count -ne 8 -or ($recordActions -join ',') -cne ($launcherActions -join ',')) {
    throw "The launcher's judged physical actions differ from the record's: $($launcherActions -join ',')"
}
# 0.4.0 (WP3): the authoring run's judged gestures are the record's
# AuthoringActions, in order.
$authoringBlock = [regex]::Match($recordSource, 'public static readonly string\[\] AuthoringActions =\s*\{([^}]*)\}').Groups[1].Value
$recordAuthoring = @([regex]::Matches($authoringBlock, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
$launcherAuthoringBlock = [regex]::Match((Get-Content -LiteralPath (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1') -Raw),
    'if \(\$expectation -ceq ''authoring''\) \{\s*\$expected = @\(([^)]*)\)').Groups[1].Value
$launcherAuthoring = @([regex]::Matches($launcherAuthoringBlock, "'([^']+)'") | ForEach-Object { $_.Groups[1].Value })
if ($recordAuthoring.Count -ne 12 -or ($recordAuthoring -join ',') -cne ($launcherAuthoring -join ',')) {
    throw "The launcher's judged authoring gestures differ from the record's: $($launcherAuthoring -join ',')"
}
# The allowance writer (review C5): what it writes from recorded selection
# evidence is exactly what the launcher's own checks accept, bound to the
# selection run's profile, identity and WORKING save; it never overwrites,
# never reuses a run id and refuses unclean or mismatched evidence.
$writerRoot = Join-Path $env:TEMP ('kbp-writer-' + [Guid]::NewGuid().ToString('N'))
$writerScript = Join-Path $PSScriptRoot 'New-KbpRunAllowance.ps1'
try {
    $writerHead = (& git -C (Join-Path $PSScriptRoot '..') rev-parse HEAD).Trim()
    $writerApprovals = Join-Path $writerRoot 'approvals'
    $writerEvidence = Join-Path $writerRoot 'evidence'
    $writerBackups = Join-Path $writerRoot 'backups'
    foreach ($directory in @($writerApprovals, $writerEvidence, (Join-Path $writerBackups "rc-frozen\$writerHead"))) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
    $writerFreeze = [ordered]@{ schemaVersion = 1; commit = $writerHead; packageSha256 = ('a' * 64); dllSha256 = ('b' * 64)
        assemblyMvid = '11111111-2222-3333-4444-555555555555'; version = '0.0.0-test' }
    Write-KbpJsonAtomic (Join-Path $writerBackups "rc-frozen\$writerHead\FREEZE.json") $writerFreeze
    $writerManifest = [pscustomobject]@{ commit = $writerHead; packageSha256 = ('a' * 64); dllSha256 = ('b' * 64)
        assemblyMvid = '11111111-2222-3333-4444-555555555555' }
    function New-WriterSelection([string]$Name, [string]$Scenario, [string]$Mode, [hashtable]$Files, [string]$Status = 'PASS') {
        $directory = Join-Path $writerEvidence $Name
        New-Item -ItemType Directory -Path $directory | Out-Null
        Write-KbpJsonAtomic (Join-Path $directory 'runtime-result.json') ([ordered]@{ status = $Status })
        Write-KbpJsonAtomic (Join-Path $directory 'runtime-request.json') ([ordered]@{
            scenario = $Scenario; expectedCommit = $writerHead; expectedPackageSha256 = ('a' * 64)
            expectedDllSha256 = ('b' * 64); profileId = 'full-user'
            parameters = [ordered]@{ expectedGameId = 'game'; workingSha256 = ('9' * 64); executionMode = $Mode } })
        Write-KbpJsonAtomic (Join-Path $directory 'run-completion.json') ([ordered]@{
            complete = $true; profileId = 'full-user'; compatibilityIdentity = ('e' * 64)
            fixture = [ordered]@{ workingSha256 = ('9' * 64); gameId = 'game' } })
        foreach ($file in $Files.Keys) { Write-KbpJsonAtomic (Join-Path $directory $file) $Files[$file] }
    }
    $forecastIds = @(('1' * 64), ('2' * 64), ('3' * 64), ('3' * 64), ('3' * 64))
    New-WriterSelection 'qual-select' 'live-cast-qual-select' 'instant' @{ 'qual-outcome.json' = [ordered]@{
        castingScenario = $false; violations = @()
        selection = [ordered]@{ selected = $true; recipe = 'zero-cost-mixed'; castings = @('qual-cast-1', 'qual-cast-2', 'qual-cast-3') }
        forecast = @(
            [ordered]@{ name = 'stop'; projectionId = $forecastIds[0]; castingIds = @('qual-cast-1', 'qual-cast-2', 'qual-cast-3') },
            [ordered]@{ name = 'complete'; projectionId = $forecastIds[1]; castingIds = @('qual-cast-2', 'qual-cast-3') },
            [ordered]@{ name = 'recast'; projectionId = $forecastIds[2]; castingIds = @('qual-cast-1') },
            [ordered]@{ name = 'disable'; projectionId = $forecastIds[3]; castingIds = @('qual-cast-1') },
            [ordered]@{ name = 'recover'; projectionId = $forecastIds[4]; castingIds = @('qual-cast-1') }) } }
    # Final review C4: a finite-direct-mixed selection (asked for with
    # -QualificationRecipe) gets a finite allowance whose budget is the
    # sum of its forecast castings (stop 2 + complete 1 + recast 1).
    $finiteIds = @(('4' * 64), ('5' * 64), ('6' * 64))
    New-WriterSelection 'finite-select' 'live-cast-qual-select' 'instant' @{ 'qual-outcome.json' = [ordered]@{
        castingScenario = $false; violations = @()
        selection = [ordered]@{ selected = $true; recipe = 'finite-direct-mixed'; castings = @('qual-cast-1', 'qual-cast-2') }
        forecast = @(
            [ordered]@{ name = 'stop'; projectionId = $finiteIds[0]; castingIds = @('qual-cast-1', 'qual-cast-2') },
            [ordered]@{ name = 'complete'; projectionId = $finiteIds[1]; castingIds = @('qual-cast-2') },
            [ordered]@{ name = 'recast'; projectionId = $finiteIds[2]; castingIds = @('qual-cast-1') }) } }
    $finiteRequestPath = Join-Path $writerEvidence 'finite-select\runtime-request.json'
    $finiteRequest = Read-KbpJson $finiteRequestPath
    $finiteRequest.parameters | Add-Member -NotePropertyName qualificationRecipe -NotePropertyValue 'finite-direct-mixed'
    Write-KbpJsonAtomic $finiteRequestPath $finiteRequest
    # The same finite selection recorded as asked for the default recipe is
    # inconsistent evidence and is refused.
    New-WriterSelection 'finite-unasked' 'live-cast-qual-select' 'instant' @{ 'qual-outcome.json' = [ordered]@{
        castingScenario = $false; violations = @()
        selection = [ordered]@{ selected = $true; recipe = 'finite-direct-mixed'; castings = @('qual-cast-1', 'qual-cast-2') }
        forecast = @([ordered]@{ name = 'stop'; projectionId = $finiteIds[0]; castingIds = @('qual-cast-1', 'qual-cast-2') }) } }
    # H4: both shared recipes write allowances the launcher accepts (the
    # shared-personal purpose was 441 characters; the launcher's bound is
    # 400), with a budget that is the sum of their shared and witness phases.
    foreach ($sharedRecipe in @('shared-personal', 'shared-powerful')) {
        New-WriterSelection "$sharedRecipe-select" 'live-cast-qual-select' 'instant' @{ 'qual-outcome.json' = [ordered]@{
            castingScenario = $false; violations = @()
            selection = [ordered]@{ selected = $true; recipe = $sharedRecipe; castings = @('cast-1', 'qual-cast-2') }
            forecast = @(
                [ordered]@{ name = 'shared'; projectionId = ('7' * 64); castingIds = @('cast-1') },
                [ordered]@{ name = 'witness'; projectionId = ('8' * 64); castingIds = @('qual-cast-2') }) } }
        $sharedRequestPath = Join-Path $writerEvidence "$sharedRecipe-select\runtime-request.json"
        $sharedRequest = Read-KbpJson $sharedRequestPath
        $sharedRequest.parameters | Add-Member -NotePropertyName qualificationRecipe -NotePropertyValue $sharedRecipe
        Write-KbpJsonAtomic $sharedRequestPath $sharedRequest
    }
    # 0.4.0 WP6: a sticky-touch-direct selection (one forecast use step)
    # writes allowances the launcher accepts in both modes, with a budget
    # of its one casting and a purpose within the launcher's bound.
    New-WriterSelection 'sticky-select' 'live-cast-qual-select' 'instant' @{ 'qual-outcome.json' = [ordered]@{
        castingScenario = $false; violations = @()
        selection = [ordered]@{ selected = $true; recipe = 'sticky-touch-direct'; castings = @('qual-cast-1') }
        forecast = @([ordered]@{ name = 'use'; projectionId = ('a' * 64); castingIds = @('qual-cast-1') }) } }
    $stickyRequestPath = Join-Path $writerEvidence 'sticky-select\runtime-request.json'
    $stickyRequest = Read-KbpJson $stickyRequestPath
    $stickyRequest.parameters | Add-Member -NotePropertyName qualificationRecipe -NotePropertyValue 'sticky-touch-direct'
    Write-KbpJsonAtomic $stickyRequestPath $stickyRequest
    # H3: a cold-moon physical selection (typed seed evidence, digest record
    # whose cap is exactly its Long castings) gets a cf-physical allowance
    # the launcher accepts; an unseeded selection or a whole-plan cap is
    # refused.
    foreach ($physCase in @('phys-select', 'phys-unseeded', 'phys-whole-plan-cap')) {
        $outcomeCase = [ordered]@{ violations = @(); notes = @('cold-seed:long:caster>target;source=s')
            coldSessionBeforeMoon = $true; seedLongCastings = @('seed-long-1'); seedImportantCastings = @('seed-important-1') }
        $digestCase = [ordered]@{ runId = $physCase; routineId = 'long'; planDigest = ('f' * 64); castings = 1
            planCastings = 16; executionMode = 'instant'; longCastings = @('seed-long-1') }
        if ($physCase -ceq 'phys-unseeded') { $outcomeCase.seedLongCastings = @() }
        if ($physCase -ceq 'phys-whole-plan-cap') { $digestCase.castings = 16 }
        New-WriterSelection $physCase 'live-workspace-physical' 'instant' @{
            'physical-workspace.json' = $outcomeCase; 'cf-plan-digest.json' = $digestCase }
        $physRequestPath = Join-Path $writerEvidence "$physCase\runtime-request.json"
        $physRequest = Read-KbpJson $physRequestPath
        $physRequest.parameters | Add-Member -NotePropertyName physicalExpectation -NotePropertyValue 'select'
        Write-KbpJsonAtomic $physRequestPath $physRequest
    }
    $classicPlan = [ordered]@{ executionMode = 'animated'; planDigest = ('d' * 64)
        steps = @([ordered]@{ index = 0; provider = 'p'; targets = @('t'); pool = 'x|unlimited'; unlimited = $true }) }
    $classicSelection = [ordered]@{ castingScenario = $false; planDigest = ('d' * 64); planSteps = 1; violations = @() }
    New-WriterSelection 'classic-select' 'live-classic-select' 'animated' @{
        'classic-plan.json' = $classicPlan; 'classic-outcome.json' = $classicSelection }
    New-WriterSelection 'classic-failed' 'live-classic-select' 'animated' @{
        'classic-plan.json' = $classicPlan; 'classic-outcome.json' = $classicSelection } 'FAIL'
    $writerCommon = @{ ExpectedCommit = $writerHead; FreezeKind = 'rc-frozen'; ApprovedBy = 'Howie'
        Authority = 'writer test'; ApprovalsRoot = $writerApprovals; EvidenceRoot = $writerEvidence; BackupRoot = $writerBackups }
    $qualPath = & $writerScript -Kind qualification -RunId 'qual-run' -SelectionRunId 'qual-select' -ExecutionMode animated @writerCommon |
        Select-Object -Last 1
    $qualJson = [IO.File]::ReadAllText($qualPath)
    $qualWritten = $qualJson | ConvertFrom-Json
    if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $qualJson -RunId 'qual-run' `
            -BuildManifest $writerManifest -Recipe 'zero-cost-mixed' -ExecutionMode 'animated') -or
        $null -ne (Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $qualJson -ProfileId 'full-user' `
            -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'game') -or
        [int]$qualWritten.maximumNativeSubmissions -ne 8 -or
        ((@($qualWritten.approvedProjectionIds) -join ',') -cne ($forecastIds -join ',')) -or
        -not (Test-Path -LiteralPath (Join-Path $writerApprovals 'qual-run.authorization.md') -PathType Leaf)) {
        throw 'The written qualification allowance is not what the launcher accepts.'
    }
    $finitePath = & $writerScript -Kind qualification -RunId 'finite-run' -SelectionRunId 'finite-select' -ExecutionMode instant @writerCommon |
        Select-Object -Last 1
    $finiteJson = [IO.File]::ReadAllText($finitePath)
    $finiteWritten = $finiteJson | ConvertFrom-Json
    if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $finiteJson -RunId 'finite-run' `
            -BuildManifest $writerManifest -Recipe 'finite-direct-mixed' -ExecutionMode 'instant') -or
        (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $finiteJson -RunId 'finite-run' `
            -BuildManifest $writerManifest -Recipe 'zero-cost-mixed' -ExecutionMode 'instant') -cne 'recipe-differs' -or
        [string]$finiteWritten.recipe -cne 'finite-direct-mixed' -or [int]$finiteWritten.maximumNativeSubmissions -ne 4 -or
        -not ([string]$finiteWritten.purpose).StartsWith('finite-direct-mixed casting-first qualification in instant mode') -or
        ((@($finiteWritten.approvedProjectionIds) -join ',') -cne ($finiteIds -join ','))) {
        throw 'The written finite qualification allowance is not what the launcher accepts.'
    }
    $classicPath = & $writerScript -Kind classic -RunId 'classic-run' -SelectionRunId 'classic-select' -ExecutionMode animated @writerCommon |
        Select-Object -Last 1
    $classicJson = [IO.File]::ReadAllText($classicPath)
    if ($null -ne (Get-KbpClassicAllowanceBuildRefusal -AllowanceJson $classicJson -RunId 'classic-run' `
            -BuildManifest $writerManifest -ExecutionMode 'animated') -or
        $null -ne (Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $classicJson -ProfileId 'full-user' `
            -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'game') -or
        [string]($classicJson | ConvertFrom-Json).approvedPlanDigest -cne ('d' * 64)) {
        throw 'The written Classic allowance is not what the launcher accepts.'
    }
    foreach ($sharedRecipe in @('shared-personal', 'shared-powerful')) {
        foreach ($sharedMode in @('instant', 'animated')) {
            $sharedPath = & $writerScript -Kind qualification -RunId "$sharedRecipe-$sharedMode-run" `
                -SelectionRunId "$sharedRecipe-select" -ExecutionMode $sharedMode @writerCommon | Select-Object -Last 1
            $sharedJson = [IO.File]::ReadAllText($sharedPath)
            $sharedWritten = $sharedJson | ConvertFrom-Json
            if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $sharedJson -RunId "$sharedRecipe-$sharedMode-run" `
                    -BuildManifest $writerManifest -Recipe $sharedRecipe -ExecutionMode $sharedMode) -or
                [int]$sharedWritten.maximumNativeSubmissions -ne 2 -or [string]$sharedWritten.recipe -cne $sharedRecipe) {
                throw "The written $sharedRecipe ($sharedMode) allowance is not what the launcher accepts."
            }
        }
    }
    foreach ($stickyMode in @('instant', 'animated')) {
        $stickyPath = & $writerScript -Kind qualification -RunId "sticky-$stickyMode-run" `
            -SelectionRunId 'sticky-select' -ExecutionMode $stickyMode @writerCommon | Select-Object -Last 1
        $stickyJson = [IO.File]::ReadAllText($stickyPath)
        $stickyWritten = $stickyJson | ConvertFrom-Json
        if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $stickyJson -RunId "sticky-$stickyMode-run" `
                -BuildManifest $writerManifest -Recipe 'sticky-touch-direct' -ExecutionMode $stickyMode) -or
            $null -ne (Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $stickyJson -ProfileId 'full-user' `
                -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'game') -or
            [int]$stickyWritten.maximumNativeSubmissions -ne 1 -or [string]$stickyWritten.recipe -cne 'sticky-touch-direct' -or
            [string]$stickyWritten.executionMode -cne $stickyMode -or
            ((@($stickyWritten.approvedProjectionIds) -join ',') -cne ('a' * 64)) -or
            -not ([string]$stickyWritten.purpose).StartsWith("sticky-touch-direct casting-first qualification in $stickyMode mode")) {
            throw "The written sticky-touch-direct ($stickyMode) allowance is not what the launcher accepts."
        }
    }
    $physPath = & $writerScript -Kind cf-physical -RunId 'phys-run' -SelectionRunId 'phys-select' -ExecutionMode instant @writerCommon |
        Select-Object -Last 1
    $physJson = [IO.File]::ReadAllText($physPath)
    $physWritten = $physJson | ConvertFrom-Json
    if ($null -ne (Get-KbpCfAllowanceBuildRefusal -AllowanceJson $physJson -RunId 'phys-run' `
            -BuildManifest $writerManifest -ExecutionMode 'instant') -or
        $null -ne (Get-KbpAllowanceFixtureBindingRefusal -AllowanceJson $physJson -ProfileId 'full-user' `
            -CompatibilityIdentity ('e' * 64) -WorkingSaveSha256 ('9' * 64) -FixtureGameId 'game') -or
        [string]$physWritten.approvedPlanDigest -cne ('f' * 64) -or [int]$physWritten.maximumNativeSubmissions -ne 1 -or
        [string]$physWritten.routineId -cne 'long') {
        throw 'The written cf-physical allowance is not exactly the seeded Long plan the launcher accepts.'
    }
    $classicBytes = [IO.File]::ReadAllBytes($classicPath)
    $writerRefusals = [ordered]@{
        'existing-allowance' = @{ Kind = 'classic'; RunId = 'classic-run'; SelectionRunId = 'classic-select'; ExecutionMode = 'animated' }
        'failed-selection' = @{ Kind = 'classic'; RunId = 'classic-run-2'; SelectionRunId = 'classic-failed'; ExecutionMode = 'animated' }
        'other-mode' = @{ Kind = 'classic'; RunId = 'classic-run-3'; SelectionRunId = 'classic-select'; ExecutionMode = 'instant' }
        'other-kind-evidence' = @{ Kind = 'qualification'; RunId = 'qual-run-2'; SelectionRunId = 'classic-select'; ExecutionMode = 'animated' }
        'reused-run-id' = @{ Kind = 'classic'; RunId = 'classic-select'; SelectionRunId = 'classic-select'; ExecutionMode = 'animated' }
        'recipe-not-asked-for' = @{ Kind = 'qualification'; RunId = 'finite-run-2'; SelectionRunId = 'finite-unasked'; ExecutionMode = 'instant' }
        'phys-unseeded' = @{ Kind = 'cf-physical'; RunId = 'phys-run-2'; SelectionRunId = 'phys-unseeded'; ExecutionMode = 'instant' }
        'phys-whole-plan-cap' = @{ Kind = 'cf-physical'; RunId = 'phys-run-3'; SelectionRunId = 'phys-whole-plan-cap'; ExecutionMode = 'instant' }
    }
    foreach ($case in $writerRefusals.Keys) {
        $arguments = $writerRefusals[$case]
        $refused = $false
        try { & $writerScript @arguments @writerCommon | Out-Null }
        catch { $refused = $true }
        if (-not $refused) { throw "The allowance writer accepted case $case." }
        if ($case -cne 'existing-allowance' -and
            (Test-Path -LiteralPath (Join-Path $writerApprovals ($arguments.RunId + '.json')))) {
            throw "The allowance writer left an allowance for refused case $case."
        }
    }
    $otherCommon = @{} + $writerCommon
    $otherCommon.ExpectedCommit = ('0' * 40)
    $refused = $false
    try { & $writerScript -Kind classic -RunId 'classic-run-4' -SelectionRunId 'classic-select' -ExecutionMode animated @otherCommon | Out-Null }
    catch { $refused = $true }
    if (-not $refused -or -not [Linq.Enumerable]::SequenceEqual([byte[]]$classicBytes, [byte[]][IO.File]::ReadAllBytes($classicPath))) {
        throw 'The allowance writer accepted another commit or changed an existing allowance.'
    }
}
finally { Remove-Item -LiteralPath $writerRoot -Recurse -Force -ErrorAction SilentlyContinue }
# The Steam-session log judgement (Test-KbpSteamSessionLogState): mid-
# session requires the full post-start offline/transfer evidence; a fresh
# Steam session with no game yet is accepted ONLY when the last recorded
# App 640820 line is the terminal offline state (the reboot false-negative
# repair - Steam writes these lines only at game lifecycle events).
function SteamLine([string]$timestamp, [string]$message) {
    return [pscustomobject]@{
        timestamp = [DateTime]::ParseExact($timestamp, 'yyyy-MM-dd HH:mm:ss',
            [Globalization.CultureInfo]::InvariantCulture)
        message = $message
    }
}
$steamConnection = @(
    (SteamLine '2026-09-28 10:19:32' '[Logged Off, 0, 0] [U:1:1] CCMInterface::SetSteamID('),
    (SteamLine '2026-09-28 10:37:10' 'Connect: connectivity test OK'))
$midSessionCloud = @(
    (SteamLine '2026-09-28 11:00:00' '[AppID 640820] Starting sync (AC Exit,Sync Disabled,)'),
    (SteamLine '2026-09-28 11:00:01' '[AppID 640820] Failed sync for ''AC Exit,Sync Disabled,'' [login=false][offlineMode=true]'))
$settledPriorCloud = @(
    (SteamLine '2026-09-28 08:18:08' '[AppID 640820] AutoCloud complete'),
    (SteamLine '2026-09-28 08:18:08' '[AppID 640820] Failed sync for ''AC Exit,Sync Disabled,'' [login=false][offlineMode=true]'),
    (SteamLine '2026-09-28 08:18:08' '[AppID 640820] YldWriteCacheDirectoryToFile - saved'))
$transferAfterOfflineCloud = @(
    (SteamLine '2026-09-28 11:00:00' '[AppID 640820] Failed sync for ''AC Exit,Sync Disabled,'' [login=false][offlineMode=true]'),
    (SteamLine '2026-09-28 11:05:00' '[AppID 640820] Upload OK'))
$unsettledPriorCloud = @(
    (SteamLine '2026-09-28 08:18:08' '[AppID 640820] Starting sync (AC Exit,Sync Disabled,)'))
$steamStart = [DateTime]::ParseExact('2026-09-28 10:19:25', 'yyyy-MM-dd HH:mm:ss',
    [Globalization.CultureInfo]::InvariantCulture)
if (@((Test-KbpSteamSessionLogState -ConnectionLines $steamConnection -CloudLinesApp $midSessionCloud `
        -SteamStartTime $steamStart -PriorCloudLinesApp @()).problems).Count -ne 0) {
    throw 'A mid-session offline cloud state was refused.'
}
if (@((Test-KbpSteamSessionLogState -ConnectionLines $steamConnection -CloudLinesApp @() `
        -SteamStartTime $steamStart -PriorCloudLinesApp $settledPriorCloud).problems).Count -ne 0) {
    throw 'A fresh Steam session with terminal prior App 640820 state was refused (the reboot false negative).'
}
if (@((Test-KbpSteamSessionLogState -ConnectionLines $steamConnection -CloudLinesApp $transferAfterOfflineCloud `
        -SteamStartTime $steamStart -PriorCloudLinesApp @()).problems).Count -eq 0) {
    throw 'A successful transfer after the offline line was accepted.'
}
if (@((Test-KbpSteamSessionLogState -ConnectionLines $steamConnection -CloudLinesApp @() `
        -SteamStartTime $steamStart -PriorCloudLinesApp $unsettledPriorCloud).problems).Count -eq 0) {
    throw 'A fresh session with an unsettled prior cloud state was accepted.'
}
if (@((Test-KbpSteamSessionLogState -ConnectionLines @() -CloudLinesApp $midSessionCloud `
        -SteamStartTime $steamStart -PriorCloudLinesApp @()).problems).Count -eq 0) {
    throw 'A session without connection evidence was accepted.'
}

# Display modes: a window larger than the session's display is refused; the
# Unity arguments name exactly the size; the owner's settings add none.
if (-not (Test-KbpDisplayModeSupported -Size '1920x1200' -DisplaySize '1920x1200') -or
    -not (Test-KbpDisplayModeSupported -Size '1920x1080' -DisplaySize '1920x1200') -or
    (Test-KbpDisplayModeSupported -Size '2560x1440' -DisplaySize '1920x1200') -or
    -not (Test-KbpDisplayModeSupported -Size '2560x1440' -DisplaySize '3840x2160') -or
    (Test-KbpDisplayModeSupported -Size '1920x1080' -DisplaySize 'unknown') -or
    @(Get-KbpDisplayModeArguments -Size $null).Count -ne 0 -or
    ((Get-KbpDisplayModeArguments -Size '1920x1080') -join ' ') -cne '-screen-fullscreen 0 -popupwindow -screen-width 1920 -screen-height 1080') {
    throw 'The display-mode rules are wrong.'
}
if ((Get-KbpSessionDisplaySize) -notmatch '^[0-9]{3,5}x[0-9]{3,5}$') { throw 'The session display size was not measured.' }
# The game registry restoration, on a scratch key of this test only.
$scratchName = 'KingmakerBuffPlannerLabTest-' + [Guid]::NewGuid().ToString('N')
$scratchKey = 'HKCU:\Software\' + $scratchName
$scratch = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\' + $scratchName)
try {
    $scratch.SetValue('Screenmanager Resolution Width_h182942802', 1920, [Microsoft.Win32.RegistryValueKind]::DWord)
    $scratch.SetValue('Screenmanager Fullscreen mode_h3630240806', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
    $scratch.SetValue('Binary_h1', [byte[]](1, 2, 3, 0), [Microsoft.Win32.RegistryValueKind]::Binary)
    $scratch.SetValue('Text_h2', 'kept', [Microsoft.Win32.RegistryValueKind]::String)
    $scratch.SetValue('Large_h3', [long]5000000000, [Microsoft.Win32.RegistryValueKind]::QWord)
    $snapshot = Get-KbpRegistryValueSnapshot -KeyPath $scratchKey
    if (@(Restore-KbpRegistryValues -KeyPath $scratchKey -Snapshot $snapshot).Count -ne 0) {
        throw 'An unchanged key was rewritten.'
    }
    # The windowed screen values the launcher applies for a display-mode run
    # (the game's saved options override Unity's command-line flags): set,
    # verified, and reversed exactly by the same restore machinery.
    Set-KbpWindowedScreenValues -KeyPath $scratchKey -Size '1920x1080'
    if ([int]$scratch.GetValue('Screenmanager Resolution Width_h182942802') -ne 1920 -or
        [int]$scratch.GetValue('Screenmanager Resolution Height_h2627697771') -ne 1080 -or
        [int]$scratch.GetValue('Screenmanager Fullscreen mode_h3630240806') -ne 0 -or
        [int]$scratch.GetValue('Screenmanager Resolution Use Native_h1405027254') -ne 0 -or
        (($scratch.GetValue('DisplayMode_h1925482108') -join ',') -cne '48')) {
        throw 'The windowed screen values were not applied.'
    }
    @(Restore-KbpRegistryValues -KeyPath $scratchKey -Snapshot $snapshot) | Out-Null
    if (@(Compare-KbpRegistrySnapshot -Before $snapshot -After (Get-KbpRegistryValueSnapshot -KeyPath $scratchKey)).Count -ne 0 -or
        [int]$scratch.GetValue('Screenmanager Fullscreen mode_h3630240806') -ne 1) {
        throw 'The windowed screen values were not restored to the owner''s exact state.'
    }
    $scratch.SetValue('Screenmanager Resolution Width_h182942802', 1600, [Microsoft.Win32.RegistryValueKind]::DWord)
    $scratch.SetValue('Binary_h1', [byte[]](9), [Microsoft.Win32.RegistryValueKind]::Binary)
    $scratch.DeleteValue('Text_h2')
    $scratch.SetValue('Added_h4', 'new', [Microsoft.Win32.RegistryValueKind]::String)
    $restoredValues = @(Restore-KbpRegistryValues -KeyPath $scratchKey -Snapshot $snapshot)
    $after = Get-KbpRegistryValueSnapshot -KeyPath $scratchKey
    if (@(Compare-KbpRegistrySnapshot -Before $snapshot -After $after).Count -ne 0 -or $restoredValues.Count -ne 4 -or
        [int]$scratch.GetValue('Screenmanager Resolution Width_h182942802') -ne 1920 -or
        $scratch.GetValueKind('Large_h3') -ne [Microsoft.Win32.RegistryValueKind]::QWord -or
        $null -ne $scratch.GetValue('Added_h4')) {
        throw "The registry key was not restored exactly: $($restoredValues -join ', ')"
    }
}
finally {
    $scratch.Dispose()
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree('Software\' + $scratchName, $false)
}
# The finite recipe binds; a recipe named on the launcher must match.
$finiteJson = New-QualificationFixtureJson @{ recipe = 'finite-direct-mixed' }
if ($null -ne (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $finiteJson -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture -Recipe 'finite-direct-mixed') -or
    (Get-KbpQualificationAllowanceBuildRefusal -AllowanceJson $finiteJson -RunId 'qual-bind-test' `
        -BuildManifest $manifestFixture -Recipe 'zero-cost-mixed') -cne 'recipe-differs') {
    throw 'The qualification recipe binding is wrong.'
}
$ErrorActionPreference = 'Continue'
$recipeOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launcher -Scenario live-cast-probe-select `
    -QualificationRecipe finite-direct-mixed -WhatIf 2>&1)
$recipeExit = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($recipeExit -eq 0 -or -not (@($recipeOutput | Where-Object { "$_" -like '*only valid with -Scenario live-cast-qual-select*' }).Count -ge 1)) {
    throw "A qualification recipe on another scenario was not refused: $($recipeOutput -join ' ')"
}
# H1 (beta-3c1c5d4ar13-w1080-01): a 1920x1080 surface on a 1920x1200
# desktop is letterboxed by 60 px bars, and Unity saw the cursor exactly a
# bar away from the old stretched mapping. The launcher's OWN input helper is
# compiled in a child process (its static constructor declares DPI
# awareness, which must not leak into this one) and its mapping is checked
# against the observed geometry, plus the unchanged equal-size and
# uniform-scale cases.
$inputSourceMatch = [regex]::Match($launcherText, "(?s)Add-Type @'\r?\n(using System;.*?public static class KbpPhysicalInput \{.*?)\r?\n'@")
if (-not $inputSourceMatch.Success) { throw 'The launcher physical input helper source was not found.' }
$mappingScript = Join-Path ([System.IO.Path]::GetTempPath()) ('kbp-mapping-' + [Guid]::NewGuid().ToString('N') + '.ps1')
try {
    $mappingSource = Join-Path ([System.IO.Path]::GetTempPath()) ('kbp-mapping-' + [Guid]::NewGuid().ToString('N') + '.cs')
    [System.IO.File]::WriteAllText($mappingSource, $inputSourceMatch.Groups[1].Value)
    [System.IO.File]::WriteAllText($mappingScript, @"
`$ErrorActionPreference = 'Stop'
Add-Type -Path '$mappingSource'
function M([double]`$x, [double]`$y, [int]`$uw, [int]`$uh, [int]`$cw, [int]`$ch) {
    `$p = [KbpPhysicalInput]::MapToClient(`$x, `$y, `$uw, `$uh, `$cw, `$ch); "`$(`$p.X),`$(`$p.Y)"
}
@(
    (M 1276 556.42 1920 1080 1920 1200),
    (M 1791.99988 65.84394 1920 1080 1920 1200),
    (M 197.776108 794.4199 1920 1080 1920 1200),
    (M 960 540 1920 1080 1920 1080),
    (M 1791.99988 65.84394 1920 1080 1920 1080),
    (M 960 540 1920 1080 2560 1440),
    (M 0 1080 1920 1080 1920 1200),
    (M 960 540 1920 1080 2560 1080),
    [KbpPhysicalInput]::DescribeMapping(1920, 1080, 1920, 1200)
) -join '|'
"@)
    $mappingOutput = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $mappingScript 2>&1)
    $mapped = ($mappingOutput | ForEach-Object { "$_" }) -join ''
    $expectedMapping = '1276,584|1792,1074|198,346|960,540|1792,1014|1280,720|0,60|1280,540|' +
        'surface=1920x1080;clientSize=1920x1200;scale=1;bars=0,60'
    if ($mapped -cne $expectedMapping) {
        throw "The launcher's physical input mapping is wrong: $mapped (expected $expectedMapping)"
    }
}
finally {
    Remove-Item -LiteralPath $mappingScript -Force -ErrorAction SilentlyContinue
    if ($mappingSource) { Remove-Item -LiteralPath $mappingSource -Force -ErrorAction SilentlyContinue }
}
Write-Host 'Launcher -File WhatIf purity: PASS=13 FAIL=0'
