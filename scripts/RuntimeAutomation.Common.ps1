Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot 'RuntimeHarness.Common.ps1')
. (Join-Path $PSScriptRoot 'HeroismQualificationEvidence.Common.ps1')
. (Join-Path $PSScriptRoot 'HeroismFixturePreparation.Common.ps1')

function Read-KbpBuildManifest([string]$PackagePath) {
    $manifestPath = $PackagePath + '.build-local.json'
    $manifest = Read-KbpJson $manifestPath
    $root = Get-KbpRepositoryRoot
    $head = (& git -C $root rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Unable to read Git HEAD.' }
    if ($manifest.schemaVersion -ne 1 -or
        $manifest.generator -cne 'scripts/Build-Local.ps1' -or
        $manifest.version -cne (Get-KbpVersion) -or
        $manifest.commit -cne $head -or
        $manifest.packagePath -cne $PackagePath -or
        $manifest.packageSha256 -cne (Get-KbpSha256 $PackagePath) -or
        $manifest.validated -ne $true) {
        throw 'Build-local manifest does not match the exact package and clean HEAD.'
    }
    Assert-KbpFrozenBuildReceipt $manifest $PackagePath
    return $manifest
}

# A receipt is reusable for runtime qualification only when it names a clean producing source, the current build
# inputs (including MSBuild-resolved local references), and the package/DLL it was made from. The package is
# revalidated from one private snapshot before anything is staged, and every recorded identity must agree with it.
function Assert-KbpFrozenBuildReceipt($Manifest, [string]$PackagePath) {
    $names = @($Manifest.PSObject.Properties.Name)
    foreach ($field in @('commit', 'buildInputsSha256', 'packageSha256', 'dllSha256', 'embeddedCommit')) {
        if ($names -notcontains $field -or -not ($Manifest.$field -is [string])) { throw "Build receipt has no string $field; rebuild with Build-Local.ps1." }
    }
    if ([string]$Manifest.commit -cnotmatch '^[0-9a-f]{40}$' -or [string]$Manifest.embeddedCommit -cnotmatch '^[0-9a-f]{40}$' -or
        (@('buildInputsSha256', 'packageSha256', 'dllSha256') | Where-Object { [string]$Manifest.$_ -cnotmatch '^[0-9a-f]{64}$' })) {
        throw 'Build receipt digests or revisions are malformed; rebuild with Build-Local.ps1.'
    }
    if ($names -notcontains 'assemblyMvid' -or -not ($Manifest.assemblyMvid -is [string]) -or [string]$Manifest.assemblyMvid -cnotmatch '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$') {
        throw 'Build receipt MVID is malformed; rebuild with Build-Local.ps1.'
    }
    if ($names -notcontains 'sourceDirty' -or -not ($Manifest.sourceDirty -is [bool])) { throw 'Build receipt has no boolean sourceDirty; rebuild with Build-Local.ps1.' }
    if ($Manifest.sourceDirty) { throw 'Build receipt is from a dirty development build; only a clean build is eligible for frozen reuse.' }
    $current = @(Get-KbpCompilerInputs 'Release' ([string]$Manifest.commit))
    $recorded = @($Manifest.compilerInputs)
    if ($recorded.Count -ne $current.Count) { throw 'Build inputs changed since this package was built: the receipt compiler inputs differ from the inputs MSBuild resolves now (entry count); rebuild with Build-Local.ps1.' }
    for ($i = 0; $i -lt $current.Count; $i++) {
        foreach ($field in @('kind', 'name', 'sha256')) {
            if (-not ($recorded[$i].$field -is [string]) -or [string]$recorded[$i].$field -cne [string]$current[$i].$field) {
                throw "Build inputs changed since this package was built: the receipt compiler inputs differ from the inputs MSBuild resolves now (entry $i $field); rebuild with Build-Local.ps1."
            }
        }
    }
    if ([string]$Manifest.buildInputsSha256 -cne (Get-KbpBuildInputFingerprint 'Release' $current)) {
        throw 'Build inputs changed since this package was built (source, project, pins, wrappers or resolved local references); rebuild with Build-Local.ps1.'
    }
    $report = Join-Path ([IO.Path]::GetTempPath()) ('kbp-receipt-validation-' + [Guid]::NewGuid().ToString('N') + '.json')
    try {
        & (Join-Path $PSScriptRoot 'validate-package.ps1') -PackagePath $PackagePath -ReportPath $report | Out-Null
        $validated = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
    }
    finally { Remove-Item -LiteralPath $report -Force -ErrorAction SilentlyContinue }
    $mismatches = @()
    if ([string]$validated.package_sha256 -cne [string]$Manifest.packageSha256) { $mismatches += 'package SHA-256' }
    if ([string]$validated.dll_sha256 -cne [string]$Manifest.dllSha256) { $mismatches += 'DLL SHA-256' }
    if ([string]$validated.dll_mvid -cne [string]$Manifest.assemblyMvid) { $mismatches += 'MVID' }
    if ([string]$validated.embedded_commit -cne [string]$Manifest.embeddedCommit -or [string]$Manifest.embeddedCommit -cne [string]$Manifest.commit) { $mismatches += 'embedded source revision' }
    if ($mismatches.Count -ne 0) { throw "Build receipt does not match the validated package: $($mismatches -join ', ')." }
}

function Get-KbpTimestampedLogLines([string]$Path, [DateTime]$NotBefore) {
    $records = @()
    foreach ($line in @(Get-Content -LiteralPath $Path -ErrorAction Stop)) {
        if ($line -match '^\[(?<timestamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})\] (?<message>.*)$') {
            $timestamp = [DateTime]::ParseExact(
                $Matches.timestamp, 'yyyy-MM-dd HH:mm:ss',
                [Globalization.CultureInfo]::InvariantCulture,
                [Globalization.DateTimeStyles]::AssumeLocal)
            if ($timestamp -ge $NotBefore) {
                $records += [pscustomobject]@{
                    timestamp = $timestamp
                    message = [string]$Matches.message
                }
            }
        }
    }
    return @($records)
}

# The Steam-session log judgement, pure over log lines so its rules can be
# regression-tested with fixtures (see Test-RuntimeLauncherFileWhatIf.ps1).
# Steam writes App 640820 cloud lines only at GAME lifecycle events, so a
# freshly started Steam session with no game yet legitimately has none:
# in that state the durable offline/sync-disabled condition is proven by
# the LAST recorded 640820 line being the terminal offline failure that
# follows AutoCloud complete (or its final cache write). Mid-session, the
# full post-start evidence is required exactly as before.
function Test-KbpSteamSessionLogState {
    param(
        [Parameter(Mandatory = $true)]$ConnectionLines,
        [Parameter(Mandatory = $true)]$CloudLinesApp,
        [Parameter(Mandatory = $true)][DateTime]$SteamStartTime,
        [Parameter(Mandatory = $true)]$PriorCloudLinesApp)
    $lastLoggedOn = @($ConnectionLines | Where-Object message -match '\[(Logged On|Logging On|Connected),' |
        Sort-Object timestamp | Select-Object -Last 1)
    $lastLoggedOff = @($ConnectionLines | Where-Object message -match '\[(Logged Off|Logging Off),' |
        Sort-Object timestamp | Select-Object -Last 1)
    if ($ConnectionLines.Count -eq 0) {
        return [pscustomobject]@{ problems = @('no connection lines this Steam session') }
    }
    if ($lastLoggedOff.Count -ne 1 -or
        ($lastLoggedOn.Count -eq 1 -and $lastLoggedOff[0].timestamp -lt $lastLoggedOn[0].timestamp)) {
        return [pscustomobject]@{ problems = @('Steam Offline Mode is not proven for the current session') }
    }
    if ($CloudLinesApp.Count -eq 0) {
        if ($PriorCloudLinesApp.Count -eq 0) {
            return [pscustomobject]@{ problems = @('no App 640820 cloud evidence exists at all') }
        }
        $last = $PriorCloudLinesApp[-1].message
        if ($last -notmatch 'Failed sync.*offlineMode=true|YldWriteCacheDirectoryToFile') {
            return [pscustomobject]@{ problems = @('fresh Steam session without terminal App 640820 cloud state') }
        }
        return [pscustomobject]@{
            problems = @()
            loggedOffAt = $lastLoggedOff[0].timestamp
            offlineCloudAt = $PriorCloudLinesApp[-1].timestamp
        }
    }
    $offlineCloud = @($CloudLinesApp | Where-Object message -match 'Sync Disabled.*offlineMode=true|offlineMode=true' |
        Sort-Object timestamp | Select-Object -Last 1)
    $successfulTransfer = @($CloudLinesApp | Where-Object message -match '(Download|Upload) OK|Success\.' |
        Sort-Object timestamp | Select-Object -Last 1)
    if ($offlineCloud.Count -ne 1 -or
        ($successfulTransfer.Count -eq 1 -and $offlineCloud[0].timestamp -le $successfulTransfer[0].timestamp)) {
        return [pscustomobject]@{ problems = @('Steam Cloud disabled/offline state is not proven after the latest App 640820 transfer') }
    }
    return [pscustomobject]@{
        problems = @()
        loggedOffAt = $lastLoggedOff[0].timestamp
        offlineCloudAt = $offlineCloud[0].timestamp
    }
}

function Assert-KbpSteamSafety {
    param([string]$SteamPath = 'C:\Program Files (x86)\Steam\steam.exe')
    if (-not (Test-Path -LiteralPath $SteamPath -PathType Leaf)) { throw 'The exact Steam executable is missing.' }
    Assert-KbpNotRunning
    $installers = @(Get-Process -Name UnityModManager -ErrorAction SilentlyContinue)
    if ($installers.Count -ne 0) { throw 'Unity Mod Manager installer is running; runtime launch is ambiguous.' }
    $steamProcesses = @(Get-Process -Name steam -ErrorAction SilentlyContinue)
    if ($steamProcesses.Count -ne 1) { throw 'Exactly one already-running Steam client is required.' }
    $steam = $steamProcesses[0]
    if (-not $steam.Path.Equals((Resolve-Path -LiteralPath $SteamPath).Path, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Running Steam executable path is unexpected.'
    }

    $steamRoot = Split-Path -Parent $SteamPath
    $connectionLog = Join-Path $steamRoot 'logs\connection_log.txt'
    $cloudLog = Join-Path $steamRoot 'logs\cloud_log.txt'
    $connection = @(Get-KbpTimestampedLogLines $connectionLog $steam.StartTime)
    $cloud = @(Get-KbpTimestampedLogLines $cloudLog $steam.StartTime |
        Where-object message -match '^\[AppID 640820\]')
    $priorCloud = @(Get-KbpTimestampedLogLines $cloudLog ([DateTime]::MinValue) |
        Where-Object message -match '^\[AppID 640820\]')
    $steamState = Test-KbpSteamSessionLogState -ConnectionLines $connection -CloudLinesApp $cloud `
        -SteamStartTime $steam.StartTime -PriorCloudLinesApp $priorCloud
    if (@($steamState.problems).Count -ne 0) {
        throw ('Current Steam-session safety logs are incomplete. ' + ($steamState.problems -join '; '))
    }

    $appManifest = Join-Path $steamRoot 'steamapps\appmanifest_640820.acf'
    $manifestText = Get-Content -LiteralPath $appManifest -Raw
    if ($manifestText -notmatch '"StateFlags"\s+"4"' -or
        $manifestText -notmatch '"buildid"\s+"6757524"') {
        throw 'Kingmaker Steam app state is not the qualified fully-installed build.'
    }
    return [ordered]@{
        steamProcessId = $steam.Id
        steamStartedAtUtc = $steam.StartTime.ToUniversalTime().ToString('o')
        loggedOffAtUtc = $steamState.loggedOffAt.ToUniversalTime().ToString('o')
        offlineCloudAtUtc = $steamState.offlineCloudAt.ToUniversalTime().ToString('o')
        cloudPolicy = 'Sync Disabled; offlineMode=true'
        appManifestSha256 = Get-KbpSha256 $appManifest
    }
}

function New-KbpRuntimeRequest {
    param(
        [string]$RunId, [string]$EvidenceDirectory, $BuildManifest,
        [int]$TimeoutSeconds, [bool]$ExitAfterCompletion,
        [ValidateSet('native-only', 'call-of-the-wild', 'human-reproduction', 'full-user', 'advanced-gunslinger-0136')][string]$ProfileId = 'native-only',
        [object[]]$ExpectedOptionalMods = @(), [string[]]$ExpectedBlueprintGuids = @(),
        [hashtable]$Parameters = @{}, $ExpectedLoader,
        [ValidateSet('mod-load-smoke', 'native-buff-catalog', 'ui-root-smoke', 'live-ui-bootstrap', 'ui-native-contract-probe', 'final-no-save-core', 'performance-probe', 'launch-render-diagnostic', 'menu-input-diagnostic', 'live-workspace-qual', 'live-workspace-reload', 'live-workspace-import', 'live-workspace-manual', 'live-cast-probe-select', 'live-cast-probe', 'live-advanced-inspect', 'live-cast-qual-select', 'live-cast-qual', 'live-classic-select', 'live-classic-cast', 'live-workspace-physical', 'live-workspace-removal', 'live-workspace-party', 'live-workspace-native-ui', 'live-heroism-fixture-prepare')][string]$Scenario = 'mod-load-smoke')
    # This ValidateSet must equal the launcher's -Scenario set exactly
    # (Test-RuntimeHarness builds a request for every launcher scenario).
    return [ordered]@{
        schemaVersion = 1
        enabled = $true
        runId = $RunId
        scenario = $Scenario
        profileId = $ProfileId
        expectedModVersion = [string]$BuildManifest.version
        expectedCommit = [string]$BuildManifest.commit
        evidenceDirectory = $EvidenceDirectory
        expectedPackageSha256 = [string]$BuildManifest.packageSha256
        expectedDllSha256 = [string]$BuildManifest.dllSha256
        timeoutSeconds = $TimeoutSeconds
        exitAfterCompletion = $ExitAfterCompletion
        expectedOptionalMods = @($ExpectedOptionalMods)
        expectedBlueprintGuids = @($ExpectedBlueprintGuids)
        parameters = $Parameters
        expectedLoader = if ($null -eq $ExpectedLoader) { $null } else { [ordered]@{
            loaderId = [string]$ExpectedLoader.loaderId
            unityModManager = [ordered]@{ version = [string]$ExpectedLoader.unityModManager.version; sha256 = [string]$ExpectedLoader.unityModManager.sha256 }
            harmony12 = [ordered]@{ version = [string]$ExpectedLoader.harmony12.version; sha256 = [string]$ExpectedLoader.harmony12.sha256 }
            harmony2 = [ordered]@{ version = [string]$ExpectedLoader.harmony2.version; sha256 = [string]$ExpectedLoader.harmony2.sha256 } } }
    }
}

function Get-KbpDisposableSavePair {
    # -Family selects the sealed pair: Automation (default, unchanged) or the
    # separately approved Advanced copy. -SaveRoot exists for isolated tests;
    # production always uses the exact Kingmaker save root.
    param(
        [ValidateSet('Automation', 'Advanced')][string]$Family = 'Automation',
        [string]$SaveRoot
    )
    $prefix = if ($Family -ceq 'Advanced') { 'KBP_ADVANCED' } else { 'KBP_AUTOMATION' }
    $baselineLabel = $prefix + '_BASELINE'
    $workingLabel = $prefix + '_WORKING'
    $saveRoot = if ([string]::IsNullOrWhiteSpace($SaveRoot)) {
        Join-Path $env:USERPROFILE 'AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\Saved Games'
    } else { $SaveRoot }
    if (-not (Test-Path -LiteralPath $saveRoot -PathType Container)) {
        throw 'The exact Kingmaker save root is unavailable.'
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $matches = @()
    foreach ($file in @(Get-ChildItem -LiteralPath $saveRoot -Filter '*.zks' -File)) {
        $archive = $null
        $reader = $null
        try {
            $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
            $entry = $archive.GetEntry('header.json')
            if ($null -eq $entry) { continue }
            $reader = [IO.StreamReader]::new($entry.Open())
            $header = ($reader.ReadToEnd() | ConvertFrom-Json)
            if ($header.Name -cin @($baselineLabel, $workingLabel)) {
                $matches += [pscustomobject]@{
                    name = [string]$header.Name; fileName = $file.Name; path = $file.FullName
                    sha256 = Get-KbpSha256 $file.FullName; gameName = [string]$header.GameName
                    gameId = [string]$header.GameId; area = [string]$header.Area
                    length = $file.Length
                }
            }
        }
        catch [IO.InvalidDataException] {
            if ($file.Name -like ('*' + $prefix + '_*')) {
                throw "Authorized disposable save archive is unreadable: $($file.Name)"
            }
            continue
        }
        finally {
            if ($null -ne $reader) { $reader.Dispose() }
            if ($null -ne $archive) { $archive.Dispose() }
        }
    }
    $baseline = @($matches | Where-Object name -ceq $baselineLabel)
    $working = @($matches | Where-Object name -ceq $workingLabel)
    if ($baseline.Count -ne 1 -or $working.Count -ne 1) {
        throw "Disposable save ambiguity: baseline=$($baseline.Count); working=$($working.Count)."
    }
    if ($baseline[0].fileName -cnotmatch ('^Manual_[0-9]+_' + $baselineLabel + '\.zks$') -or
        $working[0].fileName -cnotmatch ('^Manual_[0-9]+_' + $workingLabel + '\.zks$') -or
        $baseline[0].path -ceq $working[0].path -or
        $baseline[0].gameId -cne $working[0].gameId -or
        $baseline[0].gameName -cne $working[0].gameName -or
        $baseline[0].area -cne $working[0].area) {
        throw 'Disposable save pair descriptors are not exact, distinct, and campaign-correlated.'
    }
    return [pscustomobject]@{ family = $Family; baseline = $baseline[0]; working = $working[0] }
}

# Protected-save comparison (advanced-copy safeguard): every save-folder
# file by name, length and SHA-256.
function Get-KbpSaveFolderSnapshot {
    param([Parameter(Mandatory = $true)][string]$SaveRoot)
    if (-not (Test-Path -LiteralPath $SaveRoot -PathType Container)) { throw "Save root is unavailable: $SaveRoot" }
    $snapshot = New-KbpNameMap
    foreach ($file in @(Get-ChildItem -LiteralPath $SaveRoot -File -Force -ErrorAction Stop | Sort-Object Name)) {
        $snapshot[$file.Name] = [pscustomobject]@{ length = $file.Length; sha256 = Get-KbpSha256 $file.FullName }
    }
    return $snapshot
}

# Returns every violation: a new file (e.g. an autosave or cloud sync), a
# removed file, or a changed file other than the explicitly allowed ones
# (the WORKING copy of the run). An empty result means protected saves are
# byte-identical.
function Compare-KbpSaveFolderSnapshot {
    param(
        [Parameter(Mandatory = $true)]$Before,
        [Parameter(Mandatory = $true)]$After,
        [string[]]$AllowedChangedFileNames = @()
    )
    $violations = New-Object System.Collections.Generic.List[string]
    # psbase: a file called Keys would otherwise answer for the names.
    foreach ($name in @($After.psbase.Keys)) {
        if (-not $Before.Contains($name)) { $violations.Add("new:$name"); continue }
        if ($Before[$name].sha256 -cne $After[$name].sha256 -and
            @($AllowedChangedFileNames | Where-Object { Test-KbpSameText $_ $name }).Count -eq 0) { $violations.Add("changed:$name") }
    }
    foreach ($name in @($Before.psbase.Keys)) {
        if (-not $After.Contains($name)) { $violations.Add("removed:$name") }
    }
    return ,$violations.ToArray()
}

# Final review C1/C2: a run's protected-save baseline is kept beside its
# transaction, not only in the launcher's memory, so a comparison the
# launcher could not make (the game outlived it, or it was stopped) is
# finished by Restore-Local.ps1 -RunId; until then the transaction counts as
# unresolved. A blocking violation is recorded where every later run sees it
# and blocks them until the owner has reviewed and acknowledged it.
function Save-KbpProtectedSaveBaseline {
    param(
        [Parameter(Mandatory = $true)][string]$TransactionDirectory,
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$Scenario,
        [Parameter(Mandatory = $true)][string]$FixtureFamily,
        [Parameter(Mandatory = $true)][string]$WorkingFileName,
        [Parameter(Mandatory = $true)][string]$SaveRoot,
        [Parameter(Mandatory = $true)]$Snapshot)
    $files = @(foreach ($name in @($Snapshot.psbase.Keys)) {
        [ordered]@{ name = [string]$name; length = [long]$Snapshot[$name].length; sha256 = [string]$Snapshot[$name].sha256 }
    })
    $path = Join-Path $TransactionDirectory 'protected-saves-before.json'
    Write-KbpJsonAtomic $path ([ordered]@{
        schemaVersion = 1; runId = $RunId; scenario = $Scenario; fixtureFamily = $FixtureFamily
        workingFileName = $WorkingFileName; saveRoot = $SaveRoot; compared = $false; blocking = @()
        files = $files
    })
    return $path
}

# Compares the saves now with the run's baseline under the run's policy,
# writes the run's protected-saves.json and, for a blocking violation, the
# run's violation record under the state root.
function Invoke-KbpProtectedSaveComparison {
    param(
        [Parameter(Mandatory = $true)]$Before,
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$Scenario,
        [Parameter(Mandatory = $true)][string]$FixtureFamily,
        [Parameter(Mandatory = $true)][string]$WorkingFileName,
        [Parameter(Mandatory = $true)][string]$SaveRoot,
        [Parameter(Mandatory = $true)][string]$EvidenceDirectory,
        [string]$StateRoot = $script:KbpRuntimeStateRoot)
    $savePolicy = Get-KbpProtectedSavePolicy -Scenario $Scenario -FixtureFamily $FixtureFamily `
        -WorkingFileName $WorkingFileName
    $allowedChanged = @($savePolicy.allowedChanged)
    $violations = Compare-KbpSaveFolderSnapshot -Before $Before `
        -After (Get-KbpSaveFolderSnapshot -SaveRoot $SaveRoot) -AllowedChangedFileNames $allowedChanged
    # A casting qualification writes no save at all (review P3-9): even the
    # WORKING save and new autosaves count against it.
    $blocking = @($violations | Where-Object { $_ -notlike 'new:*' -or $savePolicy.newFilesBlocking })
    if (Test-Path -LiteralPath $EvidenceDirectory -PathType Container) {
        Write-KbpJsonAtomic (Join-Path $EvidenceDirectory 'protected-saves.json') ([ordered]@{
            schemaVersion = 1; runId = $RunId; fixtureFamily = $FixtureFamily
            allowedChanged = @($allowedChanged)
            violations = @($violations); blocking = @($blocking)
        })
    }
    if ($blocking.Count -ne 0) {
        $folder = Join-Path $StateRoot 'protected-save-violations'
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        $record = Join-Path $folder ($RunId + '.json')
        if (-not (Test-Path -LiteralPath $record)) {
            Write-KbpJsonAtomic $record ([ordered]@{
                schemaVersion = 1; runId = $RunId; scenario = $Scenario; fixtureFamily = $FixtureFamily
                blocking = @($blocking); evidenceDirectory = $EvidenceDirectory
                recordedAtUtc = [DateTime]::UtcNow.ToString('o')
            })
        }
    }
    return [pscustomobject]@{ violations = @($violations); blocking = @($blocking) }
}

# The game's registry first, then the physical display, as the launcher's own
# cleanup and Restore-Local.ps1 both do it. Nothing is changed unless every
# record of the run passes.
function Restore-KbpRunSettings {
    param([Parameter(Mandatory = $true)][string]$RunId,
        [string]$StateRoot = $script:KbpRuntimeStateRoot, [string]$StagingRoot = $script:KbpRuntimeStagingRoot,
        [string]$BackupRoot = $script:KbpRuntimeBackupRoot, [string]$KingmakerInstallDir = (Get-KbpGamePath),
        [string]$RegistryKeyPath = $script:KbpGameRegistryKey, [string]$EvidenceRoot = $script:KbpRuntimeEvidenceRoot)
    $records = Assert-KbpRecoveryRecords @PSBoundParameters
    # Without a lock they can still be this run's to put back (its Mods may be
    # back already); while another holds it, the settings may be that one's.
    if ($records.registryPath -and -not (Read-KbpRegistrySnapshotFile $records.registryPath).restored -and
        (Test-Path -LiteralPath $records.paths.lockPath) -and -not (Test-KbpRunLockHeld -State $records.state -RunId $RunId)) {
        throw "The deployment lock is not that of run $RunId; the game settings are not put back while it stands."
    }
    $values = if ($records.registryPath) {
        @(Restore-KbpRegistrySnapshotFile -Path $records.registryPath -RunId $RunId -KeyPath $RegistryKeyPath)
    } else { @() }
    $physical = if ($records.physicalPath) {
        Confirm-KbpPhysicalDisplaySnapshotFile -Path $records.physicalPath -CurrentSnapshot (Get-KbpSessionDisplaySnapshot) `
            -Reverify:($records.state.status -cne 'Restored')
    } else { $null }
    return [pscustomobject]@{ registry = $null -ne $records.registryPath; restoredValues = @($values); physicalDisplay = $physical }
}

function Get-KbpBaselineSaves($Baseline) {
    $saves = New-KbpNameMap
    foreach ($file in @($Baseline.files)) {
        $saves.Add([string]$file.name, [pscustomobject]@{ length = [long]$file.length; sha256 = [string]$file.sha256 })
    }
    return $saves
}

# A fixture preparation the launcher left unfinished: its working save goes
# back before the saves are compared, which would let that change pass. What
# is replaced is kept beside the evidence. A finished one stays.
function Restore-KbpPendingFixturePreparation([string]$BaselinePath, [string]$RunId, [string]$EvidenceDirectory, [string]$StateRoot) {
    $recordPath = Join-Path $EvidenceDirectory 'heroism-preparation-transaction.json'
    if (-not (Test-Path -LiteralPath $recordPath -PathType Leaf)) { return }
    $baseline = Get-KbpProtectedSaveBaseline $BaselinePath $RunId
    if ($null -eq $baseline) { throw "The protected-save baseline of run $RunId cannot be read: $BaselinePath" }
    # Whoever asks next refuses a flag that is no yes or no; until then nothing is put back.
    if ($baseline.compared -isnot [bool]) { throw "The protected-save baseline does not say whether it was compared: $BaselinePath" }
    if ($baseline.compared -or [string]$baseline.scenario -cne 'live-heroism-fixture-prepare') { return }
    $record = Read-KbpJson $recordPath
    foreach ($name in @('schemaVersion', 'runId', 'status')) {
        if ($record -isnot [Management.Automation.PSCustomObject] -or $null -eq $record.PSObject.Properties[$name]) { throw "The fixture preparation record is invalid: $recordPath" }
    }
    if ($record.schemaVersion -isnot [int] -or $record.schemaVersion -ne 1 -or $record.runId -isnot [string] -or $record.status -isnot [string] -or
        -not (Test-KbpSameText $record.runId $RunId)) { throw "The fixture preparation record does not belong to run ${RunId}: $recordPath" }
    if ((Test-KbpSameText $record.status 'RolledBack') -or (Test-KbpSameText $record.status 'Prepared')) { return }
    # The hash of the finished save is written together with that status.
    if (-not (Test-KbpSameText $record.status 'BackedUp') -or $null -ne $record.PSObject.Properties['preparedSha256']) { throw "The fixture preparation has an unknown state: $recordPath" }
    # Only the game's own save folder, or that of a harness test, and nothing beyond a link.
    $name = $baseline.workingFileName; $folder = $baseline.saveRoot
    if ($name -isnot [string] -or $name -cnotmatch '\AManual_[0-9]+_KBP_AUTOMATION_WORKING\.zks\z' -or $folder -isnot [string]) {
        throw "The protected-save baseline of run $RunId does not name its working save."
    }
    $allowed = if (Test-KbpSamePath $StateRoot $script:KbpRuntimeStateRoot) {
        [string]::Equals($folder.TrimEnd('\'), (Join-Path $env:USERPROFILE 'AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\Saved Games'), [StringComparison]::OrdinalIgnoreCase)
    } else { [IO.Path]::IsPathRooted($folder) -and (Test-KbpHarnessTestPath $folder) }
    if (-not $allowed -or (Find-KbpLinkedPath @(Join-Path $folder $name))) { throw "The working save of run $RunId is not in the save folder: $folder" }
    # What the comparison needs next, so that a save is not put back for one that cannot be made.
    if ($null -eq $baseline.PSObject.Properties['fixtureFamily'] -or $baseline.fixtureFamily -isnot [string] -or $baseline.fixtureFamily -cne 'Automation') {
        throw "The protected-save baseline of run $RunId is not that of a fixture preparation."
    }
    $before = Get-KbpBaselineSaves $baseline
    if (-not $before.Contains($name)) { throw "The protected-save baseline of run $RunId does not list its working save." }
    Restore-KbpHeroismWorkingBackup -WorkingPath (Join-Path $folder $name) -EvidenceDirectory $EvidenceDirectory `
        -ExpectedSha256 $before[$name].sha256 -RunId $RunId -BeforeSnapshot $before
}

# Finishes a run's pending comparison from its kept baseline (once: an
# already compared baseline returns its recorded result). Kingmaker must
# not run.
function Complete-KbpProtectedSaveComparison {
    param(
        [Parameter(Mandatory = $true)][string]$BaselinePath,
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$EvidenceDirectory,
        [string]$StateRoot = $script:KbpRuntimeStateRoot,
        [int[]]$KnownProcessIds)
    $baseline = Get-KbpProtectedSaveBaseline $BaselinePath $RunId
    if ($null -eq $baseline) { throw "The protected-save baseline of run $RunId cannot be read: $BaselinePath" }
    if ($baseline.compared -isnot [bool]) {
        throw "The protected-save baseline does not say whether it was compared: $BaselinePath (Restore-Local.ps1 -CloseUnverifiableComparison records it for the owner's review)."
    }
    if ($baseline.compared) {
        return [pscustomobject]@{ violations = @(); blocking = @($baseline.blocking) }
    }
    if ($PSBoundParameters.ContainsKey('KnownProcessIds')) {
        Assert-KbpNotRunning -KnownProcessIds $KnownProcessIds
    } else { Assert-KbpNotRunning }
    $comparison = Invoke-KbpProtectedSaveComparison -Before (Get-KbpBaselineSaves $baseline) -RunId $RunId `
        -Scenario ([string]$baseline.scenario) -FixtureFamily ([string]$baseline.fixtureFamily) `
        -WorkingFileName ([string]$baseline.workingFileName) -SaveRoot ([string]$baseline.saveRoot) `
        -EvidenceDirectory $EvidenceDirectory -StateRoot $StateRoot
    $baseline.compared = $true
    $baseline.blocking = @($comparison.blocking)
    $baseline | Add-Member -NotePropertyName comparedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    Write-KbpJsonAtomic $BaselinePath $baseline
    return $comparison
}

# Focused re-review: what the launcher does with the Mods folder at the end
# of a run, as one tested rule: nothing without a transaction; blocked while
# the game runs; withheld while a kept protected-save comparison is
# unfinished (the lock stays until Restore-Local.ps1 -RunId compares);
# otherwise restored.
function Get-KbpRestorationDecision {
    param([bool]$TransactionEntered, [bool]$KingmakerRunning, [bool]$BaselineKept, [bool]$SavesCompared)
    if (-not $TransactionEntered) { return 'none' }
    if ($KingmakerRunning) { return 'blocked-running' }
    if ($BaselineKept -and -not $SavesCompared) { return 'withheld-pending' }
    return 'restore'
}

# Whether the run still holds its deployment lock (its own run and token).
function Test-KbpRunLockHeld {
    param([Parameter(Mandatory = $true)]$State, [Parameter(Mandatory = $true)][string]$RunId)
    try {
        Assert-KbpOwnedLock ([string]$State.lockPath) $RunId ([string]$State.token)
        return $true
    }
    catch { return $false }
}

# Re-review (harness): a pending comparison whose run's lock was already
# released can no longer be attributed to that run (another operation may
# have changed the saves since). It is closed as unverifiable: recorded as a
# blocking violation for the owner's review, never compared.
function Close-KbpUnverifiableProtectedSaveComparison {
    param(
        [Parameter(Mandatory = $true)][string]$BaselinePath,
        [Parameter(Mandatory = $true)][string]$Reason,
        [Parameter(Mandatory = $true)][string]$EvidenceDirectory,
        [string]$StateRoot = $script:KbpRuntimeStateRoot,
        # Whose baseline it is, and why the comparison could not be made.
        [Parameter(Mandatory = $true)][string]$RunId,
        [string]$Detail)
    $baseline = Get-KbpProtectedSaveBaseline $BaselinePath $RunId
    if ($null -eq $baseline) {
        # The unreadable baseline is copied aside first and replaced by the
        # closed one last, so an interruption leaves it pending (targeted
        # review).
        $kept = Join-Path (Split-Path -Parent $BaselinePath) ('protected-saves-before.unreadable-' +
            [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '.json')
        Copy-Item -LiteralPath $BaselinePath -Destination $kept
        $baseline = [pscustomobject]@{
            schemaVersion = 1; runId = $RunId; scenario = 'unknown'; fixtureFamily = 'unknown'
            workingFileName = ''; saveRoot = ''; compared = $false; blocking = @(); files = @()
        }
        $Reason = 'baseline-unreadable'
    }
    if (Test-KbpTrue $baseline.compared) { return @($baseline.blocking) }
    $blocking = @('unverifiable:' + $Reason)
    $folder = Join-Path $StateRoot 'protected-save-violations'
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    $record = Join-Path $folder ($RunId + '.json')
    if (-not (Test-Path -LiteralPath $record)) {
        Write-KbpJsonAtomic $record ([ordered]@{
            schemaVersion = 1; runId = $RunId; scenario = [string]$baseline.scenario
            fixtureFamily = [string]$baseline.fixtureFamily; blocking = $blocking
            detail = if ([string]::IsNullOrWhiteSpace($Detail)) { $null } else { $Detail }
            evidenceDirectory = $EvidenceDirectory; recordedAtUtc = [DateTime]::UtcNow.ToString('o')
        })
    }
    $baseline.compared = $true
    $baseline.blocking = $blocking
    $baseline | Add-Member -NotePropertyName comparedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    Write-KbpJsonAtomic $BaselinePath $baseline
    return $blocking
}

function Wait-KbpNewKingmakerProcess {
    param([int[]]$PreexistingIds, [int]$TimeoutSeconds)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        $candidates = @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue |
            Where-Object { $PreexistingIds -notcontains $_.Id } | Sort-Object StartTime)
        if ($candidates.Count -eq 1) { return $candidates[0] }
        if ($candidates.Count -gt 1) { throw 'More than one new Kingmaker process appeared.' }
        Start-Sleep -Milliseconds 250
    }
    throw 'Steam did not create exactly one Kingmaker process before the launch timeout.'
}

function Assert-KbpRuntimeResult {
    # The loader row the request carried (expectedLoader) is the expected identity of every loader assembly the game
    # actually loaded and of the installed files beside them.
    param($Result, $Request, $BuildManifest)
    $ExpectedLoader = if ($Request.PSObject.Properties.Name -contains 'expectedLoader') { $Request.expectedLoader } else { $null }
    if ($null -eq $ExpectedLoader) { throw 'Runtime request carries no expected loader row.' }
    foreach ($component in @('unityModManager', 'harmony12', 'harmony2')) {
        $row = $ExpectedLoader.$component
        if ($null -eq $row -or [string]$row.version -cnotmatch '^[0-9]+([.][0-9]+){3}$' -or [string]$row.sha256 -cnotmatch '^[0-9a-f]{64}$') {
            throw "Expected loader identity is incomplete: $component"
        }
    }
    $checks = [ordered]@{
        schemaVersion = [pscustomobject]@{ expected = 1; observed = $Result.schemaVersion }
        runId = [pscustomobject]@{ expected = $Request.runId; observed = $Result.runId }
        scenario = [pscustomobject]@{ expected = $Request.scenario; observed = $Result.scenario }
        profileId = [pscustomobject]@{ expected = $Request.profileId; observed = $Result.profileId }
        loadedModId = [pscustomobject]@{ expected = 'KingmakerBuffPlanner'; observed = $Result.loadedModId }
        loadedModVersion = [pscustomobject]@{ expected = $BuildManifest.version; observed = $Result.loadedModVersion }
        commit = [pscustomobject]@{ expected = $BuildManifest.commit; observed = $Result.commit }
        packageSha256 = [pscustomobject]@{ expected = $BuildManifest.packageSha256; observed = $Result.packageSha256 }
        assemblySha256 = [pscustomobject]@{ expected = $BuildManifest.dllSha256; observed = $Result.assemblySha256 }
        gameVersion = [pscustomobject]@{ expected = '2.1.7'; observed = $Result.gameVersion }
        gameExecutableSha256 = [pscustomobject]@{ expected = '94a779c5423199fcb0470bd89884a3b3875dee2072eb1a7b1d7bc8e67accb1a1'; observed = $Result.gameExecutableSha256 }
        # The loader the game actually ran (UnityModManager, 0Harmony12 and the bound Harmony2 module) must be the
        # compatibility profile's verified identity; a result without the Harmony2 fields is not admitted.
        ummVersion = [pscustomobject]@{ expected = [string]$ExpectedLoader.unityModManager.version; observed = $Result.ummVersion }
        ummSha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.unityModManager.sha256; observed = $Result.ummSha256 }
        harmonyVersion = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony12.version; observed = $Result.harmonyVersion }
        harmonySha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony12.sha256; observed = $Result.harmonySha256 }
        harmony2Version = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony2.version; observed = $(if ($Result.PSObject.Properties.Name -contains 'harmony2Version') { $Result.harmony2Version } else { '(absent)' }) }
        harmony2Sha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony2.sha256; observed = $(if ($Result.PSObject.Properties.Name -contains 'harmony2Sha256') { $Result.harmony2Sha256 } else { '(absent)' }) }
        # The installed files beside the loaded assemblies must be the same identity (loaded-versus-installed).
        ummInstalledSha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.unityModManager.sha256; observed = $(if ($Result.PSObject.Properties.Name -contains 'ummInstalledSha256') { $Result.ummInstalledSha256 } else { '(absent)' }) }
        harmonyInstalledSha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony12.sha256; observed = $(if ($Result.PSObject.Properties.Name -contains 'harmonyInstalledSha256') { $Result.harmonyInstalledSha256 } else { '(absent)' }) }
        harmony2InstalledSha256 = [pscustomobject]@{ expected = [string]$ExpectedLoader.harmony2.sha256; observed = $(if ($Result.PSObject.Properties.Name -contains 'harmony2InstalledSha256') { $Result.harmony2InstalledSha256 } else { '(absent)' }) }
    }
    $mismatches = @()
    foreach ($name in $checks.Keys) {
        if ([string]$checks[$name].observed -cne [string]$checks[$name].expected) {
            $mismatches += @("$name expected=$($checks[$name].expected) observed=$($checks[$name].observed)")
        }
    }
    if ($mismatches.Count -ne 0) { throw "Runtime result identity/hash mismatch: $($mismatches -join '; ')" }
    if ($Result.status -notin @('PASS', 'FAIL', 'BLOCKED')) { throw 'Runtime result status is invalid.' }
    if (@($Result.assertions).Count -lt 5) { throw 'Runtime result assertion list is incomplete.' }
    if ($Result.status -ceq 'PASS' -and
        [int]$Result.optionalLoadedAssemblyCount -ne @($Request.expectedOptionalMods).Count) {
        # Failure-path results terminate before optional identity evaluation;
        # the count contract is only asserted for completed runs.
        throw 'Loaded optional assembly count does not match the requested profile.'
    }
    if ($Result.status -ceq 'PASS' -and
        [int]$Result.optionalLoadedUmmEntryCount -ne @($Request.expectedOptionalMods).Count) {
        throw 'Loaded optional UMM entry count does not match the requested profile.'
    }
    if ($Result.status -ceq 'BLOCKED') {
        if ($Request.scenario -cne 'ui-root-smoke' -or
            $Result.stage -cne 'campaign-ui-unavailable' -or
            -not ([string]$Result.exceptionSummary).Contains('Campaign UI is required')) {
            throw 'Runtime BLOCKED result does not match an authorized campaign-UI precondition.'
        }
        return
    }
    if ($Request.scenario -ceq 'live-ui-bootstrap') {
        if ($Result.PSObject.Properties.Name -contains 'uiPlannerScaling' -and
            (-not (Test-KbpPlannerScaling $Result.uiPlannerScaling) -or
                -not [bool]$Result.uiPlannerScaling.pixelPerfect -or
                -not [bool]$Result.uiLayoutPreservedTransforms)) {
            throw 'Classic planner scaling, pixel alignment or layout transform evidence is invalid.'
        }
        $screenshotPath = Join-Path $Request.evidenceDirectory 'planner-render.png'
        if (-not (Test-Path -LiteralPath $screenshotPath -PathType Leaf) -or
            [string]$Result.uiRenderScreenshotSha256 -cne (Get-KbpSha256 $screenshotPath) -or
            @($Result.uiRenderExpectedNames).Count -ne 5 -or
            @($Result.uiRenderRowScreenRectangles).Count -ne 5 -or
            @($Result.uiRenderRowEvidence).Count -ne 5 -or
            @($Result.uiRenderDetailsEvidence).Count -lt 1 -or
            [int]$Result.uiRenderBoundRowCount -lt 5 -or
            [string]::IsNullOrWhiteSpace([string]$Result.uiRenderSelectedRowName) -or
            [string]$Result.uiRenderSelectedRowName -cne [string]$Result.uiRenderDetailsTitleText -or
            [string]$Result.uiRenderCanaryEvidence -cne 'absent' -or
            -not ([string]$Result.uiRenderMaskEvidence).Contains('color=RGBA(1.000, 1.000, 1.000, 1.000)') -or
            -not ([string]$Result.uiRenderMaskEvidence).Contains('showGraphic=False')) {
            throw 'Live production screenshot/render evidence is incomplete or inconsistent.'
        }
        $presentationScreenshots = [ordered]@{
            'planner-selected-details.png' = [string]$Result.uiSelectedDetailsScreenshotSha256
            'planner-grid-overview.png' = [string]$Result.uiGridOverviewScreenshotSha256
            'planner-target-colors.png' = [string]$Result.uiTargetColorsScreenshotSha256
            'planner-settings.png' = [string]$Result.uiSettingsScreenshotSha256
            'hud-integration.png' = [string]$Result.uiHudScreenshotSha256
        }
        foreach ($name in $presentationScreenshots.Keys) {
            $path = Join-Path $Request.evidenceDirectory $name
            if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or
                [string]::IsNullOrWhiteSpace([string]$presentationScreenshots[$name]) -or
                [string]$presentationScreenshots[$name] -cne (Get-KbpSha256 $path)) {
                throw "Presentation screenshot evidence is missing or inconsistent: $name"
            }
        }
        if ([int]$Result.uiRenderAbilityIconCount + [int]$Result.uiRenderMissingIconCount -ne
                [int]$Result.uiRenderBoundRowCount -or
            [int]$Result.uiCastingModeControlCount -ne 1 -or
            [int]$Result.uiRetiredPrimaryLabelCount -ne 0 -or
            -not ([string]$Result.uiThemeResolution).Contains('parchment=') -or
            -not ([string]$Result.uiThemeResolution).Contains('font=')) {
            throw 'Live presentation icon, single-mode, filter-removal, or theme evidence is invalid.'
        }
        foreach ($rowEvidence in @($Result.uiRenderRowEvidence)) {
            if (-not ([string]$rowEvidence).Contains('rendererCull=False') -or
                -not ([string]$rowEvidence).Contains('inheritedAlpha=1') -or
                -not ([string]$rowEvidence).Contains('shader=UI/Default') -or
                -not ([string]$rowEvidence).Contains('font=Arial')) {
                throw 'A production row failed the CanvasRenderer/font/alpha/material evidence contract.'
            }
        }
        if ([string]::IsNullOrWhiteSpace([string]$Result.uiCatalogControlEvidence) -or
            -not ([string]$Result.uiCatalogControlEvidence).Contains('longSelected=1') -or
            -not ([string]$Result.uiCatalogControlEvidence).Contains('importantSelected=0') -or
            ([regex]::Matches([string]$Result.uiHudObjectEvidence,
                'nativeSkin=True')).Count -ne 4 -or
            ([regex]::Matches([string]$Result.uiHudObjectEvidence,
                'cellArt=native-composed:')).Count -ne 4 -or
            -not ([string]$Result.uiHudObjectEvidence).Contains('frame=stepped-native;encloses=True;railUnderRow=hidden') -or
            -not ([string]$Result.uiHudObjectEvidence).Contains('style=targetSprite=True') -or
            -not ([string]$Result.uiHudObjectEvidence).Contains('highlighted=') -or
            -not ([string]$Result.uiHudObjectEvidence).Contains('pressed=') -or
            [int]$Result.uiTooltipNativeTriggerCount -ne 4 -or
            -not [bool]$Result.uiTooltipUsesNativeParchmentPresentation -or
            [int]$Result.uiSetupOpenSoundCount -lt 1 -or
            [int]$Result.uiCatalogProviderCount -lt [int]$Result.uiCatalogAggregateAbilityCount -or
            [int]$Result.uiCatalogAggregateAbilityCount -lt [int]$Result.uiCatalogVisibleViewModels -or
            [int]$Result.uiDirectSelectedTargetCount -lt 1) {
            throw 'Catalog-control or native HUD evidence is incomplete.'
        }

        Add-Type -AssemblyName System.Drawing
        $bitmap = [Drawing.Bitmap]::new($screenshotPath)
        try {
            $measure = {
                param([string]$EvidenceRectangle)
                $match = [regex]::Match($EvidenceRectangle,
                    '(?:^|screen=)(?<x1>-?[0-9.]+),(?<y1>-?[0-9.]+)-(?<x2>-?[0-9.]+),(?<y2>-?[0-9.]+)')
                if (-not $match.Success) { throw "Invalid Unity screen rectangle: $EvidenceRectangle" }
                $culture = [Globalization.CultureInfo]::InvariantCulture
                $x1 = [Math]::Max(0, [int][Math]::Ceiling([double]::Parse($match.Groups['x1'].Value, $culture)) + 3)
                $x2 = [Math]::Min($bitmap.Width - 1, [int][Math]::Floor([double]::Parse($match.Groups['x2'].Value, $culture)) - 3)
                $unityY1 = [double]::Parse($match.Groups['y1'].Value, $culture)
                $unityY2 = [double]::Parse($match.Groups['y2'].Value, $culture)
                $y1 = [Math]::Max(0, $bitmap.Height - [int][Math]::Floor($unityY2) + 3)
                $y2 = [Math]::Min($bitmap.Height - 1, $bitmap.Height - [int][Math]::Ceiling($unityY1) - 3)
                if ($x2 -le $x1 -or $y2 -le $y1) { throw 'Screenshot rectangle has no measurable pixels.' }
                $colors = [Collections.Generic.HashSet[int]]::new()
                $minimum = 255
                $maximum = 0
                $samples = 0
                for ($y = $y1; $y -le $y2; $y += 2) {
                    for ($x = $x1; $x -le $x2; $x += 2) {
                        $pixel = $bitmap.GetPixel($x, $y)
                        [void]$colors.Add($pixel.ToArgb())
                        $luminance = [int][Math]::Round(0.2126 * $pixel.R + 0.7152 * $pixel.G + 0.0722 * $pixel.B)
                        $minimum = [Math]::Min($minimum, $luminance)
                        $maximum = [Math]::Max($maximum, $luminance)
                        $samples++
                    }
                }
                [pscustomobject]@{
                    rectangle = $EvidenceRectangle
                    sampleCount = $samples
                    distinctArgb = $colors.Count
                    minimumLuminance = $minimum
                    maximumLuminance = $maximum
                    luminanceRange = $maximum - $minimum
                }
            }
            $rowPixels = @($Result.uiRenderRowScreenRectangles | ForEach-Object { & $measure ([string]$_) })
            $detailsHeading = [string](@($Result.uiRenderDetailsEvidence)[0])
            $detailsPixels = & $measure $detailsHeading
            if (@($rowPixels | Where-Object { $_.distinctArgb -lt 4 -or $_.luminanceRange -lt 12 }).Count -ne 0 -or
                $detailsPixels.distinctArgb -lt 4 -or $detailsPixels.luminanceRange -lt 12) {
                throw 'Actual screenshot pixels do not show readable production row/details contrast.'
            }
            Write-KbpJsonAtomic (Join-Path $Request.evidenceDirectory 'live-row-pixel-evidence.json') ([ordered]@{
                schemaVersion = 1
                screenshotSha256 = [string]$Result.uiRenderScreenshotSha256
                expectedNames = @($Result.uiRenderExpectedNames)
                rowScreenRectangles = @($Result.uiRenderRowScreenRectangles)
                selectedRowName = [string]$Result.uiRenderSelectedRowName
                detailsTitleText = [string]$Result.uiRenderDetailsTitleText
                productionCanary = [string]$Result.uiRenderCanaryEvidence
                rowPixels = $rowPixels
                detailsTitlePixels = $detailsPixels
            })
        }
        finally { $bitmap.Dispose() }
    }
    if ($Request.scenario -in @('launch-render-diagnostic', 'menu-input-diagnostic') -and
        $Result.stage -cne 'unhandled-exception') {
        $menuFramePath = Join-Path $Request.evidenceDirectory 'menu-frame.png'
        if (-not (Test-Path -LiteralPath $menuFramePath -PathType Leaf) -or
            [string]::IsNullOrWhiteSpace([string]$Result.menuFrameScreenshotSha256) -or
            [string]$Result.menuFrameScreenshotSha256 -cne (Get-KbpSha256 $menuFramePath)) {
            throw 'Menu diagnostic read-pixels screenshot evidence is missing or inconsistent.'
        }
        $menuMarkerPath = Join-Path $Request.evidenceDirectory 'menu-render.json'
        if (-not (Test-Path -LiteralPath $menuMarkerPath -PathType Leaf)) {
            throw 'Menu diagnostic render marker evidence is missing.'
        }
        if ($Request.scenario -ceq 'menu-input-diagnostic' -and [bool]$Result.menuWindowOpened) {
            $windowFramePath = Join-Path $Request.evidenceDirectory 'menu-saveload-window.png'
            if (-not (Test-Path -LiteralPath $windowFramePath -PathType Leaf) -or
                [string]$Result.menuWindowScreenshotSha256 -cne (Get-KbpSha256 $windowFramePath)) {
                throw 'Menu diagnostic save-load-window screenshot evidence is missing or inconsistent.'
            }
        }
    }
    if ($Request.scenario -in @('native-buff-catalog', 'final-no-save-core')) {
        $catalogPath = Join-Path $Request.evidenceDirectory 'native-buff-catalog.json'
        if (-not (Test-Path -LiteralPath $catalogPath -PathType Leaf)) { throw 'Native catalog evidence is missing.' }
        if ($Result.catalogSha256 -cne (Get-KbpSha256 $catalogPath)) { throw 'Native catalog hash mismatch.' }
        if ([int]$Result.catalogAbilityCount -le 0) { throw 'Native catalog is empty.' }
        $catalog = Read-KbpJson $catalogPath
        if ([int]$catalog.schemaVersion -ne 5 -or
            [string]$catalog.profile -cne [string]$Request.profileId -or
            [int]$catalog.abilityCount -ne [int]$Result.catalogAbilityCount -or
            @($catalog.abilities).Count -ne [int]$catalog.abilityCount) {
            throw 'Native catalog JSON contract does not reconcile with the runtime result.'
        }
        $missingExpressions = @($catalog.abilities | Where-Object {
            [string]::IsNullOrWhiteSpace([string]$_.expression.expressionType)
        })
        if ($missingExpressions.Count -ne 0) { throw 'Native catalog contains expressions without discriminators.' }
        # The 0.4.0 catalogue audit (WP5): present, hashed, reconciled with the
        # catalog's own audit summary, and it only ever removes entries.
        $auditPath = Join-Path $Request.evidenceDirectory 'native-buff-catalog-audit.json'
        if (-not (Test-Path -LiteralPath $auditPath -PathType Leaf)) { throw 'Native catalog audit evidence is missing.' }
        if ([string]$Result.catalogAuditSha256 -cne (Get-KbpSha256 $auditPath)) { throw 'Native catalog audit hash mismatch.' }
        $audit = Read-KbpJson $auditPath
        $totals = $audit.summary.totals
        $catalogTotals = $catalog.audit040.totals
        if ([int]$audit.schemaVersion -ne 1 -or [string]$audit.profile -cne [string]$Request.profileId -or
            @($audit.records).Count -ne [int]$Result.catalogAuditRecordCount -or
            [int]$totals.staticIncluded -ne [int]$Result.catalogAuditStaticIncluded -or
            [int]$totals.staticIncludedBefore040 -ne [int]$Result.catalogAuditStaticIncludedBefore040 -or
            [int]$totals.liveIncluded -ne [int]$Result.catalogAuditLiveIncluded -or
            [int]$totals.liveIncludedBefore040 -ne [int]$Result.catalogAuditLiveIncludedBefore040 -or
            [int]$catalogTotals.staticIncluded -ne [int]$totals.staticIncluded -or
            [int]$catalogTotals.liveIncluded -ne [int]$totals.liveIncluded -or
            [int]$audit.summary.addedCount -ne 0 -or [int]$Result.catalogAuditAddedCount -ne 0 -or
            [int]$totals.staticIncluded -gt [int]$totals.staticIncludedBefore040 -or
            [int]$totals.liveIncluded -gt [int]$totals.liveIncludedBefore040) {
            throw 'Native catalog audit does not reconcile with the catalog and the runtime result.'
        }
        # rc4 (review finding 1): who reads the buffs the audit's decisions
        # turn on - present, hashed, and reconciled with the runtime result.
        $referencesPath = Join-Path $Request.evidenceDirectory 'blueprint-references.json'
        if (-not (Test-Path -LiteralPath $referencesPath -PathType Leaf)) { throw 'Blueprint reference evidence is missing.' }
        if ([string]$Result.catalogReferencesSha256 -cne (Get-KbpSha256 $referencesPath)) {
            throw 'Blueprint reference evidence hash mismatch.'
        }
        $references = Read-KbpJson $referencesPath
        if ([int]$references.schemaVersion -ne 1 -or [string]$references.profile -cne [string]$Request.profileId -or
            [int]$references.scannedBlueprints -le 0 -or
            [int]$references.scannedBlueprints -ne [int]$Result.catalogReferenceScannedCount -or
            @($references.targets).Count -ne [int]$Result.catalogReferenceTargetCount) {
            throw 'Blueprint reference evidence does not reconcile with the runtime result.'
        }
        $harmonyPath = Join-Path $Request.evidenceDirectory 'harmony-patch-inventory.json'
        if (-not (Test-Path -LiteralPath $harmonyPath -PathType Leaf)) { throw 'Harmony patch inventory evidence is missing.' }
        if ($Result.harmonyPatchInventorySha256 -cne (Get-KbpSha256 $harmonyPath)) {
            throw 'Harmony patch inventory hash mismatch.'
        }
        $harmonyInventory = Read-KbpJson $harmonyPath
        if ([int]$harmonyInventory.schemaVersion -ne 1 -or
            [string]$harmonyInventory.profileId -cne [string]$Request.profileId -or
            @($harmonyInventory.targets).Count -ne [int]$harmonyInventory.targetCount -or
            [int]$harmonyInventory.targetCount -ne [int]$Result.harmonyPatchTargetCount -or
            [int]$harmonyInventory.patchCount -ne [int]$Result.harmonyPatchRecordCount -or
            [int]$harmonyInventory.multiOwnerTargetCount -ne [int]$Result.harmonyMultiOwnerTargetCount -or
            [int]$harmonyInventory.buffPlannerOverlapTargetCount -ne 0 -or
            [int]$Result.harmonyBuffPlannerOverlapTargetCount -ne 0) {
            throw 'Harmony patch inventory contract does not reconcile with the runtime result.'
        }
        if ($Request.profileId -ceq 'call-of-the-wild') {
            if ([int]$Result.catalogOptionalAbilityCount -le 0 -or
                [int]$Result.catalogOptionalCandidateCount -le 0 -or
                [int]$Result.catalogOptionalIncludedCount -le 0 -or
                [int]$Result.catalogOptionalUnsupportedCount -ne 0 -or
                [int]$catalog.optionalAbilityCount -ne [int]$Result.catalogOptionalAbilityCount -or
                [int]$catalog.optionalCandidateCount -ne [int]$Result.catalogOptionalCandidateCount -or
                [int]$catalog.optionalIncludedCount -ne [int]$Result.catalogOptionalIncludedCount -or
                [int]$catalog.optionalUnsupportedCount -ne [int]$Result.catalogOptionalUnsupportedCount -or
                [int]$Result.harmonyPatchRecordCount -le 0) {
                throw 'Call of the Wild catalog ownership/support counts are invalid.'
            }
            foreach ($guid in @($Request.expectedBlueprintGuids)) {
                $matches = @($catalog.abilities | Where-Object {
                    $_.abilityGuid -ceq $guid -and $_.ownership -ceq 'call-of-the-wild' -and
                    $_.disposition -ceq 'include'
                })
                if ($matches.Count -ne 1) { throw "Expected optional blueprint is not uniquely included: $guid" }
            }
        }
    }
    if ($Request.scenario -ceq 'ui-root-smoke') {
        if ([int]$Result.uiRootCount -ne 1 -or [int]$Result.uiRenderedOpenFrames -le 0 -or
            [int]$Result.uiOpenCloseCycles -lt 21 -or
            [int]$Result.uiScreenWidth -le 0 -or [int]$Result.uiScreenHeight -le 0 -or
            [int]$Result.uiHudButtonCount -ne 4 -or
            [int]$Result.uiHudListenerCount -ne 4 -or
            [string]::IsNullOrWhiteSpace([string]$Result.uiHudAnchorPath) -or
            [string]::IsNullOrWhiteSpace([string]$Result.uiHudRaycastCanvasPath) -or
            [string]$Result.uiHudButtonOrder -cne 'Setup|Long|Important|Short' -or
            -not [bool]$Result.uiHudRowAboveNativeCluster -or
            -not [bool]$Result.uiHudHitboxesOwnRaycasts -or
            [int]$Result.uiHudUnderlyingNativeActivationCount -ne 0 -or
            [int]$Result.uiFullScreenRootCount -ne 1 -or
            -not [bool]$Result.uiFullScreenOpaque -or
            -not [bool]$Result.uiFullScreenBlocksRaycasts -or
            -not [bool]$Result.uiGraphicRaycasterPresent -or
            -not [bool]$Result.uiPresentationValid -or
            [double]$Result.uiPresentationCoverage -lt 0.98 -or
            -not [bool]$Result.uiPresentationOwnsCenterRaycast -or
            -not [string]::IsNullOrEmpty([string]$Result.uiPresentationFailure) -or
            [int]$Result.uiPresentationValidatedCount -le 0 -or
            [int]$Result.uiPresentationValidatedOrder -le 0 -or
            [int]$Result.uiInputLeaseAcquiredOrder -le [int]$Result.uiPresentationValidatedOrder -or
            [string]$Result.uiLifecycleState -cne 'Open' -or
            -not [bool]$Result.uiPlannerOpen -or
            -not [bool]$Result.uiFullScreenModeActive -or
            -not [bool]$Result.uiSelectionDisabled -or
            -not [bool]$Result.uiEventSystemPresent -or
            [int]$Result.uiInputLeaseAcquireCount -le 0 -or
            [int]$Result.uiInputLeaseReleaseCountAfterClose -ne [int]$Result.uiInputLeaseAcquireCount -or
            [bool]$Result.uiFullScreenModeActiveAfterClose -or
            [bool]$Result.uiSelectionDisabledAfterClose -ne [bool]$Result.uiSelectionDisabledBeforeOpen -or
            [bool]$Result.uiPausedAfterClose -ne [bool]$Result.uiPausedBeforeOpen -or
            [string]$Result.uiModeAfterClose -cne [string]$Result.uiModeBeforeOpen -or
            [int]$Result.uiPointerEventCount -lt 2 -or
            [int]$Result.uiScrollEventCount -lt 1 -or [int]$Result.uiDragEventCount -lt 2 -or
            [int]$Result.uiLongPointerEnterCount -ne 1 -or
            [int]$Result.uiLongPointerEventCount -ne 1 -or
            [int]$Result.uiLongListenerCount -ne 1 -or
            [int]$Result.uiLongGroupResolvedCount -ne 1 -or
            [int]$Result.uiLongPlanRevalidatedCount -ne 1 -or
            [int]$Result.uiLongExecutionInvokedCount -ne 0 -or
            [int]$Result.uiLongRefusalCount -ne 1 -or
            [int]$Result.uiLongResultPresentedCount -ne 1 -or
            [string]$Result.uiLongResultMessage -cne 'No Long buffs are configured.' -or
            -not ([string]$Result.uiSetupTooltip).Contains('Ctrl+Shift+B') -or
            -not ([string]$Result.uiLongTooltip).Contains('Long') -or
            [int]$Result.uiInputPlayerCommandCount -ne 0 -or
            [int]$Result.uiInputMovementCommandCount -ne 0 -or
            [int]$Result.uiInputAbilityCommandCount -ne 0 -or
            [int]$Result.uiInputSelectionEventCount -ne 0 -or
            [int]$Result.uiInputAbilityTargetEventCount -ne 0 -or
            -not [bool]$Result.uiInputSelectionUnchanged -or
            -not [bool]$Result.uiInputCameraUnchanged -or
            -not [bool]$Result.uiInputScrollConsumed -or
            -not [bool]$Result.uiInputCancelConsumed -or
            -not [bool]$Result.uiGroupSelectorChanged -or
            [int]$Result.uiReconstructionCount -ne 1) {
            throw 'Full-screen UI/input-isolation result is incomplete or invalid.'
        }
    }
    if ($Request.scenario -ceq 'ui-native-contract-probe') {
        $contractPath = Join-Path $Request.evidenceDirectory 'native-ui-contract.json'
        if (-not (Test-Path -LiteralPath $contractPath -PathType Leaf)) {
            throw 'Native UI contract evidence is missing.'
        }
        if ($Result.nativeUiContractSha256 -cne (Get-KbpSha256 $contractPath)) {
            throw 'Native UI contract hash mismatch.'
        }
        $contract = Read-KbpJson $contractPath
        if ([int]$contract.schemaVersion -ne 1 -or
            [string]::IsNullOrWhiteSpace([string]$contract.eventSystemPath) -or
            [string]::IsNullOrWhiteSpace([string]$contract.staticCanvasPath) -or
            [string]::IsNullOrWhiteSpace([string]$contract.serviceWindowTabsPath) -or
            @($contract.buttons).Count -ne [int]$Result.nativeUiButtonCount -or
            @($contract.buttons).Count -le 0 -or @($contract.raycasters).Count -le 0) {
            throw 'Native UI contract is incomplete or does not reconcile.'
        }
    }
    if ($Request.scenario -ceq 'performance-probe') {
        $performancePath = Join-Path $Request.evidenceDirectory 'performance-profile.json'
        if (-not (Test-Path -LiteralPath $performancePath -PathType Leaf)) {
            throw 'Performance profile evidence is missing.'
        }
        if ([string]$Result.performanceProfileSha256 -cne (Get-KbpSha256 $performancePath)) {
            throw 'Performance profile hash mismatch.'
        }
        $performance = Read-KbpJson $performancePath
        if ([int]$performance.schemaVersion -ne 1 -or
            [string]$performance.runId -cne [string]$Request.runId -or
            [string]$performance.version -cne [string]$BuildManifest.version -or
            [string]$performance.commit -cne [string]$BuildManifest.commit -or
            [bool]$performance.disableHudDiscovery -ne [bool]$Request.parameters.disableHudDiscovery -or
            [int]$performance.requestedDurationSeconds -ne [int]$Request.parameters.durationSeconds -or
            @($performance.samples).Count -lt 1 -or
            [int]$performance.totalFrameCount -lt 1 -or
            [int]$performance.qualifiedSampleCount -lt 1 -or
            -not [bool]$performance.meetsRequestedMinimum) {
            throw 'Performance profile is incomplete, mismatched, or below its requested minimum.'
        }
    }
}

# Review N1: the launcher-side binding of an owner allowance to THIS build.
# Returns $null when it matches, otherwise the first refusal reason.
function Get-KbpProbeAllowanceBuildRefusal {
    param([string]$AllowanceJson, [string]$RunId, $BuildManifest)
    try { $allowance = $AllowanceJson | ConvertFrom-Json }
    catch { return 'unreadable' }
    if ($null -eq $allowance) { return 'unreadable' }
    $names = @($allowance.PSObject.Properties | ForEach-Object Name)
    foreach ($required in @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'maximumNativeSubmissions', 'compatibilityProfileId', 'compatibilityIdentity',
            'workingSaveSha256', 'purpose')) {
        if ($names -cnotcontains $required) { return "missing:$required" }
    }
    if (-not ($allowance.schemaVersion -is [int] -or $allowance.schemaVersion -is [long]) -or
        [int]$allowance.schemaVersion -ne 3) { return 'schema' }
    if ([string]$allowance.kind -cne 'kbp-single-cast-probe') { return 'kind' }
    if ([string]$allowance.runId -cne $RunId) { return 'run-id' }
    if ([string]$allowance.sourceCommit -cne [string]$BuildManifest.commit) { return 'commit' }
    if ([string]$allowance.packageSha256 -cne [string]$BuildManifest.packageSha256) { return 'package' }
    if ([string]$allowance.dllSha256 -cne [string]$BuildManifest.dllSha256) { return 'dll' }
    if ([string]$allowance.assemblyMvid -cne [string]$BuildManifest.assemblyMvid) { return 'mvid' }
    if (-not ($allowance.maximumNativeSubmissions -is [int] -or $allowance.maximumNativeSubmissions -is [long]) -or
        [int]$allowance.maximumNativeSubmissions -ne 1) { return 'submissions' }
    $bindingFormat = Get-KbpAllowanceBindingFormatRefusal -Allowance $allowance
    if ($null -ne $bindingFormat) { return $bindingFormat }
    return Get-KbpAllowanceShapeRefusal -Allowance $allowance -Kind probe
}

# Casting-qualification allowance (schema 5) against THIS build, before any
# deployment: run id, commit, package, DLL, MVID, recipe, casting mode, a
# 1..24 submission budget and a purpose; its profile, identity and WORKING
# save are checked by Get-KbpAllowanceFixtureBindingRefusal once they are
# resolved. The host re-parses it strictly and re-measures the loaded
# identity; the forecast projections are checked in game.
function Get-KbpQualificationAllowanceBuildRefusal {
    # -Recipe (optional): the recipe the launcher was asked for; the
    # allowance must name the same one. -ExecutionMode (optional): the
    # casting mode the launcher runs; schema 4 names the one approved.
    param([string]$AllowanceJson, [string]$RunId, $BuildManifest, [string]$Recipe, [string]$ExecutionMode)
    try { $allowance = $AllowanceJson | ConvertFrom-Json }
    catch { return 'unreadable' }
    if ($null -eq $allowance) { return 'unreadable' }
    $names = @($allowance.PSObject.Properties | ForEach-Object Name)
    foreach ($required in @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'recipe', 'executionMode', 'approvedProjectionIds',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')) {
        if ($names -cnotcontains $required) { return "missing:$required" }
    }
    if (-not ($allowance.schemaVersion -is [int] -or $allowance.schemaVersion -is [long]) -or
        [int]$allowance.schemaVersion -ne 5) { return 'schema' }
    if ([string]$allowance.kind -cne 'kbp-casting-qualification') { return 'kind' }
    if ([string]$allowance.runId -cne $RunId) { return 'run-id' }
    if ([string]$allowance.sourceCommit -cne [string]$BuildManifest.commit) { return 'commit' }
    if ([string]$allowance.packageSha256 -cne [string]$BuildManifest.packageSha256) { return 'package' }
    if ([string]$allowance.dllSha256 -cne [string]$BuildManifest.dllSha256) { return 'dll' }
    if ([string]$allowance.assemblyMvid -cne [string]$BuildManifest.assemblyMvid) { return 'mvid' }
    if (@('zero-cost-mixed', 'finite-direct-mixed', 'group-mixed', 'enhanced-direct', 'ability-pool-direct', 'rod-extend-direct',
            'shared-personal', 'shared-powerful', 'policy-shared-powerful', 'sticky-touch-direct', 'heroism-successor') -cnotcontains [string]$allowance.recipe) { return 'recipe' }
    if (-not [string]::IsNullOrEmpty($Recipe) -and [string]$allowance.recipe -cne $Recipe) { return 'recipe-differs' }
    if (@('instant', 'animated') -cnotcontains [string]$allowance.executionMode) { return 'execution-mode' }
    if (-not [string]::IsNullOrEmpty($ExecutionMode) -and [string]$allowance.executionMode -cne $ExecutionMode) {
        return 'execution-mode-differs'
    }
    if (-not ($allowance.maximumNativeSubmissions -is [int] -or $allowance.maximumNativeSubmissions -is [long]) -or
        [int]$allowance.maximumNativeSubmissions -lt 1 -or [int]$allowance.maximumNativeSubmissions -gt 24) {
        return 'submissions'
    }
    $bindingFormat = Get-KbpAllowanceBindingFormatRefusal -Allowance $allowance
    if ($null -ne $bindingFormat) { return $bindingFormat }
    return Get-KbpAllowanceShapeRefusal -Allowance $allowance -Kind qualification
}

# Final review C7: the host parsers' shape rules, checked before anything is
# deployed so a malformed allowance is refused before launch: exactly the
# kind's members, a named approver (and authority), a fixture campaign, the
# approved projection ids (1..8 lowercase SHA-256) or the probe's one
# projection and its distinct caster, target and source.
function Get-KbpAllowanceShapeRefusal {
    param([Parameter(Mandatory = $true)]$Allowance,
        [Parameter(Mandatory = $true)][ValidateSet('qualification', 'classic', 'probe', 'cf')][string]$Kind)
    $members = @{
        qualification = @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'recipe', 'executionMode', 'approvedProjectionIds',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')
        classic = @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'executionMode', 'routineId', 'approvedPlanDigest',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')
        cf = @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'executionMode', 'routineId', 'approvedPlanDigest',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')
        probe = @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'approvedProjectionId', 'casterUnitId', 'targetUnitId', 'sourceId',
            'maximumNativeSubmissions', 'approvedBy', 'compatibilityProfileId', 'compatibilityIdentity',
            'workingSaveSha256', 'purpose')
    }[$Kind]
    $names = @($Allowance.PSObject.Properties | ForEach-Object Name)
    foreach ($name in $names) { if ($members -cnotcontains $name) { return "unknown:$name" } }
    foreach ($name in $members) { if ($names -cnotcontains $name) { return "missing:$name" } }
    if (-not ($Allowance.approvedBy -is [string]) -or [string]::IsNullOrEmpty($Allowance.approvedBy)) { return 'approved-by' }
    if ($Kind -cne 'probe') {
        if (-not ($Allowance.authority -is [string]) -or [string]::IsNullOrEmpty($Allowance.authority)) { return 'authority' }
        if (-not ($Allowance.fixtureGameId -is [string]) -or [string]::IsNullOrEmpty($Allowance.fixtureGameId)) { return 'fixture-game-id' }
    }
    if ($Kind -ceq 'qualification') {
        $ids = @($Allowance.approvedProjectionIds)
        if (-not ($Allowance.approvedProjectionIds -is [array]) -or $ids.Count -lt 1 -or $ids.Count -gt 8 -or
            @($ids | Where-Object { -not ($_ -is [string]) -or $_ -cnotmatch '^[0-9a-f]{64}$' }).Count -ne 0) {
            return 'projection-ids'
        }
    }
    if ($Kind -ceq 'probe') {
        if (-not ($Allowance.approvedProjectionId -is [string]) -or
            $Allowance.approvedProjectionId -cnotmatch '^[0-9a-f]{64}$') { return 'projection-id' }
        foreach ($name in @('casterUnitId', 'targetUnitId', 'sourceId')) {
            if (-not ($Allowance.$name -is [string]) -or [string]::IsNullOrEmpty($Allowance.$name)) { return 'selection' }
        }
        if ([string]$Allowance.casterUnitId -ceq [string]$Allowance.targetUnitId) { return 'selection' }
    }
    return $null
}

# The fixture binding's own form, with the host parser's rules (re-review:
# the launcher must not accept what the host would refuse only after
# launch): JSON strings, a known profile, lowercase SHA-256 identity and
# WORKING save, and a purpose of at most 400 characters.
function Get-KbpAllowanceBindingFormatRefusal {
    param([Parameter(Mandatory = $true)]$Allowance)
    foreach ($name in @('compatibilityProfileId', 'compatibilityIdentity', 'workingSaveSha256', 'purpose')) {
        if (-not ($Allowance.$name -is [string])) { return "binding-format:$name" }
    }
    if (@('native-only', 'call-of-the-wild', 'human-reproduction', 'full-user', 'advanced-gunslinger-0136') -cnotcontains $Allowance.compatibilityProfileId) {
        return 'binding-format:compatibilityProfileId'
    }
    if ($Allowance.compatibilityIdentity -cnotmatch '^[0-9a-f]{64}$') { return 'binding-format:compatibilityIdentity' }
    if ($Allowance.workingSaveSha256 -cnotmatch '^[0-9a-f]{64}$') { return 'binding-format:workingSaveSha256' }
    if ([string]::IsNullOrWhiteSpace($Allowance.purpose) -or $Allowance.purpose.Length -gt 400) { return 'purpose' }
    return $null
}

# Review C6: the launcher's own reading of a PASS run's scenario evidence,
# independent of the host's verdict. A Classic cast ran exactly the approved
# plan, once, under its grant; a Classic selection used no grant and ran no
# Classic routine; a physical workspace run judged exactly the actions this
# launcher delivered (every request acknowledged, none failed, the typed
# text the one the host recorded). Other scenarios pass through.
function Assert-KbpProblemNavigationOutcome {
    param([Parameter(Mandatory = $true)]$Request)
    $directory = [string]$Request.evidenceDirectory
    $path = Join-Path $directory 'physical-workspace-problems.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Physical problem evidence is missing.' }
    $record = Read-KbpJson $path
    $required = @('schemaVersion', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256', 'assemblyMvid',
        'screenWidth', 'screenHeight', 'plannerClosedBeforeHud', 'coldSessionBeforeHud', 'plannerOpenedByHud',
        'graphOverflow', 'firstChipVisibleBeforeReveal', 'graphScrollBefore', 'graphScrollAfter',
        'sourceId', 'firstCastingId', 'secondCastingId', 'documentBefore', 'documentAfter',
        'profileBeforeSha256', 'profileAfterSha256', 'resourcesBefore', 'resourcesAfter', 'effectsBefore',
        'effectsAfter', 'runsStarted', 'dispatchAttempts', 'undoBefore', 'undoAfter', 'acceptedDigestAfter',
        'escapeLeftFocus', 'plannerClosedAfterEscape', 'inputLeaseReleased', 'acknowledged',
        'failures', 'observations', 'violations')
    foreach ($key in $required) {
        if ($null -eq $record.PSObject.Properties[$key]) { throw "Physical problem evidence is missing $key." }
    }
    $schemaVersion = [int]$record.schemaVersion
    if ($schemaVersion -notin @(1, 2) -or [string]$record.runId -cne [string]$Request.runId -or
        [string]$record.sourceCommit -cne [string]$Request.expectedCommit -or
        [string]$record.packageSha256 -cne [string]$Request.expectedPackageSha256 -or
        [string]$record.dllSha256 -cne [string]$Request.expectedDllSha256 -or
        [string]$record.assemblyMvid -cnotmatch '^[0-9a-f-]{36}$' -or
        @($record.failures).Count -ne 0) {
        throw 'Physical problem evidence does not match this candidate-bound request or has failures.'
    }
    $observations = @($record.observations)
    # Schema 1 did not record content/viewport geometry or a fit verdict. Keep
    # its original top-position requirement. Schema 2 may relax that requirement
    # only for the exact observations that explicitly record a Boolean no-overflow
    # fact; the reader still checks their controls and visible text below.
    $allowedHostViolations = @()
    if ($schemaVersion -eq 2) {
        $allowedHostViolations = @(0..2 | Where-Object {
            $index = $_
            $observations.Count -gt $index -and
                $null -ne $observations[$index].PSObject.Properties['inspectorContentFitsViewport'] -and
                $observations[$index].inspectorContentFitsViewport -is [bool] -and
                [bool]$observations[$index].inspectorContentFitsViewport
        } | ForEach-Object { 'problem-inspector-or-controls-not-actionable:' + $_ })
    }
    $unexpectedHostViolations = @($record.violations | Where-Object {
        $allowedHostViolations -cnotcontains [string]$_
    })
    if ($unexpectedHostViolations.Count -ne 0) {
        throw "Physical problem evidence retains unexpected host violations: $($unexpectedHostViolations -join ', ')"
    }
    $actions = @('problem-moon', 'problem-next', 'problem-previous', 'problem-escape-focus', 'problem-escape-close')
    $acknowledged = @($record.acknowledged)
    if (@($actions | Where-Object { $acknowledged -cnotcontains $_ }).Count -ne 0 -or
        @($acknowledged | Where-Object { ($actions + @('problem-menu-close-1', 'problem-menu-close-2',
            'problem-menu-close-3')) -cnotcontains $_ }).Count -ne 0) {
        throw 'Physical problem actions are incomplete or unexpected.'
    }
    foreach ($action in $acknowledged) {
        $ack = Read-KbpJson (Join-Path $directory ("physical-input-{0}.ack.json" -f $action))
        $expectedAction = if ($action -like '*escape*' -or $action -like 'problem-menu-close-*') {
            'key-escape'
        } else { 'click' }
        $failureProperty = $ack.PSObject.Properties['deliveryFailed']
        $deliveryFailed = $null -ne $failureProperty -and [bool]$failureProperty.Value
        if ($deliveryFailed -or [string]$ack.runId -cne [string]$Request.runId -or
            [string]$ack.actionId -cne [string]$action -or [string]$ack.action -cne $expectedAction) {
            throw "Physical action was not delivered with the expected identity: $action"
        }
    }
    if (-not [bool]$record.plannerClosedBeforeHud -or -not [bool]$record.coldSessionBeforeHud -or
        -not [bool]$record.plannerOpenedByHud -or -not [bool]$record.graphOverflow -or
        [bool]$record.firstChipVisibleBeforeReveal -or [double]$record.graphScrollAfter -ge [double]$record.graphScrollBefore -or
        -not [bool]$record.escapeLeftFocus -or -not [bool]$record.plannerClosedAfterEscape -or
        -not [bool]$record.inputLeaseReleased) { throw 'HUD reveal or nested Escape evidence failed.' }
    # ProfileIntentSignature is campaign + U+0002 + normalized profile JSON.
    # Check that machine contract; preserve exact equality at every step.
    $signature = [string]$record.documentBefore
    $separator = $signature.IndexOf([char]2)
    if ($separator -le 0) { throw 'Physical problem evidence has no campaign-bound authored intent.' }
    $campaign = $signature.Substring(0, $separator)
    try { $intent = $signature.Substring($separator + 1) | ConvertFrom-Json }
    catch { throw 'Physical problem evidence has no readable authored intent.' }
    foreach ($key in @('schemaVersion', 'campaignId', 'routines', 'castings', 'ui', 'execution')) {
        if ($null -eq $intent -or $null -eq $intent.PSObject.Properties[$key]) {
            throw 'Physical problem evidence has no structured authored intent.'
        }
    }
    if ([int]$intent.schemaVersion -ne 0 -or [string]$intent.campaignId -cne $campaign -or
        @($intent.routines).Count -eq 0 -or @($intent.castings).Count -eq 0) {
        throw 'Physical problem evidence has unbound or empty authored intent.'
    }
    if ([string]$record.documentBefore -cne [string]$record.documentAfter -or
        [string]$record.profileBeforeSha256 -cnotmatch '^[0-9a-f]{64}$' -or
        [string]$record.profileBeforeSha256 -cne [string]$record.profileAfterSha256 -or
        [string]::IsNullOrEmpty([string]$record.resourcesBefore) -or
        [string]$record.resourcesBefore -cne [string]$record.resourcesAfter -or
        [string]::IsNullOrEmpty([string]$record.effectsBefore) -or
        [string]$record.effectsBefore -cne [string]$record.effectsAfter -or
        [int]$record.runsStarted -ne 0 -or [int]$record.dispatchAttempts -ne 0 -or
        [bool]$record.undoBefore -ne [bool]$record.undoAfter -or $null -ne $record.acceptedDigestAfter) {
        throw 'Blocked navigation changed plan, persistence, Undo, authorization or native state.'
    }
    $ids = @('wp2a-blocked-late', 'wp2a-blocked-last', 'wp2a-blocked-late')
    if ($observations.Count -ne 3 -or [string]$record.firstCastingId -cne $ids[0] -or
        [string]$record.secondCastingId -cne $ids[1]) { throw 'Problem order evidence is incomplete.' }
    for ($index = 0; $index -lt 3; $index++) {
        $observation = $observations[$index]
        $position = if ($index -eq 1) { 2 } else { 1 }
        $contentFitsViewport = $false
        if ($schemaVersion -eq 2) {
            $fitProperty = $observation.PSObject.Properties['inspectorContentFitsViewport']
            if ($null -eq $fitProperty -or $fitProperty.Value -isnot [bool]) {
                throw "Problem $position has no explicit Boolean inspector fit fact."
            }
            $contentFitsViewport = [bool]$fitProperty.Value
        }
        $inspectorScroll = [double]$observation.inspectorScroll
        $scrollValid = -not [double]::IsNaN($inspectorScroll) -and
            -not [double]::IsInfinity($inspectorScroll) -and
            $(if ($contentFitsViewport) {
                $inspectorScroll -ge -0.001 -and $inspectorScroll -le 1.001
            } else { [Math]::Abs($inspectorScroll - 1.0) -le 0.001 })
        if ([string]$observation.castingId -cne $ids[$index] -or
            [string]$observation.routineId -cne 'long' -or [string]$observation.sourceId -cne [string]$record.sourceId -or
            [int]$observation.position -ne $position -or [int]$observation.count -ne 2 -or
            [string]$observation.documentSignature -cne [string]$record.documentBefore -or
            [double]$observation.chipVisibleFraction -lt 0.9 -or
            -not $scrollValid -or
            [bool]$observation.previousEnabled -ne ($position -gt 1) -or
            [bool]$observation.nextEnabled -ne ($position -lt 2) -or
            [string]$observation.inspectorText -cnotlike "*Problem $position of 2*" -or
            [string]$observation.inspectorText -cnotlike '*this casting is a Draft; finish its choices and mark it Ready*' -or
            [string]$observation.inspectorText -cnotlike '*Previous Problem*' -or
            [string]$observation.inspectorText -cnotlike '*Next Problem*' -or
            [string]$observation.footerText -cnotlike "*Problem $position of 2*" -or
            (@($observation.machineReasons) -join ',') -cne 'unresolved-saved-request') {
            throw "Problem $position does not show the correct actionable inspector and controls."
        }
        foreach ($prefix in @('chip', 'catalogue', 'routine')) {
            $x = $observation.PSObject.Properties[$prefix + 'X'].Value
            $y = $observation.PSObject.Properties[$prefix + 'Y'].Value
            if ($null -eq $x -or $null -eq $y -or [double]$x -le 0 -or [double]$y -le 0 -or
                [double]$x -ge [int]$record.screenWidth -or [double]$y -ge [int]$record.screenHeight) {
                throw "Problem $position has no actual on-screen $prefix point."
            }
        }
        $shot = Join-Path $directory ('problem-' + ($index + 1) + '.png')
        if (-not (Test-Path -LiteralPath $shot -PathType Leaf) -or (Get-Item -LiteralPath $shot).Length -lt 1024) {
            throw "Physical problem screenshot is missing: $shot"
        }
    }
}
# Actual physical search facts; no missing Boolean is interpreted as false.
function Assert-KbpPhysicalSearchObservation {
    param([Parameter(Mandatory = $true)]$Observation)
    $required = @('dispatch','cleanupDispatch','query','typedQuery','typedWithBindingLetter',
        'modeBefore','modeAfterQuery','modeAfterBindingLetter','focusedBeforeTyping','plannerStayedOpen',
        'documentUnchanged','cleanupComplete','preservedSelectedSource','expectedSources','observedSources',
        'expectedSourcesAfterBindingLetter','sourcesAfterBindingLetter','captureFailure','captures')
    foreach ($key in $required) {
        if ($null -eq $Observation.PSObject.Properties[$key]) { throw "Physical search observation missing $key." }
    }
    foreach ($key in @('focusedBeforeTyping','plannerStayedOpen','documentUnchanged','cleanupComplete')) {
        if ($Observation.$key -isnot [bool] -or -not $Observation.$key) { throw "Physical search actual Boolean failed: $key" }
    }
    $expectedVisible = @($Observation.expectedSources) + @([string]$Observation.preservedSelectedSource)
    $expectedVisible = @($expectedVisible | Select-Object -Unique)
    if ($Observation.dispatch -cne 'physical-os-input' -or $Observation.cleanupDispatch -cne 'view-callback' -or
        [string]$Observation.query -cnotmatch '^[a-z]{1,31}$' -or
        $Observation.typedQuery -cne $Observation.query -or $Observation.typedWithBindingLetter -cne ($Observation.query+'b') -or
        [string]::IsNullOrEmpty([string]$Observation.modeBefore) -or
        $Observation.modeBefore -cne $Observation.modeAfterQuery -or
        $Observation.modeBefore -cne $Observation.modeAfterBindingLetter -or
        [string]::IsNullOrEmpty([string]$Observation.preservedSelectedSource) -or
        @($Observation.expectedSources).Count -eq 0 -or
        @($Observation.expectedSources | Select-Object -Unique).Count -ne @($Observation.expectedSources).Count -or
        @($Observation.observedSources | Select-Object -Unique).Count -ne @($Observation.observedSources).Count -or
        @((Compare-Object $expectedVisible @($Observation.observedSources) -CaseSensitive)).Count -ne 0 -or
        $null -eq $Observation.expectedSourcesAfterBindingLetter -or
        [int]$Observation.expectedSourcesAfterBindingLetter -lt 0 -or
        $null -eq $Observation.sourcesAfterBindingLetter -or
        [int]$Observation.sourcesAfterBindingLetter -ne [int]$Observation.expectedSourcesAfterBindingLetter -or
        $null -ne $Observation.captureFailure -or @($Observation.captures).Count -ne 2) {
        throw 'Physical typing, native owner, row membership or capture outcome failed.'
    }
    foreach ($file in @('physical-cf-search-filtered.png','physical-cf-search-binding-text.png')) {
        $capture = @($Observation.captures | Where-Object {$_.file -ceq $file})
        if ($capture.Count -ne 1 -or $null -eq $capture[0].PSObject.Properties['requestFrame'] -or
            $null -eq $capture[0].PSObject.Properties['completedFrame'] -or
            [int]$capture[0].completedFrame -le [int]$capture[0].requestFrame) {
            throw 'Physical search capture did not hold its actual state through a later frame.'
        }
    }
}

# Interpret current native footer geometry and historical placement receipts.
# The entry controller obtains paired from real native activeInHierarchy.
function Test-KbpSpellbookPlacement {
    param([AllowNull()][string]$Placement)
    if ([string]::IsNullOrEmpty($Placement)) { return $false }
    if (-not $Placement.StartsWith('footer-pair;', [StringComparison]::Ordinal)) {
        return $Placement.Contains('conflictFree=True') -and -not $Placement.Contains('conflictFree=False')
    }
    $number = '[+-]?\d+(?:\.\d+)?'
    $pattern = '\Afooter-pair;paired=(?<paired>True|False);metamagic=(?<mx>' + $number +
        ')/(?<mw>' + $number + ');planner=(?<px>' + $number + ')/(?<pw>' + $number +
        ');plateExtension=(?<extension>' + $number + ')\z'
    $match = [regex]::Match($Placement, $pattern)
    if (-not $match.Success) { return $false }
    $values = @{}
    foreach ($key in @('mx','mw','px','pw','extension')) {
        $value = 0.0
        if (-not [double]::TryParse($match.Groups[$key].Value, [Globalization.NumberStyles]::Float,
            [Globalization.CultureInfo]::InvariantCulture, [ref]$value) -or
            [double]::IsNaN($value) -or [double]::IsInfinity($value)) { return $false }
        $values[$key] = $value
    }
    if ($values.mw -le 0 -or $values.pw -le 0 -or $values.extension -lt 0) { return $false }
    if ($match.Groups['paired'].Value -ceq 'False') { return $values.extension -eq 0 }
    $metamagicRight = $values.mx + $values.mw / 2
    $plannerLeft = $values.px - $values.pw / 2
    $plannerRight = $values.px + $values.pw / 2
    return $plannerLeft -ge ($metamagicRight - 0.11) -and
        ($metamagicRight + $values.extension) -ge ($plannerRight - 0.11)
}

function Assert-KbpSpellbookPauseObservation {
    param([Parameter(Mandatory=$true)]$Observation)
    foreach($key in @('originalPaused','pauseAppliedAtWorld','pausedBeforeKey','pausedWithSpellbook',
        'pausedWithPlanner','pausedAfterEscape','originalPauseRestored','plannerClosedAfterSwitch',
        'spellbookShownAfterSwitch','leaseReleasedAfterSwitch','pausedAfterSwitch')) {
        if($null -eq $Observation.PSObject.Properties[$key] -or $Observation.$key -isnot [bool] -or
            ($key -cne 'originalPaused' -and -not $Observation.$key)){throw "Physical spellbook pause fact invalid: $key"}
    }
    if($null -eq $Observation.PSObject.Properties['captureFailure'] -or $null -ne $Observation.captureFailure -or
        $null -eq $Observation.PSObject.Properties['captures'] -or @($Observation.captures).Count -ne 10){throw 'Physical spellbook capture outcome incomplete.'}
    $files=@('1','2','3','fault') | ForEach-Object {"spellbook-$_-open.png";"spellbook-$_-after-click.png"}
    $files+=@('spellbook-2-paused-switch.png','spellbook-closed.png')
    foreach($file in $files){
        $capture=@($Observation.captures | Where-Object {$_.file -ceq $file})
        if($capture.Count -ne 1 -or $null -eq $capture[0].PSObject.Properties['requestFrame'] -or
            $null -eq $capture[0].PSObject.Properties['completedFrame'] -or
            [int]$capture[0].completedFrame -le [int]$capture[0].requestFrame){throw 'Physical spellbook screenshot lacked a later capture boundary.'}
    }
}

# WP2B: the guarded spellbook handoff, judged independently of the host.
function Assert-KbpSpellbookEntryOutcome {
    param([Parameter(Mandatory = $true)]$Request)
    $directory = [string]$Request.evidenceDirectory
    $path = Join-Path $directory 'physical-spellbook-entry.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Physical spellbook evidence is missing.' }
    $record = Read-KbpJson $path
    $required = @('schemaVersion', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256', 'assemblyMvid',
        'screenWidth', 'screenHeight', 'castingFirst', 'plannerClosedAtStart', 'openSpellsBinding',
        'openSpellsVirtualKey', 'documentBefore', 'documentAfter', 'profileBeforeSha256', 'profileAfterSha256',
        'resourcesBefore', 'resourcesAfter', 'effectsBefore', 'effectsAfter', 'runsStarted', 'faultArmed',
        'movementCommands', 'abilityCommands', 'abilityTargetEvents', 'selectionUnchanged',
        'acknowledged', 'failures', 'cycles', 'violations')
    foreach ($key in $required) {
        if ($null -eq $record.PSObject.Properties[$key]) { throw "Physical spellbook evidence is missing $key." }
    }
    if ([int]$record.schemaVersion -notin @(1,2) -or [string]$record.runId -cne [string]$Request.runId -or
        [string]$record.sourceCommit -cne [string]$Request.expectedCommit -or
        [string]$record.packageSha256 -cne [string]$Request.expectedPackageSha256 -or
        [string]$record.dllSha256 -cne [string]$Request.expectedDllSha256 -or
        [string]$record.assemblyMvid -cnotmatch '^[0-9a-f-]{36}$' -or
        @($record.failures).Count -ne 0 -or @($record.violations).Count -ne 0) {
        throw 'Physical spellbook evidence does not match this candidate-bound request or has violations.'
    }
    $expectedSchema = if($Request.parameters -is [System.Collections.IDictionary]) {
        if($Request.parameters.Contains('physicalSpellbookSchema')){[int]$Request.parameters['physicalSpellbookSchema']}else{1}
    } elseif($null -ne $Request.parameters.PSObject.Properties['physicalSpellbookSchema']) {[int]$Request.parameters.physicalSpellbookSchema}else{1}
    if($expectedSchema -ge 2 -and [int]$record.schemaVersion -ne 2){throw 'New physical spellbook request requires schema 2.'}
    if([int]$record.schemaVersion -eq 2){
        Assert-KbpSpellbookPauseObservation $record.pause
        $closed=Join-Path $directory 'spellbook-closed.png'
        if(-not(Test-Path -LiteralPath $closed -PathType Leaf) -or (Get-Item -LiteralPath $closed).Length -lt 1024){throw 'Physical spellbook closed screenshot missing.'}
    }
    $actions = @()
    foreach ($suffix in @('1', '2', '3', 'fault')) {
        $actions += @("sb-open-$suffix", "sb-click-$suffix", "sb-escape-$suffix")
    }
    if([int]$record.schemaVersion -eq 2){$actions+=@('sb-switch-2')}
    $acknowledged = @($record.acknowledged | ForEach-Object { [string]$_ })
    if (@($actions | Where-Object { $acknowledged -cnotcontains $_ }).Count -ne 0 -or
        @($acknowledged | Where-Object { ($actions + @('sb-menu-close-1', 'sb-menu-close-2',
            'sb-menu-close-3')) -cnotcontains $_ }).Count -ne 0) {
        throw 'Physical spellbook actions are incomplete or unexpected.'
    }
    foreach ($action in $acknowledged) {
        $ack = Read-KbpJson (Join-Path $directory ("physical-input-{0}.ack.json" -f $action))
        $expectedAction = if ($action -like 'sb-open-*' -or $action -ceq 'sb-switch-2') { 'key' }
            elseif ($action -like 'sb-click-*') { 'click' } else { 'key-escape' }
        $failureProperty = $ack.PSObject.Properties['deliveryFailed']
        $deliveryFailed = $null -ne $failureProperty -and [bool]$failureProperty.Value
        if ($deliveryFailed -or [string]$ack.runId -cne [string]$Request.runId -or
            [string]$ack.actionId -cne [string]$action -or [string]$ack.action -cne $expectedAction) {
            throw "Physical spellbook action was not delivered with the expected identity: $action"
        }
    }
    if (-not [bool]$record.castingFirst -or -not [bool]$record.plannerClosedAtStart -or
        [int]$record.openSpellsVirtualKey -lt 0x41 -or [int]$record.openSpellsVirtualKey -gt 0x5A -or
        -not [bool]$record.faultArmed) { throw 'Spellbook scenario did not start cold and armed.' }
    if ([string]$record.documentBefore -cne [string]$record.documentAfter -or
        [string]::IsNullOrEmpty([string]$record.profileBeforeSha256) -or
        [string]$record.profileBeforeSha256 -cne [string]$record.profileAfterSha256 -or
        [string]::IsNullOrEmpty([string]$record.resourcesBefore) -or
        [string]$record.resourcesBefore -cne [string]$record.resourcesAfter -or
        [string]::IsNullOrEmpty([string]$record.effectsBefore) -or
        [string]$record.effectsBefore -cne [string]$record.effectsAfter -or [int]$record.runsStarted -ne 0) {
        throw 'The spellbook handoff changed plan, persistence or native state.'
    }
    if ([int]$record.movementCommands -ne 0 -or [int]$record.abilityCommands -ne 0 -or
        [int]$record.abilityTargetEvents -ne 0 -or -not [bool]$record.selectionUnchanged) {
        throw 'Spellbook gestures leaked into the game world.'
    }
    $cycles = @($record.cycles)
    if ($cycles.Count -ne 4) { throw 'Spellbook cycle evidence is incomplete.' }
    for ($index = 0; $index -lt 4; $index++) {
        $cycle = $cycles[$index]
        $fault = $index -eq 3
        $suffix = if ($fault) { 'fault' } else { [string]($index + 1) }
        if ([int]$cycle.cycle -ne ($index + 1) -or [bool]$cycle.faultInjected -ne $fault -or
            -not [bool]$cycle.spellbookShown -or -not [bool]$cycle.buttonAttached -or
            -not [bool]$cycle.buttonInteractable -or [bool]$cycle.plannerOpenBeforeClick -or
            [int]$cycle.ownedButtonCount -ne 1 -or [int]$cycle.listenerCount -ne 1 -or
            -not [bool]$cycle.topmostHitIsOwned -or -not (Test-KbpSpellbookPlacement ([string]$cycle.placement)) -or
            $null -eq $cycle.buttonX -or [double]$cycle.buttonX -le 0 -or
            [double]$cycle.buttonX -ge [int]$record.screenWidth -or $null -eq $cycle.buttonY -or
            [double]$cycle.buttonY -le 0 -or [double]$cycle.buttonY -ge [int]$record.screenHeight -or
            [int]$cycle.nativeCloseInvocations -ne 1 -or [int]$cycle.openerInvocations -ne 1 -or
            [int]$cycle.nativeReleases -ne 1) {
            throw "Spellbook cycle $suffix did not offer one topmost button and hand off exactly once."
        }
        if ($fault) {
            if ([int]$cycle.workspaceOpens -ne 0 -or [string]$cycle.handoffState -cne 'Failed' -or
                [string]$cycle.handoffFailure -cne 'planner-open-refused' -or
                [bool]$cycle.plannerOpenAfterClick -or [bool]$cycle.inputLeaseHeldAfterClick -or
                -not [bool]$cycle.spellbookShownAfterClick -or -not [bool]$cycle.buttonRestoredAfterRecovery -or
                [int]$cycle.ownedButtonsAfterRecovery -ne 1) {
                throw 'The simulated handoff failure did not recover to the native spellbook.'
            }
        }
        elseif ([int]$cycle.workspaceOpens -ne 1 -or [string]$cycle.handoffState -cne 'Completed' -or
            -not [bool]$cycle.plannerOpenAfterClick -or -not [bool]$cycle.inputLeaseHeldAfterClick -or
            [bool]$cycle.spellbookShownAfterClick -or [bool]$cycle.serviceWindowShownAfterClick -or
            -not [bool]$cycle.plannerOwnsFullScreenAfterClick -or [int]$cycle.plannerRootsAfterClick -ne 1) {
            throw "Spellbook cycle $suffix did not open the planner exactly once after the native close."
        }
        if (-not [bool]$cycle.plannerClosedAfterEscape -or -not [bool]$cycle.inputLeaseReleasedAfterEscape -or
            [bool]$cycle.spellbookShownAfterEscape -or [bool]$cycle.nativeOwnerActiveAfterEscape -or
            [bool]$cycle.nativeMenuOpenAfterEscape -or [int]$cycle.ownedButtonsAfterEscape -ne 0 -or
            [int]$cycle.plannerRootsAfterEscape -ne 0) {
            throw "Spellbook cycle $suffix Escape did not return a usable game interface."
        }
        foreach ($shot in @("spellbook-$suffix-open.png", "spellbook-$suffix-after-click.png")) {
            $shotPath = Join-Path $directory $shot
            if (-not (Test-Path -LiteralPath $shotPath -PathType Leaf) -or (Get-Item -LiteralPath $shotPath).Length -lt 1024) {
                throw "Physical spellbook screenshot is missing: $shot"
            }
        }
    }
}

# 0.4.2 (B), re-read from a raw removal record (the physical "removal"
# expectation and live-workspace-removal alike): spell S removed from
# book A through the game's own RemoveSpell (known before, not after) edits
# no plan: its two castings stay, blocked because the caster no longer knows
# S, with nothing removed, archived or announced; book B (another caster) was spent to zero through
# the game's own spend and kept S and T and their castings; the unrelated
# Draft and every seed stayed; the ordinary run evaluated the reconciled
# plan; every other intent, blocker and resource pool was unchanged.
function Assert-KbpRemovalEvidence {
    param([Parameter(Mandatory = $true)]$Record, [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Label)
    $removalKeys = @('removalAuthored', 'removalKnownBefore', 'removalKnownAfter', 'removalSpentSlotsBefore',
        'removalSpentSlotsAfter', 'removalSpentKnownAfter', 'removalStatus', 'removalDurable', 'removalRemoved',
        'removalArchived', 'removalStored', 'removalNotice', 'removalFooter', 'removalNoticeShown', 'removalLongPlan',
        'removalBlockerReadiness', 'removalIntentKept', 'removalIntentDiff', 'removalPoolsBefore',
        'removalPoolsAfter', 'removalForgottenAdmission', 'removalForgottenReadiness',
        'removalForgottenImportantReadiness')
    $names = @($record.PSObject.Properties | ForEach-Object Name)
    $missingRemoval = @($removalKeys | Where-Object { $names -cnotcontains $_ })
    if ($missingRemoval.Count -ne 0) {
        throw "The $Label evidence is unread ($($missingRemoval -join ', ')): $path"
    }
    $removed = @($record.removalRemoved | ForEach-Object { [string]$_ })
    $stored = @($record.removalStored | ForEach-Object { [string]$_ })
    $seeds = @(@($record.seedLongCastings) + @($record.seedImportantCastings) + @($record.seedShortCastings) |
        ForEach-Object { [string]$_ })
    # The whole state of the intended caster's casting: at the press's own gate
    # (Long), and compiled afterwards for Long and Important.
    $forgotten = 'Blocked:spell-no-longer-known:' + [string]$record.removalKnownCaster
    if (@($record.removalAuthored).Count -ne 5 -or
        [string]::IsNullOrEmpty([string]$record.removalKnownCaster) -or
        [string]$record.removalKnownCaster -ceq [string]$record.removalSpentCaster -or
        $null -eq $record.removalKnownBefore -or -not [bool]$record.removalKnownBefore -or
        $null -eq $record.removalKnownAfter -or [bool]$record.removalKnownAfter -or
        $null -eq $record.removalSpentSlotsBefore -or [int]$record.removalSpentSlotsBefore -le 0 -or
        $null -eq $record.removalSpentSlotsAfter -or [int]$record.removalSpentSlotsAfter -ne 0 -or
        $null -eq $record.removalSpentKnownAfter -or -not [bool]$record.removalSpentKnownAfter -or
        [string]$record.removalStatus -cne 'Unchanged' -or -not [bool]$record.removalDurable -or
        $removed.Count -ne 0 -or
        $stored -cnotcontains 'rm-known-long' -or $stored -cnotcontains 'rm-known-important' -or
        $stored -cnotcontains 'rm-spent-important' -or $stored -cnotcontains 'rm-other-book' -or
        $stored -cnotcontains 'rm-unrelated-draft' -or
        @($seeds | Where-Object { $stored -cnotcontains $_ }).Count -ne 0 -or
        [bool]$record.removalArchived -or
        $record.removalFooter -isnot [string] -or
        -not [string]::IsNullOrEmpty([string]$record.removalNotice) -or [bool]$record.removalNoticeShown -or
        -not (Test-KbpEvidenceText $record.removalForgottenAdmission $forgotten) -or
        -not (Test-KbpEvidenceText $record.removalForgottenReadiness $forgotten) -or
        -not (Test-KbpEvidenceText $record.removalForgottenImportantReadiness $forgotten)) {
        throw "The $Label did not keep every saved casting with the forgotten spell's own blocked for that reason: $path"
    }
    # The ordinary run evaluated the whole plan (Long holds the seed
    # and the forgotten casting), the unrelated Draft still blocks, every other
    # casting kept its saved intent and order, and the press changed
    # no resource pool.
    $longPlan = @($record.removalLongPlan | ForEach-Object { [string]$_ } | Sort-Object)
    $seedLong = @(@($record.seedLongCastings) + @('rm-known-long') | ForEach-Object { [string]$_ } | Sort-Object)
    if (($longPlan -join ',') -cne ($seedLong -join ',') -or
        -not ([string]$record.removalBlockerReadiness).StartsWith('Draft:', [StringComparison]::Ordinal) -or
        -not [bool]$record.removalIntentKept -or
        [string]::IsNullOrEmpty([string]$record.removalPoolsBefore) -or
        [string]$record.removalPoolsAfter -cne [string]$record.removalPoolsBefore) {
        throw "The $Label's press did not evaluate the whole plan with every other intent, blocker and resource unchanged: $path"
    }
}

# A field of the party record, of exactly the JSON type asked for: the text
# "false" is not a boolean and "0" is not a count. Throws the field's name.
# By its characters: the operators of Windows PowerShell overlook some.
function Test-KbpEvidenceText([string]$Left, [string]$Right) { return [string]::Equals($Left, $Right, [StringComparison]::Ordinal) }

function Read-KbpPartyField($Owner, [string]$Name, [string]$Type, [string]$At = '') {
    $property = if ($Owner -is [Management.Automation.PSCustomObject]) { $Owner.PSObject.Properties[$Name] }
    if ($null -eq $property -or -not (Test-KbpEvidenceText $property.Name $Name)) { throw "$At$Name`: missing" }
    $value = $property.Value
    $valid = switch ($Type) {
        'bool' { $value -is [bool] }
        'count' { $value -is [int] -or $value -is [long] }
        'text' { $value -is [string] }
        'object' { $value -is [Management.Automation.PSCustomObject] }
        'list' { $value -is [array] }
        'ids' { $value -is [array] -and
            @($value | Where-Object { $_ -isnot [string] -or [string]::IsNullOrWhiteSpace($_) }).Count -eq 0 -and
            [Collections.Generic.HashSet[string]]::new([string[]]$value, [StringComparer]::Ordinal).Count -eq $value.Count }
    }
    if (-not $valid) { throw "$At$Name`: not $Type" }
    return ,$value
}

# Why the party record does not stand for a PASS; nothing when it does. The
# rules are PartyChangeRecord.Violations, applied again to the raw fields and
# to the files themselves; party-change-cases.json holds both to the same.
function Get-KbpPartyRecordProblem {
    param($Record, [string]$RunId, [string]$Directory)
    # The same texts, in any order; one text never stands for several.
    $same = { param($Left, $Right)
        $a = [string[]]@($Left); $b = [string[]]@($Right)
        if ($a.Length -ne $b.Length) { return $false }
        [Array]::Sort($a, [StringComparer]::Ordinal); [Array]::Sort($b, [StringComparer]::Ordinal)
        for ($at = 0; $at -lt $a.Length; $at++) { if (-not [string]::Equals($a[$at], $b[$at], [StringComparison]::Ordinal)) { return $false } }
        return $true
    }
    # Left without Right.
    $less = { param($Left, $Right)
        $rest = [Collections.Generic.HashSet[string]]::new([string[]]@($Left), [StringComparer]::Ordinal)
        $rest.ExceptWith([string[]]@($Right))
        return @($rest)
    }
    try {
        if ((Read-KbpPartyField $Record 'schemaVersion' 'count') -ne 2) { return 'schemaVersion' }
        if (-not (Test-KbpEvidenceText (Read-KbpPartyField $Record 'runId' 'text') $RunId)) { return 'runId' }
        if (-not (Test-KbpEvidenceText (Read-KbpPartyField $Record 'standIn' 'text') ('stand-in:Player.DetachPartyMember+AttachPartyMember+' +
                'InvalidateCharacterLists;not-a-capital-visit;never-saved'))) { return 'standIn' }
        foreach ($name in @('failures', 'cleanupFailures', 'unresolved', 'violations')) {
            if ((Read-KbpPartyField $Record $name 'list').Count -ne 0) { return $name }
        }
        if ((Read-KbpPartyField $Record 'runsStarted' 'count') -ne 0) { return 'runsStarted' }
        foreach ($name in @('awayQuestionShown', 'awayQuestionCancelled', 'backQuestionShown', 'backQuestionCancelled',
                'savedPlanClosed', 'workspaceClosed', 'partyRestored')) {
            if (-not (Read-KbpPartyField $Record $name 'bool')) { return $name }
        }

        $stages = @{}; $party = @{}
        foreach ($name in @('full', 'away', 'back')) {
            $stages[$name] = Read-KbpPartyField $Record $name 'object'
            $party[$name] = Read-KbpPartyField $stages[$name] 'party' 'ids' "$name."
        }
        if ($party.away.Count -eq 0 -or @(& $less $party.away $party.full).Count -ne 0) { return 'away.party' }
        # Exactly those who left, and nobody else, neither more nor fewer.
        $detached = Read-KbpPartyField $Record 'detached' 'ids'
        if ($detached.Count -eq 0 -or
            -not (& $same $detached @(& $less $party.full $party.away))) { return 'detached' }
        if (-not (& $same $party.back $party.full)) { return 'back.party' }
        if ((Read-KbpPartyField $Record 'literalSolo' 'bool') -ne ($party.away.Count -eq 1)) { return 'literalSolo' }

        $long = @('party-stays', 'party-caster-away', 'party-target-away')
        foreach ($expected in @(@('full', $long, 0), @('away', @('party-stays'), 2), @('back', $long, 0))) {
            $name = $expected[0]; $stage = $stages[$name]
            if (-not (& $same (Read-KbpPartyField $stage 'graphTargets' 'ids' "$name.") $party[$name])) { return "$name.graphTargets" }
            foreach ($list in @('graphCastings', 'longPlan')) {
                if (-not (& $same (Read-KbpPartyField $stage $list 'ids' "$name.") $expected[1])) { return "$name.$list" }
            }
            if ((Read-KbpPartyField $stage 'graphHidden' 'count' "$name.") -ne $expected[2]) { return "$name.graphHidden" }
            if ((Read-KbpPartyField $stage 'storedDiff' 'text' "$name.").Length -ne 0) { return "$name.storedDiff" }
        }
        foreach ($pair in @(@('graphBeforeAwayQuestion', 'full'), @('graphBeforeBackQuestion', 'away'))) {
            if (-not (& $same (Read-KbpPartyField $Record $pair[0] 'ids') $party[$pair[1]])) { return $pair[0] }
        }
        if (-not (& $same (Read-KbpPartyField $Record 'savedPlanRows' 'ids') @($long + 'party-both-away'))) { return 'savedPlanRows' }

        # One finished picture of each state, still on disk as recorded.
        $captures = Read-KbpPartyField $Record 'captures' 'list'
        $order = @('full', 'away', 'saved-plan', 'back')
        if ($captures.Count -ne $order.Count) { return 'captures' }
        $before = ''
        for ($index = 0; $index -lt $order.Count; $index++) {
            $capture = $captures[$index]; $name = $order[$index]; $at = "captures.$name."
            if (-not (Test-KbpEvidenceText (Read-KbpPartyField $capture 'stage' 'text' $at) $name)) { return 'captures' }
            if (-not (Test-KbpEvidenceText (Read-KbpPartyField $capture 'file' 'text' $at) "party-$name.png")) { return "captures.$name.file" }
            if (-not (Read-KbpPartyField $capture 'nonBlack' 'bool' $at)) { return "captures.$name.nonBlack" }
            $sha = Read-KbpPartyField $capture 'sha256' 'text' $at
            $file = Join-Path $Directory "party-$name.png"
            if ($sha -ceq $before -or -not (Test-Path -LiteralPath $file -PathType Leaf) -or -not (Test-KbpEvidenceText (Get-KbpSha256 $file) $sha)) { return "captures.$name.sha256" }
            $bytes = [IO.File]::ReadAllBytes($file)
            if ($bytes.Length -lt 8 -or [BitConverter]::ToString($bytes, 0, 8) -cne '89-50-4E-47-0D-0A-1A-0A') { return "captures.$name.png" }
            $before = $sha
        }
    }
    catch { return $_.Exception.Message }
}

function Assert-KbpScenarioOutcome {
    param([Parameter(Mandatory = $true)]$Request)
    $scenario = [string]$Request.scenario
    $directory = [string]$Request.evidenceDirectory
    if ($scenario -ceq 'live-cast-qual-select' -or $scenario -ceq 'live-cast-qual') {
        $path = Join-Path $directory 'qual-outcome.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Qualification outcome evidence is missing.' }
        $outcome = Read-KbpJson $path
        $cast = $scenario -ceq 'live-cast-qual'
        if ([string]$outcome.runId -cne [string]$Request.runId -or [string]$outcome.scenario -cne $scenario -or
            [bool]$outcome.castingScenario -ne $cast -or @($outcome.violations).Count -ne 0 -or
            @($outcome.failures).Count -ne 0 -or $null -eq $outcome.selection -or
            -not [bool]$outcome.selection.selected -or [string]$outcome.terminalReason -cne 'completed') {
            throw "Qualification outcome evidence is inconsistent with a PASS: $path"
        }
        # The shared recipes (v1.2 E16-E20): the launcher re-reads the typed
        # Share evidence itself rather than trusting the host's verdict
        # alone.
        $policyRecipe = [string]$outcome.selection.recipe -ceq 'policy-shared-powerful'
        if ([string]$outcome.selection.recipe -ceq 'heroism-successor') {
            Assert-KbpHeroismQualificationSelection $outcome
            if ($cast -and ((@($outcome.steps.name) -join ',') -cne 'heroism-first,heroism-recast,heroism-skip' -or
                [int]$outcome.plannedSubmissions -ne 5)) {
                throw 'Heroism casting evidence does not show all three approved phases and five submissions.'
            }
        }
        $sharedRecipe = @('shared-personal', 'shared-powerful', 'policy-shared-powerful') -ccontains [string]$outcome.selection.recipe
        if ($sharedRecipe -and -not $cast -and ($null -eq $outcome.share -or -not [bool]$outcome.share.persisted)) {
            throw "Share qualification evidence does not show the per-casting Share intent persisted: $path"
        }
        if (-not $cast) { return }
        $allowance = [string]$Request.parameters.qualificationAllowance | ConvertFrom-Json
        $forecastIds = @($outcome.forecast | ForEach-Object { [string]$_.projectionId })
        if ([string]$outcome.allowanceStatus -cne 'valid' -or
            ($forecastIds -join ',') -cne (@($allowance.approvedProjectionIds) -join ',') -or
            [string]$outcome.executionMode -cne [string]$allowance.executionMode -or
            [int]$outcome.maximumSubmissions -ne [int]$allowance.maximumNativeSubmissions -or
            [int]$outcome.plannedSubmissions -gt [int]$allowance.maximumNativeSubmissions) {
            throw "Qualification evidence does not show exactly the approved projections within the budget: $path"
        }
        if ($sharedRecipe) {
            # The exact, once-charged, isolated Share contract from the raw
            # reads: the shared cast spent exactly the projection's demand,
            # which equals the independently derived one; nothing changed
            # from the post-shared read through the witness and the refused
            # shortage; the intent was persisted, a draft disarm kept the
            # casting, the baseline was unarmed, and all three steps ran.
            $share = $outcome.share
            $reads = @('reservoirBeforeShared', 'reservoirAfterShared', 'reservoirBeforeWitness',
                'reservoirAfterWitness', 'reservoirBeforeShortage', 'reservoirAfterShortage')
            $unread = $null -eq $share -or $null -eq $share.expectedSpend -or $null -eq $share.independentDemand -or
                @($reads | Where-Object { $null -eq $share.$_ }).Count -ne 0
            if ($unread -or [int]$share.expectedSpend -lt 1 -or
                [int]$share.expectedSpend -ne [int]$share.independentDemand -or
                ([int]$share.reservoirBeforeShared - [int]$share.reservoirAfterShared) -ne [int]$share.expectedSpend -or
                [int]$share.reservoirAfterShared -ne [int]$share.reservoirBeforeWitness -or
                [int]$share.reservoirBeforeWitness -ne [int]$share.reservoirAfterWitness -or
                [int]$share.reservoirAfterWitness -ne [int]$share.reservoirBeforeShortage -or
                [int]$share.reservoirBeforeShortage -ne [int]$share.reservoirAfterShortage -or
                -not [bool]$share.persisted -or -not [bool]$share.draftDisarmKeptCasting -or
                -not [string]::IsNullOrEmpty([string]$share.baselineArmed) -or [int]$share.shortageCastings -lt 1 -or
                (@($outcome.steps | ForEach-Object { [string]$_.name }) -join ',') -cne $(if ($policyRecipe) {
                    'shared,witness,shortage,cast-available' } else { 'shared,witness,shortage' })) {
                throw "Share qualification evidence does not show the exact, once-charged, isolated Share contract: $path"
            }
            if ($policyRecipe) {
                if ([int]$outcome.schemaVersion -ne 2 -or $null -eq $outcome.policy) {
                    throw "Policy qualification evidence is missing its schema-2 policy record: $path"
                }
                $policy = $outcome.policy
                $executable = @($policy.executableCastingIds | ForEach-Object { [string]$_ })
                $costIds = @($policy.projectedCosts | ForEach-Object { ([string]$_).Split('|')[0] })
                $strictOmissions = @($policy.strictOmissions | ForEach-Object { [string]$_ })
                $availableOmissions = @($policy.availableOmissions | ForEach-Object { [string]$_ })
                $available = @($outcome.steps | Where-Object { [string]$_.name -ceq 'cast-available' })
                $strict = @($outcome.steps | Where-Object { [string]$_.name -ceq 'shortage' })
                $confirmed = @($available.entries | Where-Object { [string]$_ -match '=EffectConfirmed;' } |
                    ForEach-Object { ([string]$_).Split('=')[0] })
                $strictAvailabilityChanged = @($strict.availability | Where-Object {
                    $match = [regex]::Match([string]$_, '^[^:]+:(-?\d+)>(-?\d+)$')
                    -not $match.Success -or $match.Groups[1].Value -cne $match.Groups[2].Value
                }).Count -ne 0
                if ([string]$policy.before -cne 'require-full-plan' -or
                    [string]$policy.after -cne 'cast-available' -or
                    [string]$policy.reloaded -cne 'cast-available' -or
                    [string]$policy.strictMode -cne 'Ordinary' -or
                    [string]$policy.plannerMode -cne 'ReadyCastsOnly' -or
                    [string]$policy.hudMode -cne 'ReadyCastsOnly' -or
                    -not [bool]$policy.authoredIntentPreserved -or
                    $executable.Count -lt 1 -or ($executable -join ',') -cne ($costIds -join ',') -or
                    @($policy.projectedCosts | Where-Object {
                        [string]$_ -notlike '*|native=*:*|enhancements=*:*' -or
                        [string]$_ -like '*|native=none*' }).Count -ne 0 -or
                    @($strictOmissions | Where-Object { $_ -like 'qual-short-*|*pool-exhausted:*' }).Count -lt 1 -or
                    @($availableOmissions | Where-Object { $_ -like 'qual-short-*|*pool-exhausted:*' }).Count -lt 1 -or
                    $strict.Count -ne 1 -or [bool]$strict[0].applyAllowed -or $null -ne $strict[0].terminal -or
                    @($strict[0].entries).Count -ne 0 -or $strictAvailabilityChanged -or
                    (@($strict[0].omissions | ForEach-Object { [string]$_ }) -join ',') -cne
                        ($strictOmissions -join ',') -or
                    $available.Count -ne 1 -or -not [bool]$available[0].applyAllowed -or
                    [string]$available[0].terminal -cne 'completed' -or
                    ($confirmed -join ',') -cne ($executable -join ',') -or
                    (@($available[0].omissions | ForEach-Object { [string]$_ }) -join ',') -cne
                        ($availableOmissions -join ',') -or
                    [string]$available[0].projectionId -cne [string](@($outcome.forecast |
                        Where-Object { [string]$_.name -ceq 'cast-available' })[0].projectionId) -or
                    -not ([string]$policy.noOpReason).StartsWith('nothing-to-cast:', [StringComparison]::Ordinal) -or
                    [string]$policy.globalRefusalReason -cne 'combat-active' -or
                    -not [bool]$policy.postchecksSpentNothing) {
                    throw "Policy qualification evidence does not prove strict refusal and remembered affordable execution: $path"
                }
            }
        }
        return
    }
    # Final review C6: a probe PASS is read by the launcher too. A selection
    # submits nothing; a cast used a valid allowance, submitted at most once,
    # exactly the approved projection, from the measured build it was
    # launched with, and cleaned up.
    if ($scenario -ceq 'live-cast-probe-select' -or $scenario -ceq 'live-cast-probe') {
        $path = Join-Path $directory 'probe-outcome.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Probe outcome evidence is missing.' }
        $outcome = Read-KbpJson $path
        $cast = $scenario -ceq 'live-cast-probe'
        $entries = @($outcome.invocation.entries)
        if ([string]$outcome.runId -cne [string]$Request.runId -or [bool]$outcome.castingScenario -ne $cast -or
            [string]$outcome.terminalReason -cne 'completed' -or @($outcome.violations).Count -ne 0 -or
            -not [bool]$outcome.cleanup.recorded -or @($outcome.cleanup.failures).Count -ne 0) {
            throw "Probe outcome evidence is inconsistent with a PASS: $path"
        }
        if (-not $cast) {
            if ([bool]$outcome.submitted -or $entries.Count -ne 0) { throw "A probe selection submitted a cast: $path" }
            return
        }
        $allowance = [string]$Request.parameters.probeAllowance | ConvertFrom-Json
        $approved = [string]$allowance.approvedProjectionId
        $identity = 'commit=' + [string]$Request.expectedCommit + ';package=' + [string]$Request.expectedPackageSha256 +
            ';dll=' + [string]$Request.expectedDllSha256 + ';mvid=' + [string]$allowance.assemblyMvid
        $submissions = @($entries | Where-Object { [bool]$_.nativeSubmissionReported }).Count
        if ([string]$outcome.allowanceStatus -cne 'valid' -or -not [bool]$outcome.submitted -or
            $submissions -gt 1 -or [string]$outcome.invocation.outcomeProjectionId -cne $approved -or
            [string]$outcome.submitReason -cne ('probe-submitted:' + $approved) -or
            [string]$outcome.measuredIdentity -cne $identity) {
            throw "Probe evidence does not show one submission of the approved projection by the measured build: $path"
        }
        return
    }
    if ($scenario -ceq 'live-classic-select' -or $scenario -ceq 'live-classic-cast') {
        $path = Join-Path $directory 'classic-outcome.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Classic outcome evidence is missing.' }
        $outcome = Read-KbpJson $path
        $cast = $scenario -ceq 'live-classic-cast'
        $steps = @($outcome.steps)
        if ([int]$outcome.schemaVersion -ne 2 -or [string]$outcome.runId -cne [string]$Request.runId -or
            [string]$outcome.scenario -cne $scenario -or [bool]$outcome.castingScenario -ne $cast -or
            @($outcome.violations).Count -ne 0 -or @($outcome.failures).Count -ne 0 -or
            [string]$outcome.planDigest -cnotmatch '^[0-9a-f]{64}$' -or [int]$outcome.planSteps -lt 1 -or
            [string]$outcome.executionMode -cne [string]$Request.parameters.executionMode -or
            [bool]$outcome.grantArmedAtEnd -or [int]$outcome.castingFirstRuns -ne 0) {
            throw "Classic outcome evidence is inconsistent with a PASS: $path"
        }
        if (-not $cast) {
            if ([bool]$outcome.grantConsumed -or [int]$outcome.grantAttempts -ne 0 -or [bool]$outcome.classicRunSeen) {
                throw 'A Classic selection run used a grant or ran a Classic routine.'
            }
            return
        }
        $allowance = [string]$Request.parameters.classicAllowance | ConvertFrom-Json
        if ([string]$outcome.allowanceStatus -cne 'valid' -or
            [string]$outcome.planDigest -cne [string]$allowance.approvedPlanDigest -or
            [string]$outcome.executionMode -cne [string]$allowance.executionMode -or
            [int]$outcome.planSteps -gt [int]$allowance.maximumNativeSubmissions -or
            -not [bool]$outcome.grantConsumed -or [int]$outcome.grantAttempts -ne 1 -or
            [string]$outcome.quickDisposition -cne 'Completed' -or $steps.Count -ne [int]$outcome.planSteps -or
            @($steps | Where-Object { [string]$_.finalStatus -cne 'EffectConfirmed' }).Count -ne 0) {
            throw "Classic cast evidence does not show exactly the approved plan run once under its grant: $path"
        }
        return
    }
    if ($scenario -ceq 'live-workspace-physical' -and
        [string]$Request.parameters.physicalExpectation -ceq 'problems') {
        Assert-KbpProblemNavigationOutcome -Request $Request
        return
    }
    # 0.4.2 (B): the no-input removal scenario - a cold Long press through
    # the HUD's own routine entry, refused by the session lock, then the
    # removal evidence, and the planner closed with its lease released.
    # Native UI finish: the no-input native UI scenario's own record, re-read
    # raw. Every stage: the record of this run and stage, judged clean by the
    # host, nothing cast, nothing left open, and the native and planner
    # frames it names present. The qualify stage also re-reads the window
    # switches, the native popup presenter and the game-log line.
    if ($scenario -ceq 'live-heroism-fixture-prepare') {
        Assert-KbpHeroismPreparationOutcome -Request $Request
        return
    }
    if ($scenario -ceq 'live-workspace-native-ui') {
        $path = Join-Path $directory 'native-ui.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Native UI scenario evidence is missing.' }
        $record = [IO.File]::ReadAllText($path) | ConvertFrom-Json
        $stage = [string]$Request.parameters.nativeUiStage
        if ([string]$record.RunId -cne [string]$Request.runId -or [string]$record.Stage -cne $stage -or
            @($record.violations).Count -ne 0 -or @($record.Failures).Count -ne 0 -or
            @($record.MissingCaptures).Count -ne 0 -or [int]$record.RunsStarted -ne 0 -or
            -not [bool]$record.LeaseReleasedAtEnd -or [bool]$record.FullScreenModeAtEnd -or
            -not [bool]$record.NativePopupOpened -or -not [bool]$record.PlannerOpened) {
            throw "The native UI scenario run is inconsistent with a PASS: $path"
        }
        if ([int]$record.SchemaVersion -ge 11 -and
            ($record.PSObject.Properties.Name -notcontains 'PlannerScaling' -or
                -not (Test-KbpPlannerScaling $record.PlannerScaling))) {
            throw 'Native UI planner scaling evidence is missing or invalid.'
        }
        $requiredCaptures = @('nui-hud.png', 'nui-native-popup.png', 'nui-planner-casting.png',
            'nui-planner-popup.png', 'nui-gamelog.png')
        if ([int]$record.SchemaVersion -ge 5) {
            $requiredCaptures += @('nui-resources.png', 'nui-resources-all.png')
        }
        if ([int]$record.SchemaVersion -ge 6) {
            $requiredCaptures += @('nui-resources-selected-again.png', 'nui-resources-reopened.png')
        }
        if ([int]$record.SchemaVersion -ge 9 -and $stage -ceq 'qualify') {
            $requiredCaptures += @('nui-playtest-policy-cast-available.png', 'nui-playtest-policy-require-full-plan.png')
            $labels = @($record.RefusalCastingLabels)
            $lines = @($record.GameLogPlannerLines)
            $reason = '(native-submission-disabled:runtime-test-session:live-workspace-native-ui:cf-grant-absent).'
            # Schema 9: one checkbox caption in both states. Schema 10 (0.6.12):
            # a native state button naming the CURRENT policy, and silent autosave.
            $schemaLabel = if ([int]$record.SchemaVersion -ge 10) { 'schema-10' } else { 'schema-9' }
            $castAvailableState = if ([int]$record.SchemaVersion -ge 10) { 'cast-available|Plan: Cast available' } else { 'cast-available|Require full plan' }
            $requireFullState = if ([int]$record.SchemaVersion -ge 10) { 'require-full-plan|Plan: Require full' } else { 'require-full-plan|Require full plan' }
            if ([int]$record.SchemaVersion -ge 10 -and (
                [string]$record.ResourcesSaveStatus -ceq 'Saved' -or
                ([string]$record.AvailabilityPolicyCaption -and
                    [string]$record.AvailabilityPolicyCaption -cnotin @('Plan: Cast available', 'Plan: Require full')))) {
                throw 'Native UI schema-10 policy caption or idle save text is not the schema-10 contract.'
            }
            if ($labels.Count -eq 0 -or @($labels | Select-Object -Unique).Count -ne $labels.Count -or
                $lines.Count -ne $labels.Count + 1 -or
                -not $lines[0].StartsWith(('Buff Planner: Long ' + [char]0x2014 + ' 0 cast.'), [StringComparison]::Ordinal) -or
                -not $lines[0].EndsWith($reason, [StringComparison]::Ordinal) -or
                @($record.AvailabilityStates).Count -ne 2 -or -not [bool]$record.AvailabilityIntentRestored -or
                @($record.AvailabilityStates) -cnotcontains $castAvailableState -or
                @($record.AvailabilityStates) -cnotcontains $requireFullState) {
                throw "Native UI $schemaLabel refusal summary or policy observations are incomplete."
            }
            for ($index = 0; $index -lt $labels.Count; $index++) {
                if (-not $lines[$index + 1].StartsWith(('Not cast: ' + $labels[$index] + ' ' + [char]0x2014 + ' not attempted: '), [StringComparison]::Ordinal) -or
                    -not $lines[$index + 1].EndsWith($reason, [StringComparison]::Ordinal)) {
                    throw "Native UI $schemaLabel refusal detail is missing or belongs to a different casting."
                }
            }
        }
        foreach ($capture in $requiredCaptures) {
            if (@($record.Captures) -cnotcontains $capture -or
                -not (Test-Path -LiteralPath (Join-Path $directory $capture) -PathType Leaf)) {
                throw "The native UI scenario frame $capture is missing: $path"
            }
        }
        if ($stage -ceq 'qualify') {
            $switches = @($record.Switches)
            if ($switches.Count -lt 3 -or
                @($switches | Where-Object { [bool]$_.PlannerOpenAfter -or -not [bool]$_.NativeShownAfter -or
                    -not [bool]$_.PlannerReopened -or
                    [string]$_.SelectedSourceBefore -cne [string]$_.SelectedSourceAfterReopen }).Count -ne 0 -or
                [string]$record.PlannerPopupPresenter -cne 'native-description-window' -or
                @($record.GameLogPlannerLines).Count -ne $(if ([int]$record.SchemaVersion -ge 9) { @($record.RefusalCastingLabels).Count + 1 } else { 1 }) -or
                -not [bool]$record.RoutinePressRefused) {
                throw "The native UI qualification did not show the native window switching, popup and game log: $path"
            }
        }
        return
    }
    if ($scenario -ceq 'live-workspace-removal') {
        $path = Join-Path $directory 'removal-reconcile.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Removal scenario evidence is missing.' }
        $record = Read-KbpJson $path
        if ([string]$record.runId -cne [string]$Request.runId -or @($record.violations).Count -ne 0 -or
            @($record.failures).Count -ne 0 -or
            [string]$record.press -cne 'BuffPlannerUiRoot.PressRoutineForRuntime(long)' -or
            $null -eq $record.coldSessionBeforeMoon -or -not [bool]$record.coldSessionBeforeMoon -or
            $null -eq $record.editorNeverOpenedBeforeMoon -or -not [bool]$record.editorNeverOpenedBeforeMoon -or
            @($record.seedLongCastings).Count -lt 1 -or [bool]$record.moonRunStarted -or
            -not ([string]$record.moonRefusal -like 'native-submission-disabled*') -or
            -not [bool]$record.moonWorkspaceStayedClosed -or -not [bool]$record.removalWorkspaceClosed) {
            throw "The removal scenario run is inconsistent with a PASS: $path"
        }
        Assert-KbpRemovalEvidence -Record $record -Path $path -Label 'removal scenario run'
        return
    }
    if ($scenario -ceq 'live-workspace-party') {
        $path = Join-Path $directory 'party-change.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Party scenario evidence is missing.' }
        $problem = Get-KbpPartyRecordProblem -Record (Read-KbpJson $path) -RunId ([string]$Request.runId) -Directory $directory
        if ($problem) { throw "The party scenario run is inconsistent with a PASS ($problem): $path" }
        return
    }
    if ($scenario -ceq 'live-workspace-physical' -and
        [string]$Request.parameters.physicalExpectation -ceq 'spellbook') {
        Assert-KbpSpellbookEntryOutcome -Request $Request
        return
    }
    if ($scenario -ceq 'live-workspace-physical') {
        $path = Join-Path $directory 'physical-workspace.json'
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Physical workspace evidence is missing.' }
        $record = Read-KbpJson $path
        # v1.2 casting-first gesture set: the cold moon press comes BEFORE
        # the planner is ever opened (the open is this launcher's own
        # planner hotkey, judged below); the conditional pre-steps (native
        # Escape-menu veil closes, reverse wheel recovery) are allowed beside
        # it and every requested action is still checked for its
        # acknowledgement below.
        $expectation = [string]$Request.parameters.physicalExpectation
        if ([string]::IsNullOrEmpty($expectation)) { $expectation = 'cast' }
        $expected = @('cf-moon', 'cf-routine-short', 'cf-wheel', 'cf-right-click', 'cf-inspect-wheel', 'cf-long-wheel',
            'cf-escape-inspect', 'cf-escape-close')
        if ($expectation -ceq 'select') {
            $expectedSearchSchema = if ($Request.parameters -is [System.Collections.IDictionary]) {
                if ($Request.parameters.Contains('physicalSearchSchema')) { [int]$Request.parameters['physicalSearchSchema'] } else { 1 }
            } elseif ($null -ne $Request.parameters.PSObject.Properties['physicalSearchSchema']) {
                [int]$Request.parameters.physicalSearchSchema
            } else { 1 }
            if ($expectedSearchSchema -ge 2 -and [int]$record.schemaVersion -ne 2) { throw 'New physical search requires schema 2.' }
            if ([int]$record.schemaVersion -eq 2) {
                Assert-KbpPhysicalSearchObservation $record.physicalSearch
                $expected += @('cf-search-focus','cf-search-query','cf-search-binding-text')
                foreach ($file in @('physical-cf-search-filtered.png','physical-cf-search-binding-text.png')) {
                    $shot = Join-Path $directory $file
                    if (-not (Test-Path -LiteralPath $shot -PathType Leaf) -or (Get-Item -LiteralPath $shot).Length -lt 1024) {
                        throw "Physical search screenshot missing: $file"
                    }
                }
            }
        }
        $conditional = @('cf-menu-close-1', 'cf-menu-close-2', 'cf-menu-close-3',
            'cf-wheel-back-1', 'cf-wheel-back-2')
        # 0.4.0: the combat run presses the moon in combat first; the
        # authoring run replaces the browse and description gestures with
        # the direct graph gestures (the tile click and the provider change
        # happen only when their controls are on screen).
        if ($expectation -ceq 'combat') { $expected = @('cf-moon-combat') + $expected }
        if ($expectation -ceq 'authoring') {
            $expected = @('cf-moon', 'auth-caster', 'auth-source', 'auth-add', 'auth-remove', 'auth-readd',
                'auth-arm-retarget', 'auth-retarget', 'auth-undo', 'auth-focus', 'auth-escape-focus', 'cf-escape-close')
            $conditional = @('cf-menu-close-1', 'cf-menu-close-2', 'cf-menu-close-3', 'auth-tile',
                'auth-arm-provider', 'auth-provider-caster', 'auth-provider-source', 'auth-undo-retarget')
        }
        $acknowledged = @($record.acknowledged | ForEach-Object { [string]$_ })
        if ([string]$record.runId -cne [string]$Request.runId -or @($record.violations).Count -ne 0 -or
            @($record.failures).Count -ne 0 -or -not [bool]$record.openedPhysically -or
            -not [bool]$record.castingFirst -or
            @($expected | Where-Object { $acknowledged -cnotcontains $_ }).Count -ne 0 -or
            @($acknowledged | Where-Object { ($expected + $conditional) -cnotcontains $_ }).Count -ne 0) {
            throw "Physical workspace evidence is inconsistent with a PASS: $path"
        }
        # The moon-run contract: the record judges the expectation this
        # request set; a selection run was refused BY THE LOCK and never
        # ran, a cast run ran Long once under its consumed grant.
        if ([string]$record.moonExpectation -cne $expectation) {
            throw "The physical run judged another moon expectation: $($record.moonExpectation) (expected $expectation)."
        }
        # E12 cold start, re-read from the raw record: no planner session and
        # no editor open before the press, the stored plan held Long AND
        # Important castings, the editor stayed closed, and the planner's
        # closing Escape did not open the game's own menu.
        if (-not [bool]$record.coldSessionBeforeMoon -or -not [bool]$record.editorNeverOpenedBeforeMoon -or
            @($record.seedLongCastings).Count -lt 1 -or @($record.seedImportantCastings).Count -lt 1 -or
            -not [bool]$record.moonWorkspaceStayedClosed -or $null -eq $record.escMenuOpenAfterClose -or
            [bool]$record.escMenuOpenAfterClose) {
            throw "The physical run's moon press was not a cold, closed-editor press with a clean close: $path"
        }
        # 0.4.0 (WP4) re-read from the raw record: the in-combat press found
        # the party in combat it was not in before, was refused with the
        # combat message before any dispatch, started nothing, opened
        # nothing, spent and landed nothing, and the state was cleared
        # before the ordinary press.
        if ($expectation -ceq 'combat') {
            $combatKeys = @('combatInCombatBefore', 'combatAtPress', 'combatRunStarted', 'combatEditorOpened',
                'combatDispatchRefusals', 'combatRefusal', 'combatAvailability', 'combatEffectAfter',
                'combatClearedBeforeMoon', 'classicCombatRefusal', 'classicCombatYielded', 'classicCombatRefreshes',
                'classicCombatPreviews', 'classicCombatReportChanged', 'classicCombatExecuting',
                'classicCombatProfileUnchanged')
            $names = @($record.PSObject.Properties | ForEach-Object Name)
            $availability = ([string]$record.combatAvailability).Split('>')
            if (@($combatKeys | Where-Object { $names -cnotcontains $_ }).Count -ne 0 -or
                $null -eq $record.combatInCombatBefore -or [bool]$record.combatInCombatBefore -or
                $null -eq $record.combatAtPress -or -not [bool]$record.combatAtPress -or
                $null -eq $record.combatRunStarted -or [bool]$record.combatRunStarted -or
                $null -eq $record.combatEditorOpened -or [bool]$record.combatEditorOpened -or
                $null -eq $record.combatDispatchRefusals -or [int]$record.combatDispatchRefusals -ne 0 -or
                ([string]$record.combatRefusal).IndexOf('Buff routines cannot run during combat.', [StringComparison]::Ordinal) -lt 0 -or
                $availability.Count -ne 2 -or $availability[0] -cne $availability[1] -or
                $null -eq $record.combatEffectAfter -or [bool]$record.combatEffectAfter -or
                $null -eq $record.combatClearedBeforeMoon -or -not [bool]$record.combatClearedBeforeMoon) {
                throw "The physical combat press was not refused for combat before dispatch with nothing spent: $path"
            }
            # rc4 review finding 2: the Classic route in the same combat was
            # refused at its admission - nothing yielded, refreshed, previewed,
            # reported, left executing, or written.
            if (([string]$record.classicCombatRefusal).IndexOf('Buff routines cannot run during combat.', [StringComparison]::Ordinal) -lt 0 -or
                $null -eq $record.classicCombatYielded -or [int]$record.classicCombatYielded -ne 0 -or
                $null -eq $record.classicCombatRefreshes -or [int]$record.classicCombatRefreshes -ne 0 -or
                $null -eq $record.classicCombatPreviews -or [int]$record.classicCombatPreviews -ne 0 -or
                $null -eq $record.classicCombatReportChanged -or [bool]$record.classicCombatReportChanged -or
                $null -eq $record.classicCombatExecuting -or [bool]$record.classicCombatExecuting -or
                $null -eq $record.classicCombatProfileUnchanged -or -not [bool]$record.classicCombatProfileUnchanged) {
                throw "The Classic route was not refused for combat before any preparation: $path"
            }
        }
        # 0.4.0 (WP3) re-read: every direct graph gesture did what the
        # contract says, a provider change (when exercised) kept the target
        # and was undone, the edits saved themselves, and Escape left the
        # focused casting before it closed the planner.
        if ($expectation -ceq 'authoring') {
            $flags = @('authoringBuffSelected', 'authoringAdded', 'authoringRemoved', 'authoringReadded',
                'authoringRetargeted', 'authoringUndoRestored', 'authoringFocusedBeforeEscape',
                'authoringEscapeClearedFocus', 'authoringOpenAfterFirstEscape', 'authoringDurable')
            $names = @($record.PSObject.Properties | ForEach-Object Name)
            $notTrue = @($flags | Where-Object { $names -cnotcontains $_ -or $null -eq $record.$_ -or -not [bool]$record.$_ })
            $provider = $null -ne $record.authoringProviderChanged
            if ($notTrue.Count -ne 0 -or
                $null -eq $record.authoringCountBefore -or $null -eq $record.authoringCountAfter -or
                [int]$record.authoringCountAfter -ne [int]$record.authoringCountBefore + 1 -or
                ($provider -and (-not [bool]$record.authoringProviderChanged -or
                    -not [bool]$record.authoringProviderKeptTarget -or -not [bool]$record.authoringProviderUndone))) {
                throw "The physical authoring gestures did not all behave as the direct-manipulation contract says ($($notTrue -join ', ')): $path"
            }
        }
        # 0.4.2 (B) re-read from the raw record (Assert-KbpRemovalEvidence).
        if ($expectation -ceq 'removal') {
            Assert-KbpRemovalEvidence -Record $record -Path $path -Label 'physical removal run'
        }
        # E05/E06 re-read from the raw record. D11: the earlier record judged
        # only that the description panel was active while it rendered at a
        # negative size. Now: a panel of real size on screen, titled, showing
        # exactly the chip's own native description; the physical wheel over
        # it scrolled the long native text, never closed it and never moved
        # the graph beneath. (Not part of an authoring run.)
        $inspectKeys = @('screen', 'inspectPanelWidth', 'inspectPanelHeight', 'inspectTitle', 'inspectTitleNative',
            'inspectBodyChars', 'seedShortCastings', 'routineSelected', 'graphOverflow', 'graphWheelEvidence',
            'inspectExpectedChars', 'inspectBodyNative', 'inspectOverflow', 'inspectScrollBefore',
            'inspectScrollAfter', 'longProbeChars', 'longProbeOverflow', 'longScrollBefore', 'longScrollAfter',
            'inspectOpenAfterWheels', 'graphScrollUnderInspectBefore', 'graphScrollUnderInspectAfter')
        $recordNames = @($record.PSObject.Properties | ForEach-Object Name)
        $missingInspect = @($inspectKeys | Where-Object { $recordNames -cnotcontains $_ })
        if ($expectation -ceq 'authoring') { $missingInspect = @() }
        if ($missingInspect.Count -ne 0) {
            throw "The physical run's description evidence is unread ($($missingInspect -join ', ')): $path"
        }
        $screenParts = ([string]$record.screen).Split('x')
        if ($expectation -cne 'authoring' -and (
            $screenParts.Count -ne 2 -or $null -eq $record.inspectPanelWidth -or $null -eq $record.inspectPanelHeight -or
            [double]$record.inspectPanelWidth -lt 0.25 * [double]$screenParts[0] -or
            [double]$record.inspectPanelHeight -lt 0.25 * [double]$screenParts[1] -or
            [string]::IsNullOrWhiteSpace([string]$record.inspectTitle) -or
            $null -eq $record.inspectTitleNative -or -not [bool]$record.inspectTitleNative -or
            $null -eq $record.inspectBodyNative -or -not [bool]$record.inspectBodyNative -or
            [int]$record.inspectExpectedChars -le 0 -or [int]$record.inspectBodyChars -lt [int]$record.inspectExpectedChars)) {
            throw "The physical run's description was not visibly the chip's native text: $path"
        }
        if ($expectation -cne 'authoring' -and (
            [int]$record.longProbeChars -le 0 -or [double]$record.longProbeOverflow -le 1 -or
            $null -eq $record.longScrollBefore -or $null -eq $record.longScrollAfter -or
            [double]$record.longScrollAfter -ge [double]$record.longScrollBefore - 0.001 -or
            ([double]$record.inspectOverflow -gt 1 -and ($null -eq $record.inspectScrollBefore -or
                $null -eq $record.inspectScrollAfter -or
                [double]$record.inspectScrollAfter -ge [double]$record.inspectScrollBefore - 0.001)) -or
            $null -eq $record.inspectOpenAfterWheels -or -not [bool]$record.inspectOpenAfterWheels -or
            $null -eq $record.graphScrollUnderInspectBefore -or $null -eq $record.graphScrollUnderInspectAfter -or
            [Math]::Abs([double]$record.graphScrollUnderInspectAfter - [double]$record.graphScrollUnderInspectBefore) -ge 0.001)) {
            throw "The physical run's description did not scroll its own long content in isolation: $path"
        }
        # D13: the continuous scroll REALLY scrolled - the Short tab (seeded
        # to overflow) was selected by the physical click and the wheel moved
        # the overflowing graph (every earlier run's graph fitted).
        if ($expectation -cne 'authoring' -and (
            @($record.seedShortCastings).Count -lt 14 -or $null -eq $record.routineSelected -or
            -not [bool]$record.routineSelected -or -not [bool]$record.graphOverflow -or
            [string]$record.graphWheelEvidence -cne 'scrolled')) {
            throw "The physical run's continuous scroll did not overflow and scroll under the physical wheel: $path"
        }
        if ($expectation -ceq 'select' -or $expectation -ceq 'combat' -or $expectation -ceq 'authoring' -or
            $expectation -ceq 'removal') {
            if ([bool]$record.moonRunStarted -or
                -not ([string]$record.moonRefusal -like 'native-submission-disabled*')) {
                throw "A physical selection run was not refused by the session lock: $path"
            }
        }
        elseif (-not [bool]$record.moonRunStarted -or $null -eq $record.moonGrantConsumed -or
            -not [bool]$record.moonGrantConsumed -or [int]$record.moonGrantAttempts -ne 1 -or
            [int]$record.moonRunsStarted -ne 1 -or [string]$record.moonRunRoutine -cne 'long' -or
            [string]$record.moonRunTerminal -cne 'completed' -or -not [bool]$record.longEffectAfter -or
            $null -eq $record.importantEffectAfter -or [bool]$record.importantEffectAfter) {
            throw "A physical cast run did not run Long - only Long, once - under its consumed grant: $path"
        }
        # expectedScreen is OPTIONAL: the launcher sets it only for a
        # windowed -DisplayMode, so an owner-display request has no such
        # member and a plain read throws under strict mode
        # (beta-3c1c5d4ar13-phys-sel-01: a PASS run failed here).
        $parameters = $Request.parameters
        $expectedScreen = if ($parameters -is [System.Collections.IDictionary]) {
            if ($parameters.Contains('expectedScreen')) { [string]$parameters['expectedScreen'] } else { '' }
        }
        elseif ($null -ne $parameters -and $null -ne $parameters.PSObject.Properties['expectedScreen']) {
            [string]$parameters.expectedScreen
        }
        else { '' }
        if (-not [string]::IsNullOrEmpty($expectedScreen) -and [string]$record.screen -cne $expectedScreen) {
            throw "The physical run judged another screen: $($record.screen) (expected $expectedScreen)."
        }
        # The launcher's own facts: it sent the planner hotkey, the host did
        # not fall back to its programmatic open, and every request of the
        # run is one of the judged or conditional actions.
        $orchestration = Read-KbpJson (Join-Path $directory 'orchestration.json')
        $orchestrationNames = @($orchestration.PSObject.Properties | ForEach-Object Name)
        if ($orchestrationNames -cnotcontains 'plannerHotkeySentAtUtc' -or
            [string]::IsNullOrEmpty([string]$orchestration.plannerHotkeySentAtUtc) -or
            $orchestrationNames -cnotcontains 'kingmakerProcessId' -or
            (Test-Path -LiteralPath (Join-Path $directory 'programmatic-open.json'))) {
            throw 'The physical run was not opened through the planner hotkey this launcher sent.'
        }
        $requestNames = @(Get-ChildItem -LiteralPath $directory -Filter 'physical-input-*.json' -File |
            Where-Object { $_.Name -notlike '*.ack.json' } |
            ForEach-Object { $_.Name -replace '^physical-input-', '' -replace '\.json$', '' } | Sort-Object)
        $allowed = @($expected + $conditional | Sort-Object)
        if (@($requestNames | Where-Object { $allowed -cnotcontains $_ }).Count -ne 0) {
            throw "The physical run requested actions outside the physical contract: $($requestNames -join ',')"
        }
        foreach ($actionId in $requestNames) {
            $requestPath = Join-Path $directory ('physical-input-{0}.json' -f $actionId)
            $ackPath = Join-Path $directory ('physical-input-{0}.ack.json' -f $actionId)
            if (-not (Test-Path -LiteralPath $requestPath -PathType Leaf) -or
                -not (Test-Path -LiteralPath $ackPath -PathType Leaf)) {
                throw "Physical action $actionId has no request or no acknowledgement."
            }
            $sent = Read-KbpJson $requestPath
            $ack = Read-KbpJson $ackPath
            $failed = @($ack.PSObject.Properties | ForEach-Object Name) -ccontains 'deliveryFailed' -and [bool]$ack.deliveryFailed
            if ([string]$sent.runId -cne [string]$Request.runId -or [string]$ack.runId -cne [string]$Request.runId -or
                [string]$sent.actionId -cne $actionId -or [string]$ack.actionId -cne $actionId -or
                [string]$ack.action -cne [string]$sent.action -or $failed) {
                throw "Physical action $actionId was not delivered as the game requested it."
            }
            if ($actionId -ceq 'cf-search-focus' -and [string]$sent.action -cne 'click') {
                throw 'Search focus was not physically clicked.'
            }
            if ($actionId -ceq 'cf-search-query' -or $actionId -ceq 'cf-search-binding-text') {
                $text = if ($actionId -ceq 'cf-search-query') { [string]$record.physicalSearch.query } else { 'b' }
                if ([string]$sent.action -cne 'type' -or [string]$sent.text -cne $text -or [string]$ack.text -cne $text) {
                    throw 'Physical search text differs from its single-shot request/ACK.'
                }
            }
            if ([string]$ack.processId -cne [string]$orchestration.kingmakerProcessId) {
                throw "Physical action $actionId was acknowledged for another process."
            }
        }
        foreach ($ackFile in @(Get-ChildItem -LiteralPath $directory -Filter 'physical-input-*.ack.json' -File)) {
            $ack = Read-KbpJson $ackFile.FullName
            if (@($ack.PSObject.Properties | ForEach-Object Name) -ccontains 'deliveryFailed' -and [bool]$ack.deliveryFailed) {
                throw "A physical action failed delivery: $($ackFile.Name)"
            }
        }
        return
    }
}

# Review C5: a casting allowance names the compatibility profile, its exact
# identity digest (the external mod copies) and the WORKING save it was
# approved for. Checked against the profile and save pair this launcher
# resolved, before anything is deployed. $null when they match.
function Get-KbpAllowanceFixtureBindingRefusal {
    param([string]$AllowanceJson, [string]$ProfileId, [string]$CompatibilityIdentity, [string]$WorkingSaveSha256,
        # Final review C7: an allowance that names its fixture campaign names
        # the WORKING save's campaign.
        [string]$FixtureGameId)
    try { $allowance = $AllowanceJson | ConvertFrom-Json }
    catch { return 'unreadable' }
    if ($null -eq $allowance) { return 'unreadable' }
    if ([string]::IsNullOrEmpty($ProfileId) -or [string]$allowance.compatibilityProfileId -cne $ProfileId) { return 'profile' }
    if ([string]::IsNullOrEmpty($CompatibilityIdentity) -or
        [string]$allowance.compatibilityIdentity -cne $CompatibilityIdentity) { return 'compatibility-identity' }
    if ([string]::IsNullOrEmpty($WorkingSaveSha256) -or
        [string]$allowance.workingSaveSha256 -cne $WorkingSaveSha256) { return 'working-save' }
    if (@($allowance.PSObject.Properties | ForEach-Object Name) -ccontains 'fixtureGameId' -and
        ([string]::IsNullOrEmpty($FixtureGameId) -or [string]$allowance.fixtureGameId -cne $FixtureGameId)) {
        return 'fixture-game-id'
    }
    return $null
}

# This session's physical display geometry, measured in a separate DPI-aware
# process (this process keeps its own, proven DPI context). The virtual bounds
# and monitor count let the transaction detect a newer topology change too.
function Get-KbpSessionDisplaySnapshot {
    $script = 'Add-Type -TypeDefinition ''using System; using System.Runtime.InteropServices; public static class KbpDisplayProbe { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index); }''; [void][KbpDisplayProbe]::SetProcessDPIAware(); $v=@([KbpDisplayProbe]::GetSystemMetrics(0),[KbpDisplayProbe]::GetSystemMetrics(1),[KbpDisplayProbe]::GetSystemMetrics(76),[KbpDisplayProbe]::GetSystemMetrics(77),[KbpDisplayProbe]::GetSystemMetrics(78),[KbpDisplayProbe]::GetSystemMetrics(79),[KbpDisplayProbe]::GetSystemMetrics(80)); $v -join ''|'''
    # Encoded: the embedded quotes survive the child command line intact.
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
    $output = @(& powershell.exe -NoProfile -NonInteractive -EncodedCommand $encoded 2>$null)
    $line = [string]($output | Select-Object -Last 1)
    $parts = @($line -split '\|')
    if ($parts.Count -ne 7 -or @($parts | Where-Object { $_ -notmatch '^-?[0-9]{1,6}$' }).Count -ne 0) {
        throw "The session display geometry could not be measured: $line"
    }
    return [pscustomobject][ordered]@{
        primarySize = $parts[0] + 'x' + $parts[1]
        primaryWidth = [int]$parts[0]; primaryHeight = [int]$parts[1]
        virtualLeft = [int]$parts[2]; virtualTop = [int]$parts[3]
        virtualWidth = [int]$parts[4]; virtualHeight = [int]$parts[5]
        monitorCount = [int]$parts[6]
    }
}

function Get-KbpSessionDisplaySize {
    return [string](Get-KbpSessionDisplaySnapshot).primarySize
}

# Whether a <width>x<height> window fits the display.
function Test-KbpPlannerScaling($Scaling) {
    if ($null -eq $Scaling) { return $false }
    foreach ($name in @('schemaVersion','pixelWidth','pixelHeight','rootOwners','nestedOwners',
            'automaticRootOwner','canvasScale','logicalWidth','logicalHeight','projectedWidth','projectedHeight','valid')) {
        if ($Scaling.PSObject.Properties.Name -notcontains $name) { return $false }
    }
    $width = [double]$Scaling.pixelWidth
    $height = [double]$Scaling.pixelHeight
    $factor = [Math]::Max(1.0, [Math]::Min($width / 1920.0, $height / 1080.0))
    return $Scaling.schemaVersion -eq 1 -and $width -gt 0 -and $height -gt 0 -and
        $Scaling.rootOwners -eq 1 -and $Scaling.nestedOwners -eq 0 -and
        $Scaling.valid -eq $true -and $Scaling.automaticRootOwner -eq $true -and
        [Math]::Abs($Scaling.canvasScale - $factor) -lt 0.001 -and
        [Math]::Abs($Scaling.logicalWidth * $factor - $width) -le 2 -and
        [Math]::Abs($Scaling.logicalHeight * $factor - $height) -le 2 -and
        [Math]::Abs($Scaling.projectedWidth - $width) -le 2 -and
        [Math]::Abs($Scaling.projectedHeight - $height) -le 2
}

function Test-KbpDisplayModeSupported {
    param([Parameter(Mandatory = $true)][string]$Size, [Parameter(Mandatory = $true)][string]$DisplaySize)
    if ($Size -notmatch '^([0-9]+)x([0-9]+)$') { return $false }
    $width = [int]$Matches[1]; $height = [int]$Matches[2]
    if ($DisplaySize -notmatch '^([0-9]+)x([0-9]+)$') { return $false }
    return $width -le [int]$Matches[1] -and $height -le [int]$Matches[2]
}

# Unity's own launch arguments for a borderless window of an exact size
# (none for the owner's settings).
function Get-KbpDisplayModeArguments {
    param([string]$Size)
    if ([string]::IsNullOrEmpty($Size)) { return @() }
    if ($Size -notmatch '^([0-9]+)x([0-9]+)$') { throw "Display size is invalid: $Size" }
    return @('-screen-fullscreen', '0', '-popupwindow', '-screen-width', $Matches[1], '-screen-height', $Matches[2])
}

function Get-KbpRequestExpectedScreen {
    param([Parameter(Mandatory = $true)]$Request)
    $parameters = $Request.parameters
    $value = if ($parameters -is [System.Collections.IDictionary]) {
        if ($parameters.Contains('expectedScreen')) { [string]$parameters['expectedScreen'] } else { '' }
    }
    elseif ($null -ne $parameters -and
        $null -ne $parameters.PSObject.Properties['expectedScreen']) {
        [string]$parameters.expectedScreen
    }
    else { '' }
    return $value
}

# Reads the PNG signature and IHDR dimensions directly. No image library or
# dependency is needed, and truncated/non-PNG evidence fails closed.
function Get-KbpPngDimensions {
    param([Parameter(Mandatory = $true)][string]$Path)
    $resolved = (Resolve-Path -LiteralPath $Path -ErrorAction Stop).ProviderPath
    $stream = [IO.File]::Open($resolved, [IO.FileMode]::Open,
        [IO.FileAccess]::Read, [IO.FileShare]::Read)
    try {
        $bytes = New-Object byte[] 24
        $offset = 0
        while ($offset -lt $bytes.Length) {
            $read = $stream.Read($bytes, $offset, $bytes.Length - $offset)
            if ($read -le 0) { throw "PNG header is truncated: $Path" }
            $offset += $read
        }
    }
    finally { $stream.Dispose() }
    $signature = @(137, 80, 78, 71, 13, 10, 26, 10)
    for ($index = 0; $index -lt $signature.Count; $index++) {
        if ([int]$bytes[$index] -ne $signature[$index]) { throw "PNG signature is invalid: $Path" }
    }
    if ([Text.Encoding]::ASCII.GetString($bytes, 12, 4) -cne 'IHDR') {
        throw "PNG IHDR is missing: $Path"
    }
    $widthBytes = [byte[]]@($bytes[19], $bytes[18], $bytes[17], $bytes[16])
    $heightBytes = [byte[]]@($bytes[23], $bytes[22], $bytes[21], $bytes[20])
    $width = [BitConverter]::ToUInt32($widthBytes, 0)
    $height = [BitConverter]::ToUInt32($heightBytes, 0)
    if ($width -eq 0 -or $height -eq 0) { throw "PNG dimensions are invalid: $Path" }
    return [pscustomobject]@{ width = [int]$width; height = [int]$height
        size = [string]$width + 'x' + [string]$height }
}

# Correlates the requested window size with the game's screen assertion, the
# native UI record and every full-screen PNG named by that record. This is a
# content-state/size check, not a claim of pixel correctness.
function Assert-KbpExpectedScreenEvidence {
    param([Parameter(Mandatory = $true)]$Request,
        [Parameter(Mandatory = $true)]$Result)
    $expected = Get-KbpRequestExpectedScreen $Request
    if ([string]::IsNullOrEmpty($expected)) { return $null }
    if ($expected -notmatch '^(?<width>[0-9]{3,5})x(?<height>[0-9]{3,5})$') {
        throw "Requested screen size is invalid: $expected"
    }
    $expectedWidth = [int]$Matches.width
    $expectedHeight = [int]$Matches.height
    $scenario = [string]$Request.scenario
    $unityEvidence = $null
    if ($scenario -ceq 'live-workspace-physical') {
        $physicalPath = Join-Path ([string]$Request.evidenceDirectory) 'physical-workspace.json'
        $physical = Read-KbpJson $physicalPath
        if ([string]$physical.screen -cne $expected) {
            throw "The physical workspace record has screen $($physical.screen), expected $expected."
        }
        $unityEvidence = [string]$physical.screen
    }
    else {
        $screenAssertions = @($Result.assertions | Where-Object { [string]$_.id -ceq 'screen-size' })
        if ($screenAssertions.Count -ne 1 -or [string]$screenAssertions[0].status -cne 'PASS' -or
            [string]$screenAssertions[0].expected -cne $expected -or
            -not ([string]$screenAssertions[0].observed).StartsWith($expected + ';',
                [StringComparison]::Ordinal)) {
            throw "The Unity screen-size assertion does not prove $expected."
        }
        $unityEvidence = [string]$screenAssertions[0].observed
    }

    $pngs = New-Object System.Collections.Generic.List[object]
    $nativeScreen = $null
    if ($scenario -ceq 'live-workspace-native-ui') {
        $nativePath = Join-Path ([string]$Request.evidenceDirectory) 'native-ui.json'
        $native = Read-KbpJson $nativePath
        $nativeScreen = [string]$native.ScreenWidth + 'x' + [string]$native.ScreenHeight
        if ([int]$native.ScreenWidth -ne $expectedWidth -or
            [int]$native.ScreenHeight -ne $expectedHeight) {
            throw "The native UI record has screen $nativeScreen, expected $expected."
        }
        foreach ($name in @($native.Captures | ForEach-Object { [string]$_ } |
                Select-Object -Unique)) {
            if ([string]::IsNullOrWhiteSpace($name)) { throw 'The native UI record names an empty capture.' }
            $capturePath = Join-Path ([string]$Request.evidenceDirectory) $name
            $dimensions = Get-KbpPngDimensions $capturePath
            if ([int]$dimensions.width -ne $expectedWidth -or
                [int]$dimensions.height -ne $expectedHeight) {
                throw "Native UI PNG $name is $($dimensions.size), expected $expected."
            }
            $pngs.Add([ordered]@{ file = $name; width = [int]$dimensions.width
                height = [int]$dimensions.height; sha256 = Get-KbpSha256 $capturePath })
        }
        if ($pngs.Count -eq 0) { throw 'The native UI record names no PNG captures.' }
    }
    $evidence = [ordered]@{
        schemaVersion = 1; runId = [string]$Request.runId; scenario = $scenario
        requested = $expected; unityObserved = $unityEvidence
        nativeUiObserved = $nativeScreen; pngCount = $pngs.Count; pngs = $pngs.ToArray()
        boundary = 'Unity screen assertion plus native record and PNG IHDR dimensions; no pixel-correctness claim'
        verifiedAtUtc = [DateTime]::UtcNow.ToString('o')
    }
    Write-KbpJsonAtomic (Join-Path ([string]$Request.evidenceDirectory) 'screen-validation.json') $evidence
    return [pscustomobject]$evidence
}

# The classic cast allowance (kind kbp-classic-cast, schema 2) must name this
# run, this build, one casting mode (the launcher's), a 1..24 budget and a
# purpose; its profile, identity and WORKING save are checked by
# Get-KbpAllowanceFixtureBindingRefusal once they are resolved.
function Get-KbpClassicAllowanceBuildRefusal {
    param([string]$AllowanceJson, [string]$RunId, $BuildManifest, [string]$ExecutionMode)
    try { $allowance = $AllowanceJson | ConvertFrom-Json }
    catch { return 'unreadable' }
    if ($null -eq $allowance) { return 'unreadable' }
    $names = @($allowance.PSObject.Properties | ForEach-Object Name)
    foreach ($required in @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'executionMode', 'routineId', 'approvedPlanDigest',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')) {
        if ($names -cnotcontains $required) { return "missing:$required" }
    }
    if (-not ($allowance.schemaVersion -is [int] -or $allowance.schemaVersion -is [long]) -or
        [int]$allowance.schemaVersion -ne 2) { return 'schema' }
    if ([string]$allowance.kind -cne 'kbp-classic-cast') { return 'kind' }
    if ([string]$allowance.runId -cne $RunId) { return 'run-id' }
    if ([string]$allowance.sourceCommit -cne [string]$BuildManifest.commit) { return 'commit' }
    if ([string]$allowance.packageSha256 -cne [string]$BuildManifest.packageSha256) { return 'package' }
    if ([string]$allowance.dllSha256 -cne [string]$BuildManifest.dllSha256) { return 'dll' }
    if ([string]$allowance.assemblyMvid -cne [string]$BuildManifest.assemblyMvid) { return 'mvid' }
    if (@('instant', 'animated') -cnotcontains [string]$allowance.executionMode) { return 'execution-mode' }
    if (-not [string]::IsNullOrEmpty($ExecutionMode) -and [string]$allowance.executionMode -cne $ExecutionMode) {
        return 'execution-mode-differs'
    }
    if ([string]$allowance.routineId -cne 'long') { return 'routine' }
    if ([string]$allowance.approvedPlanDigest -cnotmatch '^[0-9a-f]{64}$') { return 'plan-digest' }
    if (-not ($allowance.maximumNativeSubmissions -is [int] -or $allowance.maximumNativeSubmissions -is [long]) -or
        [int]$allowance.maximumNativeSubmissions -lt 1 -or [int]$allowance.maximumNativeSubmissions -gt 24) {
        return 'submissions'
    }
    $bindingFormat = Get-KbpAllowanceBindingFormatRefusal -Allowance $allowance
    if ($null -ne $bindingFormat) { return $bindingFormat }
    return Get-KbpAllowanceShapeRefusal -Allowance $allowance -Kind classic
}

function Get-KbpCfAllowanceBuildRefusal {
    param([string]$AllowanceJson, [string]$RunId, $BuildManifest, [string]$ExecutionMode)
    try { $allowance = $AllowanceJson | ConvertFrom-Json }
    catch { return 'unreadable' }
    if ($null -eq $allowance) { return 'unreadable' }
    $names = @($allowance.PSObject.Properties | ForEach-Object Name)
    foreach ($required in @('schemaVersion', 'kind', 'runId', 'sourceCommit', 'packageSha256', 'dllSha256',
            'assemblyMvid', 'fixtureGameId', 'executionMode', 'routineId', 'approvedPlanDigest',
            'maximumNativeSubmissions', 'approvedBy', 'authority', 'compatibilityProfileId',
            'compatibilityIdentity', 'workingSaveSha256', 'purpose')) {
        if ($names -cnotcontains $required) { return "missing:$required" }
    }
    if (-not ($allowance.schemaVersion -is [int] -or $allowance.schemaVersion -is [long]) -or
        [int]$allowance.schemaVersion -ne 1) { return 'schema' }
    if ([string]$allowance.kind -cne 'kbp-cf-physical-cast') { return 'kind' }
    if ([string]$allowance.runId -cne $RunId) { return 'run-id' }
    if ([string]$allowance.sourceCommit -cne [string]$BuildManifest.commit) { return 'commit' }
    if ([string]$allowance.packageSha256 -cne [string]$BuildManifest.packageSha256) { return 'package' }
    if ([string]$allowance.dllSha256 -cne [string]$BuildManifest.dllSha256) { return 'dll' }
    if ([string]$allowance.assemblyMvid -cne [string]$BuildManifest.assemblyMvid) { return 'mvid' }
    if (@('instant', 'animated') -cnotcontains [string]$allowance.executionMode) { return 'execution-mode' }
    if (-not [string]::IsNullOrEmpty($ExecutionMode) -and [string]$allowance.executionMode -cne $ExecutionMode) {
        return 'execution-mode-differs'
    }
    if (@('long', 'important', 'short') -cnotcontains [string]$allowance.routineId) { return 'routine' }
    if ([string]$allowance.approvedPlanDigest -cnotmatch '^[0-9a-f]{64}$') { return 'plan-digest' }
    if (-not ($allowance.maximumNativeSubmissions -is [int] -or $allowance.maximumNativeSubmissions -is [long]) -or
        [int]$allowance.maximumNativeSubmissions -lt 1 -or [int]$allowance.maximumNativeSubmissions -gt 24) {
        return 'submissions'
    }
    $bindingFormat = Get-KbpAllowanceBindingFormatRefusal -Allowance $allowance
    if ($null -ne $bindingFormat) { return $bindingFormat }
    return Get-KbpAllowanceShapeRefusal -Allowance $allowance -Kind cf
}

# Advanced-copy binding: the pair found by name must be exactly the pair the
# guarded bootstrap published - the immutable BASELINE bytes, the same
# WORKING file and the same campaign - from exactly one completed advanced
# bootstrap. Any other advanced-named save, a second bootstrap, or a
# changed BASELINE is refused before anything is deployed or launched.
function Assert-KbpAdvancedFixtureBinding {
    param(
        [Parameter(Mandatory = $true)]$Pair,
        [string]$FixtureStateRoot = (Join-Path $script:KbpLabRoot 'runtime-fixture-state')
    )
    if (-not (Test-Path -LiteralPath $FixtureStateRoot -PathType Container)) {
        throw 'Advanced fixture binding: the fixture state root is missing.'
    }
    $bound = New-Object System.Collections.Generic.List[object]
    foreach ($runRoot in @(Get-ChildItem -LiteralPath $FixtureStateRoot -Directory -Force)) {
        $transactionPath = Join-Path $runRoot.FullName 'transaction.json'
        if (-not (Test-Path -LiteralPath $transactionPath -PathType Leaf)) { continue }
        $transaction = Read-KbpJson $transactionPath
        if ([string]$transaction.status -cne 'Completed') { continue }
        $manifestPath = [string]$transaction.manifestPath
        if ([string]::IsNullOrWhiteSpace($manifestPath) -or
            -not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { continue }
        $manifest = Read-KbpJson $manifestPath
        if ([string]$manifest.baseline.fileName -cnotmatch '^Manual_[0-9]+_KBP_ADVANCED_BASELINE\.zks$') { continue }
        $bound.Add([pscustomobject]@{
            runId = [string]$transaction.runId; manifestPath = $manifestPath; manifest = $manifest
        })
    }
    if ($bound.Count -ne 1) {
        throw "Advanced fixture binding requires exactly one completed advanced bootstrap; found $($bound.Count)."
    }
    $record = $bound[0]
    if ([string]$record.manifest.baseline.fileName -cne [string]$Pair.baseline.fileName -or
        [string]$record.manifest.baseline.sha256 -cne [string]$Pair.baseline.sha256 -or
        [string]$record.manifest.working.fileName -cne [string]$Pair.working.fileName -or
        [string]$record.manifest.gameId -cne [string]$Pair.working.gameId -or
        [string]$record.manifest.gameId -cne [string]$Pair.baseline.gameId) {
        throw 'The advanced save pair does not match its bootstrap manifest (baseline bytes, file names or campaign).'
    }
    return $record
}

# The identity of a compatibility profile as a run used it: every mod entry
# (directory, version, directory manifest, file count, bytes) and the
# profile id, as one SHA-256. Evidence from a run with another identity
# never qualifies a later run.
function Get-KbpCompatibilityIdentityDigest {
    param([Parameter(Mandatory = $true)]$Profile, $Loader)
    $lines = @('profile|' + [string]$Profile.profileId) + @(@($Profile.mods) | ForEach-Object {
        [string]$_.directoryName + '|' + [string]$_.version + '|' + [string]$_.directoryManifestSha256 + '|' +
            [string]$_.fileCount + '|' + [string]$_.totalBytes
    } | Sort-Object)
    # The verified loader identity is part of the compatibility identity, so allowances and earlier passes recorded
    # under one loader are not admitted under another.
    if ($null -ne $Loader) {
        $lines += 'loader|' + [string]$Loader.loaderId
        foreach ($component in @('unityModManager', 'harmony12', 'harmony2')) {
            $lines += 'loader|' + $component + '|' + [string]$Loader.$component.version + '|' + [string]$Loader.$component.sha256
        }
    }
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($lines -join "`n") + "`n")
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($hasher.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant() }
    finally { $hasher.Dispose() }
}

# Review RC3 (mission section 9): nothing casts on the advanced copy before
# a non-casting inspection of the SAME bound pair has passed its WHOLE
# lifecycle: game PASS, harness success, owned Kingmaker exit, verified
# Mods restoration and a clean protected-save comparison, recorded in
# run-completion.json against the same fixture files and hashes, the same
# campaign, the same binding manifest and the same compatibility identity.
# Returns that inspection run id; throws when there is none.
function Assert-KbpAdvancedInspectionPassed {
    param(
        [Parameter(Mandatory = $true)]$Binding,
        [Parameter(Mandatory = $true)]$Pair,
        [Parameter(Mandatory = $true)][string]$ProfileId,
        [Parameter(Mandatory = $true)][string]$CompatibilityIdentity,
        [string]$EvidenceRoot)
    if ([string]::IsNullOrWhiteSpace($EvidenceRoot)) { $EvidenceRoot = $script:KbpRuntimeEvidenceRoot }
    $required = @('schemaVersion', 'runId', 'scenario', 'fixtureFamily', 'profileId', 'compatibilityIdentity',
        'advancedBindingManifest', 'fixture', 'gameResultStatus', 'harnessSucceeded', 'kingmakerExited',
        'restorationVerified', 'protectedSavesCompared', 'protectedSavesClean', 'complete')
    foreach ($directory in @(Get-ChildItem -LiteralPath $EvidenceRoot -Directory -ErrorAction SilentlyContinue |
            Sort-Object Name)) {
        $completionPath = Join-Path $directory.FullName 'run-completion.json'
        if (-not (Test-Path -LiteralPath $completionPath -PathType Leaf)) { continue }
        try { $completion = Read-KbpJson $completionPath } catch { continue }
        $names = @($completion.PSObject.Properties | ForEach-Object Name)
        if (@($required | Where-Object { $names -cnotcontains $_ }).Count -ne 0) { continue }
        $fixture = $completion.fixture
        if ($null -eq $fixture) { continue }
        $fixtureNames = @($fixture.PSObject.Properties | ForEach-Object Name)
        if (@('baselineFileName', 'baselineSha256', 'workingFileName', 'workingSha256', 'gameId' |
                Where-Object { $fixtureNames -cnotcontains $_ }).Count -ne 0) { continue }
        if ([string]$completion.scenario -cne 'live-advanced-inspect' -or
            [string]$completion.fixtureFamily -cne 'Advanced' -or
            [string]$completion.runId -cne $directory.Name -or
            [string]$completion.advancedBindingManifest -cne [string]$Binding.manifestPath -or
            [string]$completion.profileId -cne $ProfileId -or
            [string]$completion.compatibilityIdentity -cne $CompatibilityIdentity -or
            [string]$fixture.baselineFileName -cne [string]$Pair.baseline.fileName -or
            [string]$fixture.baselineSha256 -cne [string]$Pair.baseline.sha256 -or
            [string]$fixture.workingFileName -cne [string]$Pair.working.fileName -or
            [string]$fixture.workingSha256 -cne [string]$Pair.working.sha256 -or
            [string]$fixture.gameId -cne [string]$Pair.working.gameId) { continue }
        if ([string]$completion.gameResultStatus -ceq 'PASS' -and [bool]$completion.harnessSucceeded -and
            [bool]$completion.kingmakerExited -and [bool]$completion.restorationVerified -and
            [bool]$completion.protectedSavesCompared -and [bool]$completion.protectedSavesClean -and
            [bool]$completion.complete) {
            return [string]$completion.runId
        }
    }
    throw 'Casting on the advanced copy requires a completed live-advanced-inspect run (game PASS, owned exit, verified restoration, clean protected saves) of the same bound pair and compatibility identity first.'
}

# Which save changes a run may make. A casting qualification, its selection
# run, the native casting probe and every advanced-copy run change no save
# at all: the inspection must leave the bound WORKING bytes intact, or it
# could never qualify a later casting run (review of e7c5207..f7726c9,
# P3-4; f7726c9..1332ed8, P3-J). Other runs may change only the WORKING
# save. New save files block on the advanced copy and for every native
# casting run.
function Get-KbpProtectedSavePolicy {
    param(
        [Parameter(Mandatory = $true)][string]$Scenario,
        [Parameter(Mandatory = $true)][string]$FixtureFamily,
        [Parameter(Mandatory = $true)][string]$WorkingFileName)
    # The in-game reload and the first-open import load or read the WORKING
    # save and must leave it and the save folder untouched as well (review of
    # 1332ed8..542cd66, P1-2).
    $strict = $FixtureFamily -ceq 'Advanced' -or
        @('live-cast-qual', 'live-cast-qual-select', 'live-advanced-inspect', 'live-cast-probe',
            'live-workspace-reload', 'live-workspace-import', 'live-classic-select',
            'live-classic-cast', 'live-workspace-physical', 'live-workspace-removal',
            'live-workspace-party', 'live-workspace-native-ui') -ccontains $Scenario
    return [pscustomobject]@{
        allowedChanged = if ($strict) { @() } else { @($WorkingFileName) }
        newFilesBlocking = $FixtureFamily -ceq 'Advanced' -or
            @('live-cast-qual', 'live-cast-probe', 'live-workspace-reload', 'live-workspace-import',
                'live-classic-cast', 'live-workspace-physical', 'live-workspace-removal',
                'live-workspace-party', 'live-workspace-native-ui', 'live-heroism-fixture-prepare') -ccontains $Scenario
    }
}

# Review RC3: the whole-run terminal record, written last by the launcher.
# A run is complete only when the game reported PASS, the harness itself
# succeeded, Kingmaker exited, the Mods transaction was restored and
# verified (read from the transaction's own state) and the protected saves
# were compared clean. Later gates (advanced casting) read only this record.
function New-KbpRunCompletionRecord {
    param(
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$Scenario,
        [Parameter(Mandatory = $true)][string]$FixtureFamily,
        [Parameter(Mandatory = $true)][string]$ProfileId,
        [string]$CompatibilityIdentity,
        [string]$AdvancedBindingManifest,
        $SavePair,
        [string]$GameResultStatus,
        [bool]$HarnessSucceeded,
        [bool]$KingmakerExited,
        [string]$TransactionStatePath,
        # The launcher's own restoration failure (a failed or blocked
        # Restore-Local); never verified while it is set.
        [string]$RestoreFailure,
        [bool]$ProtectedSavesCompared,
        [string]$ProtectedSaveFailure,
        # Final review C5: a rehearsal of the manual session says so.
        [bool]$ManualRehearsal,
        # Re-review (harness): a scenario without a fixture save compares
        # no saves; focused re-review: its saves are then recorded as not
        # known (null), never as clean, and a reported failure still counts.
        [bool]$ProtectedSavesApplicable = $true)
    $restored = $false
    if (-not [string]::IsNullOrWhiteSpace($TransactionStatePath) -and
        (Test-Path -LiteralPath $TransactionStatePath -PathType Leaf)) {
        $state = Read-KbpJson $TransactionStatePath
        $restored = @($state.PSObject.Properties | ForEach-Object Name) -ccontains 'restorationVerified' -and
            [bool]$state.restorationVerified
    }
    if (-not [string]::IsNullOrWhiteSpace($RestoreFailure)) { $restored = $false }
    $game = if ([string]::IsNullOrWhiteSpace($GameResultStatus)) { 'none' } else { $GameResultStatus }
    $clean = if ($ProtectedSavesApplicable) { $ProtectedSavesCompared -and [string]::IsNullOrEmpty($ProtectedSaveFailure) }
        elseif ([string]::IsNullOrEmpty($ProtectedSaveFailure)) { $null } else { $false }
    $savesSettled = ($clean -eq $true) -or (-not $ProtectedSavesApplicable -and $null -eq $clean)
    return [ordered]@{
        schemaVersion = 1; runId = $RunId; scenario = $Scenario; fixtureFamily = $FixtureFamily
        profileId = $ProfileId
        compatibilityIdentity = if ([string]::IsNullOrWhiteSpace($CompatibilityIdentity)) { $null } else { $CompatibilityIdentity }
        advancedBindingManifest = if ([string]::IsNullOrWhiteSpace($AdvancedBindingManifest)) { $null } else { $AdvancedBindingManifest }
        fixture = if ($null -eq $SavePair) { $null } else { [ordered]@{
            baselineFileName = [string]$SavePair.baseline.fileName; baselineSha256 = [string]$SavePair.baseline.sha256
            workingFileName = [string]$SavePair.working.fileName; workingSha256 = [string]$SavePair.working.sha256
            gameId = [string]$SavePair.working.gameId } }
        gameResultStatus = $game
        harnessSucceeded = $HarnessSucceeded
        kingmakerExited = $KingmakerExited
        restorationVerified = $restored
        restorationFailure = if ([string]::IsNullOrWhiteSpace($RestoreFailure)) { $null } else { $RestoreFailure }
        protectedSavesApplicable = $ProtectedSavesApplicable
        protectedSavesCompared = $ProtectedSavesCompared
        protectedSavesClean = $clean
        manualRehearsal = $ManualRehearsal
        complete = ($game -ceq 'PASS') -and $HarnessSucceeded -and $KingmakerExited -and $restored -and $savesSettled
        completedAtUtc = [DateTime]::UtcNow.ToString('o')
    }
}
