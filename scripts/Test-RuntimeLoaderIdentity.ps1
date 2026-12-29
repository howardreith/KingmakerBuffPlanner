[CmdletBinding()]
param(
    # Optional folder holding the official NuGet packages (unitymodmanager.<v>.nupkg, lib.harmony.<v>.nupkg); otherwise
    # they are downloaded. Every package and extracted DLL is hash-checked.
    [string]$PackageDirectory,
    [string]$ReportPath,
    # Optional Build-Local package of this checkout: enables the Deploy-Local / compatibility-wrapper -WhatIf cases.
    [string]$CandidatePackage
)
# Offline tests of the selectable runtime loader rows (compatibility/loaders) with private copies of real loader files:
# the installed-loader preflight for each measured row, cross-row and Harmony2-only mismatches, the shared installation
# preflight used by the launcher, Deploy-Local and the profile test, and runtime-result admission against the row the
# request carried (loaded and installed identities). Nothing is launched, deployed or written to the installation.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')
. (Join-Path $PSScriptRoot 'compatibility\CompatibilityProfile.Common.ps1')
Add-Type -AssemblyName System.IO.Compression.FileSystem

$cases = [Collections.Generic.List[object]]::new()
function Add-Case([string]$Name, [bool]$Passed, [string]$Detail) {
    $cases.Add([ordered]@{ name = $Name; passed = $Passed; detail = $Detail })
    Write-Host ("{0} {1} :: {2}" -f $(if ($Passed) { 'PASS' } else { 'FAIL' }), $Name, $Detail)
}
function Invoke-Expecting([string]$Name, [scriptblock]$Action, [string]$RefusalPattern) {
    try {
        $value = & $Action
        if ($RefusalPattern) { Add-Case $Name $false 'accepted, refusal expected' } else { Add-Case $Name $true 'accepted' }
        return $value
    }
    catch {
        $message = $_.Exception.Message
        if ($RefusalPattern -and $message -match $RefusalPattern) { Add-Case $Name $true ('refused: ' + $message) }
        else { Add-Case $Name $false ('unexpected: ' + $message) }
    }
}
function Copy-Object($Value) { return ($Value | ConvertTo-Json -Depth 8 | ConvertFrom-Json) }

$packages = @{
    'unitymodmanager.0.31.1.nupkg' = @('https://api.nuget.org/v3-flatcontainer/unitymodmanager/0.31.1/unitymodmanager.0.31.1.nupkg', '05a82b66bc44d56d1246f146d16e9fa8f9a42c450c5bc334bcfa9efddbdb53c9')
    'unitymodmanager.0.32.4.nupkg' = @('https://api.nuget.org/v3-flatcontainer/unitymodmanager/0.32.4/unitymodmanager.0.32.4.nupkg', 'a8438e921ca7b0e5805f5a31c196ae65c90f236543885bea0146457d082c9ec9')
    'unitymodmanager.0.33.4.nupkg' = @('https://api.nuget.org/v3-flatcontainer/unitymodmanager/0.33.4/unitymodmanager.0.33.4.nupkg', '7cbab8edccd9db54f8a9e61fdd7969ae1e908c1f53d1509d29ad20fdfdade66b')
    'lib.harmony.2.3.1.1.nupkg' = @('https://api.nuget.org/v3-flatcontainer/lib.harmony/2.3.1.1/lib.harmony.2.3.1.1.nupkg', 'b9096d3e2191ca18b803e2894511a2ee4ec6c92050e53853b46ebfeed46798aa')
    'lib.harmony.2.3.6.nupkg' = @('https://api.nuget.org/v3-flatcontainer/lib.harmony/2.3.6/lib.harmony.2.3.6.nupkg', '498f99c5ca97cfec0e6cb277d721c242071ea9d9f019312cf9eaf015762de075')
    'lib.harmony.2.4.3.nupkg' = @('https://api.nuget.org/v3-flatcontainer/lib.harmony/2.4.3/lib.harmony.2.4.3.nupkg', 'f07af11a0d62447e7e1b6e3fcf1e28fc75d9f8d1abf2d6ee79aabcdc4db43e88')
}
$temp = Join-Path ([IO.Path]::GetTempPath()) ('kbp-loader-identity-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    function Get-Package([string]$Name) {
        $target = Join-Path $temp $Name
        if (-not (Test-Path -LiteralPath $target)) {
            if ($PackageDirectory -and (Test-Path -LiteralPath (Join-Path $PackageDirectory $Name))) { Copy-Item -LiteralPath (Join-Path $PackageDirectory $Name) -Destination $target }
            else { Invoke-WebRequest -Uri $packages[$Name][0] -OutFile $target -UseBasicParsing }
            if ((Get-KbpSha256 $target) -cne $packages[$Name][1]) { throw "Package hash mismatch: $Name" }
        }
        return $target
    }
    function Expand-PackageEntry([string]$Package, [string]$Entry, [string]$Destination) {
        $a = [IO.Compression.ZipFile]::OpenRead((Get-Package $Package))
        try { [IO.Compression.ZipFileExtensions]::ExtractToFile($a.GetEntry($Entry), $Destination, $true) } finally { $a.Dispose() }
    }
    $pins = Join-Path (Get-KbpRepositoryRoot) 'artifacts\references'
    $installedDir = Join-Path (Get-KbpGamePath) 'Kingmaker_Data\Managed\UnityModManager'
    # Private loader folders assembled from the official packages (and a read-only copy of the owner's installation).
    $folders = [ordered]@{}
    foreach ($spec in @(@('0.31.1', 'unitymodmanager.0.31.1.nupkg', 'lib.harmony.2.3.1.1.nupkg'), @('0.32.4', 'unitymodmanager.0.32.4.nupkg', 'lib.harmony.2.3.6.nupkg'), @('0.33.4', 'unitymodmanager.0.33.4.nupkg', 'lib.harmony.2.4.3.nupkg'))) {
        $dir = Join-Path $temp ('loader ' + $spec[0]); New-Item -ItemType Directory -Path $dir | Out-Null
        Expand-PackageEntry $spec[1] 'lib/net35/UnityModManager.dll' (Join-Path $dir 'UnityModManager.dll')
        Expand-PackageEntry $spec[2] 'lib/net48/0Harmony.dll' (Join-Path $dir '0Harmony.dll')
        Copy-Item -LiteralPath (Join-Path $pins '0Harmony12.dll') -Destination $dir
        $folders[$spec[0]] = $dir
    }
    $ownerDir = Join-Path $temp 'loader owner-0.33.0'; New-Item -ItemType Directory -Path $ownerDir | Out-Null
    foreach ($file in @('UnityModManager.dll', '0Harmony12.dll', '0Harmony.dll')) { Copy-Item -LiteralPath (Join-Path $installedDir $file) -Destination $ownerDir }
    $folders['owner-0.33.0'] = $ownerDir
    $mismatchDir = Join-Path $temp 'loader 0.33.4 with harmony 2.3.6'; New-Item -ItemType Directory -Path $mismatchDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $folders['0.33.4'] 'UnityModManager.dll'), (Join-Path $pins '0Harmony12.dll') -Destination $mismatchDir
    Expand-PackageEntry 'lib.harmony.2.3.6.nupkg' 'lib/net48/0Harmony.dll' (Join-Path $mismatchDir '0Harmony.dll')

    # 1. Each measured row is selectable and matches its own private loader folder.
    $rows = [ordered]@{}
    foreach ($id in $folders.Keys) {
        $rows[$id] = Get-KbpLoaderIdentity $id
        Invoke-Expecting "preflight-row-$id-matching-loader-accepted" { Assert-KbpInstalledLoaderIdentity -Loader $rows[$id] -UnityModManagerDir $folders[$id] } '' | Out-Null
    }
    Invoke-Expecting 'preflight-cross-row-0.31.1-files-under-0.32.4-row-refused' { Assert-KbpInstalledLoaderIdentity -Loader $rows['0.32.4'] -UnityModManagerDir $folders['0.31.1'] } 'unityModManager expected=0\.32\.4\.0' | Out-Null
    Invoke-Expecting 'preflight-harmony2-only-mismatch-refused' { Assert-KbpInstalledLoaderIdentity -Loader $rows['0.33.4'] -UnityModManagerDir $mismatchDir } '^Installed loader does not match loader row 0\.33\.4: harmony2 expected=2\.4\.3\.0' | Out-Null
    Invoke-Expecting 'loader-row-unknown-id-refused' { Get-KbpLoaderIdentity 'unknown-row' } 'does not belong to the set' | Out-Null

    # 2. The shared installation preflight (launcher, Deploy-Local, profile test) against a private game-directory fixture.
    $game = Join-Path $temp 'private game'
    New-Item -ItemType Directory -Path (Join-Path $game 'Kingmaker_Data\Managed\UnityModManager'), (Join-Path $game 'Mods') -Force | Out-Null
    $profile = Get-KbpCompatibilityProfile 'native-only'
    foreach ($file in @('UnityModManager.dll', '0Harmony12.dll', '0Harmony.dll')) { Copy-Item -LiteralPath (Join-Path $folders['0.31.1'] $file) -Destination (Join-Path $game 'Kingmaker_Data\Managed\UnityModManager') }
    Invoke-Expecting 'installation-preflight-matching-row-accepted' { Assert-KbpInstallationPreflight -Profile $profile -Loader $rows['0.31.1'] -KingmakerInstallDir $game } '' | Out-Null
    Copy-Item -LiteralPath (Join-Path $mismatchDir '0Harmony.dll') -Destination (Join-Path $game 'Kingmaker_Data\Managed\UnityModManager\0Harmony.dll') -Force
    Invoke-Expecting 'installation-preflight-harmony2-only-mismatch-refused' { Assert-KbpInstallationPreflight -Profile $profile -Loader $rows['0.31.1'] -KingmakerInstallDir $game } 'harmony2 expected=2\.3\.1\.1' | Out-Null
    $profileTest = Join-Path $PSScriptRoot 'compatibility\Test-KingmakerCompatibilityProfile.ps1'
    $ErrorActionPreference = 'Continue'
    $out = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $profileTest -ProfileId native-only -KingmakerInstallDir $game -LoaderId 0.31.1 2>&1 | ForEach-Object { "$_" }) -join ' '
    $ErrorActionPreference = 'Stop'
    Add-Case 'profile-test-entry-point-refuses-harmony2-only-mismatch' ($LASTEXITCODE -ne 0 -and $out -match 'harmony2 expected=2\.3\.1\.1') ("exit $LASTEXITCODE")
    Copy-Item -LiteralPath (Join-Path $folders['0.31.1'] '0Harmony.dll') -Destination (Join-Path $game 'Kingmaker_Data\Managed\UnityModManager\0Harmony.dll') -Force
    $ErrorActionPreference = 'Continue'
    $out = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $profileTest -ProfileId native-only -KingmakerInstallDir $game -LoaderId 0.31.1 2>&1 | ForEach-Object { "$_" }) -join ' '
    $ErrorActionPreference = 'Stop'
    Add-Case 'profile-test-entry-point-accepts-matching-row' ($LASTEXITCODE -eq 0 -and $out -match 'PASS=1 FAIL=0 .*loader=0\.31\.1') ("exit ${LASTEXITCODE}: $out")
    $deploy = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Deploy-Local.ps1'))
    $launcher = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'))
    $ok = $deploy.IndexOf('Assert-KbpInstallationPreflight') -gt 0 -and $deploy.IndexOf('Assert-KbpInstallationPreflight') -lt $deploy.IndexOf('$PSCmdlet.ShouldProcess') -and
        $launcher.IndexOf('Assert-KbpInstallationPreflight') -gt 0 -and $launcher.IndexOf('Assert-KbpInstallationPreflight') -lt $launcher.IndexOf('New-KbpRuntimeRequest -RunId')
    Add-Case 'deploy-and-launcher-run-the-shared-preflight-before-staging' $ok 'Deploy-Local and the launcher call Assert-KbpInstallationPreflight (with the selected row and the caller''s KingmakerInstallDir) before any staging or request'

    # 3. Result admission against the row the request carried.
    $manifest = [pscustomobject]@{ version = '9.9.9'; commit = ('c' * 40); packageSha256 = ('a' * 64); dllSha256 = ('d' * 64) }
    function New-Request($Row) { return (New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -ExpectedLoader $Row -Scenario 'ui-root-smoke' | ConvertTo-Json -Depth 8 | ConvertFrom-Json) }
    function New-Result($Row) {
        return [pscustomobject]@{
            schemaVersion = 1; runId = 'loader-identity'; scenario = 'ui-root-smoke'; profileId = 'native-only'
            loadedModId = 'KingmakerBuffPlanner'; loadedModVersion = '9.9.9'; commit = ('c' * 40)
            packageSha256 = ('a' * 64); assemblySha256 = ('d' * 64); gameVersion = '2.1.7'
            gameExecutableSha256 = '94a779c5423199fcb0470bd89884a3b3875dee2072eb1a7b1d7bc8e67accb1a1'
            ummVersion = $Row.unityModManager.version; ummSha256 = $Row.unityModManager.sha256
            harmonyVersion = $Row.harmony12.version; harmonySha256 = $Row.harmony12.sha256
            harmony2Version = $Row.harmony2.version; harmony2Sha256 = $Row.harmony2.sha256
            ummInstalledSha256 = $Row.unityModManager.sha256; harmonyInstalledSha256 = $Row.harmony12.sha256; harmony2InstalledSha256 = $Row.harmony2.sha256
            status = 'BLOCKED'; stage = 'campaign-ui-unavailable'; exceptionSummary = 'Campaign UI is required for this scenario.'
            assertions = @(1, 2, 3, 4, 5)
        }
    }
    foreach ($id in $rows.Keys) {
        Invoke-Expecting "result-row-$id-admitted" { Assert-KbpRuntimeResult -Result (New-Result $rows[$id]) -Request (New-Request $rows[$id]) -BuildManifest $manifest } '' | Out-Null
    }
    Invoke-Expecting 'result-cross-row-refused' { Assert-KbpRuntimeResult -Result (New-Result $rows['0.31.1']) -Request (New-Request $rows['owner-0.33.0']) -BuildManifest $manifest } 'ummVersion expected=0\.33\.0\.0 observed=0\.31\.1\.0' | Out-Null
    $r = New-Result $rows['0.33.4']; $r.harmony2Version = '2.3.6.0'; $r.harmony2Sha256 = $rows['0.32.4'].harmony2.sha256; $r.harmony2InstalledSha256 = $rows['0.32.4'].harmony2.sha256
    Invoke-Expecting 'result-harmony2-only-mismatch-refused' { Assert-KbpRuntimeResult -Result $r -Request (New-Request $rows['0.33.4']) -BuildManifest $manifest } '^Runtime result identity/hash mismatch: harmony2Version expected=2\.4\.3\.0' | Out-Null
    $r = New-Result $rows['0.31.1']; $r.ummInstalledSha256 = $rows['0.32.4'].unityModManager.sha256
    Invoke-Expecting 'result-loaded-versus-installed-mismatch-refused' { Assert-KbpRuntimeResult -Result $r -Request (New-Request $rows['0.31.1']) -BuildManifest $manifest } '^Runtime result identity/hash mismatch: ummInstalledSha256 expected=' | Out-Null
    $r = New-Result $rows['0.31.1']; $r.PSObject.Properties.Remove('harmony2Version'); $r.PSObject.Properties.Remove('harmony2Sha256')
    Invoke-Expecting 'result-earlier-shape-without-harmony2-refused' { Assert-KbpRuntimeResult -Result $r -Request (New-Request $rows['0.31.1']) -BuildManifest $manifest } 'harmony2Version expected=2\.3\.1\.1 observed=\(absent\)' | Out-Null
    $noLoader = New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -Scenario 'ui-root-smoke' | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    Invoke-Expecting 'result-for-request-without-loader-row-refused' { Assert-KbpRuntimeResult -Result (New-Result $rows['0.31.1']) -Request $noLoader -BuildManifest $manifest } 'carries no expected loader row' | Out-Null
    # The launcher's retained request: written once, decoded from the bytes written; a later change of the evidence file
    # (here to another row) does not change the expectation.
    $requestFile = Join-Path $temp 'runtime-request.json'
    $retained = Save-KbpRuntimeRequest $requestFile (New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -ExpectedLoader $rows['0.31.1'] -Scenario 'ui-root-smoke')
    Write-KbpJsonAtomic $requestFile (New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -ExpectedLoader $rows['0.33.4'] -Scenario 'ui-root-smoke')
    Invoke-Expecting 'retained-request-refuses-other-row-result-after-file-changed' { Assert-KbpRuntimeResult -Result (New-Result $rows['0.33.4']) -Request $retained -BuildManifest $manifest } 'ummVersion expected=0\.31\.1\.0 observed=0\.33\.4\.0' | Out-Null
    Invoke-Expecting 'retained-request-admits-its-own-row-result' { Assert-KbpRuntimeResult -Result (New-Result $rows['0.31.1']) -Request $retained -BuildManifest $manifest } '' | Out-Null
    # A writer that replaces the destination at the write boundary (the atomic writer wrapped in this process) cannot
    # change the retained request: it keeps its loader row and non-ASCII text and refuses a result for the replacement row.
    $originalWriter = ${function:Write-KbpTextAtomic}
    $replacement = (New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -ExpectedLoader $rows['0.33.4'] -Scenario 'ui-root-smoke') | ConvertTo-Json -Depth 20
    Set-Item -Path function:Write-KbpTextAtomic -Value { param([string]$Path, [string]$json) & $originalWriter $Path $json; [IO.File]::WriteAllText($Path, $replacement) }
    $nonAscii = 'Pr' + [char]0x00FC + 'fung ' + [char]0x2013 + ' ' + [char]0x00DC + 'n' + [char]0x00EF + 'c' + [char]0x00F8 + 'd' + [char]0x00E9 + ' ' + [char]0x2713
    $boundaryRequest = New-KbpRuntimeRequest -RunId 'loader-identity' -EvidenceDirectory 'evidence' -BuildManifest $manifest -TimeoutSeconds 60 -ExitAfterCompletion $true -ExpectedLoader $rows['0.31.1'] -Scenario 'ui-root-smoke'
    $boundaryRequest['operatorNote'] = $nonAscii
    try { $boundaryRetained = Save-KbpRuntimeRequest (Join-Path $temp 'boundary-request.json') $boundaryRequest }
    finally { Set-Item -Path function:Write-KbpTextAtomic -Value $originalWriter }
    $onDisk = Get-Content -LiteralPath (Join-Path $temp 'boundary-request.json') -Raw | ConvertFrom-Json
    Add-Case 'retained-request-survives-replacement-at-the-write-boundary' ([string]$boundaryRetained.expectedLoader.unityModManager.version -eq '0.31.1.0' -and [string]$boundaryRetained.operatorNote -ceq $nonAscii -and [string]$onDisk.expectedLoader.unityModManager.version -eq '0.33.4.0') "retained row $($boundaryRetained.expectedLoader.unityModManager.version) (file now $($onDisk.expectedLoader.unityModManager.version)); note preserved: $([string]$boundaryRetained.operatorNote -ceq $nonAscii)"
    Invoke-Expecting 'boundary-retained-request-refuses-the-replacement-row-result' { Assert-KbpRuntimeResult -Result (New-Result $rows['0.33.4']) -Request $boundaryRetained -BuildManifest $manifest } 'ummVersion expected=0\.31\.1\.0 observed=0\.33\.4\.0' | Out-Null
    # A mixed-case owner ID resolves to the canonical owner-0.33.0 identity.
    $mixed = Get-KbpLoaderIdentity -LoaderId 'Owner-0.33.0'
    Add-Case 'mixed-case-owner-loader-id-resolves-to-the-canonical-row' ($mixed.loaderId -ceq 'owner-0.33.0' -and ($mixed | ConvertTo-Json -Depth 6) -ceq ((Get-KbpLoaderIdentity -LoaderId 'owner-0.33.0') | ConvertTo-Json -Depth 6)) "loaderId $($mixed.loaderId)"
    $request = New-Request $rows['0.32.4']
    Add-Case 'request-carries-selected-row' ($request.expectedLoader.loaderId -ceq '0.32.4' -and $request.expectedLoader.harmony2.sha256 -ceq $rows['0.32.4'].harmony2.sha256) "expectedLoader $($request.expectedLoader.loaderId)"

    # 4. The compatibility identity (allowances, earlier-pass admission) changes with the selected row only.
    $d1 = Get-KbpCompatibilityIdentityDigest $profile -Loader $rows['0.31.1']
    $d2 = Get-KbpCompatibilityIdentityDigest $profile -Loader $rows['owner-0.33.0']
    Add-Case 'compatibility-identity-binds-loader-row' ($d1 -cne $d2 -and $d1 -cmatch '^[0-9a-f]{64}$') "native-only + 0.31.1 $d1; + owner-0.33.0 $d2"

    # 5. The launcher forwards its -LoaderId to both Deploy-Local calls (parsed, not run: the launcher operates the game).
    $tokens = $null; $parseErrors = $null
    $launcherAst = [Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'), [ref]$tokens, [ref]$parseErrors)
    $deployCalls = @($launcherAst.FindAll({ param($n) $n -is [Management.Automation.Language.CommandAst] -and $n.Extent.Text -match "Deploy-Local\.ps1'\)" }, $true))
    $forwarded = @($deployCalls | Where-Object {
        $elements = @($_.CommandElements)
        $index = -1; for ($i = 0; $i -lt $elements.Count; $i++) { if ($elements[$i] -is [Management.Automation.Language.CommandParameterAst] -and $elements[$i].ParameterName -eq 'LoaderId') { $index = $i } }
        $index -ge 0 -and $index + 1 -lt $elements.Count -and $elements[$index + 1].Extent.Text -ceq '$LoaderId' })
    $loaderParam = @($launcherAst.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -eq 'LoaderId' })
    $validateSet = @(if ($loaderParam.Count) { @($loaderParam[0].Attributes | Where-Object { $_.TypeName.Name -eq 'ValidateSet' } | ForEach-Object { $_.PositionalArguments.Value }) })
    Add-Case 'launcher-forwards-loader-row-to-both-deployment-calls' ($deployCalls.Count -eq 2 -and $forwarded.Count -eq 2 -and @(@('0.31.1', '0.32.4', 'owner-0.33.0', '0.33.4') | Where-Object { $validateSet -notcontains $_ }).Count -eq 0) ("Deploy-Local calls $($deployCalls.Count), with -LoaderId `$LoaderId $($forwarded.Count); launcher rows: $($validateSet -join ', ')")

    # 6. Deploy-Local -WhatIf and the compatibility wrapper with each row against a private game folder holding that row's
    #    loader files: the matching row clears the loader check (a later independent host guard, such as an unrelated lab
    #    transaction or a running Kingmaker owned by another session, is reported separately); a crossed row is refused
    #    before staging; the private game folder is unchanged.
    if ($CandidatePackage) {
        $CandidatePackage = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($CandidatePackage)
        $wrapper = Join-Path $PSScriptRoot 'compatibility\Enter-KingmakerCompatibilityProfile.ps1'
        $deployScript = Join-Path $PSScriptRoot 'Deploy-Local.ps1'
        function Invoke-Deploy([string]$Entry, [string]$Game, [string]$Row) {
            $common = @('-PackagePath', $CandidatePackage, '-RunId', 'loader-row-whatif', '-KingmakerInstallDir', $Game, '-LoaderId', $Row, '-WhatIf')
            $argv = if ($Entry -eq 'deploy-local') { @('-File', $deployScript, '-CompatibilityProfileId', 'native-only') + $common } else { @('-File', $wrapper, '-ProfileId', 'native-only') + $common }
            $ErrorActionPreference = 'Continue'
            $o = (& powershell.exe -NoProfile -ExecutionPolicy Bypass @argv 2>&1 | ForEach-Object { "$_" }) -join ' '
            return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($o -replace '\s+', ' ') }
        }
        function New-RowGame([string]$Name, [string]$LoaderFolder) {
            $g = Join-Path $temp ('deploy game ' + $Name)
            New-Item -ItemType Directory -Path (Join-Path $g 'Kingmaker_Data\Managed\UnityModManager'), (Join-Path $g 'Mods') -Force | Out-Null
            Set-Content -LiteralPath (Join-Path $g 'Kingmaker.exe') -Value 'fixture' -Encoding Ascii
            foreach ($file in @('UnityModManager.dll', '0Harmony12.dll', '0Harmony.dll')) { Copy-Item -LiteralPath (Join-Path $LoaderFolder $file) -Destination (Join-Path $g 'Kingmaker_Data\Managed\UnityModManager') }
            return $g
        }
        $games = @()
        foreach ($id in $rows.Keys) {
            $g = New-RowGame $id $folders[$id]; $games += $g
            foreach ($entry in @('deploy-local', 'compatibility-wrapper')) {
                $m = Invoke-Deploy $entry $g $id
                $cleared = $m.Output -notmatch 'Installed loader does not match'
                $preflight = $m.ExitCode -eq 0 -and $m.Output -match 'Deployment preflight PASS'
                $hostGuard = $m.ExitCode -ne 0 -and $m.Output -match 'Unresolved runtime transaction (exists|[\w.-]+: its administrative closure)|Pathfinder: Kingmaker is running'
                $guardText = if ($hostGuard) { [regex]::Match($m.Output, '(Unresolved runtime transaction (?:exists|[\w.-]+: its administrative closure)[^.]*|Pathfinder: Kingmaker is running \(PID\(s\): [0-9, ]+\))').Value } else { '' }
                Add-Case "$entry-whatif-row-$id-clears-loader-check" ($cleared -and ($preflight -or $hostGuard)) $(if ($preflight) { 'Deployment preflight PASS' } else { "loader check cleared; independent host guard afterwards: $guardText (exit $($m.ExitCode))" })
            }
        }
        $crossed = New-RowGame 'crossed 0.31.1 files' $folders['0.31.1']; $games += $crossed
        foreach ($entry in @('deploy-local', 'compatibility-wrapper')) {
            $m = Invoke-Deploy $entry $crossed '0.32.4'
            Add-Case "$entry-whatif-crossed-row-refused" ($m.ExitCode -ne 0 -and $m.Output -match 'Installed loader does not match loader row 0\.32\.4: unityModManager expected=0\.32\.4\.0') ("exit $($m.ExitCode); " + [regex]::Match($m.Output, 'Installed loader does not match[^;]*').Value)
        }
        $untouched = @($games | Where-Object { @(Get-ChildItem -LiteralPath (Join-Path $_ 'Mods') -Force).Count -ne 0 }).Count -eq 0
        Add-Case 'deploy-row-fixtures-unchanged' $untouched 'every private game Mods folder is still empty (WhatIf staged nothing)'
    }

    $failed = @($cases | Where-Object { -not $_.passed })
    $summary = [ordered]@{ schema = 'kbp.runtime-loader-identity-tests.v2'; rows = @($rows.Keys); passed = $cases.Count - $failed.Count; total = $cases.Count; cases = @($cases) }
    if ($ReportPath) { $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ReportPath -Encoding UTF8 }
    Write-Host ("RESULT {0}/{1} runtime loader identity checks passed" -f $summary.passed, $summary.total)
    if ($failed.Count -gt 0) { throw "$($failed.Count) runtime loader identity check(s) failed." }
}
finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
