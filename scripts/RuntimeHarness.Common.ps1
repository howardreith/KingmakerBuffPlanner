Set-StrictMode -Version Latest

# Windows PowerShell 5.1 only. PowerShell 7's ConvertFrom-Json turns the
# manifests' ISO timestamp strings into DateTime values whose re-serialization
# drops trailing fractional zeros, so exact manifest comparisons (including
# live Mods restoration verification) fail on unchanged files. Refuse rather
# than mis-verify (reproduced 2026-09-22).
if ($PSVersionTable.PSEdition -cne 'Desktop') {
    throw 'The Kingmaker runtime harness requires Windows PowerShell 5.1 (powershell.exe); PowerShell 7 JSON date conversion breaks exact manifest verification.'
}

. (Join-Path $PSScriptRoot 'Common.ps1')

$script:KbpLabRoot = 'C:\Dev\KingmakerBuffPlannerLab'
$script:KbpRuntimeStateRoot = Join-Path $script:KbpLabRoot 'runtime-state'
$script:KbpRuntimeStagingRoot = Join-Path $script:KbpLabRoot 'runtime-staging'
$script:KbpRuntimeBackupRoot = Join-Path $script:KbpLabRoot 'runtime-backups'
$script:KbpRuntimeEvidenceRoot = Join-Path $script:KbpLabRoot 'runtime-evidence'

# Another project's live lease on the same Kingmaker installation: the
# owner's KingmakerGunslinger lab replaces Mods\KingmakerGunslinger and
# launches the game while this lock exists (coordinated with that session
# on 2026-09-23; it checks this lab's deployment.lock in turn). No runtime
# transaction or local install starts while one is held.
$script:KbpForeignRuntimeLeases = @('C:\Dev\KingmakerGunslingerLab\compatibility-state\compatibility.lock')

function Assert-KbpNoForeignRuntimeLease {
    param([string[]]$LeasePaths = $script:KbpForeignRuntimeLeases)
    foreach ($lease in @($LeasePaths | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })) {
        if (Test-Path -LiteralPath $lease) {
            throw "Another project's Kingmaker runtime lease is active: $lease. Wait until it is released."
        }
    }
}

# Double-checked cross-project lease, run once this project's own lock is
# held: a foreign lease or a game process that appeared after the first
# checks refuses the operation before anything is created or moved, and this
# project's lock is released again. The other lab checks this lab's lock
# before it takes its lease, so this narrows the remaining race to that
# lab's own check-then-lease step.
function Confirm-KbpLockedWithoutForeignLease {
    param(
        [Parameter(Mandatory = $true)][string]$LockPath,
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$Token,
        [string[]]$LeasePaths = $script:KbpForeignRuntimeLeases,
        [switch]$SkipForeignLease,
        [int[]]$KnownProcessIds,
        # Final review C7: an operation on one game root (the install
        # rollback) is blocked only by a game running from that root.
        [string]$GameRoot,
        [object[]]$Processes,
        # Re-review (harness): a runtime entry re-checks the fixture lock once
        # its own lock is held, as a fixture operation re-checks this lock
        # once it holds its own, so the two can never both proceed.
        [string]$FixtureLockPath)
    try {
        Assert-KbpFixtureLockAbsent $FixtureLockPath
        if (-not $SkipForeignLease) { Assert-KbpNoForeignRuntimeLease -LeasePaths $LeasePaths }
        if (-not [string]::IsNullOrEmpty($GameRoot)) {
            if ($PSBoundParameters.ContainsKey('Processes')) {
                Assert-KbpGameRootNotRunning -GameRoot $GameRoot -Processes $Processes
            } else { Assert-KbpGameRootNotRunning -GameRoot $GameRoot }
        }
        elseif ($PSBoundParameters.ContainsKey('KnownProcessIds')) {
            Assert-KbpNotRunning -KnownProcessIds $KnownProcessIds
        } else { Assert-KbpNotRunning }
    }
    catch {
        Remove-KbpOwnedLock $LockPath $RunId $Token
        throw
    }
}

# The game's own registry key: Unity PlayerPrefs (screen size and mode) and
# the game's settings. A display-mode run restores it byte-exact.
$script:KbpGameRegistryKey = 'HKCU:\Software\Owlcat Games\Pathfinder Kingmaker'

# The game's saved graphics options override Unity's -screen-fullscreen
# command line (a windowed run launched fullscreen in
# casting-graph-qual-1080-01/-02 while claiming the windowed mode), so a
# windowed run sets the Unity screen-manager values itself, for this run
# only: the launcher snapshots the key first and restores the owner's
# values exactly afterwards (Restore-KbpRegistryValues above, verified by
# the launcher's registry-restoration check).
function Set-KbpWindowedScreenValues {
    param(
        [Parameter(Mandatory = $true)][string]$KeyPath,
        [Parameter(Mandatory = $true)][string]$Size)
    if ($Size -notmatch '^([0-9]+)x([0-9]+)$') { throw "Display size is invalid: $Size" }
    $subKey = $KeyPath -replace '^HKCU:\\', ''
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($subKey)
    try {
        $key.SetValue('Screenmanager Resolution Width_h182942802', [int]$Matches[1],
            [Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('Screenmanager Resolution Height_h2627697771', [int]$Matches[2],
            [Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('Screenmanager Fullscreen mode_h3630240806', 0,
            [Microsoft.Win32.RegistryValueKind]::DWord)
        $key.SetValue('Screenmanager Resolution Use Native_h1405027254', 0,
            [Microsoft.Win32.RegistryValueKind]::DWord)
        # The game's own options layer: its DisplayMode enum is serialized
        # as one ASCII character ('0' Windowed, '1' FullScreen - the value
        # observed on this machine while fullscreen); the Unity values
        # above alone are overridden at boot.
        $key.SetValue('DisplayMode_h1925482108', [byte[]](48),
            [Microsoft.Win32.RegistryValueKind]::Binary)
    }
    finally { $key.Dispose() }
}

function Get-KbpRegistryCanonical([string]$Kind, $Value) {
    $data = if ($Value -is [byte[]]) { [Convert]::ToBase64String([byte[]]$Value) }
        elseif ($Value -is [string[]]) { (@($Value) | ForEach-Object {
            [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$_)) }) -join ',' }
        else { [string]$Value }
    return $Kind + ':' + $data
}

# Every value under one registry key, with its kind and exact data, in a
# comparable canonical form.
function Get-KbpRegistryValueSnapshot {
    param([Parameter(Mandatory = $true)][string]$KeyPath)
    $snapshot = New-KbpNameMap
    $key = Get-Item -LiteralPath $KeyPath -ErrorAction Stop
    try {
        foreach ($name in @($key.GetValueNames() | Sort-Object)) {
            $kind = $key.GetValueKind($name)
            $value = $key.GetValue($name, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
            $snapshot[$name] = [pscustomobject]@{ kind = [string]$kind; value = $value
                canonical = Get-KbpRegistryCanonical ([string]$kind) $value }
        }
    }
    finally { $key.Dispose() }
    return $snapshot
}

function Compare-KbpRegistrySnapshot {
    param([Parameter(Mandatory = $true)]$Before, [Parameter(Mandatory = $true)]$After)
    $differences = New-Object System.Collections.Generic.List[string]
    # psbase: a value called Keys would otherwise answer for the names.
    foreach ($name in @($Before.psbase.Keys)) {
        if (-not $After.Contains($name)) { $differences.Add('removed:' + $name) }
        elseif (-not (Test-KbpSameText $After[$name].canonical $Before[$name].canonical)) { $differences.Add('changed:' + $name) }
    }
    foreach ($name in @($After.psbase.Keys)) { if (-not $Before.Contains($name)) { $differences.Add('added:' + $name) } }
    # Plain output: callers wrap it in @() (an empty result is no output).
    return $differences.ToArray()
}

# Puts every value of the key back exactly as in the snapshot (changed and
# removed values rewritten with their kind, added values deleted), then
# verifies; returns what it restored.
function Restore-KbpRegistryValues {
    param([Parameter(Mandatory = $true)][string]$KeyPath, [Parameter(Mandatory = $true)]$Snapshot)
    $differences = @(Compare-KbpRegistrySnapshot -Before $Snapshot -After (Get-KbpRegistryValueSnapshot -KeyPath $KeyPath))
    if ($differences.Count -ne 0) {
        if ($KeyPath -notmatch '^HKCU:\\(.+)$') { throw "Only HKCU keys are restored: $KeyPath" }
        $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($Matches[1], $true)
        if ($null -eq $key) { throw "Registry key is missing: $KeyPath" }
        try {
            foreach ($difference in $differences) {
                $name = $difference.Substring($difference.IndexOf(':') + 1)
                if ($difference.StartsWith('added:')) { $key.DeleteValue($name, $false) }
                else {
                    $key.SetValue($name, $Snapshot[$name].value,
                        [Microsoft.Win32.RegistryValueKind]([string]$Snapshot[$name].kind))
                }
            }
        }
        finally { $key.Dispose() }
    }
    $remaining = @(Compare-KbpRegistrySnapshot -Before $Snapshot -After (Get-KbpRegistryValueSnapshot -KeyPath $KeyPath))
    if ($remaining.Count -ne 0) { throw 'Registry restoration mismatch: ' + ($remaining -join ', ') }
    # Plain output: what was restored (nothing when the key was unchanged).
    return $differences
}

# A display-mode run's registry snapshot, kept beside its transaction: what a
# blocked or interrupted restoration needs to finish later (Restore-Local.ps1
# -RunId), and what keeps any later run or install from starting before it
# did (Assert-KbpNoUnresolvedTransaction).
function Save-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path, [Parameter(Mandatory = $true)][string]$KeyPath,
        [Parameter(Mandatory = $true)]$Snapshot, [Parameter(Mandatory = $true)][string]$RunId)
    $values = New-KbpNameMap
    foreach ($name in @($Snapshot.psbase.Keys)) {
        $entry = $Snapshot[$name]
        $data = if ($entry.value -is [byte[]]) { [Convert]::ToBase64String([byte[]]$entry.value) }
            elseif ($entry.value -is [string[]]) { ,@($entry.value) }
            else { [string]$entry.value }
        $values[$name] = [ordered]@{ kind = [string]$entry.kind; data = $data }
    }
    $file = [ordered]@{
        schemaVersion = 1; runId = $RunId; keyPath = $KeyPath; restored = $false
        savedAtUtc = [DateTime]::UtcNow.ToString('o'); values = $values
    }
    # The caller changes settings next, so it must be readable again first:
    # some names (an unnamed value, PSBase) cannot be a property here.
    $trial = $Path + '.trial'
    try {
        Write-KbpJsonAtomic $trial $file
        $lost = @(Compare-KbpRegistrySnapshot -Before $Snapshot -After (Read-KbpRegistrySnapshotFile $trial).snapshot)
        if ($lost.Count -ne 0) { throw ($lost -join ', ') }
    }
    catch { throw "The game registry cannot be kept in a snapshot that can be read again; nothing was changed: $($_.Exception.Message)" }
    finally { if (Test-Path -LiteralPath $trial) { Remove-Item -LiteralPath $trial -Force } }
    Write-KbpJsonAtomic $Path $file
}

function Read-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    $file = Read-KbpJson $Path
    # Only a JSON false may put old values back, and only a true says it is done.
    if ($file.schemaVersion -isnot [int] -or $file.schemaVersion -ne 1 -or
        $file.runId -isnot [string] -or [string]::IsNullOrWhiteSpace($file.runId) -or
        $file.keyPath -isnot [string] -or [string]::IsNullOrWhiteSpace($file.keyPath) -or
        $file.restored -isnot [bool] -or $file.values -isnot [Management.Automation.PSCustomObject]) {
        throw "Registry snapshot file is invalid: $Path"
    }
    $snapshot = New-KbpNameMap
    foreach ($property in @($file.values.PSObject.Properties)) {
        # All of them before the first is put back; exactly as written.
        $kind = @('Binary', 'None', 'DWord', 'QWord', 'MultiString', 'String', 'ExpandString' | Where-Object {
            $property.Value.kind -is [string] -and (Test-KbpSameText $_ $property.Value.kind) })
        if ($kind.Count -ne 1) { throw "Registry value kind $($property.Value.kind) cannot be restored: $($property.Name)" }
        $kind = $kind[0]
        $data = $property.Value.data
        # Data is kept as text, a list only for MultiString. A conversion would
        # turn anything else, or nothing at all, into a value nobody had.
        $wellFormed = if ($kind -ceq 'MultiString') { $data -is [array] -and @($data | Where-Object { $_ -isnot [string] }).Count -eq 0 }
            else { $data -is [string] -and ($kind -cnotin 'DWord', 'QWord' -or $data -cmatch '\A-?[0-9]{1,19}\z') }
        if (-not $wellFormed) { throw "Registry value data is not that of a ${kind}: $($property.Name)" }
        $value = switch ($kind) {
            { $_ -cin 'Binary', 'None' } { ,[Convert]::FromBase64String([string]$data) }
            'DWord' { [int][string]$data }
            'QWord' { [long][string]$data }
            'MultiString' { ,[string[]]@($data) }
            default { [string]$data }
        }
        $snapshot[$property.Name] = [pscustomobject]@{ kind = $kind; value = $value
            canonical = Get-KbpRegistryCanonical $kind $value }
    }
    return [pscustomobject]@{ keyPath = [string]$file.keyPath; restored = $file.restored
        runId = [string]$file.runId; snapshot = $snapshot }
}

function Complete-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path, [string[]]$RestoredValues)
    $file = Read-KbpJson $Path
    $file.restored = $true
    $file | Add-Member -NotePropertyName restoredAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    $file | Add-Member -NotePropertyName restoredValues -NotePropertyValue @($RestoredValues) -Force
    Write-KbpJsonAtomic $Path $file
}

function Assert-KbpRegistrySnapshotOwner($Saved, [string]$RunId, [string]$KeyPath, [string]$Path) {
    if (-not (Test-KbpSameText $Saved.runId $RunId) -or -not (Test-KbpSameText $Saved.keyPath $KeyPath)) {
        throw "Registry snapshot file does not belong to run ${RunId}: $Path"
    }
}

# Puts back a saved snapshot that is not restored yet; the game must not run.
# Only the run that took it may, and only into the key it is meant for.
function Restore-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path, [Parameter(Mandatory = $true)][string]$RunId,
        [string]$KeyPath = $script:KbpGameRegistryKey, [int[]]$KnownKingmakerProcessIds)
    $saved = Read-KbpRegistrySnapshotFile -Path $Path
    Assert-KbpRegistrySnapshotOwner $saved $RunId $KeyPath $Path
    if ($saved.restored) { return }
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Assert-KbpNotRunning -KnownProcessIds $KnownKingmakerProcessIds
    } else { Assert-KbpNotRunning }
    $restored = @(Restore-KbpRegistryValues -KeyPath $saved.keyPath -Snapshot $saved.snapshot)
    Complete-KbpRegistrySnapshotFile -Path $Path -RestoredValues $restored
    return $restored
}

# A windowed-size run does not intentionally change the Windows display
# mode. It nevertheless snapshots the relevant physical geometry while the
# runtime lock is held and verifies it after Kingmaker exits. A mismatch is
# deliberately not rewritten: it may be a newer user display change, so the
# durable pending snapshot blocks later runs for explicit review.
function Get-KbpPhysicalDisplaySnapshotValues {
    param([Parameter(Mandatory = $true)]$Snapshot)
    $required = @('primarySize', 'primaryWidth', 'primaryHeight', 'virtualLeft',
        'virtualTop', 'virtualWidth', 'virtualHeight', 'monitorCount')
    $values = [ordered]@{}
    foreach ($name in $required) {
        $property = $Snapshot.PSObject.Properties[$name]
        if ($null -eq $property) { throw "Physical display snapshot is missing $name." }
        $values[$name] = if ($name -ceq 'primarySize') { [string]$property.Value }
            else { [int]$property.Value }
    }
    if ([string]$values.primarySize -cne
        ([string]$values.primaryWidth + 'x' + [string]$values.primaryHeight) -or
        [int]$values.primaryWidth -le 0 -or [int]$values.primaryHeight -le 0 -or
        [int]$values.virtualWidth -le 0 -or [int]$values.virtualHeight -le 0 -or
        [int]$values.monitorCount -le 0) {
        throw 'Physical display snapshot has invalid geometry.'
    }
    return [pscustomobject]$values
}

function Compare-KbpPhysicalDisplaySnapshot {
    param([Parameter(Mandatory = $true)]$Before,
        [Parameter(Mandatory = $true)]$After)
    $left = Get-KbpPhysicalDisplaySnapshotValues $Before
    $right = Get-KbpPhysicalDisplaySnapshotValues $After
    $differences = New-Object System.Collections.Generic.List[string]
    foreach ($name in @('primarySize', 'primaryWidth', 'primaryHeight', 'virtualLeft',
            'virtualTop', 'virtualWidth', 'virtualHeight', 'monitorCount')) {
        if ([string]$left.$name -cne [string]$right.$name) {
            $differences.Add($name + ':' + [string]$left.$name + '->' + [string]$right.$name)
        }
    }
    return $differences.ToArray()
}

function Save-KbpPhysicalDisplaySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]$Snapshot,
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$ExpectedWindowSize)
    $values = Get-KbpPhysicalDisplaySnapshotValues $Snapshot
    Write-KbpJsonAtomic $Path ([ordered]@{
        schemaVersion = 1; kind = 'kbp-windowed-display-verification'; runId = $RunId
        expectedWindowSize = $ExpectedWindowSize; restored = $false
        savedAtUtc = [DateTime]::UtcNow.ToString('o'); original = $values
    })
}

function Read-KbpPhysicalDisplaySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    $file = Read-KbpJson $Path
    if ($file.schemaVersion -isnot [int] -or $file.schemaVersion -ne 1 -or
        [string]$file.kind -cne 'kbp-windowed-display-verification' -or $file.runId -isnot [string] -or
        [string]::IsNullOrWhiteSpace($file.runId) -or $file.restored -isnot [bool] -or
        [string]$file.expectedWindowSize -notmatch '^[0-9]{3,5}x[0-9]{3,5}$') {
        throw "Physical display snapshot file is invalid: $Path"
    }
    [void](Get-KbpPhysicalDisplaySnapshotValues $file.original)
    return $file
}

function Confirm-KbpPhysicalDisplaySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]$CurrentSnapshot,
        [switch]$Reverify)
    $file = Read-KbpPhysicalDisplaySnapshotFile -Path $Path
    if ($file.restored -and -not $Reverify) { return $file }
    $current = Get-KbpPhysicalDisplaySnapshotValues $CurrentSnapshot
    $differences = @(Compare-KbpPhysicalDisplaySnapshot -Before $file.original -After $current)
    if ($differences.Count -ne 0) {
        throw ("Physical display state changed during run $($file.runId): " +
            ($differences -join ', ') + '. Refusing to overwrite a potentially newer user change; ' +
            'the pending snapshot must be reviewed before another run.')
    }
    $file.restored = $true
    $file | Add-Member -NotePropertyName verifiedAtUtc `
        -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    $file | Add-Member -NotePropertyName observedAfter -NotePropertyValue $current -Force
    Write-KbpJsonAtomic $Path $file
    return $file
}

# Waits (bounded) until no foreign runtime lease is held; throws otherwise.
function Wait-KbpNoForeignRuntimeLease {
    param([string[]]$LeasePaths = $script:KbpForeignRuntimeLeases,
        [ValidateRange(0, 3600)][int]$TimeoutSeconds = 600, [ValidateRange(1, 60)][int]$PollSeconds = 5)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $held = @($LeasePaths | Where-Object { -not [string]::IsNullOrWhiteSpace($_) -and (Test-Path -LiteralPath $_) })
        if ($held.Count -eq 0) { return }
        if ($clock.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
            throw "Another project's Kingmaker runtime lease is still active after $TimeoutSeconds s: $($held -join ', '). The restoration waits for it (Restore-Local.ps1 -RunId finishes it)."
        }
        Start-Sleep -Seconds $PollSeconds
    }
}

# The other lab's activity signature for a live comparison window: its
# lease files, the entries of its state folders (each of its runs adds one)
# and how many Kingmaker processes run. Equal quiet signatures around a
# window mean the other lab did not start, run or end a run inside it.
function Get-KbpForeignActivitySignature {
    param([string[]]$LeasePaths = $script:KbpForeignRuntimeLeases,
        [scriptblock]$GameCount = { @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue).Count })
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($lease in @($LeasePaths | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })) {
        $parts.Add('lease=' + [bool](Test-Path -LiteralPath $lease))
        $state = Split-Path -Parent $lease
        $entries = if (Test-Path -LiteralPath $state -PathType Container) {
            @(Get-ChildItem -LiteralPath $state -Force -ErrorAction SilentlyContinue | ForEach-Object Name | Sort-Object) -join ','
        } else { '' }
        $parts.Add('entries=' + $entries)
    }
    $parts.Add('game=' + [int](& $GameCount))
    return ($parts -join ';')
}

# A live-state purity window. The owner's other lab rewrites the shared Mods
# folder under its own lease, so a comparison it overlapped proves nothing
# either way. The action runs between two snapshots of the targets. A
# change in a window the other lab left quiet fails at once. A change in a
# window it overlapped is inconclusive: the case waits for quiet and runs
# again, at most $Attempts times, and fails if it never gets a quiet window.
function Invoke-KbpLivePurityWindow {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string[]]$Targets,
        [Parameter(Mandatory = $true)][scriptblock]$Action,
        [ValidateRange(1, 5)][int]$Attempts = 3,
        [string[]]$LeasePaths = $script:KbpForeignRuntimeLeases,
        [scriptblock]$GameCount = { @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue).Count },
        [ValidateRange(0, 3600)][int]$LeaseWaitSeconds = 1800)
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        Wait-KbpNoForeignRuntimeLease -LeasePaths $LeasePaths -TimeoutSeconds $LeaseWaitSeconds
        $signatureBefore = Get-KbpForeignActivitySignature -LeasePaths $LeasePaths -GameCount $GameCount
        $before = @{}
        foreach ($target in $Targets) {
            $before[$target] = if (Test-Path -LiteralPath $target -PathType Container) {
                @(Get-KbpDirectoryManifest $target)
            } else { $null }
        }
        & $Action
        $changed = @()
        foreach ($target in $Targets) {
            $after = if (Test-Path -LiteralPath $target -PathType Container) {
                @(Get-KbpDirectoryManifest $target)
            } else { $null }
            if (($null -eq $before[$target]) -ne ($null -eq $after) -or
                ($null -ne $after -and -not (Test-KbpManifestEqual @($before[$target]) @($after)))) {
                $changed += @($target)
            }
        }
        $signatureAfter = Get-KbpForeignActivitySignature -LeasePaths $LeasePaths -GameCount $GameCount
        if (@($changed).Count -eq 0) { return }
        $quiet = $signatureBefore -ceq $signatureAfter -and $signatureBefore -notmatch 'lease=True' -and
            $signatureBefore -match ';game=0$'
        if ($quiet) { throw "$Label changed: $($changed -join ', ')" }
        Write-Host "${Label}: the other lab was active during the comparison; the case runs again once it is quiet."
    }
    throw "$Label changed in each of $Attempts comparisons, each overlapped by the other lab."
}

function Assert-KbpNotRunning {
    param([int[]]$KnownProcessIds)
    $ids = if ($PSBoundParameters.ContainsKey('KnownProcessIds')) {
        @($KnownProcessIds)
    } else {
        @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue | ForEach-Object Id)
    }
    $ids = @($ids | Where-Object { $null -ne $_ -and [int]$_ -gt 0 })
    if (@($ids).Count -ne 0) { throw "Pathfinder: Kingmaker is running (PID(s): $($ids -join ', '))." }
}

# No Kingmaker may run from this game root. A game running from another
# installation (for example the owner's other lab testing an isolated copy)
# holds no file here; a process whose path cannot be read blocks (fail
# closed).
function Assert-KbpGameRootNotRunning {
    param([Parameter(Mandatory = $true)][string]$GameRoot, [object[]]$Processes)
    $root = [IO.Path]::GetFullPath($GameRoot).TrimEnd('\') + '\'
    $candidates = if ($PSBoundParameters.ContainsKey('Processes')) { @($Processes) }
        else { @(Get-Process -Name Kingmaker -ErrorAction SilentlyContinue) }
    $blocking = @($candidates | Where-Object { $null -ne $_ } | Where-Object {
        $path = $null
        try { $path = [string]$_.Path } catch { $path = $null }
        [string]::IsNullOrEmpty($path) -or $path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)
    })
    if ($blocking.Count -ne 0) {
        throw "Pathfinder: Kingmaker is running from $root (PID(s): $(@($blocking | ForEach-Object { $_.Id }) -join ', '))."
    }
}

function Get-KbpRelativePath([string]$Root, [string]$Path) {
    $rootUri = [Uri]([IO.Path]::GetFullPath($Root).TrimEnd('\') + '\')
    return [Uri]::UnescapeDataString(
        $rootUri.MakeRelativeUri([Uri][IO.Path]::GetFullPath($Path)).ToString()).Replace('/', '\')
}

function Get-KbpDirectoryManifest([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { throw "Directory is missing: $Path" }
    $root = (Resolve-Path -LiteralPath $Path).Path
    $directories = @(Get-ChildItem -LiteralPath $root -Directory -Recurse -Force |
        Sort-Object FullName | ForEach-Object {
            [ordered]@{ path = Get-KbpRelativePath $root $_.FullName; kind = 'directory' }
        })
    $enumerated = @(Get-ChildItem -LiteralPath $root -File -Recurse -Force | Sort-Object FullName)
    if (-not ('KbpRuntimeHarness.RuntimeManifestReader' -as [type])) {
        Add-Type -Path (Join-Path $PSScriptRoot 'RuntimeManifestReader.cs') -ErrorAction Stop
    }
    $files = @([KbpRuntimeHarness.RuntimeManifestReader]::Read($root, [IO.FileInfo[]]$enumerated) | ForEach-Object {
            [ordered]@{
                path = $_.Path
                kind = 'file'
                length = $_.Length
                lastWriteTimeUtc = $_.LastWriteTimeUtc
                sha256 = $_.Sha256
            }
        })
    return @([ordered]@{ path = '.'; kind = 'directory' }) + $directories + $files
}

# The operators of Windows PowerShell compare and sort by language: they
# ignore a soft hyphen and depend on the culture. Evidence is compared and
# ordered by its characters, a path the way Windows does.
function Test-KbpSameText([string]$Left, [string]$Right) { return [string]::Equals($Left, $Right, [StringComparison]::Ordinal) }
function Test-KbpSamePath([string]$Left, [string]$Right) {
    if ([string]::IsNullOrWhiteSpace($Left) -or [string]::IsNullOrWhiteSpace($Right)) { return $false }
    return [string]::Equals((Get-KbpAbsolutePath $Left), (Get-KbpAbsolutePath $Right), [StringComparison]::OrdinalIgnoreCase)
}
# Where the cmdlets would go: a relative path starts at PowerShell's own
# location, which is not the current directory .NET knows.
function Get-KbpAbsolutePath([string]$Path) {
    return [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)).TrimEnd('\')
}
# The player's own plans live outside Mods, in the user data folder that a
# test run shares with ordinary play. Names, sizes and times only: the
# contents are never read. The DLL keeps every staged run away from them
# (ProfileStorageStart); this proves it for each run. A folder counts by name
# only and a file is asked directly: Windows refreshes the times in a folder
# listing late, which would look like a change.
function Get-KbpPlayerPlanSnapshot {
    param([string]$Root = (Join-Path $env:USERPROFILE 'AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\KingmakerBuffPlanner'))
    if (-not (Test-Path -LiteralPath $Root)) { return 'absent' }
    $lines = @(Get-ChildItem -LiteralPath $Root -Recurse -Force -ErrorAction Stop | ForEach-Object {
        $name = $_.FullName.Substring($Root.Length)
        if ($_.PSIsContainer) { $name + '|folder' }
        else {
            $file = [IO.FileInfo]::new($_.FullName)
            $name + '|' + $file.Length + '|' + $file.LastWriteTimeUtc.Ticks + '|' + $file.CreationTimeUtc.Ticks
        }
    })
    return 'present' + "`n" + ((Get-KbpOrdinalSorted $lines) -join "`n")
}
function Get-KbpOrdinalSorted([string[]]$Values) {
    $sorted = [string[]]@($Values)
    [Array]::Sort($sorted, [StringComparer]::Ordinal)
    return $sorted
}
# What a record says is done is done only by a JSON true: PowerShell finds
# the text "false" true as well.
function Test-KbpTrue($Value) { return $Value -is [bool] -and $Value }

# By file or value name, in the order of adding; two names Windows tells
# apart stay two.
function New-KbpNameMap { return ,[Collections.Specialized.OrderedDictionary]::new([StringComparer]::OrdinalIgnoreCase) }

function Test-KbpManifestEqual($Expected, $Actual) {
    return (Test-KbpSameText ($Expected | ConvertTo-Json -Depth 8 -Compress) ($Actual | ConvertTo-Json -Depth 8 -Compress))
}

# The same entries give the same digest in any order.
function Get-KbpManifestEntriesSha256($Manifest) {
    return (Get-KbpTextSha256 ((Get-KbpOrdinalSorted @($Manifest | ForEach-Object { $_ | ConvertTo-Json -Depth 8 -Compress })) -join "`n"))
}

function Get-KbpDirectoryContentIdentity([string]$Path) {
    $manifest = @(Get-KbpDirectoryManifest $Path)
    $lines = foreach ($entry in $manifest) {
        if ($entry.kind -ceq 'directory') { "D|$($entry.path)" }
        else { "F|$($entry.path)|$($entry.length)|$($entry.sha256)" }
    }
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($lines -join "`n") + "`n")
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { $digest = ([BitConverter]::ToString($hasher.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant() }
    finally { $hasher.Dispose() }
    $files = @($manifest | Where-Object kind -ceq 'file')
    return [pscustomobject]@{
        directoryManifestSha256 = $digest
        fileCount = $files.Count
        totalBytes = [long](($files | ForEach-Object { [long]$_['length'] } |
            Measure-Object -Sum).Sum)
        manifest = $manifest
    }
}

# Prospective fixture-seal evidence: a complete per-file inventory bound to
# a seal identity. Writing one at future seal creation makes later drift
# exactly explainable (added/removed/changed paths with hashes and sizes).
# This does not recover missing historical evidence and does not authorize
# any current fixture: an aggregate-only mismatch without a bound inventory
# stays blocked as insufficient historical evidence.
function Write-KbpFixtureSealInventory(
    [Parameter(Mandatory = $true)][string]$ModName,
    [Parameter(Mandatory = $true)]$Identity,
    [Parameter(Mandatory = $true)][string]$DestinationRoot)
{
    $safeName = if ($ModName -cmatch '^[A-Za-z0-9._-]{1,100}$') { $ModName } else { 'unsafe' }
    $inventory = [ordered]@{
        schemaVersion = 1
        modName = $safeName
        boundDirectoryManifestSha256 = [string]$Identity.directoryManifestSha256
        fileCount = [int]$Identity.fileCount
        totalBytes = [long]$Identity.totalBytes
        files = @($Identity.manifest | Where-Object kind -ceq 'file' | ForEach-Object {
            [ordered]@{ path = [string]$_.path; length = [long]$_.length; sha256 = [string]$_.sha256 }
        })
    }
    $fileName = 'fixture-inventory-{0}-{1}.json' -f $safeName, ([string]$Identity.directoryManifestSha256).Substring(0, 12)
    $directory = Join-Path $DestinationRoot 'fixture-inventories'
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $path = Join-Path $directory $fileName
    Write-KbpJsonAtomic $path $inventory
    return $path
}

# Exact comparison of a live identity against a bound per-file inventory.
# Returns a result object: status 'match', 'differs' (with exact added,
# removed, and changed path details), or 'insufficient-historical-evidence'
# when no per-file inventory exists — which callers must keep blocked under
# the existing policy rather than treating as a pass.
function Compare-KbpFixtureInventory(
    [Parameter(Mandatory = $true)]$SealInventory,
    [Parameter(Mandatory = $true)]$ActualIdentity)
{
    $actual = @{}
    foreach ($file in ($ActualIdentity.manifest | Where-Object kind -ceq 'file')) {
        $actual[[string]$file.path] = $file
    }
    $sealed = @{}
    foreach ($file in @($SealInventory.files)) {
        $sealed[[string]$file.path] = $file
    }
    $added = @($actual.Keys | Where-Object { -not $sealed.ContainsKey($_) } | Sort-Object)
    $removed = @($sealed.Keys | Where-Object { -not $actual.ContainsKey($_) } | Sort-Object)
    $changed = @($actual.Keys | Where-Object {
        $sealed.ContainsKey($_) -and (
            [long]$sealed[$_].length -ne [long]$actual[$_].length -or
            [string]$sealed[$_].sha256 -cne [string]$actual[$_].sha256)
    } | Sort-Object)
    if ($added.Count -eq 0 -and $removed.Count -eq 0 -and $changed.Count -eq 0) {
        return [pscustomobject]@{ status = 'match'; added = @(); removed = @(); changed = @() }
    }
    return [pscustomobject]@{
        status = 'differs'
        added = $added
        removed = $removed
        changed = $changed
    }
}

function Get-KbpFixtureSealInventory([string]$InventoryRoot, [string]$ModName, [string]$BoundManifestSha256) {
    if ([string]::IsNullOrWhiteSpace($InventoryRoot) -or -not (Test-Path -LiteralPath $InventoryRoot -PathType Container)) { return $null }
    $fileName = 'fixture-inventory-{0}-{1}.json' -f $ModName, $BoundManifestSha256.Substring(0, 12)
    $path = Join-Path (Join-Path $InventoryRoot 'fixture-inventories') $fileName
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $null }
    return Read-KbpJson $path
}

function Assert-KbpCompatibilityModIdentity($Expected, [string]$Path) {
    if ($Expected.directoryName -notmatch '^[A-Za-z0-9._-]{1,100}$') {
        throw 'Compatibility mod directory name is unsafe.'
    }
    $identity = Get-KbpDirectoryContentIdentity $Path
    if ($identity.directoryManifestSha256 -cne [string]$Expected.directoryManifestSha256 -or
        $identity.fileCount -ne [int]$Expected.fileCount -or
        $identity.totalBytes -ne [long]$Expected.totalBytes) {
        throw "Compatibility fixture identity mismatch: $($Expected.directoryName)"
    }
    $info = Join-Path $Path 'info.json'
    if (-not (Test-Path -LiteralPath $info -PathType Leaf)) { $info = Join-Path $Path 'Info.json' }
    $assembly = Join-Path $Path ([string]$Expected.assemblyName)
    if (-not (Test-Path -LiteralPath $info -PathType Leaf) -or
        -not (Test-Path -LiteralPath $assembly -PathType Leaf) -or
        (Get-KbpSha256 $info) -cne [string]$Expected.infoSha256 -or
        (Get-KbpSha256 $assembly) -cne [string]$Expected.assemblySha256) {
        throw "Compatibility fixture primary-file mismatch: $($Expected.directoryName)"
    }
    return $identity
}

# External exact-copy fixtures (profile entries with fixtureRelativePath)
# live under the lab examples root, never in the repository or a package.
$script:KbpExternalFixtureRoot = Join-Path $script:KbpLabRoot 'examples'

function Get-KbpCompatibilitySourcePath($Expected, [string]$LiveModsPath) {
    if ($Expected.PSObject.Properties.Name -contains 'fixtureRelativePath') {
        $fixtureRoot = $script:KbpExternalFixtureRoot
        $candidate = [IO.Path]::GetFullPath((Join-Path $fixtureRoot ([string]$Expected.fixtureRelativePath)))
        [void](Assert-KbpPathWithin -Path $candidate -Root $fixtureRoot)
        return $candidate
    }
    return Join-Path $LiveModsPath ([string]$Expected.directoryName)
}

# Writes the runtime request and returns the decoded snapshot of the bytes just written: the launcher keeps it in memory
# and checks the result against it, never against a later read of the evidence file.
function Save-KbpRuntimeRequest([string]$Path, $Request) {
    # The retained request is decoded from the exact serialization passed to the atomic writer (never a reread of the
    # destination, which another process could replace, and independent of the reader's default encoding).
    $json = ($Request | ConvertTo-Json -Depth 20) + [Environment]::NewLine
    Write-KbpTextAtomic $Path $json
    return ($json | ConvertFrom-Json)
}

function Write-KbpJsonAtomic([string]$Path, $Value) {
    Write-KbpTextAtomic $Path (($Value | ConvertTo-Json -Depth 20) + [Environment]::NewLine)
}

function Write-KbpTextAtomic([string]$Path, [string]$json) {
    $directory = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $directory -PathType Container)) {
        throw "Atomic JSON destination directory is missing: $directory"
    }
    $temporary = Join-Path $directory ('.' + [IO.Path]::GetFileName($Path) + '.' + [Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        $bytes = [Text.UTF8Encoding]::new($false).GetBytes($json)
        $stream = [IO.File]::Open($temporary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) }
        finally { $stream.Dispose() }
        if (Test-Path -LiteralPath $Path -PathType Leaf) {
            $replacementBackup = $Path + '.' + [Guid]::NewGuid().ToString('N') + '.replace-backup'
            try { [IO.File]::Replace($temporary, $Path, $replacementBackup) }
            finally { if (Test-Path -LiteralPath $replacementBackup) { Remove-Item -LiteralPath $replacementBackup -Force } }
        } else {
            [IO.File]::Move($temporary, $Path)
        }
    }
    finally { if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force } }
}

function Read-KbpJson([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "JSON file is missing: $Path" }
    # As it is written: UTF-8, whatever this Windows calls its default.
    return Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
}

function New-KbpOwnedLock([string]$LockPath, [string]$RunId, [string]$Token) {
    $record = [ordered]@{ schemaVersion = 1; runId = $RunId; token = $Token; createdAtUtc = [DateTime]::UtcNow.ToString('o') }
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($record | ConvertTo-Json -Compress) + [Environment]::NewLine)
    try {
        $stream = [IO.File]::Open($LockPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) }
        finally { $stream.Dispose() }
    }
    catch [IO.IOException] { throw "A runtime deployment lock already exists: $LockPath" }
}

function Assert-KbpOwnedLock([string]$LockPath, [string]$RunId, [string]$Token) {
    $lock = Read-KbpJson $LockPath
    if (-not (Test-KbpOwnerRecord $lock $RunId $Token)) { throw 'Runtime deployment lock ownership is ambiguous.' }
}
# A lock or a sentinel names one run and one token, as text: a list would be
# joined into the same text, and an empty one compares as nothing at all.
function Test-KbpOwnerRecord($Record, [string]$RunId, [string]$Token) {
    foreach ($name in @('schemaVersion', 'runId', 'token')) {
        if ($Record -isnot [Management.Automation.PSCustomObject] -or $null -eq $Record.PSObject.Properties[$name]) { return $false }
    }
    return $Record.schemaVersion -is [int] -and $Record.schemaVersion -eq 1 -and $Record.runId -is [string] -and $Record.token -is [string] -and
        (Test-KbpSameText $Record.runId $RunId) -and (Test-KbpSameText $Record.token $Token)
}
function Test-KbpOwnSentinel([string]$Folder, [string]$RunId, [string]$Token, [string]$StatePath) {
    $path = Join-Path $Folder '.kbp-runtime-sentinel.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $false }
    $sentinel = Read-KbpJson $path
    return (Test-KbpOwnerRecord $sentinel $RunId $Token) -and $null -ne $sentinel.PSObject.Properties['statePath'] -and
        $sentinel.statePath -is [string] -and [string]::Equals($sentinel.statePath, $StatePath, [StringComparison]::OrdinalIgnoreCase)
}

function Remove-KbpOwnedLock([string]$LockPath, [string]$RunId, [string]$Token) {
    Assert-KbpOwnedLock $LockPath $RunId $Token
    Remove-Item -LiteralPath $LockPath -Force
}

# Focused re-review: a harness test path is inside this checkout's
# artifacts\runtime-harness-tests and reached without a junction, link or
# mount point on the way; every other path is treated as the lab's own.
function Test-KbpHarnessTestPath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    $root = [IO.Path]::GetFullPath((Join-Path (Get-KbpRepositoryRoot) 'artifacts\runtime-harness-tests')).TrimEnd('\')
    $full = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    if (-not $full.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { return $false }
    $current = $full
    while ($true) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { return $false }
        }
        if ($current.Length -le $root.Length) { break }
        $current = Split-Path -Parent $current
    }
    return $true
}

# The lab's fixture lock guards the lab's own runtime state only; a test
# state root has none unless a test names one (re-review, harness).
function Get-KbpDefaultFixtureLockPath([string]$StateRoot) {
    if (-not [string]::IsNullOrWhiteSpace($StateRoot) -and
        [IO.Path]::GetFullPath($StateRoot).TrimEnd('\').Equals($script:KbpRuntimeStateRoot, [StringComparison]::OrdinalIgnoreCase)) {
        return (Join-Path $script:KbpLabRoot 'runtime-fixture-state\fixture.lock')
    }
    return ''
}

# Final review C8 and its re-review: a fixture bootstrap or teardown in
# progress, or one that was interrupted, blocks a runtime entry; the message
# names the lock's run and what ends an interrupted one.
function Assert-KbpFixtureLockAbsent([string]$FixtureLockPath) {
    if ([string]::IsNullOrWhiteSpace($FixtureLockPath) -or -not (Test-Path -LiteralPath $FixtureLockPath)) { return }
    $holder = 'unknown'
    try { $holder = [string](Read-KbpJson $FixtureLockPath).runId } catch { }
    throw ("The fixture lock of run $holder exists: $FixtureLockPath. A fixture bootstrap or teardown is running, " +
        "or one was interrupted: New-KbpAutomationFixture.ps1 -Recover -RunId $holder (with -Family Advanced for " +
        "the advanced fixture) rolls back an interrupted bootstrap; after an interrupted teardown the owner checks " +
        "the save folder before the lock is removed.")
}

# Every file of that name below the state root, hidden ones too. A folder
# that cannot be read refuses: what is in it could be an unfinished run.
function Get-KbpStateFiles([string]$StateRoot, [string]$Name) {
    if (-not (Test-Path -LiteralPath $StateRoot)) { return }
    return @(Get-ChildItem -LiteralPath $StateRoot -Filter $Name -File -Recurse -Force -ErrorAction Stop)
}

# The protected-save baseline of this run. One that cannot be read, or names
# no run, is $null: its comparison stays pending until the owner closes it as
# unverifiable. Another run's says nothing about this one and is refused.
function Get-KbpProtectedSaveBaseline([string]$Path, [string]$RunId) {
    try { $baseline = Read-KbpJson $Path } catch { return $null }
    if ($baseline -isnot [Management.Automation.PSCustomObject]) { return $null }
    $named = $baseline.PSObject.Properties['runId']
    if ($null -eq $named -or $named.Value -isnot [string] -or [string]::IsNullOrWhiteSpace($named.Value)) { return $null }
    if (-not (Test-KbpSameText $named.Value $RunId)) { throw "Protected-save baseline file does not belong to run ${RunId}: $Path" }
    foreach ($name in @('schemaVersion', 'compared', 'blocking')) { if ($null -eq $baseline.PSObject.Properties[$name]) { return $null } }
    if ($baseline.schemaVersion -isnot [int] -or $baseline.schemaVersion -ne 1) { return $null }
    return $baseline
}

# Final review C2: a run whose protected-save comparison is still pending is
# unresolved until Restore-Local.ps1 -RunId finishes it.
function Assert-KbpNoPendingProtectedSaveComparison([string]$StateRoot) {
    foreach ($baselineFile in @(Get-KbpStateFiles $StateRoot 'protected-saves-before.json')) {
        $baselineRun = Split-Path -Leaf (Split-Path -Parent $baselineFile.FullName)
        try { $baseline = Get-KbpProtectedSaveBaseline $baselineFile.FullName $baselineRun }
        catch { throw "The protected-save comparison of run $baselineRun is pending: $($_.Exception.Message)" }
        if ($null -eq $baseline) {
            throw ("The protected-save baseline of run $baselineRun cannot be read: Restore-Local.ps1 -RunId $baselineRun " +
                "-CloseUnverifiableComparison records it for the owner's review and restores.")
        }
        if (-not (Test-KbpTrue $baseline.compared)) {
            throw "The protected-save comparison of run $baselineRun is pending (Restore-Local.ps1 -RunId $baselineRun finishes it once the game has exited)."
        }
    }
}

# Every later run (and fixture change) is refused while a recorded
# protected-save violation has no owner acknowledgement
# (scripts\Confirm-KbpProtectedSaveReview.ps1). Re-review (harness): the
# acknowledgements live in their own folder, and each must name its record's
# run and the exact bytes of the record it acknowledged.
function Assert-KbpNoUnacknowledgedSaveViolation {
    param([string]$StateRoot = $script:KbpRuntimeStateRoot)
    $folder = Join-Path $StateRoot 'protected-save-violations'
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { return }
    foreach ($record in @(Get-ChildItem -LiteralPath $folder -Filter '*.json' -File -Force -ErrorAction Stop | Sort-Object Name)) {
        # Focused re-review: a record or acknowledgement missing a field
        # still blocks, with the record's own name in the message; last
        # review: so does one that cannot be read at all.
        try { $violation = Read-KbpJson $record.FullName }
        catch {
            throw ("The protected-save violation record $($record.Name) cannot be read. No run starts until the " +
                "owner has inspected and resolved it by hand.")
        }
        $recordRun = if ($null -ne $violation.PSObject.Properties['runId']) { [string]$violation.runId } else { '' }
        $blocking = if ($null -ne $violation.PSObject.Properties['blocking']) { @($violation.blocking) -join ', ' } else { 'unknown' }
        $acknowledgement = Join-Path (Join-Path $folder 'acknowledged') ($record.BaseName + '.json')
        $acknowledged = $false
        if ($recordRun -ceq $record.BaseName -and (Test-Path -LiteralPath $acknowledgement -PathType Leaf)) {
            $ack = $null
            try { $ack = Read-KbpJson $acknowledgement } catch { }
            $ackRun = if ($null -ne $ack -and $null -ne $ack.PSObject.Properties['runId']) { [string]$ack.runId } else { '' }
            $ackSha = if ($null -ne $ack -and $null -ne $ack.PSObject.Properties['violationRecordSha256']) {
                [string]$ack.violationRecordSha256 } else { '' }
            $acknowledged = $ackRun -ceq $recordRun -and $ackSha -ceq (Get-KbpSha256 $record.FullName)
        }
        if ($recordRun -cne $record.BaseName) {
            # Targeted review: a record that does not name its own run cannot
            # be acknowledged by the script; the owner resolves it by hand.
            throw ("The protected-save violation record $($record.Name) is malformed (it names run '$recordRun'). " +
                "No run starts until the owner has inspected and resolved it by hand.")
        }
        if (-not $acknowledged) {
            throw ("Run $recordRun changed protected saves ($blocking). " +
                "No run starts until the owner has reviewed it and run scripts\Confirm-KbpProtectedSaveReview.ps1 -RunId $recordRun.")
        }
    }
}

# ---- Administrative closure of one unverifiable transaction ----------------
# docs/LAB-ADMINISTRATIVE-CLOSURE.md. A failed windowed run whose Mods folder
# was put back under its lock, and whose lock and receipts were later lost,
# can never pass ordinary restoration. The owner may acknowledge that and
# close it. That is a statement about the lab, never a passed test or a
# verified restoration: the transaction and its snapshots stay as they are.
#
# Not a rule for missing locks: only the runs named here, by the values their
# recovery was reported with at the time (docs/LOCALIZATION.md), can be closed.
$script:KbpClosableTransactions = @{
    'zhcn19-zh-auto-01' = @{
        status = 'ModsRestoredPendingDisplay'
        packageSha256 = '34e90fe9cb9881cbe309b49fc1bb10380313c10ac5f17f163c1e585edc7f910e'
        completionSha256 = 'd118e4d30d705f9f59f4516b9b164e7e4536d334624385f7b85969fd973286ab'
        recoveryReceiptSha256 = 'f06c767c16c5025cc6bc1f423202485a0b2ecd5d17770e092dd8ad69d297e439'
        displaySha256 = '6d00fd4563a6749e990d9c1eebc52dac89b9e983b5fec5da5f66055960122e7e'
        originalManifestSha256 = 'd21e8c400a04f36f7813a73cb040384094e6ff8c02ca1ef9365ab5b4eb068f56'
        originalEntries = 1134
        candidateManifestSha256 = 'a9a113ff2f87724b4bc0b550e84f46417933e03171db70d3ecad8b99c30d0110'
        candidateEntries = 1116
        protectedSaves = 95
        # The Mods folder was put back at 15:54 UTC on November 19. Its
        # receipt is lost, so this is the end of that minute.
        modsRestoredBeforeUtc = '2026-11-19T15:55:00Z'
    }
}
$script:KbpClosureEvidenceFiles = @('transaction.json', 'display-physical.json', 'display-physical.original.json',
    'display-registry.json', 'protected-saves-before.json')
$script:KbpClosureStatement = 'The recorded original state of this run can no longer be verified. The run failed and ' +
    'stays failed; nothing was restored or verified by this record. The owner accepts the remaining uncertainty.'

function Get-KbpClosureRecordPath([string]$StateRoot, [string]$RunId) {
    return (Join-Path $StateRoot ('administrative-closures\' + $RunId + '.json'))
}

function Test-KbpClosableRun([string]$RunId) {
    return @($script:KbpClosableTransactions.Keys | Where-Object { Test-KbpSameText $_ $RunId }).Count -ne 0
}

# A value at a dotted path, or $null when any part of it is missing.
function Get-KbpJsonValue($Value, [string]$Path) {
    foreach ($name in $Path.Split('.')) {
        if ($null -eq $Value -or $null -eq $Value.PSObject.Properties[$name]) { return $null }
        $Value = $Value.PSObject.Properties[$name].Value
    }
    return ,$Value
}

function Get-KbpTextSha256([string]$Text) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text))).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}

# Over every field but the digest itself, as read back from JSON.
function Get-KbpClosureContentSha256($Record) {
    $body = $Record | ConvertTo-Json -Depth 20 | ConvertFrom-Json
    $body.PSObject.Properties.Remove('contentSha256')
    return (Get-KbpTextSha256 ($body | ConvertTo-Json -Depth 20 -Compress))
}

function Get-KbpClosureEvidenceHashes([string]$StateRoot, [string]$RunId) {
    $hashes = [ordered]@{}
    foreach ($name in $script:KbpClosureEvidenceFiles) {
        $path = Join-Path $StateRoot ('transactions\' + $RunId + '\' + $name)
        $hashes[$name] = if (Test-Path -LiteralPath $path -PathType Leaf) { Get-KbpSha256 $path } else { 'missing' }
    }
    return $hashes
}

# The first of these paths, or of the folders above them, that is a link.
function Find-KbpLinkedPath([string[]]$Paths) {
    foreach ($path in $Paths) {
        while ($path) {
            if ((Test-Path -LiteralPath $path) -and
                ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { return $path }
            $path = Split-Path -Parent $path
        }
    }
}

# The kept candidate was lost; nothing is read while it is absent. Should it
# reappear it must be exactly the recorded one, its sentinel included.
function Get-KbpClosureCandidateProblem($State) {
    if (-not (Test-Path -LiteralPath $State.stagedQuarantine)) { return }
    if (-not (Test-Path -LiteralPath $State.stagedQuarantine -PathType Container) -or
        (Find-KbpLinkedPath $State.stagedQuarantine) -or
        (Get-KbpManifestEntriesSha256 $State.observedStagedManifest) -cne
        (Get-KbpManifestEntriesSha256 @(Get-KbpDirectoryManifest $State.stagedQuarantine))) {
        return 'the kept candidate contradicts its manifest'
    }
}

# Why this transaction is not the one that may be closed (nothing when it
# is). Cheap enough for every admission; the full comparison with the live
# folders is Get-KbpClosureAssessment (RuntimeAdministrativeClosure.ps1).
# GameRoot: the installation the caller is about to change, when it says so.
function Get-KbpClosureIdentityProblems([string]$StateRoot, [string]$RunId, [string]$GameRoot) {
    # Exact spelling: a hashtable key alone would ignore case.
    if (-not (Test-KbpClosableRun $RunId)) { return "run $RunId is not a named closable transaction" }
    $pin = $script:KbpClosableTransactions[$RunId]
    if (-not (Test-KbpSamePath $StateRoot $script:KbpRuntimeStateRoot)) { return 'the state root is not the lab root' }
    $directory = Join-Path $StateRoot ('transactions\' + $RunId)
    $backup = Join-Path $script:KbpRuntimeBackupRoot $RunId
    $evidence = Join-Path $script:KbpRuntimeEvidenceRoot $RunId
    $staging = Join-Path $script:KbpRuntimeStagingRoot $RunId
    foreach ($name in $script:KbpClosureEvidenceFiles) {
        if (-not (Test-Path -LiteralPath (Join-Path $directory $name) -PathType Leaf)) { return "surviving evidence is missing: $name" }
    }
    $link = Find-KbpLinkedPath (@($directory, $backup, $evidence, $staging, (Join-Path $StateRoot 'administrative-closures')) +
        @($script:KbpClosureEvidenceFiles | ForEach-Object { Join-Path $directory $_ }))
    if ($link) { return "ambiguous link in a lab path: $link" }
    $state = Read-KbpJson (Join-Path $directory 'transaction.json')
    $expected = [ordered]@{
        'schemaVersion' = 1; 'runId' = $RunId; 'status' = $pin.status; 'packageSha256' = $pin.packageSha256
        'originalExisted' = $true; 'restorationVerified' = $false; 'restoredAtUtc' = $null
        'externallyStagedModsRestored' = $true; 'stagedQuarantineKept' = $true
        'lockPath' = (Join-Path $StateRoot 'deployment.lock'); 'originalBackup' = (Join-Path $backup 'Mods.original')
        'stagedQuarantine' = (Join-Path $backup 'Mods.staged'); 'stagingRunRoot' = $staging
        'modsRecovery.proof.completion' = $pin.completionSha256
        'modsRecovery.proof.originalManifest' = $pin.originalManifestSha256
        'modsRecovery.stagedManifest' = $pin.candidateManifestSha256; 'modsRecovery.displaySha256' = $pin.displaySha256
    }
    foreach ($field in $expected.Keys) {
        $actual = Get-KbpJsonValue $state $field
        if (-not (Test-KbpSameText (ConvertTo-Json $actual -Compress) (ConvertTo-Json $expected[$field] -Compress))) { return "transaction field $field differs from the recorded recovery" }
    }
    $game = [string](Get-KbpJsonValue $state 'gameRoot')
    if ([string]::IsNullOrWhiteSpace($game) -or -not (Test-KbpSameText $state.modsPath (Join-Path $game 'Mods'))) { return 'the transaction does not name its Mods folder' }
    # What the transaction says about itself does not decide which game is
    # meant: that is the configured installation, and the one being changed.
    try { $configured = Get-KbpGamePath } catch { return "the configured game installation cannot be established ($($_.Exception.Message))" }
    foreach ($root in @($configured, $GameRoot) | Where-Object { $_ }) {
        if (-not (Test-KbpSamePath $root $game)) { return 'the transaction belongs to another game installation' }
    }
    $link = Find-KbpLinkedPath $state.modsPath
    if ($link) { return "ambiguous link in the game path: $link" }
    foreach ($name in @('display-physical.json', 'display-physical.original.json')) {
        if ((Get-KbpSha256 (Join-Path $directory $name)) -cne $pin.displaySha256) { return "$name is not the recorded physical snapshot" }
    }
    foreach ($pair in @(@('display-registry.json', 'registry'), @('protected-saves-before.json', 'saveBaseline'))) {
        if (-not (Test-KbpSameText (Get-KbpSha256 (Join-Path $directory $pair[0])) (Get-KbpJsonValue $state ('modsRecovery.proof.' + $pair[1])))) { return "$($pair[0]) is not the file the recovery was proved with" }
    }
    $comparison = Get-KbpJsonValue $state 'modsRecovery.proof.saveComparison'
    if ($comparison -isnot [string] -or $comparison -cnotmatch '\A[0-9a-f]{64}\z') { return 'the transaction does not name its save comparison' }
    # What was lost stays lost; should it reappear, it must be the original.
    foreach ($pair in @(@('run-completion.json', $pin.completionSha256), @('mods-recovery.json', $pin.recoveryReceiptSha256),
            @('protected-saves.json', $comparison))) {
        $path = Join-Path $evidence $pair[0]
        if ((Test-Path -LiteralPath $path) -and -not (Test-KbpSameText (Get-KbpSha256 $path) $pair[1])) { return "$($pair[0]) contradicts the recorded recovery" }
    }
    if (Test-Path -LiteralPath $state.originalBackup) { return 'a backup of the original Mods folder still waits to be put back' }
    if (Test-Path -LiteralPath (Join-Path $state.modsPath '.kbp-runtime-sentinel.json')) { return 'a test candidate is active in the live Mods folder' }
    if ((Test-Path -LiteralPath $staging) -and @(Get-ChildItem -LiteralPath $staging -Force).Count -ne 0) { return 'the run still has staged files' }
    return (Get-KbpClosureCandidateProblem $state)
}

# Why the closure record of this run is not accepted; nothing when it is.
function Get-KbpClosureRecordProblem([string]$StateRoot, [string]$RunId, [string]$GameRoot) {
    try {
        $path = Get-KbpClosureRecordPath $StateRoot $RunId
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return 'there is no closure record' }
        $record = Read-KbpJson $path
        # Real JSON types: Windows PowerShell finds text equal to true, and an
        # empty list different from nothing.
        foreach ($field in @('acknowledgement.reviewedBy', 'acknowledgement.note', 'acknowledgement.acknowledgedAtUtc', 'closedAtUtc')) {
            $value = Get-KbpJsonValue $record $field
            if ($value -isnot [string] -or [string]::IsNullOrWhiteSpace($value)) { return "the closure record lacks $field" }
        }
        foreach ($pair in @(@('contentSha256', 64), @('previewSha256', 64), @('harnessCommit', 40))) {
            $value = Get-KbpJsonValue $record $pair[0]
            if ($value -isnot [string] -or $value -cnotmatch "\A[0-9a-f]{$($pair[1])}\z") { return "the closure record lacks $($pair[0])" }
        }
        foreach ($field in @('missingEvidence', 'differences')) {
            if ((Get-KbpJsonValue $record $field) -isnot [array]) { return "the closure record lacks $field" }
        }
        foreach ($field in @('comparisons', 'observed')) {
            if ((Get-KbpJsonValue $record $field) -isnot [Management.Automation.PSCustomObject]) { return "the closure record lacks $field" }
        }
        $expected = [ordered]@{
            'schemaVersion' = 1; 'kind' = 'kbp-administrative-closure'; 'disposition' = 'ClosedUnverifiable'; 'runId' = $RunId
            'statement' = $script:KbpClosureStatement; 'testPassed' = $false; 'restorationVerified' = $false
            'physicalDisplayVerified' = $false; 'acknowledgement.runId' = $RunId; 'acknowledgement.statement' = $script:KbpClosureStatement
        }
        foreach ($field in $expected.Keys) {
            if (-not (Test-KbpSameText (ConvertTo-Json (Get-KbpJsonValue $record $field) -Compress) (ConvertTo-Json $expected[$field] -Compress))) { return "the closure record has an unexpected $field" }
        }
        if (-not (Test-KbpSameText (Get-KbpJsonValue $record 'contentSha256') (Get-KbpClosureContentSha256 $record))) { return 'the closure record was altered or is incomplete' }
        $current = Get-KbpClosureEvidenceHashes $StateRoot $RunId
        if (-not (Test-KbpSameText (ConvertTo-Json (Get-KbpJsonValue $record 'evidence') -Compress) (ConvertTo-Json $current -Compress))) { return 'the evidence changed after the closure' }
        return (Get-KbpClosureIdentityProblems $StateRoot $RunId $GameRoot)
    }
    catch { return "the closure record cannot be checked ($($_.Exception.Message))" }
}

# Everything under the state root that keeps a run from starting, in the
# order it is reported.
function Get-KbpUnresolvedTransactions([string]$StateRoot) {
    foreach ($stateFile in @(Get-KbpStateFiles $StateRoot 'transaction.json')) {
        $state = Read-KbpJson $stateFile.FullName
        if ($state.status -isnot [string] -or -not (Test-KbpSameText $state.status 'Restored')) {
            [pscustomobject]@{ kind = 'transaction'; path = $stateFile.FullName
                message = "Unresolved runtime transaction exists: $($state.runId) status=$($state.status)" }
        }
    }
    # A display-mode run whose game registry was not restored yet.
    foreach ($snapshotFile in @(Get-KbpStateFiles $StateRoot 'display-registry.json')) {
        $snapshotState = Read-KbpJson $snapshotFile.FullName
        if (-not (Test-KbpTrue $snapshotState.restored)) {
            [pscustomobject]@{ kind = 'registry'; path = $snapshotFile.FullName
                message = "Unrestored game registry snapshot exists: $($snapshotFile.FullName) (Restore-Local.ps1 -RunId $($snapshotState.runId) restores it)." }
        }
    }
    # A windowed run whose physical-display verification did not complete.
    foreach ($snapshotFile in @(Get-KbpStateFiles $StateRoot 'display-physical.json')) {
        $snapshotState = Read-KbpPhysicalDisplaySnapshotFile $snapshotFile.FullName
        if (-not $snapshotState.restored) {
            [pscustomobject]@{ kind = 'physical-display'; path = $snapshotFile.FullName
                message = "Unverified physical display snapshot exists: $($snapshotFile.FullName) (Restore-Local.ps1 -RunId $($snapshotState.runId) verifies it without overwriting user settings)." }
        }
    }
    # Review K6: an interrupted or unrecoverable install rollback is an
    # unresolved transaction too.
    foreach ($installFile in @(Get-KbpStateFiles $StateRoot 'install.json')) {
        $record = Read-KbpJson $installFile.FullName
        if (@('RollingBack', 'RollbackRecoveryNeeded') -ccontains [string]$record.status) {
            [pscustomobject]@{ kind = 'install'; path = $installFile.FullName
                message = "Unresolved install rollback exists: $($installFile.FullName) status=$($record.status)" }
        }
    }
}

# The named closable run an unresolved entry belongs to: only its
# transaction and its own pending physical snapshot, at their exact places.
function Get-KbpClosableRunOf([string]$StateRoot, $Entry) {
    $name = switch ($Entry.kind) { 'transaction' { 'transaction.json' } 'physical-display' { 'display-physical.json' } default { return } }
    foreach ($runId in $script:KbpClosableTransactions.Keys) {
        if (Test-KbpSamePath $Entry.path (Join-Path $StateRoot ('transactions\' + $runId + '\' + $name))) { return $runId }
    }
}

# One rule for admission and for the closure itself.
function Assert-KbpNoUnknownClosureRecord([string]$StateRoot) {
    foreach ($file in @(Get-KbpStateFiles (Join-Path $StateRoot 'administrative-closures') '*.json')) {
        if (-not (Test-KbpClosableRun $file.BaseName)) { throw "An administrative closure record names no closable run: $($file.Name)" }
    }
}

# GameRoot: the installation the caller is about to change. A closure says
# something about one installation only.
function Assert-KbpNoUnresolvedTransaction([string]$StateRoot, [string]$FixtureLockPath, [string]$GameRoot) {
    if (-not $PSBoundParameters.ContainsKey('FixtureLockPath')) {
        $FixtureLockPath = Get-KbpDefaultFixtureLockPath $StateRoot
    }
    $lock = Join-Path $StateRoot 'deployment.lock'
    if (Test-Path -LiteralPath $lock) { throw "Unresolved runtime deployment lock exists: $lock" }
    Assert-KbpFixtureLockAbsent $FixtureLockPath
    Assert-KbpNoPendingProtectedSaveComparison $StateRoot
    # A closure is checked because it exists, not because something is still
    # listed as unresolved: evidence that is gone lists nothing.
    $closed = @{}
    foreach ($runId in $script:KbpClosableTransactions.Keys) {
        if (-not (Test-Path -LiteralPath (Get-KbpClosureRecordPath $StateRoot $runId))) { continue }
        $problem = Get-KbpClosureRecordProblem $StateRoot $runId $GameRoot
        if ($problem) { throw "Unresolved runtime transaction ${runId}: its administrative closure is not accepted: $problem." }
        $closed[$runId] = $true
    }
    foreach ($entry in @(Get-KbpUnresolvedTransactions $StateRoot)) {
        $runId = Get-KbpClosableRunOf $StateRoot $entry
        if (-not $runId -or -not $closed.ContainsKey($runId)) { throw $entry.message }
    }
    Assert-KbpNoUnknownClosureRecord $StateRoot
}

function Expand-KbpPackageToStaging {
    param([string]$PackagePath, [string]$StagingRunRoot)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    New-Item -ItemType Directory -Path $StagingRunRoot | Out-Null
    [IO.Compression.ZipFile]::ExtractToDirectory($PackagePath, $StagingRunRoot)
    $mod = Join-Path $StagingRunRoot 'KingmakerBuffPlanner'
    if (-not (Test-Path -LiteralPath (Join-Path $mod 'Info.json') -PathType Leaf) -or
        -not (Test-Path -LiteralPath (Join-Path $mod 'KingmakerBuffPlanner.dll') -PathType Leaf)) {
        throw 'Staged package does not contain the expected standalone mod.'
    }
    return $mod
}

function Enter-KbpRuntimeTransaction {
    param(
        [Parameter(Mandatory = $true)][string]$PackagePath,
        [Parameter(Mandatory = $true)][string]$KingmakerInstallDir,
        [Parameter(Mandatory = $true)][string]$StateRoot,
        [Parameter(Mandatory = $true)][string]$StagingRoot,
        [Parameter(Mandatory = $true)][string]$BackupRoot,
        [Parameter(Mandatory = $true)][ValidatePattern('\A[A-Za-z0-9._-]{0,99}[A-Za-z0-9_-]\z', Options = 'None')][string]$RunId,
        [switch]$FixtureMode,
        [int[]]$KnownKingmakerProcessIds,
        $CompatibilityProfile,
        # The digest admitted by the receipt/validation preflight: the transaction copies the package once into its own
        # folder, refuses a copy with another digest before anything is activated, and extracts only that copy.
        [string]$ExpectedPackageSha256,
        # The bounded retry of the two directory moves (a transient sharing
        # lock on the live Mods folder refused the first move of live run
        # casting-qual-select-20260924-45bff28-01); tests shorten it.
        [ValidateRange(1, 20)][int]$MoveAttempts = 10,
        [ValidateRange(0, 10000)][int]$MoveDelayMilliseconds = 3000
    )
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Assert-KbpNotRunning -KnownProcessIds $KnownKingmakerProcessIds
    } else { Assert-KbpNotRunning }
    if (-not $FixtureMode) { Assert-KbpNoForeignRuntimeLease }
    $game = (Resolve-Path -LiteralPath $KingmakerInstallDir).Path
    if (-not (Test-Path -LiteralPath (Join-Path $game 'Kingmaker.exe') -PathType Leaf)) { throw 'Kingmaker executable is missing.' }
    $package = (Resolve-Path -LiteralPath $PackagePath).Path
    foreach ($root in @($StateRoot, $StagingRoot, $BackupRoot)) {
        if (-not (Test-Path -LiteralPath $root -PathType Container)) { throw "Runtime root is missing: $root" }
    }
    if (-not $FixtureMode) {
        if (-not [IO.Path]::GetFullPath($StateRoot).TrimEnd('\').Equals($script:KbpRuntimeStateRoot, [StringComparison]::OrdinalIgnoreCase) -or
            -not [IO.Path]::GetFullPath($StagingRoot).TrimEnd('\').Equals($script:KbpRuntimeStagingRoot, [StringComparison]::OrdinalIgnoreCase) -or
            -not [IO.Path]::GetFullPath($BackupRoot).TrimEnd('\').Equals($script:KbpRuntimeBackupRoot, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Public runtime transaction roots must be the exact project-owned lab roots.'
        }
    }
    Assert-KbpNoUnresolvedTransaction $StateRoot -GameRoot $game

    # Refused here, before anything exists, if a recovery would refuse it.
    $own = Get-KbpTransactionPaths $RunId $StateRoot $StagingRoot $BackupRoot $game
    Assert-KbpNoLink $own
    Assert-KbpNoRecordLink $RunId $StateRoot $script:KbpRuntimeEvidenceRoot
    $token = [Guid]::NewGuid().ToString('N')
    $lockPath = $own.lockPath
    $transactionRoot = $own.transactionRoot
    $stagingRunRoot = $own.stagingRunRoot
    $backupRunRoot = $own.backupRunRoot
    foreach ($path in @($transactionRoot, $stagingRunRoot, $backupRunRoot)) {
        if (Test-Path -LiteralPath $path) { throw "Run-owned path already exists: $path" }
    }
    New-KbpOwnedLock $lockPath $RunId $token
    $fixtureLock = Get-KbpDefaultFixtureLockPath $StateRoot
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Confirm-KbpLockedWithoutForeignLease -LockPath $lockPath -RunId $RunId -Token $token `
            -SkipForeignLease:$FixtureMode -KnownProcessIds $KnownKingmakerProcessIds -FixtureLockPath $fixtureLock
    } else {
        Confirm-KbpLockedWithoutForeignLease -LockPath $lockPath -RunId $RunId -Token $token -SkipForeignLease:$FixtureMode `
            -FixtureLockPath $fixtureLock
    }
    $statePath = $own.statePath
    try {
    New-Item -ItemType Directory -Path $transactionRoot | Out-Null
    New-Item -ItemType Directory -Path $backupRunRoot | Out-Null
    $mods = $own.modsPath
    $profileMods = if ($null -eq $CompatibilityProfile) { @() } else { @($CompatibilityProfile.mods) }
    $originalExisted = Test-Path -LiteralPath $mods -PathType Container
    $originalManifest = @(if ($originalExisted) { Get-KbpDirectoryManifest $mods })
    if ($null -ne $CompatibilityProfile -and -not $originalExisted -and
        $profileMods.Count -ne 0) {
        throw 'Compatibility profile requires an existing exact fixture tree.'
    }
    # A dependency staged from an external exact copy replaces the owner's
    # installed directory only inside this transaction: its live identity
    # (files and settings) is recorded now and re-verified after restore.
    $externallyStaged = @(foreach ($expectedMod in $profileMods) {
        if ($expectedMod.PSObject.Properties.Name -notcontains 'fixtureRelativePath') { continue }
        $liveDirectory = Join-Path $mods ([string]$expectedMod.directoryName)
        $liveExisted = Test-Path -LiteralPath $liveDirectory -PathType Container
        $liveIdentity = if ($liveExisted) { Get-KbpDirectoryContentIdentity $liveDirectory } else { $null }
        [ordered]@{
            directoryName = [string]$expectedMod.directoryName
            fixtureRelativePath = [string]$expectedMod.fixtureRelativePath
            stagedVersion = [string]$expectedMod.version
            stagedDirectoryManifestSha256 = [string]$expectedMod.directoryManifestSha256
            liveExisted = $liveExisted
            liveDirectoryManifestSha256 = if ($liveExisted) { $liveIdentity.directoryManifestSha256 } else { $null }
            liveFileCount = if ($liveExisted) { $liveIdentity.fileCount } else { 0 }
            liveTotalBytes = if ($liveExisted) { [long]$liveIdentity.totalBytes } else { [long]0 }
        }
    })
    $originalBackup = $own.originalBackup
    $stagedQuarantine = $own.stagedQuarantine
    $ownedPackage = $own.ownedPackagePath
    [IO.File]::Copy($package, $ownedPackage)
    $ownedPackageSha256 = Get-KbpSha256 $ownedPackage
    if ($ExpectedPackageSha256 -and $ownedPackageSha256 -cne $ExpectedPackageSha256) {
        Remove-Item -LiteralPath $ownedPackage -Force
        throw "The package changed after admission (admitted $ExpectedPackageSha256, now $ownedPackageSha256); nothing was staged or activated."
    }
    $state = [ordered]@{
        schemaVersion = 1; runId = $RunId; token = $token; status = 'Preparing'
        createdAtUtc = [DateTime]::UtcNow.ToString('o'); packagePath = $package; ownedPackagePath = $ownedPackage
        packageSha256 = $ownedPackageSha256; gameRoot = $own.gameRoot; modsPath = $mods
        originalExisted = $originalExisted; originalManifest = $originalManifest
        originalBackup = $originalBackup; stagedQuarantine = $stagedQuarantine
        stagingRunRoot = $stagingRunRoot; lockPath = $lockPath
        restorationVerified = $false; stagedMutationObserved = $false
        observedStagedManifest = @()
        compatibilityProfileId = if ($null -eq $CompatibilityProfile) { 'native-only' } else { [string]$CompatibilityProfile.profileId }
        compatibilityMods = @()
        externallyStagedMods = @($externallyStaged); externallyStagedModsRestored = $false
        activatedAtUtc = $null; restoredAtUtc = $null; restorationFailure = $null
    }
    Write-KbpJsonAtomic $statePath $state
    }
    catch {
        # Before the transaction state exists nothing was moved or staged
        # (the live Mods was only read): the run's empty directories go and
        # the lock is released, so a failed read never leaves an unresolved
        # lock without a record to restore from.
        $preStateFailure = $_
        if (-not (Test-Path -LiteralPath $statePath)) {
            # The transaction's own package copy (complete or partial) lives only in this run's backup folder.
            # Each cleanup step is attempted on its own; a failed step names the owned path that still needs cleanup,
            # and the token-checked lock release is attempted regardless.
            $cleanupFailures = @()
            $ownedCopy = Join-Path $backupRunRoot 'package.zip'
            try {
                if ([IO.Path]::GetFullPath($ownedCopy).StartsWith([IO.Path]::GetFullPath($backupRunRoot).TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -and
                    (Test-Path -LiteralPath $ownedCopy -PathType Leaf)) { Remove-Item -LiteralPath $ownedCopy -Force -ErrorAction Stop }
            }
            catch { $cleanupFailures += "owned package copy $ownedCopy ($($_.Exception.Message))" }
            foreach ($owned in @($backupRunRoot, $transactionRoot)) {
                try {
                    if ((Test-Path -LiteralPath $owned -PathType Container) -and
                        @(Get-ChildItem -LiteralPath $owned -Force).Count -eq 0) {
                        Remove-Item -LiteralPath $owned -Force -ErrorAction Stop
                    }
                }
                catch { $cleanupFailures += "owned folder $owned ($($_.Exception.Message))" }
            }
            $lockFailure = $null
            try { Remove-KbpOwnedLock $lockPath $RunId $token } catch { $lockFailure = $_.Exception.Message }
            if ($cleanupFailures.Count -gt 0 -or $lockFailure) {
                throw ("Runtime entry failed before its state existed (" + $preStateFailure.Exception.Message + ")" +
                    $(if ($lockFailure) { "; its lock could not be released: $lockFailure" } else { '; its lock was released' }) +
                    $(if ($cleanupFailures.Count -gt 0) { '; still to clean up: ' + ($cleanupFailures -join '; ') } else { '' }))
            }
        }
        throw $preStateFailure
    }
    try {
        $mod = Expand-KbpPackageToStaging -PackagePath $ownedPackage -StagingRunRoot $stagingRunRoot
        $stagedMods = Join-Path $stagingRunRoot 'Mods'
        New-Item -ItemType Directory -Path $stagedMods | Out-Null
        Move-Item -LiteralPath $mod -Destination (Join-Path $stagedMods 'KingmakerBuffPlanner')
        foreach ($expectedMod in $profileMods) {
            if ($expectedMod.directoryName -ceq 'KingmakerBuffPlanner') {
                throw 'Compatibility profile cannot replace the project-owned mod.'
            }
            $sourceMod = Get-KbpCompatibilitySourcePath $expectedMod $mods
            $sourceIdentity = Assert-KbpCompatibilityModIdentity $expectedMod $sourceMod
            # The staged directory takes the profile's directory name, so an
            # external copy may carry its version in its own name (two
            # copies of one mod side by side under the fixture root).
            $stagedMod = Join-Path $stagedMods ([string]$expectedMod.directoryName)
            if (Test-Path -LiteralPath $stagedMod) {
                throw "Compatibility profile stages one directory twice: $($expectedMod.directoryName)"
            }
            Copy-Item -LiteralPath $sourceMod -Destination $stagedMod -Recurse
            [void](Assert-KbpCompatibilityModIdentity $expectedMod $stagedMod)
            $state.compatibilityMods += @([ordered]@{
                directoryName = [string]$expectedMod.directoryName
                ummId = [string]$expectedMod.ummId
                version = [string]$expectedMod.version
                directoryManifestSha256 = [string]$sourceIdentity.directoryManifestSha256
                fileCount = [int]$sourceIdentity.fileCount
                totalBytes = [long]$sourceIdentity.totalBytes
            })
        }
        $sentinel = [ordered]@{ schemaVersion = 1; runId = $RunId; token = $token; statePath = $statePath }
        Write-KbpJsonAtomic (Join-Path $stagedMods '.kbp-runtime-sentinel.json') $sentinel
        $state.status = 'Prepared'
        $state.stagedManifest = @(Get-KbpDirectoryManifest $stagedMods)
        Write-KbpJsonAtomic $statePath $state

        $originalMoveAttempts = 0
        if ($originalExisted) {
            $originalMoveAttempts = Move-KbpDirectoryWithRetry -Source $mods -Destination $originalBackup `
                -Attempts $MoveAttempts -DelayMilliseconds $MoveDelayMilliseconds
        }
        $state.status = 'OriginalMoved'
        $state.originalMoveAttempts = [int]$originalMoveAttempts
        Write-KbpJsonAtomic $statePath $state
        [void](Move-KbpDirectoryWithRetry -Source $stagedMods -Destination $mods `
            -Attempts $MoveAttempts -DelayMilliseconds $MoveDelayMilliseconds)
        $state.status = 'Active'
        $state.activatedAtUtc = [DateTime]::UtcNow.ToString('o')
        Write-KbpJsonAtomic $statePath $state
        return $statePath
    }
    catch {
        $entryFailure = $_
        try {
            # Final review C8: the process ids are passed on only when the
            # caller gave them; passing an unbound (null) list would switch
            # off the live running-game check of the restoration.
            $restoreArguments = @{ RunId = $RunId; StateRoot = $StateRoot; StagingRoot = $StagingRoot; BackupRoot = $BackupRoot
                KingmakerInstallDir = $game; FixtureMode = $FixtureMode }
            if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
                $restoreArguments.KnownKingmakerProcessIds = $KnownKingmakerProcessIds
            }
            Restore-KbpRuntimeTransaction @restoreArguments | Out-Null
        }
        catch {
            throw "Runtime entry failed and restoration also failed. Entry: $($entryFailure.Exception.Message) Restore: $($_.Exception.Message)"
        }
        throw $entryFailure
    }
}

# The owner's installed directory of every externally staged dependency is
# back with exactly the identity recorded before activation (or absent if
# it was absent).
function Assert-KbpExternallyStagedLiveRestored($State, [string]$ModsPath) {
    if ($State.PSObject.Properties.Name -notcontains 'externallyStagedMods') { return }
    foreach ($record in @($State.externallyStagedMods)) {
        $liveDirectory = Join-Path $ModsPath ([string]$record.directoryName)
        $present = Test-Path -LiteralPath $liveDirectory -PathType Container
        if ([bool]$record.liveExisted -ne $present) {
            throw "Restored installed dependency presence changed: $($record.directoryName)"
        }
        if ($present) {
            $identity = Get-KbpDirectoryContentIdentity $liveDirectory
            if ($identity.directoryManifestSha256 -cne [string]$record.liveDirectoryManifestSha256 -or
                $identity.fileCount -ne [int]$record.liveFileCount -or
                [long]$identity.totalBytes -ne [long]$record.liveTotalBytes) {
                throw "Restored installed dependency identity mismatch: $($record.directoryName)"
            }
        }
    }
    $State.externallyStagedModsRestored = $true
}

# A directory rename on one volume either happens or does not. Right after
# Kingmaker exits, a file the run wrote can still be held open for a moment
# (live run casting-ws-import-20260923-i2-01: "Access to the path ...\Mods
# is denied"), so a sharing failure is retried briefly; any other failure,
# an occupied destination or a lock that outlasts the attempts still throws
# and restoration fails closed as before.
function Move-KbpDirectoryWithRetry {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [int]$Attempts = 10,
        [int]$DelayMilliseconds = 3000)
    for ($attempt = 1; ; $attempt++) {
        try {
            Move-Item -LiteralPath $Source -Destination $Destination -ErrorAction Stop
            return $attempt
        }
        catch {
            $transient = $_.Exception -is [System.UnauthorizedAccessException] -or
                $_.Exception -is [System.IO.IOException]
            if (-not $transient -or $attempt -ge $Attempts -or (Test-Path -LiteralPath $Destination) -or
                -not (Test-Path -LiteralPath $Source)) { throw }
            Start-Sleep -Milliseconds $DelayMilliseconds
        }
    }
}

# Where a run's folders are, from the lab's own configuration and the run id.
# Whatever its record says, only these are ever moved, deleted or written.
function Get-KbpTransactionPaths([string]$RunId, [string]$StateRoot, [string]$StagingRoot, [string]$BackupRoot, [string]$KingmakerInstallDir) {
    # Windows drops a dot at the end: the name would mean another folder.
    if ($RunId -cnotmatch '\A[A-Za-z0-9._-]{0,99}[A-Za-z0-9_-]\z') { throw "Invalid run id: $RunId" }
    foreach ($root in @($StateRoot, $StagingRoot, $BackupRoot, $KingmakerInstallDir)) {
        if ([string]::IsNullOrWhiteSpace($root)) { throw 'A runtime root is not known.' }
    }
    if ((Test-KbpSamePath $StateRoot $script:KbpRuntimeStateRoot) -and -not ((Test-KbpSamePath $StagingRoot $script:KbpRuntimeStagingRoot) -and
            (Test-KbpSamePath $BackupRoot $script:KbpRuntimeBackupRoot))) {
        throw 'Public runtime transaction roots must be the exact project-owned lab roots.'
    }
    $state = Get-KbpAbsolutePath $StateRoot
    $backup = Join-Path (Get-KbpAbsolutePath $BackupRoot) $RunId
    $game = Get-KbpAbsolutePath $KingmakerInstallDir
    return [pscustomobject]@{
        transactionRoot = Join-Path $state "transactions\$RunId"; statePath = Join-Path $state "transactions\$RunId\transaction.json"
        lockPath = Join-Path $state 'deployment.lock'; gameRoot = $game; modsPath = Join-Path $game 'Mods'
        backupRunRoot = $backup; originalBackup = Join-Path $backup 'Mods.original'; stagedQuarantine = Join-Path $backup 'Mods.staged'
        ownedPackagePath = Join-Path $backup 'package.zip'; stagingRunRoot = Join-Path (Get-KbpAbsolutePath $StagingRoot) $RunId
    }
}

function Test-KbpContainsLink([string]$Folder) {
    return @(Get-ChildItem -LiteralPath $Folder -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count -ne 0
}

# Neither a folder of the run nor any folder above it leads somewhere else.
function Assert-KbpNoLink($Paths) {
    $link = Find-KbpLinkedPath @($Paths.transactionRoot, $Paths.stagedQuarantine, $Paths.originalBackup,
        (Join-Path $Paths.stagingRunRoot 'Mods'), $Paths.modsPath)
    if ($link) { throw "A run-owned folder is a link to somewhere else: $link" }
}

# Nor where a recovery writes what it found.
function Assert-KbpNoRecordLink([string]$RunId, [string]$StateRoot, [string]$EvidenceRoot) {
    $link = Find-KbpLinkedPath @((Join-Path (Get-KbpAbsolutePath $EvidenceRoot) $RunId),
        (Join-Path (Get-KbpAbsolutePath $StateRoot) "protected-save-violations\$RunId.json"))
    if ($link) { throw "A run-owned folder is a link to somewhere else: $link" }
}

function Assert-KbpTransactionPaths($State, $Paths) {
    foreach ($name in @('gameRoot', 'modsPath', 'originalBackup', 'stagedQuarantine', 'stagingRunRoot', 'lockPath', 'ownedPackagePath')) {
        $recorded = $State.PSObject.Properties[$name]
        # Older records have no package copy.
        if ($null -eq $recorded -and $name -ceq 'ownedPackagePath') { continue }
        # As written, not as it could be resolved: .NET and PowerShell start a
        # relative path in different folders.
        if ($null -eq $recorded -or $recorded.Value -isnot [string] -or
            -not [string]::Equals($recorded.Value.TrimEnd('\'), $Paths.$name, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Runtime transaction $name is not the run's own: expected $($Paths.$name)"
        }
    }
    Assert-KbpNoLink $Paths
}

function Assert-KbpTransactionIdentity($State, [string]$RunId) {
    if ($State -isnot [Management.Automation.PSCustomObject] -or
        $State.schemaVersion -isnot [int] -or $State.schemaVersion -ne 1 -or
        $State.runId -isnot [string] -or -not (Test-KbpSameText $State.runId $RunId)) {
        throw "Runtime transaction state identity is invalid: it is not run $RunId."
    }
    if ($State.status -isnot [string]) { throw "Runtime transaction state has no status: $RunId" }
}

# The record of an ordinary recovery: whose it is, its phase, its fields and
# its folders. Reads only.
function Read-KbpTransactionRecord([string]$RunId, $Paths) {
    $state = Read-KbpJson $Paths.statePath
    Assert-KbpTransactionIdentity $state $RunId
    if ($null -ne $state.PSObject.Properties['modsRecovery']) {
        throw "Display recovery for $RunId must be finalized through Restore-Local.ps1."
    }
    if (@('Preparing', 'Prepared', 'OriginalMoved', 'Active', 'RestorationFailed', 'Restored' | Where-Object { Test-KbpSameText $_ $state.status }).Count -ne 1) {
        throw "Runtime transaction phase is not known: $($state.status)"
    }
    foreach ($name in @('originalExisted', 'restorationVerified', 'stagedMutationObserved')) {
        if ($null -eq $state.PSObject.Properties[$name] -or $state.$name -isnot [bool]) { throw "Runtime transaction $name is not a yes or no." }
    }
    if ($null -eq $state.PSObject.Properties['token'] -or $state.token -isnot [string] -or $state.token -cnotmatch '\A[a-f0-9]{32}\z') {
        throw 'Runtime transaction token is invalid.'
    }
    $needed = @('originalManifest', 'observedStagedManifest', 'restoredAtUtc') + @(if ($state.status -cin 'OriginalMoved', 'Active') { 'stagedManifest' })
    foreach ($name in $needed) { if ($null -eq $state.PSObject.Properties[$name]) { throw "Runtime transaction $name is missing." } }
    $rootListed = $false
    foreach ($entry in @($state.originalManifest)) {
        # Only where there was no Mods folder: kept as null or as an empty object.
        if (-not $state.originalExisted -and
            ($null -eq $entry -or ($entry -is [Management.Automation.PSCustomObject] -and @($entry.PSObject.Properties).Count -eq 0))) { continue }
        if ($entry -isnot [Management.Automation.PSCustomObject] -or $null -eq $entry.PSObject.Properties['path'] -or
            $null -eq $entry.PSObject.Properties['kind'] -or $entry.path -isnot [string] -or $entry.kind -isnot [string]) {
            throw 'Runtime transaction originalManifest is invalid.'
        }
        # Where there was no Mods folder, nothing of it can be listed.
        if (-not $state.originalExisted) { throw 'Runtime transaction originalManifest is invalid.' }
        if ($entry.path -ceq '.' -and $entry.kind -ceq 'directory') { $rootListed = $true }
    }
    # Even an empty Mods folder lists itself.
    if ($state.originalExisted -and -not $rootListed) {
        throw 'Runtime transaction originalManifest is invalid.'
    }
    Assert-KbpTransactionPaths $state $Paths
    return $state
}

# Everything an ordinary recovery is about to rely on, before the first change:
# the launcher's own cleanup and Restore-Local.ps1 both start here. Reads only.
function Assert-KbpRecoveryRecords {
    param([Parameter(Mandatory = $true)][string]$RunId,
        [string]$StateRoot = $script:KbpRuntimeStateRoot, [string]$StagingRoot = $script:KbpRuntimeStagingRoot,
        [string]$BackupRoot = $script:KbpRuntimeBackupRoot, [string]$KingmakerInstallDir = (Get-KbpGamePath),
        [string]$RegistryKeyPath = $script:KbpGameRegistryKey, [string]$EvidenceRoot = $script:KbpRuntimeEvidenceRoot)
    $paths = Get-KbpTransactionPaths $RunId $StateRoot $StagingRoot $BackupRoot $KingmakerInstallDir
    $state = Read-KbpTransactionRecord $RunId $paths
    Assert-KbpNoRecordLink $RunId $StateRoot $EvidenceRoot
    $found = @{}
    foreach ($name in @('display-registry.json', 'display-physical.json', 'protected-saves-before.json')) {
        $path = Join-Path $paths.transactionRoot $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { $found[$name] = $path }
    }
    if ($found['display-registry.json']) {
        Assert-KbpRegistrySnapshotOwner (Read-KbpRegistrySnapshotFile $found['display-registry.json']) $RunId $RegistryKeyPath $found['display-registry.json']
    }
    if ($found['display-physical.json'] -and
        -not (Test-KbpSameText (Read-KbpPhysicalDisplaySnapshotFile $found['display-physical.json']).runId $RunId)) {
        throw "Physical display snapshot file does not belong to run ${RunId}: $($found['display-physical.json'])"
    }
    if ($found['protected-saves-before.json']) { [void](Get-KbpProtectedSaveBaseline $found['protected-saves-before.json'] $RunId) }
    return [pscustomobject]@{ paths = $paths; state = $state
        registryPath = $found['display-registry.json']; physicalPath = $found['display-physical.json'] }
}

function Restore-KbpRuntimeTransaction {
    param(
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$StateRoot,
        [string]$StagingRoot = $script:KbpRuntimeStagingRoot,
        [string]$BackupRoot = $script:KbpRuntimeBackupRoot,
        [string]$KingmakerInstallDir = (Get-KbpGamePath),
        [switch]$FixtureMode,
        [int[]]$KnownKingmakerProcessIds
    )
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Assert-KbpNotRunning -KnownProcessIds $KnownKingmakerProcessIds
    } else { Assert-KbpNotRunning }
    $own = Get-KbpTransactionPaths $RunId $StateRoot $StagingRoot $BackupRoot $KingmakerInstallDir
    $statePath = $own.statePath
    $state = Read-KbpTransactionRecord $RunId $own
    if ($state.status -ceq 'Restored') { return $state }
    Assert-KbpOwnedLock $own.lockPath $RunId $state.token
    # Serialized with the owner's other lab (review C3): this run's Mods
    # folder is never moved while that lab's runtime lease is held.
    if (-not $FixtureMode) { Wait-KbpNoForeignRuntimeLease }
    $mods = $own.modsPath
    $preActivationNoOp = $false
    # A candidate still in staging is this run's too. Its sentinel is written
    # before its manifest is recorded, so only a preparation interrupted before
    # that has none. Refused before the phase is rewritten: a second attempt
    # must find the same record.
    $stagedCandidate = Join-Path $own.stagingRunRoot 'Mods'
    $stagedSentinel = Join-Path $stagedCandidate '.kbp-runtime-sentinel.json'
    if ((Test-Path -LiteralPath $stagedCandidate) -and @(Get-ChildItem -LiteralPath $stagedCandidate -Force).Count -ne 0 -and
        ((Test-Path -LiteralPath $stagedSentinel) -or $state.status -cnotin 'Preparing', 'RestorationFailed' -or
            $null -ne $state.PSObject.Properties['stagedManifest']) -and
        -not (Test-KbpOwnSentinel $stagedCandidate $RunId $state.token $statePath)) { throw 'Staged candidate ownership is ambiguous.' }
    try {
        if (-not $state.originalExisted -and (Test-Path -LiteralPath $own.originalBackup)) {
            throw 'A backup of the original Mods contradicts the record that there was none.'
        }
        # What is about to be moved is looked at first, all of it. A backup with
        # links in it only after it is back: a relative one leads to its own
        # file only from there.
        if ($state.originalExisted -and (Test-Path -LiteralPath $own.originalBackup) -and
            -not (Test-KbpContainsLink $own.originalBackup) -and
            -not (Test-KbpManifestEqual @($state.originalManifest) @(Get-KbpDirectoryManifest $own.originalBackup))) {
            throw 'Original Mods backup does not match its manifest.'
        }
        if (Test-Path -LiteralPath $own.stagedQuarantine) {
            if (-not (Test-KbpOwnSentinel $own.stagedQuarantine $RunId $state.token $statePath)) { throw 'Staged quarantine ownership is ambiguous.' }
            # Set aside by an earlier attempt, which may not have come to
            # writing down that it had changed. Whatever cannot be shown to be
            # as it was staged is kept: one with links (a package has none,
            # and from here they may lead nowhere) or one that cannot be read
            # must not keep the original away.
            if (-not $state.stagedMutationObserved) {
                $state.stagedMutationObserved = $true
                try {
                    if (-not (Test-KbpContainsLink $own.stagedQuarantine)) {
                        $setAside = @(Get-KbpDirectoryManifest $own.stagedQuarantine)
                        if ($null -ne $state.PSObject.Properties['stagedManifest'] -and
                            (Test-KbpManifestEqual @($state.stagedManifest) $setAside)) { $state.stagedMutationObserved = $false }
                        else { $state.observedStagedManifest = $setAside }
                    }
                }
                catch { Write-Warning "The candidate set aside is kept unread: $($_.Exception.Message)" }
            }
        }
        if (Test-Path -LiteralPath $mods -PathType Container) {
            $sentinelPath = Join-Path $mods '.kbp-runtime-sentinel.json'
            if (-not (Test-Path -LiteralPath $sentinelPath -PathType Leaf)) {
                $liveManifest = @(Get-KbpDirectoryManifest $mods)
                # Prepared included: the original's move can fail after the
                # staged tree is ready (live run
                # casting-qual-select-20260924-45bff28-01), leaving the
                # original in place and no backup.
                $interruptedBeforeActivation = $state.originalExisted -and
                    -not (Test-Path -LiteralPath $own.originalBackup) -and
                    $state.status -in @('Preparing', 'Prepared', 'RestorationFailed') -and
                    (Test-KbpManifestEqual @($state.originalManifest) $liveManifest)
                if ($interruptedBeforeActivation) {
                    $preActivationNoOp = $true
                }
                elseif (-not $state.originalExisted -and $state.status -ceq 'Prepared') {
                    throw 'Prepared state contradicts an unexpected live Mods directory.'
                }
                else { throw 'Live Mods ownership sentinel is missing; restoration refuses ambiguous state.' }
            }
            if (-not $preActivationNoOp) {
                if (-not (Test-KbpOwnSentinel $mods $RunId $state.token $statePath)) {
                    throw 'Live Mods ownership sentinel does not match transaction state.'
                }
                if (Test-Path -LiteralPath $own.stagedQuarantine) { throw 'Staged quarantine already exists.' }
                # Nothing is taken away before what replaces it is there.
                if ($state.originalExisted -and -not (Test-Path -LiteralPath $own.originalBackup -PathType Container)) {
                    throw 'Original Mods backup is missing.'
                }
                $currentStaged = @(Get-KbpDirectoryManifest $mods)
                $state.stagedMutationObserved = -not (Test-KbpManifestEqual @($state.stagedManifest) $currentStaged)
                if ($state.stagedMutationObserved) { $state.observedStagedManifest = $currentStaged }
                [void](Move-KbpDirectoryWithRetry -Source $mods -Destination $own.stagedQuarantine)
            }
        }

        if ($state.originalExisted) {
            if (-not $preActivationNoOp) {
                if (-not (Test-Path -LiteralPath $own.originalBackup -PathType Container)) {
                    throw 'Original Mods backup is missing.'
                }
                if (Test-Path -LiteralPath $mods) { throw 'Mods destination is occupied during restore.' }
                [void](Move-KbpDirectoryWithRetry -Source $own.originalBackup -Destination $mods)
                $restoredManifest = @(Get-KbpDirectoryManifest $mods)
                if (-not (Test-KbpManifestEqual @($state.originalManifest) $restoredManifest)) {
                    throw 'Restored Mods manifest/hash mismatch.'
                }
                Assert-KbpExternallyStagedLiveRestored -State $state -ModsPath $mods
            }
        }
        elseif (Test-Path -LiteralPath $mods) { throw 'Mods must remain absent because it was absent before entry.' }

        if (Test-Path -LiteralPath $own.stagedQuarantine -PathType Container) {
            if (-not (Test-KbpOwnSentinel $own.stagedQuarantine $RunId $state.token $statePath)) { throw 'Staged quarantine ownership is ambiguous.' }
            # A staged tree that changed during the run is evidence (the
            # change may be another lab's): it is kept, never deleted.
            if ([bool]$state.stagedMutationObserved) {
                $state | Add-Member -NotePropertyName stagedQuarantineKept -NotePropertyValue $true -Force
            }
            else {
                Assert-KbpNoLink $own
                Remove-Item -LiteralPath $own.stagedQuarantine -Recurse -Force
            }
        }
        if (Test-Path -LiteralPath $own.stagingRunRoot -PathType Container) {
            Assert-KbpNoLink $own
            # The sentinel goes last: a deletion that is interrupted can be finished.
            if (Test-Path -LiteralPath $stagedSentinel) {
                foreach ($item in @(Get-ChildItem -LiteralPath $stagedCandidate -Force | Where-Object { $_.FullName -cne $stagedSentinel })) {
                    Remove-Item -LiteralPath $item.FullName -Recurse -Force
                }
            }
            Remove-Item -LiteralPath $own.stagingRunRoot -Recurse -Force
        }
        $state.status = 'Restored'
        $state.restorationVerified = $true
        $state.restoredAtUtc = [DateTime]::UtcNow.ToString('o')
        Write-KbpJsonAtomic $statePath $state
        Remove-KbpOwnedLock $own.lockPath $RunId $state.token
        return $state
    }
    catch {
        $state.status = 'RestorationFailed'
        $state.restorationVerified = $false
        if ($state.PSObject.Properties.Name -contains 'restorationFailure') {
            $state.restorationFailure = $_.Exception.Message
        } else {
            $state | Add-Member -NotePropertyName restorationFailure -NotePropertyValue $_.Exception.Message
        }
        Write-KbpJsonAtomic $statePath $state
        throw "Runtime restoration failed closed for run $RunId. State: $statePath Cause: $($_.Exception.Message)"
    }
}
