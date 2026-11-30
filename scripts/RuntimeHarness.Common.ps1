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
        [Parameter(Mandatory = $true)][string]$Size,
        # Called with (name, 'attempted') before and (name, 'completed') after
        # each value is written (the caller journals the actual writes).
        [scriptblock]$OnValue)
    if ($Size -notmatch '^([0-9]+)x([0-9]+)$') { throw "Display size is invalid: $Size" }
    $width = [int]$Matches[1]; $height = [int]$Matches[2]
    $subKey = $KeyPath -replace '^HKCU:\\', ''
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($subKey)
    try {
        # The game's own options layer (DisplayMode_h1925482108): its
        # DisplayMode enum is serialized as one ASCII character ('0'
        # Windowed, '1' FullScreen - the value observed on this machine while
        # fullscreen); the Unity values alone are overridden at boot.
        foreach ($write in @(
                @('Screenmanager Resolution Width_h182942802', $width, [Microsoft.Win32.RegistryValueKind]::DWord),
                @('Screenmanager Resolution Height_h2627697771', $height, [Microsoft.Win32.RegistryValueKind]::DWord),
                @('Screenmanager Fullscreen mode_h3630240806', 0, [Microsoft.Win32.RegistryValueKind]::DWord),
                @('Screenmanager Resolution Use Native_h1405027254', 0, [Microsoft.Win32.RegistryValueKind]::DWord),
                @('DisplayMode_h1925482108', ([byte[]](48)), [Microsoft.Win32.RegistryValueKind]::Binary))) {
            if ($null -ne $OnValue) { & $OnValue $write[0] 'attempted' }
            $key.SetValue($write[0], $write[1], $write[2])
            if ($null -ne $OnValue) { & $OnValue $write[0] 'completed' }
        }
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
    $snapshot = [ordered]@{}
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
    foreach ($name in @($Before.Keys)) {
        if (-not $After.Contains($name)) { $differences.Add('removed:' + $name) }
        elseif ($After[$name].canonical -cne $Before[$name].canonical) { $differences.Add('changed:' + $name) }
    }
    foreach ($name in @($After.Keys)) { if (-not $Before.Contains($name)) { $differences.Add('added:' + $name) } }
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
    $values = [ordered]@{}
    foreach ($name in @($Snapshot.Keys)) {
        $entry = $Snapshot[$name]
        $data = if ($entry.value -is [byte[]]) { [Convert]::ToBase64String([byte[]]$entry.value) }
            elseif ($entry.value -is [string[]]) { ,@($entry.value) }
            else { [string]$entry.value }
        $values[$name] = [ordered]@{ kind = [string]$entry.kind; data = $data }
    }
    Write-KbpJsonAtomic $Path ([ordered]@{
        schemaVersion = 1; runId = $RunId; keyPath = $KeyPath; restored = $false
        savedAtUtc = [DateTime]::UtcNow.ToString('o'); values = $values
    })
}

function Read-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path)
    $file = Read-KbpJson $Path
    if ([int]$file.schemaVersion -ne 1 -or [string]::IsNullOrWhiteSpace([string]$file.keyPath)) {
        throw "Registry snapshot file is invalid: $Path"
    }
    $snapshot = [ordered]@{}
    foreach ($property in @($file.values.PSObject.Properties)) {
        $kind = [string]$property.Value.kind
        $data = $property.Value.data
        $value = switch ($kind) {
            'Binary' { ,[Convert]::FromBase64String([string]$data) }
            'DWord' { [int][string]$data }
            'QWord' { [long][string]$data }
            'MultiString' { ,[string[]]@($data) }
            default { [string]$data }
        }
        $snapshot[$property.Name] = [pscustomobject]@{ kind = $kind; value = $value
            canonical = Get-KbpRegistryCanonical $kind $value }
    }
    return [pscustomobject]@{ keyPath = [string]$file.keyPath; restored = [bool]$file.restored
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

# Puts back a saved snapshot that is not restored yet; the game must not run.
function Restore-KbpRegistrySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path, [int[]]$KnownKingmakerProcessIds)
    $saved = Read-KbpRegistrySnapshotFile -Path $Path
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
    if ([int]$file.schemaVersion -ne 1 -or
        [string]$file.kind -cne 'kbp-windowed-display-verification' -or
        [string]::IsNullOrWhiteSpace([string]$file.runId) -or
        [string]$file.expectedWindowSize -notmatch '^[0-9]{3,5}x[0-9]{3,5}$') {
        throw "Physical display snapshot file is invalid: $Path"
    }
    [void](Get-KbpPhysicalDisplaySnapshotValues $file.original)
    return $file
}

# Replaces a run-bound receipt with its update only over exactly the bytes
# that were admitted and consumed: the update is swapped in by File.Replace
# with a backup, and the displaced bytes must be the expected ones (otherwise
# they go back and nothing is certified). The SHA-256 of the bytes written is
# left in $script:KbpLastWrittenReceiptSha256 for the caller to carry forward.
function Write-KbpReceiptUpdate([string]$Path, $Value, [Parameter(Mandatory = $true)][string]$ExpectedSha256) {
    Resolve-KbpReceiptUpdate $Path
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes((($Value | ConvertTo-Json -Depth 20) + [Environment]::NewLine))
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $written = -join ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
    $temp = $Path + '.' + [Guid]::NewGuid().ToString('N') + '.update'
    $backup = $Path + '.displaced'
    $marker = $Path + '.update-pending'
    # The update is provisional until the displaced bytes are proven the
    # expected ones: the marker names both identities, so an interruption
    # anywhere in between is resolved (or held) by the next reader.
    Write-KbpJsonAtomic $marker ([ordered]@{ expectedSha256 = $ExpectedSha256; writtenSha256 = $written })
    [IO.File]::WriteAllBytes($temp, $bytes)
    try { [IO.File]::Replace($temp, $Path, $backup) }
    finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue } }
    Invoke-KbpTestPause 'receipt-swapped'
    if ((Get-KbpSha256 $backup) -cne $ExpectedSha256) {
        [IO.File]::Replace($backup, $Path, [NullString]::Value)
        Remove-Item -LiteralPath $marker -Force
        throw "The receipt changed while it was being consumed; the changed bytes are put back and nothing is certified: $Path"
    }
    Remove-Item -LiteralPath $backup -Force
    Remove-Item -LiteralPath $marker -Force
    $script:KbpLastWrittenReceiptSha256 = $written
}
# A receipt update interrupted between its swap and its verification: when
# the displaced bytes are the expected ones and the update is intact, it is
# completed; otherwise everything is kept and the receipt is held.
function Resolve-KbpReceiptUpdate([string]$Path) {
    $marker = $Path + '.update-pending'; $backup = $Path + '.displaced'
    if (-not (Test-Path -LiteralPath $marker) -and -not (Test-Path -LiteralPath $backup)) { return }
    $pending = $null
    try { $pending = Read-KbpJson $marker } catch { $pending = $null }
    if ($null -ne $pending -and -not (Test-Path -LiteralPath $backup) -and (Test-Path -LiteralPath $Path -PathType Leaf) -and (Get-KbpSha256 $Path) -ceq [string]$pending.expectedSha256) {
        # Interrupted before the swap: the receipt is untouched.
        Remove-Item -LiteralPath $marker -Force; return
    }
    if ($null -eq $pending -or -not (Test-Path -LiteralPath $backup -PathType Leaf) -or -not (Test-Path -LiteralPath $Path -PathType Leaf) -or
        (Get-KbpSha256 $backup) -cne [string]$pending.expectedSha256 -or (Get-KbpSha256 $Path) -cne [string]$pending.writtenSha256) {
        throw "A receipt update of $Path was interrupted with displaced bytes that are not the expected ones; both are kept and the receipt is held for the owner."
    }
    Remove-Item -LiteralPath $backup -Force
    Remove-Item -LiteralPath $marker -Force
}

function Confirm-KbpPhysicalDisplaySnapshotFile {
    param([Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]$CurrentSnapshot,
        [switch]$Reverify,
        # The admitted bytes: verified from that one read and certified only over them.
        [string]$ExpectedSha256)
    if ($ExpectedSha256) {
        $admittedBytes = [IO.File]::ReadAllBytes($Path)
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $digest = -join ($sha.ComputeHash($admittedBytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
        if ($digest -cne $ExpectedSha256) { throw "The physical display baseline changed after admission; it is preserved: $Path" }
        $file = [Text.Encoding]::UTF8.GetString($admittedBytes) | ConvertFrom-Json
        if ([int]$file.schemaVersion -ne 1 -or [string]$file.kind -cne 'kbp-windowed-display-verification' -or [string]::IsNullOrWhiteSpace([string]$file.runId) -or
            [string]$file.expectedWindowSize -notmatch '^[0-9]{3,5}x[0-9]{3,5}$') { throw "Physical display snapshot file is invalid: $Path" }
        [void](Get-KbpPhysicalDisplaySnapshotValues $file.original)
    }
    else { $file = Read-KbpPhysicalDisplaySnapshotFile -Path $Path }
    if ($ExpectedSha256) { $script:KbpLastWrittenReceiptSha256 = $ExpectedSha256 }
    if ([bool]$file.restored -and -not $Reverify) { return $file }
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
    Invoke-KbpTestPause 'physical-verify'
    if ($ExpectedSha256) { Write-KbpReceiptUpdate $Path $file $ExpectedSha256 } else { Write-KbpJsonAtomic $Path $file }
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
        [scriptblock]$GameCount = { @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue).Count })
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
        [scriptblock]$GameCount = { @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue).Count },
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
        @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue | ForEach-Object Id)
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
        else { @(Get-Process -Name $script:KbpGameProcessNames -ErrorAction SilentlyContinue) }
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

function Test-KbpManifestEqual($Expected, $Actual) {
    return (($Expected | ConvertTo-Json -Depth 8 -Compress) -ceq
        ($Actual | ConvertTo-Json -Depth 8 -Compress))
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
        $digest = [Security.Cryptography.SHA256]::Create()
        try { $script:KbpLastWrittenJsonSha256 = -join ($digest.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) } finally { $digest.Dispose() }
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
    return Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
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
    if ($lock.schemaVersion -ne 1 -or $lock.runId -cne $RunId -or $lock.token -cne $Token) {
        throw 'Runtime deployment lock ownership is ambiguous.'
    }
}

function Remove-KbpOwnedLock([string]$LockPath, [string]$RunId, [string]$Token) {
    Assert-KbpOwnedLock $LockPath $RunId $Token
    Remove-Item -LiteralPath $LockPath -Force
}

# --- Kingmaker native-test reservation, protocol 1 (docs/NATIVE-RESERVATION.md) ---
# A machine-wide convention the participating Kingmaker labs each implement on
# their own; it names no other lab and needs none to exist. This lab's rule is
# deliberately small and fails closed: a participating tool acquires the
# reservation before any mutable read and releases it last, only after its
# own verification succeeded. A refusal before any shared change releases it;
# anything unresolved after a shared change keeps it for the owner
# (docs/VALIDATION-POLICY.md, manual procedure). Nothing is adopted or resumed
# automatically.
$script:KbpReservationProtocol = 'kingmaker-native-test-reservation/1'
$script:KbpReservationLab = 'KingmakerBuffPlanner'
$script:KbpReservationMutexName = 'Global\KingmakerNativeTest.Reservation.v1'
$script:KbpReservationRecordPath = Join-Path $env:ProgramData 'KingmakerNativeTest\reservation.v1.json'

# The production convention, unless the offline-test seam
# KBP_TEST_RESERVATION_ROOT names a private reservation folder inside this
# checkout's artifacts\runtime-harness-tests. Production entrypoints never set
# it; tests set it and restore it in finally. Private mode is refused unless
# every mutable target of the operation lies in a harness test root too.
function Get-KbpReservationConvention {
    param([string[]]$Targets = @())
    $privateRoot = [string]$env:KBP_TEST_RESERVATION_ROOT
    if ([string]::IsNullOrWhiteSpace($privateRoot)) {
        return [pscustomobject]@{ MutexName = $script:KbpReservationMutexName; RecordPath = $script:KbpReservationRecordPath; Private = $false }
    }
    if (-not (Test-KbpHarnessTestPath $privateRoot)) {
        throw "KBP_TEST_RESERVATION_ROOT is not inside this checkout's artifacts\runtime-harness-tests: $privateRoot"
    }
    foreach ($target in @($Targets | Where-Object { -not [string]::IsNullOrWhiteSpace([string]$_) })) {
        if (-not (Test-KbpHarnessTestPath ([string]$target))) {
            throw "A private test reservation is refused for a shared target: $target"
        }
    }
    $full = [IO.Path]::GetFullPath($privateRoot).TrimEnd('\')
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($full.ToLowerInvariant()))[0..7] | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
    return [pscustomobject]@{ MutexName = 'Global\KbpHarnessTestReservation-' + $digest; RecordPath = Join-Path $full 'reservation.v1.json'; Private = $true }
}

# The convention for one run's reservation call: the private boundary also
# covers the run's transaction folder (journal, baselines, incident) and the
# incident folder the call names.
function Get-KbpRunReservationConvention([string]$StateRoot, [string]$RunId, [string[]]$Targets, [string]$IncidentDirectory) {
    return Get-KbpReservationConvention -Targets (@($StateRoot, (Join-Path $StateRoot ('transactions\' + $RunId)), $IncidentDirectory) + @($Targets))
}

# Reservation losses detected in this process, by the identity the caller
# asserted (run, token, state root): shared by a tool and the in-process
# helpers that borrow its reservation (each loads this file into its own
# script scope, so the state is global). A latch trips on a loss recorded
# after it began, as it does on a new incident file, whether or not that
# file could be written.
if ($null -eq (Get-Variable -Name KbpReservationLosses -Scope Global -ErrorAction SilentlyContinue)) { $global:KbpReservationLosses = @{}; $global:KbpReservationLossSequence = 0 }
function Get-KbpReservationLossKey([string]$RunId, [string]$Token, [string]$StateRoot) {
    $root = if ([string]::IsNullOrWhiteSpace($StateRoot)) { '' } else { [IO.Path]::GetFullPath($StateRoot).TrimEnd('\').ToLowerInvariant() }
    return "$RunId|$Token|$root"
}
function Set-KbpReservationLoss([string]$Key, [string]$Message) {
    $global:KbpReservationLossSequence++
    $global:KbpReservationLosses[$Key] = [pscustomobject]@{ Sequence = $global:KbpReservationLossSequence; Message = $Message }
}

# Runs $Body while holding the reservation mutex: a short critical section
# around the lease record, never held across a transaction. An abandoned mutex
# is owned all the same; the record stays the authority.
function Invoke-KbpUnderReservationMutex($Convention, [scriptblock]$Body) {
    $mutex = New-Object System.Threading.Mutex($false, [string]$Convention.MutexName)
    $owned = $false
    try {
        try { $owned = $mutex.WaitOne([TimeSpan]::FromSeconds(10)) }
        catch [System.Threading.AbandonedMutexException] { $owned = $true }
        if (-not $owned) { throw "The Kingmaker native-test reservation mutex stayed busy: $($Convention.MutexName)" }
        return (& $Body)
    }
    finally {
        if ($owned) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}

# A strict JSON reader (RFC 8259) used only to admit a lease record before the
# permissive ConvertFrom-Json sees it: one object, double-quoted names and
# strings with valid escapes, no comments, no trailing commas, no single-quoted
# or unquoted names, and no name repeated (after decoding) within any object.
function Get-KbpJsonChar {
    if ($script:KbpJsonPos -ge $script:KbpJsonText.Length) { return [char]0 }
    return $script:KbpJsonText[$script:KbpJsonPos]
}

function Skip-KbpJsonSpace {
    while ($script:KbpJsonPos -lt $script:KbpJsonText.Length -and " `t`r`n".IndexOf($script:KbpJsonText[$script:KbpJsonPos]) -ge 0) { $script:KbpJsonPos++ }
}

function Read-KbpJsonString {
    if ((Get-KbpJsonChar) -ne [char]'"') { throw 'json: string expected' }
    $script:KbpJsonPos++
    $builder = New-Object System.Text.StringBuilder
    while ($true) {
        if ($script:KbpJsonPos -ge $script:KbpJsonText.Length) { throw 'json: unterminated string' }
        $c = $script:KbpJsonText[$script:KbpJsonPos]
        if ($c -eq [char]'"') { $script:KbpJsonPos++; return $builder.ToString() }
        if ([int]$c -lt 0x20) { throw 'json: control character in string' }
        if ($c -eq [char]'\') {
            $script:KbpJsonPos++
            $e = Get-KbpJsonChar
            switch -CaseSensitive ([string]$e) {
                '"' { [void]$builder.Append('"') } '\' { [void]$builder.Append('\') } '/' { [void]$builder.Append('/') }
                'b' { [void]$builder.Append([char]8) } 'f' { [void]$builder.Append([char]12) } 'n' { [void]$builder.Append("`n") }
                'r' { [void]$builder.Append("`r") } 't' { [void]$builder.Append("`t") }
                'u' {
                    $hex = if ($script:KbpJsonPos + 4 -lt $script:KbpJsonText.Length) { $script:KbpJsonText.Substring($script:KbpJsonPos + 1, 4) } else { '' }
                    if ($hex -cnotmatch '^[0-9A-Fa-f]{4}$') { throw 'json: bad unicode escape' }
                    [void]$builder.Append([char][Convert]::ToInt32($hex, 16))
                    $script:KbpJsonPos += 4
                }
                default { throw 'json: bad escape' }
            }
            $script:KbpJsonPos++
            continue
        }
        [void]$builder.Append($c)
        $script:KbpJsonPos++
    }
}

function Read-KbpJsonValue([switch]$RequireObject) {
    Skip-KbpJsonSpace
    $c = Get-KbpJsonChar
    if ($c -eq [char]'{') {
        $script:KbpJsonPos++
        $names = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
        Skip-KbpJsonSpace
        if ((Get-KbpJsonChar) -eq [char]'}') { $script:KbpJsonPos++; return }
        while ($true) {
            Skip-KbpJsonSpace
            $name = Read-KbpJsonString
            if (-not $names.Add($name)) { throw "json: repeated name $name" }
            Skip-KbpJsonSpace
            if ((Get-KbpJsonChar) -ne [char]':') { throw 'json: colon expected' }
            $script:KbpJsonPos++
            Read-KbpJsonValue
            Skip-KbpJsonSpace
            $next = Get-KbpJsonChar
            if ($next -eq [char]',') { $script:KbpJsonPos++; continue }
            if ($next -eq [char]'}') { $script:KbpJsonPos++; return }
            throw 'json: comma or closing brace expected'
        }
    }
    if ($RequireObject) { throw 'json: object expected' }
    if ($c -eq [char]'[') {
        $script:KbpJsonPos++
        Skip-KbpJsonSpace
        if ((Get-KbpJsonChar) -eq [char]']') { $script:KbpJsonPos++; return }
        while ($true) {
            Read-KbpJsonValue
            Skip-KbpJsonSpace
            $next = Get-KbpJsonChar
            if ($next -eq [char]',') { $script:KbpJsonPos++; continue }
            if ($next -eq [char]']') { $script:KbpJsonPos++; return }
            throw 'json: comma or closing bracket expected'
        }
    }
    if ($c -eq [char]'"') { [void](Read-KbpJsonString); return }
    foreach ($literal in @('true', 'false', 'null')) {
        if ($script:KbpJsonPos + $literal.Length -le $script:KbpJsonText.Length -and
            [string]::CompareOrdinal($script:KbpJsonText, $script:KbpJsonPos, $literal, 0, $literal.Length) -eq 0) {
            $script:KbpJsonPos += $literal.Length; return
        }
    }
    $number = [regex]::new('\G-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?').Match($script:KbpJsonText, $script:KbpJsonPos)
    if ($number.Success -and $number.Length -gt 0) { $script:KbpJsonPos += $number.Length; return }
    throw 'json: value expected'
}

function Test-KbpStrictJsonObject([string]$Text) {
    $script:KbpJsonText = $Text
    $script:KbpJsonPos = 0
    try {
        Read-KbpJsonValue -RequireObject
        Skip-KbpJsonSpace
        return $script:KbpJsonPos -eq $Text.Length
    }
    catch { return $false }
}

function Test-KbpRecordTime($Value) {
    $parsed = [DateTime]::MinValue
    return $Value -is [string] -and [DateTime]::TryParse([string]$Value, [Globalization.CultureInfo]::InvariantCulture,
        [Globalization.DateTimeStyles]::RoundtripKind, [ref]$parsed)
}

# The lease record, or $null when the resources are free. Valid UTF-8 (an
# optional UTF-8 BOM aside), one strictly valid JSON object (Test-KbpStrictJsonObject),
# and every documented common field: protocol (exact), lab, runId, purpose,
# token (any non-empty string), holderProcessId (positive integer),
# holderStartUtc and createdUtc (times), host. This lab's own records must
# also carry its 32-hex token and its state root. Anything else is ambiguous:
# it refuses and is never changed.
function Read-KbpReservationRecord($Convention) {
    $path = [string]$Convention.RecordPath
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    $bytes = $null
    # A release or takeover holds the record exclusively for a moment: a
    # sharing violation is waited out briefly before the record counts as unreadable.
    for ($attempt = 0; $attempt -lt 50 -and $null -eq $bytes; $attempt++) {
        try { $bytes = [IO.File]::ReadAllBytes($path) }
        catch [IO.FileNotFoundException] { return $null }
        catch [IO.IOException] { if ($_.Exception -is [IO.DirectoryNotFoundException]) { return $null }; Start-Sleep -Milliseconds 20 }
        catch { break }
    }
    return ConvertFrom-KbpReservationBytes $bytes $path
}

function ConvertFrom-KbpReservationBytes([byte[]]$Bytes, [string]$Path) {
    $record = $null
    try {
        $bytes = $Bytes
        $offset = if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { 3 } else { 0 }
        $text = [Text.UTF8Encoding]::new($false, $true).GetString($bytes, $offset, $bytes.Length - $offset)
        if (Test-KbpStrictJsonObject $text) { $record = $text | ConvertFrom-Json }
    }
    catch { $record = $null }
    $valid = $null -ne $record -and $record -is [pscustomobject]
    if ($valid) {
        foreach ($field in @('protocol', 'lab', 'runId', 'purpose', 'token', 'holderProcessId', 'holderStartUtc', 'host', 'createdUtc')) {
            if ($null -eq $record.PSObject.Properties[$field]) { $valid = $false }
        }
    }
    $valid = $valid -and $record.protocol -is [string] -and [string]$record.protocol -ceq $script:KbpReservationProtocol -and
        $record.lab -is [string] -and -not [string]::IsNullOrEmpty([string]$record.lab) -and
        $record.runId -is [string] -and $record.purpose -is [string] -and $record.host -is [string] -and
        $record.token -is [string] -and -not [string]::IsNullOrEmpty([string]$record.token) -and
        ($record.holderProcessId -is [int] -or $record.holderProcessId -is [long]) -and [long]$record.holderProcessId -gt 0 -and
        (Test-KbpRecordTime $record.holderStartUtc) -and (Test-KbpRecordTime $record.createdUtc)
    if ($valid -and [string]$record.lab -ceq $script:KbpReservationLab) {
        $valid = [string]$record.token -cmatch '^[0-9a-f]{32}$' -and $null -ne $record.PSObject.Properties['stateRoot'] -and
            $record.stateRoot -is [string] -and -not [string]::IsNullOrEmpty([string]$record.stateRoot)
    }
    if (-not $valid) {
        throw "The Kingmaker native-test reservation record is unreadable, malformed or of an unknown protocol; it is left for the owner: $Path"
    }
    return $record
}

function Get-KbpStartInstant([string]$Text) {
    $parsed = [DateTime]::MinValue
    if (-not [DateTime]::TryParse($Text, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind, [ref]$parsed)) { return $null }
    return $parsed.ToUniversalTime()
}

# Whether the record's writer is this process (same PID and start instant).
function Test-KbpWriterIsCurrent($Record) {
    $recorded = Get-KbpStartInstant ([string]$Record.holderStartUtc)
    return [long]$Record.holderProcessId -eq $PID -and $null -ne $recorded -and (Get-Process -Id $PID).StartTime.ToUniversalTime() -eq $recorded
}

# Whether the record's writer still runs. Only a conclusive "no such process"
# or a different start instant is "exited"; an inconclusive lookup counts as
# alive.
function Test-KbpWriterAlive($Record) {
    $process = $null
    try { $process = [Diagnostics.Process]::GetProcessById([int]$Record.holderProcessId) }
    catch [ArgumentException] { return $false }
    catch { return $true }
    try {
        $recorded = Get-KbpStartInstant ([string]$Record.holderStartUtc)
        if ($null -eq $recorded) { return $true }
        return $process.StartTime.ToUniversalTime() -eq $recorded
    }
    catch { return $true }
    finally { $process.Dispose() }
}

function Test-KbpRecordBinding($Record, [string]$RunId, [string]$Token, [string]$StateRoot) {
    $stateFull = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    return $null -ne $Record -and [string]$Record.lab -ceq $script:KbpReservationLab -and [string]$Record.token -ceq $Token -and
        [string]$Record.runId -ceq $RunId -and ([string]$Record.stateRoot).Equals($stateFull, [StringComparison]::OrdinalIgnoreCase)
}

function Get-KbpHolderText($Record, [string]$ReadFailure) {
    if ($ReadFailure) { return 'an unreadable or malformed record' }
    if ($null -eq $Record) { return 'no record' }
    return "$($Record.lab) run $($Record.runId) (process $($Record.holderProcessId))"
}

# The first loss of a run's reservation is kept beside the run
# (reservation-incident.json, written once, never replaced); each later loss
# is kept beside it in its own file, so that an operation started after an
# earlier incident still sees its own.
function Write-KbpReservationIncident([string]$Directory, [string]$RunId, [string]$Observed, [string]$Progress, $Convention) {
    if ([string]::IsNullOrEmpty($Directory) -or -not (Test-Path -LiteralPath $Directory -PathType Container)) { return }
    $path = Join-Path $Directory 'reservation-incident.json'
    if (Test-Path -LiteralPath $path) { $path = Join-Path $Directory ('reservation-incident-' + [DateTime]::UtcNow.Ticks + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '.json') }
    # An unreadable replacement record is recorded as such; the incident is kept regardless.
    $recordSha = $null
    try { if (Test-Path -LiteralPath $Convention.RecordPath -PathType Leaf) { $recordSha = Get-KbpSha256 $Convention.RecordPath } }
    catch { $recordSha = 'unavailable' }
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(([ordered]@{ schemaVersion = 1; runId = $RunId; kind = 'lost Kingmaker native-test reservation'
        observed = $Observed; progress = $Progress; recordSha256 = $recordSha; recordedAtUtc = [DateTime]::UtcNow.ToString('o') } | ConvertTo-Json))
    try {
        $stream = [IO.File]::Open($path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
    } catch [IO.IOException] { }
}

function Write-KbpLeaseRecord($Convention, [System.Collections.IDictionary]$Lease, [bool]$Replace) {
    $temporary = $Convention.RecordPath + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($Lease | ConvertTo-Json))
    $stream = [IO.File]::Open($temporary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
    if ($Replace) { [IO.File]::Replace($temporary, $Convention.RecordPath, [NullString]::Value) }
    else { [IO.File]::Move($temporary, $Convention.RecordPath) }
}

# Reserves the shared Kingmaker native-test resources for one run of this lab,
# with this process as its writer, or refuses naming the holder. A present
# record is a reservation whoever wrote it and whether or not its writer runs.
function Enter-KbpNativeReservation {
    param(
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$Purpose,
        [Parameter(Mandatory = $true)][string]$StateRoot,
        [string[]]$Targets = @(),
        # The installation this run is admitted for (its own record names it;
        # recovery binds the transaction's installation to it).
        [string]$Installation)
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets
    $stateFull = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    return Invoke-KbpUnderReservationMutex $leaseConvention {
        $directory = Split-Path -Parent $leaseConvention.RecordPath
        [void][IO.Directory]::CreateDirectory($directory)
        if (((Get-Item -LiteralPath $directory -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "The Kingmaker native-test reservation folder is a link: $directory"
        }
        $current = Read-KbpReservationRecord $leaseConvention
        if ($null -ne $current) {
            throw ("Kingmaker native-test resources are reserved by $($current.lab) run $($current.runId) " +
                "(process $($current.holderProcessId)); $($leaseConvention.RecordPath)")
        }
        $lease = [ordered]@{
            protocol = $script:KbpReservationProtocol; lab = $script:KbpReservationLab; runId = $RunId; purpose = $Purpose
            token = [Guid]::NewGuid().ToString('N'); holderProcessId = $PID
            holderStartUtc = (Get-Process -Id $PID).StartTime.ToUniversalTime().ToString('o'); host = $env:COMPUTERNAME
            createdUtc = [DateTime]::UtcNow.ToString('o'); stateRoot = $stateFull
        }
        if (-not [string]::IsNullOrWhiteSpace($Installation)) { $lease.installation = [IO.Path]::GetFullPath($Installation).TrimEnd('\') }
        Write-KbpLeaseRecord $leaseConvention $lease $false
        [pscustomobject]$lease
    }
}

# A separate process recovering an abandoned transaction of this lab: under
# the mutex the record must still be this run's reservation (lab, token, run,
# state root) and its writer must have exited (or be this process); the same
# token is then re-registered to this process. A live writer refuses
# byte-for-byte; a missing, replaced or unreadable record refuses (incident).
function Resume-KbpNativeReservation {
    param([string]$RunId, [string]$Token, [string]$StateRoot, [string[]]$Targets = @(), [string]$IncidentDirectory)
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets $IncidentDirectory
    Invoke-KbpUnderReservationMutex $leaseConvention {
        $path = [string]$leaseConvention.RecordPath
        $refuse = { param($Record, $Failure)
            $refusal = Get-KbpHolderText $Record $Failure
            Write-KbpReservationIncident $IncidentDirectory $RunId $refusal 'recovery admission' $leaseConvention
            throw ("Run $RunId does not hold its Kingmaker native-test reservation (now: $refusal; $path). " +
                "Nothing was changed; the owner resolves the transaction (docs/VALIDATION-POLICY.md).") }
        # A backup an interrupted takeover left behind is removed only as the
        # verified predecessor (this run's own reservation); anything else may
        # be a displaced successor: it is kept, recorded, and nothing proceeds.
        $leftBackup = $path + '.takeover-backup'
        if (Test-Path -LiteralPath $leftBackup) {
            $predecessor = $null
            try { $predecessor = ConvertFrom-KbpReservationBytes ([IO.File]::ReadAllBytes($leftBackup)) $leftBackup } catch { $predecessor = $null }
            # The predecessor must be this run's record whose writer has exited (a live writer of the same reservation is never displaced silently).
            if (-not (Test-KbpRecordBinding $predecessor $RunId $Token $StateRoot) -or (-not (Test-KbpWriterIsCurrent $predecessor) -and (Test-KbpWriterAlive $predecessor))) {
                Write-KbpReservationIncident $IncidentDirectory $RunId "a record displaced by an interrupted takeover ($leftBackup)" 'recovery admission' $leaseConvention
                throw "An interrupted takeover left a record that is not this run's reservation at $leftBackup (possibly a displaced successor); it is kept and nothing was changed; the owner resolves it."
            }
            Remove-Item -LiteralPath $leftBackup -Force
        }
        $observed = $null; $readFailure = $null
        try { $observed = Read-KbpReservationRecord $leaseConvention } catch { $readFailure = 'an unreadable or malformed record' }
        if ($null -ne $readFailure -or -not (Test-KbpRecordBinding $observed $RunId $Token $StateRoot)) { & $refuse $observed $readFailure }
        if (-not (Test-KbpWriterIsCurrent $observed) -and (Test-KbpWriterAlive $observed)) {
            throw "Run $RunId is still held by its live process $($observed.holderProcessId); recovery waits until that process has exited."
        }
        # The record is then verified again through a handle that admits no
        # other writer, and replaced failure-atomically: a complete new record
        # is written beside it and swapped in by File.Replace (the verified
        # file kept as the backup), so the public path always holds a complete
        # record. The displaced file must be the verified one (its file
        # identity); a successor that took the path in between is put back
        # and recorded as an incident.
        $share = [IO.FileShare]::Read -bor [IO.FileShare]::Delete
        $stream = $null; $current = $null
        for ($attempt = 0; $attempt -lt 50 -and $null -eq $stream; $attempt++) {
            try { $stream = New-Object IO.FileStream($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, $share) }
            catch [IO.FileNotFoundException] { & $refuse $null $null }
            catch [IO.IOException] { Start-Sleep -Milliseconds 20 }
            catch { break }
        }
        if ($null -eq $stream) { throw "Run $RunId's reservation record could not be opened for its takeover; nothing was changed: $path" }
        $temp = $path + '.' + $PID + '.takeover'
        $backup = $path + '.takeover-backup'
        $displaced = $null; $verifiedIdentity = $null
        try {
            $buffer = New-Object byte[] $stream.Length
            $read = 0
            while ($read -lt $buffer.Length) { $chunk = $stream.Read($buffer, $read, $buffer.Length - $read); if ($chunk -le 0) { break }; $read += $chunk }
            try { $current = ConvertFrom-KbpReservationBytes $buffer $path } catch { $readFailure = 'an unreadable or malformed record' }
            if ($null -ne $readFailure -or -not (Test-KbpRecordBinding $current $RunId $Token $StateRoot) -or
                [string]$current.holderProcessId -cne [string]$observed.holderProcessId -or [string]$current.holderStartUtc -cne [string]$observed.holderStartUtc) {
                $stream.Dispose(); $stream = $null
                & $refuse $current $readFailure
            }
            $verifiedIdentity = [KbpFileIdentity]::OfHandle($stream.SafeFileHandle)
            $lease = [ordered]@{}
            foreach ($property in $current.PSObject.Properties) { $lease[$property.Name] = $property.Value }
            $lease.holderProcessId = $PID
            $lease.holderStartUtc = (Get-Process -Id $PID).StartTime.ToUniversalTime().ToString('o')
            $lease.host = $env:COMPUTERNAME
            $lease.recoveredFromProcessId = $current.holderProcessId
            Invoke-KbpTestPause 'takeover-verified'
            [IO.File]::WriteAllBytes($temp, [Text.UTF8Encoding]::new($false).GetBytes(($lease | ConvertTo-Json)))
            try { [IO.File]::Replace($temp, $path, $backup) }
            catch { throw "Run $RunId's reservation record could not be rewritten for its takeover; nothing was changed ($($_.Exception.Message)): $path" }
            Invoke-KbpTestPause 'takeover-replaced'
            $displaced = Get-KbpDirectoryIdentity $backup
        }
        finally {
            if ($null -ne $stream) { $stream.Dispose() }
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
        }
        if ($displaced -cne $verifiedIdentity) {
            # Not the verified file: a successor took the path; it goes back, this takeover's record is discarded.
            [IO.File]::Replace($backup, $path, [NullString]::Value)
            Write-KbpReservationIncident $IncidentDirectory $RunId 'a record installed during the takeover' 'recovery admission' $leaseConvention
            throw "Run $RunId's reservation record was replaced during the takeover; the replacement is kept and nothing was changed: $path"
        }
        Remove-Item -LiteralPath $backup -Force
    }
}

# Refuses unless the record is this lab's reservation for exactly this run,
# token and state root, written by this process (a tool and the in-process
# helpers that borrow its reservation). A lost, replaced or unreadable record
# stops the caller before its next shared change; the record is left alone
# and the first loss is kept in -IncidentDirectory.
function Assert-KbpNativeReservation {
    param([string]$RunId, [string]$Token, [string]$StateRoot, [string[]]$Targets = @(), [string]$IncidentDirectory, [string]$Progress,
        # Returns the verified record (its installation binding included).
        [switch]$PassThru)
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets $IncidentDirectory
    $current = $null; $readFailure = $null
    try { $current = Read-KbpReservationRecord $leaseConvention } catch { $readFailure = 'an unreadable or malformed record' }
    if ($null -eq $readFailure -and (Test-KbpRecordBinding $current $RunId $Token $StateRoot)) {
        if (Test-KbpWriterIsCurrent $current) { if ($PassThru) { return $current }; return }
        $holder = "this run, registered to process $($current.holderProcessId)"
        $loss = "Run $RunId does not hold its Kingmaker native-test reservation (registered to process $($current.holderProcessId), not this one); only a separate recovery after that process exited may continue it."
    }
    else {
        $holder = Get-KbpHolderText $current $readFailure
        $loss = ("Run $RunId does not hold its Kingmaker native-test reservation (now: $holder; $($leaseConvention.RecordPath)). " +
            "Nothing more was changed; the owner resolves the transaction (docs/VALIDATION-POLICY.md).")
    }
    # The loss is latched first (shared in-process), then recorded as the
    # run's incident; a failure to persist the incident never hides it.
    Set-KbpReservationLoss (Get-KbpReservationLossKey $RunId $Token $StateRoot) $loss
    try { Write-KbpReservationIncident $IncidentDirectory $RunId $holder $Progress $leaseConvention }
    catch { $loss += " (its incident could not be recorded: $($_.Exception.Message))" }
    throw $loss
}

# Retires this run's reservation, under the mutex and only while it is still
# exactly this run's and this process's; non-interactive, and verified gone.
function Exit-KbpNativeReservation {
    param([string]$RunId, [string]$Token, [string]$StateRoot, [string[]]$Targets = @(), [string]$IncidentDirectory,
        # Run once the verified record's deletion disposition is set, while its
        # handle is still held (the record goes when the handle closes, even
        # if this process dies): a bound retirement journals that evidence. A
        # failure here never prevents the removal.
        [scriptblock]$AfterDisposition)
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets $IncidentDirectory
    Invoke-KbpUnderReservationMutex $leaseConvention {
        # Verified and removed through the same exclusive handle.
        $opened = Open-KbpReservationRecord $leaseConvention
        $refusal = $null; $foreignWriter = $false
        try {
            $current = if ($null -ne $opened) { $opened.Record } else { $null }
            $readFailure = if ($null -ne $opened) { $opened.ReadFailure } else { $null }
            if ($null -ne $readFailure -or -not (Test-KbpRecordBinding $current $RunId $Token $StateRoot)) { $refusal = Get-KbpHolderText $current $readFailure }
            elseif (-not (Test-KbpWriterIsCurrent $current)) { $foreignWriter = $true }
            else {
                if ($null -ne $AfterDisposition) { Invoke-KbpTestPause 'retirement-held' }
                [KbpFileDisposition]::MarkForDeletion($opened.Stream.SafeFileHandle)
                if ($null -ne $AfterDisposition) { try { & $AfterDisposition } catch { Write-Warning "The removal evidence could not be journaled: $($_.Exception.Message)" } }
            }
        }
        finally { if ($null -ne $opened -and $null -ne $opened.Stream) { $opened.Stream.Dispose() } }
        if ($foreignWriter) {
            $loss = "Run $RunId's reservation is registered to process $($current.holderProcessId), not this one; only a separate recovery after that process exited may continue it."
            Set-KbpReservationLoss (Get-KbpReservationLossKey $RunId $Token $StateRoot) $loss
            throw $loss
        }
        if ($null -ne $refusal) {
            Set-KbpReservationLoss (Get-KbpReservationLossKey $RunId $Token $StateRoot) "Run $RunId does not hold its Kingmaker native-test reservation (now: $refusal)."
            try { Write-KbpReservationIncident $IncidentDirectory $RunId $refusal 'release' $leaseConvention } catch { }
            throw ("Run $RunId does not hold its Kingmaker native-test reservation (now: $refusal; $($leaseConvention.RecordPath)). " +
                "Nothing more was changed; the owner resolves the transaction (docs/VALIDATION-POLICY.md).")
        }
        if (Test-Path -LiteralPath $leaseConvention.RecordPath) { throw "Run $RunId's reservation record could not be removed: $($leaseConvention.RecordPath)" }
    }
}

# The reservation record opened without any sharing (read and delete rights),
# read whole from that handle and decoded strictly: Stream (the open handle,
# or $null when another handle holds it), Record, ReadFailure; $null when no
# record exists.
function Open-KbpReservationRecord($Convention) {
    $path = [string]$Convention.RecordPath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $null }
    $rights = [Security.AccessControl.FileSystemRights]::Read -bor [Security.AccessControl.FileSystemRights]::Delete
    $stream = $null
    try { $stream = New-Object IO.FileStream($path, [IO.FileMode]::Open, $rights, [IO.FileShare]::None, 4096, [IO.FileOptions]::None) }
    catch [IO.FileNotFoundException] { return $null }
    catch { return [pscustomobject]@{ Stream = $null; Bytes = $null; Record = $null; ReadFailure = 'an unreadable or malformed record'; OpenError = $_.Exception.Message } }
    $buffer = New-Object byte[] $stream.Length
    $read = 0
    while ($read -lt $buffer.Length) {
        $chunk = $stream.Read($buffer, $read, $buffer.Length - $read)
        if ($chunk -le 0) { break }
        $read += $chunk
    }
    $record = $null; $failure = $null
    if ($read -ne $buffer.Length) { $failure = 'an unreadable or malformed record' }
    else { try { $record = ConvertFrom-KbpReservationBytes $buffer $path } catch { $failure = 'an unreadable or malformed record' } }
    return [pscustomobject]@{ Stream = $stream; Bytes = $buffer; Record = $record; ReadFailure = $failure; OpenError = $null }
}

# The configured game folder (GamePath.props), without probing the
# installation: what a tool names as its reservation target before it holds
# the reservation.
function Get-KbpConfiguredGamePath {
    if ($null -ne $script:KbpTestGamePath) { return $script:KbpTestGamePath }
    $propsPath = Join-Path (Get-KbpRepositoryRoot) 'GamePath.props'
    if (-not (Test-Path -LiteralPath $propsPath -PathType Leaf)) { throw 'GamePath.props is missing. Create the ignored machine-local file first.' }
    [xml]$props = Get-Content -LiteralPath $propsPath -Raw
    $path = [string]$props.Project.PropertyGroup.KingmakerInstallDir
    if ([string]::IsNullOrWhiteSpace($path)) { throw 'GamePath.props does not name a Kingmaker folder.' }
    return [IO.Path]::GetFullPath($path).TrimEnd('\')
}

if (-not ('KbpFileDisposition' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class KbpFileDisposition {
  [StructLayout(LayoutKind.Sequential)] struct FileDispositionInfo { [MarshalAs(UnmanagedType.U1)] public bool DeleteFile; }
  [DllImport("kernel32.dll", SetLastError = true)]
  static extern bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass, ref FileDispositionInfo info, uint size);
  // Deletes the file this open handle refers to (FileDispositionInfo), never a pathname.
  public static void MarkForDeletion(SafeFileHandle handle) {
    FileDispositionInfo info = new FileDispositionInfo { DeleteFile = true };
    if (!SetFileInformationByHandle(handle, 4, ref info, (uint)Marshal.SizeOf(typeof(FileDispositionInfo))))
      throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  }
}
'@
}

# The owner's exceptional retirement of a reservation record they inspected
# (scripts\Clear-KbpNativeReservation.ps1): under the reservation mutex, the
# record is opened without any sharing, its bytes are read and hashed from
# that handle, and the same handle is deleted, only while the bytes have
# exactly the SHA-256 the owner names and the record is either unreadable
# (ambiguous) or this lab's own whose writer has conclusively exited (PID and
# start instant). A peer's or a live writer's record is kept.
function Remove-KbpReservationRecordIfUnchanged($Convention, [string]$ExpectedSha256) {
    Invoke-KbpUnderReservationMutex $Convention {
        $path = [string]$Convention.RecordPath
        $opened = Open-KbpReservationRecord $Convention
        if ($null -eq $opened) { throw "No Kingmaker native-test reservation record exists: $path" }
        if ($null -eq $opened.Stream) { throw "The Kingmaker native-test reservation record is being used by another process; it is kept: $path ($($opened.OpenError))" }
        try {
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $actual = -join ($sha.ComputeHash($opened.Bytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
            if ($actual -cne $ExpectedSha256.ToLowerInvariant()) {
                throw "The Kingmaker native-test reservation record is not the one inspected (now SHA-256 $actual); it is kept: $path"
            }
            $record = $opened.Record
            if ($null -ne $record) {
                if ([string]$record.lab -cne $script:KbpReservationLab) {
                    throw "The reservation record names $($record.lab) run $($record.runId); it is kept and resolved in that lab: $path"
                }
                if (Test-KbpWriterAlive $record) {
                    throw "The reservation record's writer (process $($record.holderProcessId)) is running or not conclusively exited; it is kept: $path"
                }
            }
            [KbpFileDisposition]::MarkForDeletion($opened.Stream.SafeFileHandle)
        }
        finally { $opened.Stream.Dispose() }
        if (Test-Path -LiteralPath $path) { throw "The Kingmaker native-test reservation record could not be removed: $path" }
    }
}

# A directory's identity: its volume serial number and file index (the same
# folder however it is named), for journals that must find the same folder.
if (-not ('KbpFileIdentity' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class KbpFileIdentity {
  [StructLayout(LayoutKind.Sequential)] struct Info {
    public uint Attributes; public uint C1; public uint C2; public uint A1; public uint A2; public uint W1; public uint W2;
    public uint Volume; public uint SizeHigh; public uint SizeLow; public uint Links; public uint IndexHigh; public uint IndexLow; }
  [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
  static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
  [DllImport("kernel32.dll", SetLastError = true)]
  static extern bool GetFileInformationByHandle(SafeFileHandle handle, out Info info);
  public static string Get(string path) {
    using (SafeFileHandle handle = CreateFile(path, 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero)) {
      if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
      return OfHandle(handle);
    }
  }
  public static string OfHandle(SafeFileHandle handle) {
    Info info;
    if (!GetFileInformationByHandle(handle, out info)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    return info.Volume.ToString("x8") + "-" + info.IndexHigh.ToString("x8") + info.IndexLow.ToString("x8");
  }
}
'@
}
function Get-KbpDirectoryIdentity([string]$Path) { return [KbpFileIdentity]::Get([IO.Path]::GetFullPath($Path)) }

# Offline tests only: in private test mode a test holds a public entrypoint
# at a named point by creating pause-<name>.request in the private
# reservation folder; the entrypoint writes pause-<name>.reached and waits
# for pause-<name>.release (whose text 'abort' stops it there). Without the
# private test folder this does nothing.
function Invoke-KbpTestPause([string]$Name) {
    $privateRoot = [string]$env:KBP_TEST_RESERVATION_ROOT
    if ([string]::IsNullOrWhiteSpace($privateRoot) -or -not (Test-Path -LiteralPath (Join-Path $privateRoot "pause-$Name.request"))) { return }
    if (-not (Test-KbpHarnessTestPath $privateRoot)) { return }
    [IO.File]::WriteAllText((Join-Path $privateRoot "pause-$Name.reached"), [string]$PID)
    $release = Join-Path $privateRoot "pause-$Name.release"
    $deadline = [DateTime]::UtcNow.AddMinutes(3)
    while (-not (Test-Path -LiteralPath $release)) {
        if ([DateTime]::UtcNow -gt $deadline) { throw "Test pause $Name was never released." }
        Start-Sleep -Milliseconds 100
    }
    if (([IO.File]::ReadAllText($release)).Trim() -ceq 'abort') { throw "Stopped by the test at $Name." }
}

function Get-KbpStateReservationToken($State) {
    if ($null -eq $State -or $null -eq $State.PSObject.Properties['reservationToken']) { return $null }
    return [string]$State.reservationToken
}

# Retires a run's reservation bound to its journal (the runtime transaction
# unless -JournalPath names a fixture journal), with recoverable progress, all
# under the reservation mutex (so a repair cannot interleave): the readable
# journal must name the token and record the retirement as pending before
# the record is removed (verified); the completed retirement is journaled
# last (reservationReleasedAtUtc). A refused removal is journaled as refused.
# A failure to journal the completed removal is reported apart
# ($script:KbpRetirementJournalFailure) and repaired by the next recovery. An
# unbound claim (nothing of the run was created) is released with
# Exit-KbpNativeReservation instead.
function Complete-KbpRunReservation([string]$StateRoot, [string]$RunId, [string]$Token, [string[]]$Targets = @(), [string]$JournalPath) {
    if ([string]::IsNullOrEmpty($JournalPath)) { $JournalPath = Join-Path $StateRoot ('transactions\' + $RunId + '\transaction.json') }
    $directory = Split-Path -Parent $JournalPath
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets $directory
    Invoke-KbpUnderReservationMutex $leaseConvention {
        $journal = Read-KbpJson $JournalPath
        if ((Get-KbpStateReservationToken $journal) -cne $Token) { throw "Run $RunId's journal does not name the reservation being retired; it is kept." }
        # The attempt's evidence: pending, then disposed (the verified
        # record's deletion disposition set, journaled while its handle is
        # still held), then completed; a refusal is recorded for the attempt.
        $attempt = [Guid]::NewGuid().ToString('N')
        $journal | Add-Member -NotePropertyName reservationRetiringToken -NotePropertyValue $Token -Force
        $journal | Add-Member -NotePropertyName reservationRetirementAttempt -NotePropertyValue $attempt -Force
        [void]$journal.PSObject.Properties.Remove('reservationRetirementDisposed')
        Write-KbpJsonAtomic $JournalPath $journal
        Invoke-KbpTestPause 'retirement-pending'
        $markDisposed = {
            $disposedJournal = Read-KbpJson $JournalPath
            $disposedJournal | Add-Member -NotePropertyName reservationRetirementDisposed -NotePropertyValue $attempt -Force
            Write-KbpJsonAtomic $JournalPath $disposedJournal
        }
        try { Exit-KbpNativeReservation -RunId $RunId -Token $Token -StateRoot $StateRoot -Targets $Targets -IncidentDirectory $directory -AfterDisposition $markDisposed }
        catch {
            $refused = $_
            try {
                $journal = Read-KbpJson $JournalPath
                foreach ($name in @('reservationRetiringToken', 'reservationRetirementDisposed')) { [void]$journal.PSObject.Properties.Remove($name) }
                $journal | Add-Member -NotePropertyName reservationRetirementRefused -NotePropertyValue ([ordered]@{ attempt = $attempt; reason = $refused.Exception.Message }) -Force
                Write-KbpJsonAtomic $JournalPath $journal
            }
            catch { }
            throw $refused
        }
        Invoke-KbpTestPause 'retirement-removed'
        try {
            $journal = Read-KbpJson $JournalPath
            $journal | Add-Member -NotePropertyName reservationReleasedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
            foreach ($name in @('reservationRetiringToken', 'reservationRetirementAttempt', 'reservationRetirementDisposed', 'reservationRetirementRefused')) { [void]$journal.PSObject.Properties.Remove($name) }
            Write-KbpJsonAtomic $JournalPath $journal
        }
        catch {
            $script:KbpRetirementJournalFailure = "Run $RunId's reservation was retired, but the retirement could not be journaled ($($_.Exception.Message)); the next recovery journals it."
            Write-Warning $script:KbpRetirementJournalFailure
        }
    }
}

# A pending retirement whose attempt set the verified record's deletion
# disposition (journaled while its handle was held) and whose record is gone
# or is now another reservation was completed: the completion is journaled; a
# successor's record is left alone. Without that evidence nothing is
# concluded (ownership proven before an interruption is not a removal; the
# ambiguity is kept for the owner). Decided under the reservation mutex, from
# the journal reread there.
function Repair-KbpRetirementJournal([string]$JournalPath, [string]$StateRoot, [string]$RunId, [string[]]$Targets = @()) {
    if (-not (Test-Path -LiteralPath $JournalPath -PathType Leaf)) { return }
    $leaseConvention = Get-KbpRunReservationConvention $StateRoot $RunId $Targets (Split-Path -Parent $JournalPath)
    Invoke-KbpUnderReservationMutex $leaseConvention {
        $journal = Read-KbpJson $JournalPath
        if ($null -eq $journal.PSObject.Properties['reservationRetiringToken'] -or $null -ne $journal.PSObject.Properties['reservationReleasedAtUtc']) { return }
        $retiring = [string]$journal.reservationRetiringToken
        if ($retiring -cne (Get-KbpStateReservationToken $journal)) { throw "Run $RunId's journal records an inconsistent pending retirement; recovery admits nothing." }
        $attempt = if ($null -ne $journal.PSObject.Properties['reservationRetirementAttempt']) { [string]$journal.reservationRetirementAttempt } else { '' }
        $disposed = if ($null -ne $journal.PSObject.Properties['reservationRetirementDisposed']) { [string]$journal.reservationRetirementDisposed } else { '' }
        if ([string]::IsNullOrEmpty($attempt) -or $disposed -cne $attempt) { return }
        $current = Read-KbpReservationRecord $leaseConvention
        if (Test-KbpRecordBinding $current $RunId $retiring $StateRoot) { return }
        $journal | Add-Member -NotePropertyName reservationReleasedAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
        foreach ($name in @('reservationRetiringToken', 'reservationRetirementAttempt', 'reservationRetirementDisposed')) { [void]$journal.PSObject.Properties.Remove($name) }
        Write-KbpJsonAtomic $JournalPath $journal
    }
}

function Test-KbpTrue($Value) { return $Value -is [bool] -and $Value }

# A tool's fresh ownership checks as one latch: the first loss - detected by
# the tool, or recorded by a borrowed helper as the run's incident - is
# terminal for every later shared step, even if the record reads as this run's
# again.
function Get-KbpIncidentNames([string]$Directory) {
    if (-not (Test-Path -LiteralPath $Directory -PathType Container)) { return @() }
    return @(Get-ChildItem -LiteralPath $Directory -Filter 'reservation-incident*.json' -File | ForEach-Object { $_.Name })
}
function New-KbpLeaseLatch([string]$RunId, [string]$Token, [string]$StateRoot, [string[]]$Targets) {
    # Incidents recorded before this operation began belong to earlier ones
    # (an explicit recovery under its own admission is not stopped by them).
    $incident = Join-Path $StateRoot ('transactions\' + $RunId)
    return [pscustomobject]@{ RunId = $RunId; Token = $Token; StateRoot = $StateRoot; Targets = $Targets; Lost = $null; Earlier = @(Get-KbpIncidentNames $incident)
        LossMark = $global:KbpReservationLossSequence }
}
function Test-KbpLeaseLatch($Latch, [string]$Progress) {
    if ($null -ne $Latch.Lost) { return $false }
    # A loss any helper of this process detected for this reservation.
    $shared = $global:KbpReservationLosses[(Get-KbpReservationLossKey $Latch.RunId $Latch.Token $Latch.StateRoot)]
    if ($null -ne $shared -and $shared.Sequence -gt $Latch.LossMark) { $Latch.Lost = [string]$shared.Message; return $false }
    $incident = Join-Path $Latch.StateRoot ('transactions\' + $Latch.RunId)
    $recorded = @(Get-KbpIncidentNames $incident | Where-Object { @($Latch.Earlier) -notcontains $_ })
    if ($recorded.Count -ne 0) {
        $Latch.Lost = "Run $($Latch.RunId)'s reservation loss is recorded ($(Join-Path $incident $recorded[0])); no further shared step is taken."
        return $false
    }
    try {
        Assert-KbpNativeReservation -RunId $Latch.RunId -Token $Latch.Token -StateRoot $Latch.StateRoot -Targets $Latch.Targets `
            -IncidentDirectory $(if (Test-Path -LiteralPath $incident) { $incident } else { $null }) -Progress $Progress
        return $true
    }
    catch { $Latch.Lost = $_.Exception.Message; return $false }
}

# One shared cleanup step of a tool, dispatched only while its latch holds:
# Ran is false (and the action is never called) once the reservation is lost,
# for this step and every later one; an action's failure is returned as
# Error, its result as Output. A failure that is (or follows) an ownership
# loss inside the action is a loss (Lost set): terminal for the caller.
function Invoke-KbpCleanupStep($Latch, [string]$Progress, [scriptblock]$Action) {
    if ($null -ne $Latch -and -not (Test-KbpLeaseLatch $Latch $Progress)) { return [pscustomobject]@{ Ran = $false; Lost = $Latch.Lost; Output = $null; Error = $null } }
    try { $output = & $Action; return [pscustomobject]@{ Ran = $true; Lost = $null; Output = $output; Error = $null } }
    catch {
        $failure = $_.Exception.Message
        $lost = if ($null -ne $Latch -and -not (Test-KbpLeaseLatch $Latch "$Progress (after its failure)")) { $Latch.Lost } else { $null }
        return [pscustomobject]@{ Ran = $true; Lost = $lost; Output = $null; Error = $failure }
    }
}

# A run's mutation progress (format kbp-run-progress/1, initialized by the
# entry), journaled before each mutation that makes a restoration obligation
# real: registryWrite with exactly the values the launcher writes before the
# game starts (name -> canonical value), and gameLaunch (after which the game
# may change the saves, the display, the WORKING save and any game setting).
$script:KbpRunProgressFormat = 'kbp-run-progress/1'
function Set-KbpRunProgress([string]$StatePath,
    [ValidateSet('registryWrite', 'registryValue', 'registryWriteCompleted', 'gameLaunch', 'gameLaunchObserved', 'gameLaunchFailed')][string]$Name, [System.Collections.IDictionary]$Values,
    # registryValue: one planned value and its actual write state.
    [string]$ValueName, [ValidateSet('', 'attempted', 'completed')][string]$ValueState = '') {
    $state = Read-KbpJson $StatePath
    if ($null -eq (Get-KbpRunProgress $state)) { throw "The run's journal has no valid progress record; nothing is changed: $StatePath" }
    if ($Name -ceq 'registryValue') {
        $states = if ($null -ne $state.progress.PSObject.Properties['registryValueStates']) { $state.progress.registryValueStates } else { [pscustomobject]@{} }
        $states | Add-Member -NotePropertyName $ValueName -NotePropertyValue $ValueState -Force
        $state.progress | Add-Member -NotePropertyName registryValueStates -NotePropertyValue $states -Force
        Write-KbpJsonAtomic $StatePath $state
        if ($null -eq (Get-KbpRunProgress (Read-KbpJson $StatePath))) { throw "The run's progress record became inconsistent: $StatePath" }
        return
    }
    $state.progress | Add-Member -NotePropertyName ($Name + $(if ($Name -like '*Completed' -or $Name -like '*Observed' -or $Name -like '*Failed') { 'AtUtc' } else { 'StartedAtUtc' })) -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    if ($Name -ceq 'registryWrite') {
        $written = [ordered]@{}
        foreach ($key in @($Values.Keys)) { $written[[string]$key] = [string]$Values[$key] }
        $state.progress | Add-Member -NotePropertyName registryWrites -NotePropertyValue $written -Force
        # No value is attempted yet: the empty per-value state comes with the intent.
        $state.progress | Add-Member -NotePropertyName registryValueStates -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    Write-KbpJsonAtomic $StatePath $state
    if ($null -eq (Get-KbpRunProgress (Read-KbpJson $StatePath))) { throw "The run's progress record became inconsistent: $StatePath" }
}
# The run's validated progress, or $null when the journal cannot establish
# what happened (unknown history: an older, malformed or self-contradictory
# journal). RegistryWrite: the intent to write exactly RegistryWrites (some
# may have been written). Launch: 'none'; 'failed' (the launch dispatch
# definitely failed); 'observed' (the game process was seen); or
# 'indeterminate' (dispatched, outcome unknown: the game may have started).
function Get-KbpRunProgress($State) {
    if ($null -eq $State -or $null -eq $State.PSObject.Properties['progress'] -or $State.progress -isnot [pscustomobject]) { return $null }
    $progress = $State.progress
    if ($null -eq $progress.PSObject.Properties['format'] -or [string]$progress.format -cne $script:KbpRunProgressFormat) { return $null }
    $marks = @{}
    foreach ($name in @('registryWriteStartedAtUtc', 'registryWriteCompletedAtUtc', 'gameLaunchStartedAtUtc', 'gameLaunchObservedAtUtc', 'gameLaunchFailedAtUtc')) {
        $property = $progress.PSObject.Properties[$name]
        if ($null -eq $property) { $marks[$name] = $false; continue }
        if (-not (Test-KbpRecordTime $property.Value)) { return $null }
        $marks[$name] = $true
    }
    $hasWrites = $null -ne $progress.PSObject.Properties['registryWrites']
    $writes = @{}
    if ($hasWrites) {
        if ($progress.registryWrites -isnot [pscustomobject]) { return $null }
        foreach ($property in $progress.registryWrites.PSObject.Properties) {
            if ($property.Value -isnot [string] -or [string]::IsNullOrEmpty([string]$property.Value)) { return $null }
            $writes[$property.Name] = [string]$property.Value
        }
    }
    # The actual writes: each planned value attempted, then completed.
    $valueStates = $null
    if ($null -ne $progress.PSObject.Properties['registryValueStates']) {
        if ($progress.registryValueStates -isnot [pscustomobject]) { return $null }
        $valueStates = @{}
        foreach ($property in $progress.registryValueStates.PSObject.Properties) {
            if (@('attempted', 'completed') -cnotcontains [string]$property.Value -or -not $writes.ContainsKey($property.Name)) { return $null }
            $valueStates[$property.Name] = [string]$property.Value
        }
    }
    # Relationships: the write intent and its recorded values come together
    # (never empty); a completion needs its intent and every value written;
    # a launch outcome needs its dispatch, and is one outcome. Against the
    # obligation map, both ways: a settings write needs its declared game
    # registry obligation, and a run declaring one completes the settings
    # write before it launches the game.
    if ($marks.registryWriteStartedAtUtc -ne $hasWrites -or ($hasWrites -and $writes.Count -eq 0) -or
        ($marks.registryWriteCompletedAtUtc -and -not $marks.registryWriteStartedAtUtc) -or
        ($null -ne $valueStates -and -not $marks.registryWriteStartedAtUtc) -or
        ($marks.registryWriteCompletedAtUtc -and $null -ne $valueStates -and @($writes.Keys | Where-Object { $valueStates[$_] -cne 'completed' }).Count -ne 0) -or
        (($marks.gameLaunchObservedAtUtc -or $marks.gameLaunchFailedAtUtc) -and -not $marks.gameLaunchStartedAtUtc) -or
        ($marks.gameLaunchObservedAtUtc -and $marks.gameLaunchFailedAtUtc)) { return $null }
    $obligations = if ($null -ne $State.PSObject.Properties['obligations'] -and $State.obligations -is [pscustomobject]) { $State.obligations } else { $null }
    $declaresRegistry = $null -ne $obligations -and $null -ne $obligations.PSObject.Properties['displayRegistry']
    if ($null -ne $obligations -and $marks.registryWriteStartedAtUtc -and -not $declaresRegistry) { return $null }
    if ($declaresRegistry -and $marks.gameLaunchStartedAtUtc -and -not $marks.registryWriteCompletedAtUtc) { return $null }
    # The values the run may have written: those attempted or completed when
    # the writes were journaled one by one; otherwise every planned value
    # (each restored only while it still holds what the run wrote).
    # An interrupted write without per-value states is uncertain history: it
    # cannot show which values were attempted, so it grants none (a hold).
    if ($marks.registryWriteStartedAtUtc -and -not $marks.registryWriteCompletedAtUtc -and $null -eq $valueStates) { return $null }
    $owned = @{}
    foreach ($name in @($writes.Keys)) { if ($null -eq $valueStates -or $valueStates.ContainsKey($name)) { $owned[$name] = $writes[$name] } }
    $launch = if (-not $marks.gameLaunchStartedAtUtc) { 'none' } elseif ($marks.gameLaunchObservedAtUtc) { 'observed' } elseif ($marks.gameLaunchFailedAtUtc) { 'failed' } else { 'indeterminate' }
    return [pscustomobject]@{ RegistryWrite = $marks.registryWriteStartedAtUtc; RegistryWrites = $writes; OwnedWrites = $owned; Launch = $launch
        GameLaunch = @('observed', 'indeterminate') -ccontains $launch }
}
function Test-KbpRunProgress($State, [string]$Name) {
    $progress = Get-KbpRunProgress $State
    return $null -ne $progress -and $(if ($Name -ceq 'registryWrite') { $progress.RegistryWrite } else { $progress.GameLaunch })
}
# The values the windowed settings write (name -> canonical value).
function Get-KbpWindowedScreenWrites([string]$Size) {
    if ($Size -notmatch '^([0-9]+)x([0-9]+)$') { throw "Display size is invalid: $Size" }
    return [ordered]@{
        'Screenmanager Resolution Width_h182942802' = Get-KbpRegistryCanonical 'DWord' ([int]$Matches[1])
        'Screenmanager Resolution Height_h2627697771' = Get-KbpRegistryCanonical 'DWord' ([int]$Matches[2])
        'Screenmanager Fullscreen mode_h3630240806' = Get-KbpRegistryCanonical 'DWord' 0
        'Screenmanager Resolution Use Native_h1405027254' = Get-KbpRegistryCanonical 'DWord' 0
        'DisplayMode_h1925482108' = Get-KbpRegistryCanonical 'Binary' ([byte[]](48)) }
}

# Restores a run's registry receipt from one read of its bytes, bound to the
# run, the admitted key and (when given) the receipt bytes admitted earlier;
# a receipt that changed meanwhile is preserved and refuses. After the game
# launched, the whole key comes back. Before it (only the launcher's
# journaled writes happened), only those values that still hold what it
# wrote are restored; a value changed since is recorded as a conflict and
# left as it is; every other value is untouched.
function Restore-KbpRunRegistryReceipt {
    param([Parameter(Mandatory = $true)][string]$Path, [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$KeyPath, [Parameter(Mandatory = $true)][string]$ExpectedSha256, [Parameter(Mandatory = $true)]$Progress,
        # The caller's ownership check, run at the write dispatch (a loss stops it).
        [Parameter(Mandatory = $true)][scriptblock]$OwnershipCheck)
    $bytes = [IO.File]::ReadAllBytes($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = -join ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
    if ($digest -cne $ExpectedSha256) { throw "Run $RunId's game registry receipt changed after admission; it is preserved: $Path" }
    $script:KbpLastWrittenReceiptSha256 = $digest
    if ($Progress.Launch -ceq 'indeterminate') { throw "Run $RunId's game launch has no known outcome; its game registry receipt is kept pending for the owner: $Path" }
    $file = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
    if ([int]$file.schemaVersion -ne 1 -or [string]$file.runId -cne $RunId -or [string]$file.keyPath -cne $KeyPath) {
        throw "Run $RunId's game registry receipt does not name this run and the admitted key; it is preserved: $Path"
    }
    if (Test-KbpTrue $file.restored) { return @() }
    $snapshot = [ordered]@{}
    foreach ($property in @($file.values.PSObject.Properties)) {
        $kind = [string]$property.Value.kind
        $data = $property.Value.data
        $value = switch ($kind) {
            'Binary' { ,[Convert]::FromBase64String([string]$data) }
            'DWord' { [int][string]$data }
            'QWord' { [long][string]$data }
            'MultiString' { ,[string[]]@($data) }
            default { [string]$data }
        }
        $snapshot[$property.Name] = [pscustomobject]@{ kind = $kind; value = $value; canonical = Get-KbpRegistryCanonical $kind $value }
    }
    Assert-KbpNotRunning
    $conflicts = @()
    & $OwnershipCheck
    if ($Progress.Launch -ceq 'observed') { $restored = @(Restore-KbpRegistryValues -KeyPath $KeyPath -Snapshot $snapshot) }
    else {
        $restored = @()
        if ($KeyPath -notmatch '^HKCU:\\(.+)$') { throw "Only HKCU keys are restored: $KeyPath" }
        $current = Get-KbpRegistryValueSnapshot -KeyPath $KeyPath
        $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($Matches[1], $true)
        if ($null -eq $key) { throw "Registry key is missing: $KeyPath" }
        try {
            # Only the values the run actually wrote (or may have, when interrupted mid-write).
            foreach ($name in @($Progress.OwnedWrites.Keys)) {
                $now = if ($current.Contains($name)) { $current[$name].canonical } else { $null }
                $original = if ($snapshot.Contains($name)) { $snapshot[$name].canonical } else { $null }
                if ($now -ceq $original) { continue }
                if ($now -cne [string]$Progress.OwnedWrites[$name]) { $conflicts += $name; continue }
                & $OwnershipCheck
                if ($null -eq $original) { $key.DeleteValue($name, $false) }
                else { $key.SetValue($name, $snapshot[$name].value, [Microsoft.Win32.RegistryValueKind]([string]$snapshot[$name].kind)) }
                $restored += $name
            }
        }
        finally { $key.Dispose() }
        $after = Get-KbpRegistryValueSnapshot -KeyPath $KeyPath
        foreach ($name in $restored) {
            $now = if ($after.Contains($name)) { $after[$name].canonical } else { $null }
            $original = if ($snapshot.Contains($name)) { $snapshot[$name].canonical } else { $null }
            if ($now -cne $original) { throw "Registry restoration mismatch: $name" }
        }
    }
    $file.restored = $true
    $file | Add-Member -NotePropertyName restoredAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    $file | Add-Member -NotePropertyName restoredValues -NotePropertyValue @($restored) -Force
    $file | Add-Member -NotePropertyName conflictingValues -NotePropertyValue @($conflicts) -Force
    Write-KbpReceiptUpdate $Path $file $ExpectedSha256
    return $restored
}

# Closes a receipt whose mutation never started: nothing is replayed (an
# intervening change is not this run's and is preserved).
function Close-KbpUnincurredReceipt([string]$Path, [Parameter(Mandatory = $true)][string]$ExpectedSha256) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return }
    # Only the receipt the caller admitted (its exact bytes) is closed; other bytes are preserved.
    $bytes = [IO.File]::ReadAllBytes($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = -join ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) } finally { $sha.Dispose() }
    if ($digest -cne $ExpectedSha256) { throw "The receipt changed after it was admitted; it is preserved: $Path" }
    $receipt = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
    $script:KbpLastWrittenReceiptSha256 = $ExpectedSha256
    if ($null -ne $receipt.PSObject.Properties['restored'] -and (Test-KbpTrue $receipt.restored)) { return }
    $receipt | Add-Member -NotePropertyName restored -NotePropertyValue $true -Force
    $receipt | Add-Member -NotePropertyName incurred -NotePropertyValue $false -Force
    $receipt | Add-Member -NotePropertyName restoredAtUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
    Write-KbpReceiptUpdate $Path $receipt $ExpectedSha256
}

# A run's protected-save violation record and its owner acknowledgement, as
# their SHA-256 values, when the acknowledgement names the run and the exact
# bytes of the record (scripts\Confirm-KbpProtectedSaveReview.ps1); else $null.
function Get-KbpViolationAcknowledgement([string]$StateRoot, [string]$RunId) {
    $record = Join-Path $StateRoot "protected-save-violations\$RunId.json"
    $acknowledgement = Join-Path $StateRoot "protected-save-violations\acknowledged\$RunId.json"
    if (-not (Test-Path -LiteralPath $record -PathType Leaf) -or -not (Test-Path -LiteralPath $acknowledgement -PathType Leaf)) { return $null }
    try {
        $violation = Read-KbpJson $record
        $ack = Read-KbpJson $acknowledgement
        $recordSha = Get-KbpSha256 $record
        if ($null -eq $violation.PSObject.Properties['runId'] -or [string]$violation.runId -cne $RunId -or
            $null -eq $ack.PSObject.Properties['runId'] -or [string]$ack.runId -cne $RunId -or
            $null -eq $ack.PSObject.Properties['violationRecordSha256'] -or [string]$ack.violationRecordSha256 -cne $recordSha) { return $null }
        return [pscustomobject]@{ violationRecordSha256 = $recordSha; acknowledgementSha256 = (Get-KbpSha256 $acknowledgement) }
    }
    catch { return $null }
}

# The reasons a run is not settled (empty when it is), returned as one array
# (callers use it as it is, never wrapped in @()). The single settlement rule
# every release decision uses:
# - $Provenance (the entry's record of what this invocation created): an
#   invocation that created nothing leaves nothing of its own;
# - its own lock; any run-owned path left by an entry that never journaled;
#   a transaction not Restored and verified;
# - the obligation map journaled with the first state, reconciled with the
#   actual run-bound receipts: every declared obligation is a known kind at
#   its own location (a transaction sidecar beside the journal; the Heroism
#   preparation in the run's evidence folder), and every receipt present
#   there is declared - a missing, partial or contradictory map is
#   unsettled (a legacy or interrupted run is never settled by a tool);
# - each obligation's typed, run-bound evidence: the protected-save
#   comparison clean, or a blocking change acknowledged and resolved
#   (Resolve-KbpProtectedSaveViolation); the game registry restored; the
#   physical display verified; the Heroism preparation settled.
function Get-KbpRunUnsettledReasons([string]$StateRoot, [string]$RunId, [string]$StagingRoot, [string]$BackupRoot, $Provenance,
    # The evidence root the caller admitted: the journal must still name it.
    [string]$AdmittedEvidenceRoot,
    # Receipt kind -> SHA-256 of the bytes the caller admitted or verified
    # ('' for one admitted absent): settlement is decided only over those.
    [hashtable]$VerifiedReceipts) {
    $reasons = New-Object System.Collections.Generic.List[string]
    if ($null -ne $Provenance -and -not (Test-KbpTrue $Provenance.created)) { return ,$reasons.ToArray() }
    $lockPath = Join-Path $StateRoot 'deployment.lock'
    if (Test-Path -LiteralPath $lockPath) {
        $lockRun = '?'
        try { $lockRun = [string](Read-KbpJson $lockPath).runId } catch { }
        if ($lockRun -ceq $RunId -or $lockRun -ceq '?') { $reasons.Add('its deployment lock remains') }
    }
    $directory = Join-Path $StateRoot ('transactions\' + $RunId)
    $statePath = Join-Path $directory 'transaction.json'
    if (-not (Test-Path -LiteralPath $statePath -PathType Leaf)) {
        foreach ($owned in @($directory, $(if ($StagingRoot) { Join-Path $StagingRoot $RunId }), $(if ($BackupRoot) { Join-Path $BackupRoot $RunId }))) {
            if ($owned -and (Test-Path -LiteralPath $owned)) { $reasons.Add("its owned path remains: $owned") }
        }
        return ,$reasons.ToArray()
    }
    $state = $null
    try { $state = Read-KbpJson $statePath } catch { }
    if ($null -eq $state -or $null -eq $state.PSObject.Properties['status'] -or [string]$state.status -cne 'Restored' -or
        $null -eq $state.PSObject.Properties['restorationVerified'] -or -not (Test-KbpTrue $state.restorationVerified)) {
        $reasons.Add('its transaction is not Restored and verified')
        return ,$reasons.ToArray()
    }
    if ($null -eq $state.PSObject.Properties['obligations'] -or $state.obligations -isnot [pscustomobject]) {
        $reasons.Add('its restoration obligations were never journaled (a legacy or interrupted run; the owner resolves it)')
        return ,$reasons.ToArray()
    }
    # The run's evidence root is the one its journal names (never a caller's).
    $evidenceRoot = if ($null -ne $state.PSObject.Properties['evidenceRoot'] -and $state.evidenceRoot -is [string] -and -not [string]::IsNullOrWhiteSpace([string]$state.evidenceRoot) -and
        [string]$state.evidenceRoot -match '^[A-Za-z]:\\' -and [IO.Path]::GetFullPath([string]$state.evidenceRoot).TrimEnd('\') -ieq ([string]$state.evidenceRoot).TrimEnd('\')) { [string]$state.evidenceRoot } else { $null }
    if ($null -eq $evidenceRoot) {
        $reasons.Add('its evidence location is not journaled as an absolute path (the owner resolves it)')
        return ,$reasons.ToArray()
    }
    if ($AdmittedEvidenceRoot -and [IO.Path]::GetFullPath($evidenceRoot).TrimEnd('\') -ine [IO.Path]::GetFullPath($AdmittedEvidenceRoot).TrimEnd('\')) {
        $reasons.Add("its journal changed its evidence root after admission ($evidenceRoot, admitted $AdmittedEvidenceRoot)")
        return ,$reasons.ToArray()
    }
    $locations = [ordered]@{
        protectedSaves = Join-Path $directory 'protected-saves-before.json'
        displayRegistry = Join-Path $directory 'display-registry.json'
        displayPhysical = Join-Path $directory 'display-physical.json'
        heroismPreparation = Join-Path $evidenceRoot ($RunId + '\heroism-preparation-transaction.json') }
    $obligations = [ordered]@{}
    foreach ($property in $state.obligations.PSObject.Properties) {
        $name = $property.Name
        $declared = if ($property.Value -is [string] -and -not [string]::IsNullOrWhiteSpace([string]$property.Value)) { [IO.Path]::GetFullPath([string]$property.Value) } else { $null }
        $expected = if ($locations.Contains($name)) { $locations[$name] } else { $null }
        $located = $null -ne $declared -and $null -ne $expected -and $declared -ieq [IO.Path]::GetFullPath($expected)
        if (-not $located) { $reasons.Add("its obligation $name is unknown or names another location ($($property.Value))") }
        else { $obligations[$name] = $declared }
    }
    if ($null -ne $VerifiedReceipts) {
        foreach ($name in @($VerifiedReceipts.Keys)) {
            if (-not $locations.Contains([string]$name) -or $null -eq $VerifiedReceipts[$name]) { continue }
            $now = if (Test-Path -LiteralPath $locations[[string]$name] -PathType Leaf) { Get-KbpSha256 $locations[[string]$name] } else { '' }
            if ($now -cne [string]$VerifiedReceipts[$name]) { $reasons.Add("its $name receipt is not the bytes this recovery admitted or verified") }
        }
    }
    foreach ($name in @($locations.Keys)) {
        if ((Test-Path -LiteralPath ($locations[$name] + '.update-pending')) -or (Test-Path -LiteralPath ($locations[$name] + '.displaced'))) {
            $reasons.Add("its $name receipt has an unresolved update (the owner resolves it)")
        }
        if (-not $obligations.Contains($name) -and (Test-Path -LiteralPath $locations[$name])) {
            $reasons.Add("its $name receipt exists but is not a journaled obligation")
        }
    }
    # An obligation is incurred once its mutation started (journaled
    # progress); a receipt whose mutation never started needs no evidence
    # (its capture may never have completed, and nothing is replayed).
    # A journal that cannot establish its progress (older or malformed) is
    # unknown history: every obligation counts as incurred.
    $progress = Get-KbpRunProgress $state
    # Explicit holds: a damaged or self-contradictory progress record, and a
    # launch whose outcome is unknown (the game may still start).
    if ($null -eq $progress) { $reasons.Add('its progress record is missing, damaged or contradicts its obligations (the owner resolves it)') }
    elseif ($null -ne $progress -and $progress.Launch -ceq 'indeterminate') { $reasons.Add('its game launch has no known outcome (the game may still start; the owner resolves it)') }
    $launched = $null -eq $progress -or $progress.GameLaunch
    $incurred = @{ protectedSaves = $true; displayRegistry = ($null -eq $progress -or $progress.RegistryWrite -or $progress.GameLaunch); displayPhysical = $launched; heroismPreparation = $launched }
    foreach ($name in @($obligations.Keys)) {
        if (-not $incurred[$name] -or ($name -ceq 'protectedSaves' -and -not $launched -and -not (Test-Path -LiteralPath $obligations[$name]))) { $obligations.Remove($name) }
    }
    $read = { param([string]$Path) if ($Path -and (Test-Path -LiteralPath $Path -PathType Leaf)) { try { Read-KbpJson $Path } catch { $null } } else { $null } }
    $boundTo = { param($Record) $null -ne $Record -and $null -ne $Record.PSObject.Properties['runId'] -and [string]$Record.runId -ceq $RunId }
    if ($obligations.Contains('protectedSaves')) {
        $baseline = & $read $obligations['protectedSaves']
        $clean = (& $boundTo $baseline) -and $null -ne $baseline.PSObject.Properties['compared'] -and (Test-KbpTrue $baseline.compared)
        if ($clean -and (@($baseline.blocking).Count -ne 0 -or (Test-Path -LiteralPath (Join-Path $StateRoot "protected-save-violations\$RunId.json")))) {
            $resolution = if ($null -ne $baseline.PSObject.Properties['resolution']) { $baseline.resolution } else { $null }
            $acknowledged = Get-KbpViolationAcknowledgement $StateRoot $RunId
            $clean = $null -ne $resolution -and $null -ne $acknowledged -and
                $null -ne $resolution.PSObject.Properties['violationRecordSha256'] -and [string]$resolution.violationRecordSha256 -ceq $acknowledged.violationRecordSha256 -and
                $null -ne $resolution.PSObject.Properties['acknowledgementSha256'] -and [string]$resolution.acknowledgementSha256 -ceq $acknowledged.acknowledgementSha256
        }
        if (-not $clean) { $reasons.Add('its protected-save comparison is neither clean nor an acknowledged, resolved change') }
    }
    foreach ($name in @('displayRegistry', 'displayPhysical')) {
        if ($obligations.Contains($name)) {
            $sidecar = & $read $obligations[$name]
            if (-not (& $boundTo $sidecar) -or $null -eq $sidecar.PSObject.Properties['restored'] -or -not (Test-KbpTrue $sidecar.restored)) {
                $reasons.Add("its $name snapshot is not restored and verified")
            }
        }
    }
    if ($obligations.Contains('heroismPreparation')) {
        $preparation = & $read $obligations['heroismPreparation']
        $status = if ($null -ne $preparation -and $null -ne $preparation.PSObject.Properties['status'] -and $preparation.status -is [string]) { [string]$preparation.status } else { '' }
        $settled = (& $boundTo $preparation) -and @('Prepared', 'RolledBack') -ccontains $status
        if (-not $settled -and (& $boundTo $preparation) -and $status -ceq 'BackedUp' -and $null -ne $preparation.PSObject.Properties['workingPath'] -and
            (Test-Path -LiteralPath ([string]$preparation.workingPath) -PathType Leaf)) {
            $settled = (Get-KbpSha256 ([string]$preparation.workingPath)) -ceq [string]$preparation.originalSha256
        }
        if (-not $settled) { $reasons.Add('its Heroism preparation is neither prepared nor rolled back') }
    }
    return ,$reasons.ToArray()
}

function Test-KbpRunSettled([string]$StateRoot, [string]$RunId, [string]$StagingRoot, [string]$BackupRoot, $Provenance) {
    $reasons = Get-KbpRunUnsettledReasons $StateRoot $RunId $StagingRoot $BackupRoot $Provenance
    return $reasons.Count -eq 0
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

# Final review C2: a run whose protected-save comparison is still pending is
# unresolved until Restore-Local.ps1 -RunId finishes it.
function Assert-KbpNoPendingProtectedSaveComparison([string]$StateRoot) {
    foreach ($baselineFile in @(Get-ChildItem -LiteralPath $StateRoot -Filter protected-saves-before.json -File -Recurse -ErrorAction SilentlyContinue)) {
        $baselineRun = Split-Path -Leaf (Split-Path -Parent $baselineFile.FullName)
        try { $baseline = Read-KbpJson $baselineFile.FullName }
        catch {
            throw ("The protected-save baseline of run $baselineRun cannot be read: Restore-Local.ps1 -RunId $baselineRun " +
                "-CloseUnverifiableComparison records it for the owner's review and restores.")
        }
        if (-not [bool]$baseline.compared) {
            throw "The protected-save comparison of run $($baseline.runId) is pending (Restore-Local.ps1 -RunId $($baseline.runId) finishes it once the game has exited)."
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
    foreach ($record in @(Get-ChildItem -LiteralPath $folder -Filter '*.json' -File | Sort-Object Name)) {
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

function Assert-KbpNoUnresolvedTransaction([string]$StateRoot, [string]$FixtureLockPath) {
    if (-not $PSBoundParameters.ContainsKey('FixtureLockPath')) {
        $FixtureLockPath = Get-KbpDefaultFixtureLockPath $StateRoot
    }
    $lock = Join-Path $StateRoot 'deployment.lock'
    if (Test-Path -LiteralPath $lock) { throw "Unresolved runtime deployment lock exists: $lock" }
    Assert-KbpFixtureLockAbsent $FixtureLockPath
    Assert-KbpNoPendingProtectedSaveComparison $StateRoot
    foreach ($stateFile in @(Get-ChildItem -LiteralPath $StateRoot -Filter transaction.json -File -Recurse -ErrorAction SilentlyContinue)) {
        $state = Read-KbpJson $stateFile.FullName
        if ($state.status -cne 'Restored') {
            throw "Unresolved runtime transaction exists: $($state.runId) status=$($state.status)"
        }
    }
    # A display-mode run whose game registry was not restored yet.
    foreach ($snapshotFile in @(Get-ChildItem -LiteralPath $StateRoot -Filter display-registry.json -File -Recurse -ErrorAction SilentlyContinue)) {
        $snapshotState = Read-KbpJson $snapshotFile.FullName
        if (-not [bool]$snapshotState.restored) {
            throw "Unrestored game registry snapshot exists: $($snapshotFile.FullName) (Restore-Local.ps1 -RunId $($snapshotState.runId) restores it)."
        }
    }
    # A windowed run whose physical-display verification did not complete.
    foreach ($snapshotFile in @(Get-ChildItem -LiteralPath $StateRoot -Filter display-physical.json -File -Recurse -ErrorAction SilentlyContinue)) {
        $snapshotState = Read-KbpPhysicalDisplaySnapshotFile $snapshotFile.FullName
        if (-not [bool]$snapshotState.restored) {
            throw "Unverified physical display snapshot exists: $($snapshotFile.FullName) (Restore-Local.ps1 -RunId $($snapshotState.runId) verifies it without overwriting user settings)."
        }
    }
    # Review K6: an interrupted or unrecoverable install rollback is an
    # unresolved transaction too.
    foreach ($installFile in @(Get-ChildItem -LiteralPath $StateRoot -Filter install.json -File -Recurse -ErrorAction SilentlyContinue)) {
        $record = Read-KbpJson $installFile.FullName
        if (@('RollingBack', 'RollbackRecoveryNeeded') -ccontains [string]$record.status) {
            throw "Unresolved install rollback exists: $($installFile.FullName) status=$($record.status)"
        }
    }
}

# Removes a run's staging folder as one recoverable step: the folder must
# carry the run's mark, or be the folder whose identity a started cleanup
# journaled; the identity is journaled before anything is removed, so an
# obstructed cleanup can be retried once the obstruction clears.
function Remove-KbpRunStaging($State, [string]$StatePath, [switch]$EmptyOnly) {
    $stagePath = [IO.Path]::GetFullPath([string]$State.stagingRunRoot)
    if (-not (Test-Path -LiteralPath $stagePath -PathType Container)) { return }
    $identity = Get-KbpDirectoryIdentity $stagePath
    $owner = Join-Path $stagePath '.kbp-staging-owner'
    # The mark's pathname occupied by anything (a folder included) counts as a mark.
    $markPresent = Test-Path -LiteralPath $owner
    $marked = $markPresent -and (Test-Path -LiteralPath $owner -PathType Leaf) -and ([IO.File]::ReadAllText($owner)).Trim() -ceq [string]$State.token
    $journaled = $null -ne $State.PSObject.Properties['stagingCleanupIdentity'] -and [string]$State.stagingCleanupIdentity -ceq $identity
    # A mark naming another token is never removed, whatever was journaled.
    if (($markPresent -and -not $marked) -or (-not $marked -and -not $journaled)) { throw "The staging folder is not the one this run created; it is kept: $stagePath" }
    if (-not $journaled) {
        $State | Add-Member -NotePropertyName stagingCleanupIdentity -NotePropertyValue $identity -Force
        Write-KbpJsonAtomic $StatePath $State
    }
    [void](Assert-KbpPathWithin -Path $stagePath -Root (Split-Path -Parent $stagePath))
    if ($EmptyOnly) {
        if (Test-Path -LiteralPath $owner) { [IO.File]::Delete($owner) }
        [IO.Directory]::Delete($stagePath, $false)
    }
    else { Remove-Item -LiteralPath $stagePath -Recurse -Force }
}

function Expand-KbpPackageToStaging {
    param([string]$PackagePath, [string]$StagingRunRoot, [string]$OwnerToken)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    New-Item -ItemType Directory -Path $StagingRunRoot | Out-Null
    # The run's mark on the folder it created (its restoration removes only a marked folder).
    if ($OwnerToken) { [IO.File]::WriteAllText((Join-Path $StagingRunRoot '.kbp-staging-owner'), $OwnerToken) }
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
        [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]{1,100}$')][string]$RunId,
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
        [ValidateRange(0, 10000)][int]$MoveDelayMilliseconds = 3000,
        # The Kingmaker native-test reservation the calling tool (Deploy-Local
        # or the launcher) already holds for exactly this run; it stays the
        # caller's. Without it the entry acquires its own.
        [string]$ReservationToken,
        # The caller's restoration obligations (name -> evidence path),
        # journaled with the first transaction state, before any is incurred
        # (none for a standalone deployment).
        [System.Collections.IDictionary]$Obligations,
        # Run under this run's lock, after the first transaction state and
        # before anything is staged: the caller takes and journals its
        # restoration baselines (argument: the transaction folder).
        [scriptblock]$BeforeStaging,
        # Filled for the caller that owns the reservation: created = $true
        # once this entry created anything of the run (its lock first).
        [hashtable]$Provenance,
        # The run's evidence root, journaled so that every release decision
        # reconciles the run's evidence there (never a caller's).
        [string]$EvidenceRoot
    )
    # The Kingmaker native-test reservation comes first (docs/NATIVE-RESERVATION.md),
    # before any process, installation or state observation: borrowed only for
    # exactly this run, token, state root and writer process, or acquired here.
    $leaseTargets = @($StateRoot, $StagingRoot, $BackupRoot, [IO.Path]::GetFullPath($KingmakerInstallDir))
    if ([string]::IsNullOrEmpty($ReservationToken)) {
        $entryToken = [string](Enter-KbpNativeReservation -RunId $RunId -Purpose 'runtime-transaction' -StateRoot $StateRoot -Targets $leaseTargets -Installation $KingmakerInstallDir).token
        $ownsLease = $true
    } else {
        # The installation comes from the same read that verifies the holder.
        $entryIncident = Join-Path $StateRoot ('transactions\' + $RunId)
        # Before the journal exists, the run's evidence folder holds the incident.
        if (-not (Test-Path -LiteralPath $entryIncident) -and $EvidenceRoot -and (Test-Path -LiteralPath (Join-Path $EvidenceRoot $RunId))) { $entryIncident = Join-Path $EvidenceRoot $RunId }
        $admittedRecord = Assert-KbpNativeReservation -RunId $RunId -Token $ReservationToken -StateRoot $StateRoot -Targets $leaseTargets `
            -IncidentDirectory $(if (Test-Path -LiteralPath $entryIncident) { $entryIncident } else { $null }) -Progress 'entry admission' -PassThru
        $entryToken = $ReservationToken
        $ownsLease = $false
    }
    # The installation the reservation was admitted for (its record names it)
    # must be the one entered; it is journaled for every later verification.
    if ($ownsLease) {
        $admittedRecord = $null
        try { $admittedRecord = Read-KbpReservationRecord (Get-KbpRunReservationConvention $StateRoot $RunId $leaseTargets) } catch { $admittedRecord = $null }
    }
    $enteredInstallation = [IO.Path]::GetFullPath($KingmakerInstallDir).TrimEnd('\')
    $admittedInstallation = if ($null -eq $admittedRecord) { $null }
        elseif ($null -ne $admittedRecord.PSObject.Properties['installation']) { [string]$admittedRecord.installation } else { $enteredInstallation }
    if ($admittedInstallation -ine $enteredInstallation) {
        if ($ownsLease) { try { Exit-KbpNativeReservation -RunId $RunId -Token $entryToken -StateRoot $StateRoot -Targets $leaseTargets } catch { } }
        throw "Run $RunId's reservation was not admitted for the installation $KingmakerInstallDir (its record: $(if ($null -eq $admittedRecord) { 'unreadable' } else { $admittedInstallation })); nothing was changed."
    }
    # A separate process restoring this run (Restore-Local holds the same
    # per-run mutex) cannot interleave with this entry.
    $runMutex = [Threading.Mutex]::new($false, ('Global\KbpRestore-' + $RunId.ToLowerInvariant()))
    $runMutexHeld = $false
    # What this entry created; every early exit settles from it, after the
    # local mutex (below).
    $entryProvenance = if ($null -ne $Provenance) { $Provenance } else { @{ created = $false } }
    $entrySucceeded = $false
    try {
    try { $runMutexHeld = $runMutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $runMutexHeld = $true }
    $lockTaken = $false
    try {
    if (-not $runMutexHeld) { throw "Another process is restoring run $RunId." }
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
    Assert-KbpNoUnresolvedTransaction $StateRoot

    $token = [Guid]::NewGuid().ToString('N')
    $lockPath = Join-Path $StateRoot 'deployment.lock'
    $transactionRoot = Join-Path $StateRoot ('transactions\' + $RunId)
    $stagingRunRoot = Join-Path $StagingRoot $RunId
    $backupRunRoot = Join-Path $BackupRoot $RunId
    foreach ($path in @($transactionRoot, $stagingRunRoot, $backupRunRoot)) {
        if (Test-Path -LiteralPath $path) { throw "Run-owned path already exists: $path" }
    }
    $lockTaken = $true
    New-KbpOwnedLock $lockPath $RunId $token
    Invoke-KbpTestPause 'entry-locked'
    $fixtureLock = Get-KbpDefaultFixtureLockPath $StateRoot
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Confirm-KbpLockedWithoutForeignLease -LockPath $lockPath -RunId $RunId -Token $token `
            -SkipForeignLease:$FixtureMode -KnownProcessIds $KnownKingmakerProcessIds -FixtureLockPath $fixtureLock
    } else {
        Confirm-KbpLockedWithoutForeignLease -LockPath $lockPath -RunId $RunId -Token $token -SkipForeignLease:$FixtureMode `
            -FixtureLockPath $fixtureLock
    }
    }
    catch {
        # Refused before any shared change: an own reservation is settled
        # after the local mutex (below). The admission lock is temporary: only
        # one that survives the refusal is this entry's residue.
        if ($lockTaken -and (Test-Path -LiteralPath $lockPath)) {
            $residue = $true
            try { $residue = [string](Read-KbpJson $lockPath).token -ceq $token } catch { }
            if ($residue) { $entryProvenance.created = $true }
        }
        throw
    }
    $entryProvenance.created = $true
    $statePath = Join-Path $transactionRoot 'transaction.json'
    # The run's evidence root: the caller's, else derived from the state root
    # (the lab's own for the lab's state root; otherwise its sibling evidence
    # folder), journaled for every later release decision.
    $runEvidenceRoot = if (-not [string]::IsNullOrWhiteSpace($EvidenceRoot)) { [IO.Path]::GetFullPath($EvidenceRoot).TrimEnd('\') }
        elseif ([IO.Path]::GetFullPath($StateRoot).TrimEnd('\') -ieq [IO.Path]::GetFullPath($script:KbpRuntimeStateRoot).TrimEnd('\')) { [IO.Path]::GetFullPath($script:KbpRuntimeEvidenceRoot).TrimEnd('\') }
        else { Join-Path (Split-Path -Parent ([IO.Path]::GetFullPath($StateRoot).TrimEnd('\'))) 'evidence' }
    # What this entry itself created before its journal exists (anything
    # found in place is not the run's and is kept).
    $createdTransactionRoot = $false; $createdBackupRunRoot = $false; $copiedPackage = $false
    try {
    New-Item -ItemType Directory -Path $transactionRoot | Out-Null
    $createdTransactionRoot = $true
    New-Item -ItemType Directory -Path $backupRunRoot | Out-Null
    $createdBackupRunRoot = $true
    $mods = Join-Path $game 'Mods'
    $profileMods = if ($null -eq $CompatibilityProfile) { @() } else { @($CompatibilityProfile.mods) }
    $originalExisted = Test-Path -LiteralPath $mods -PathType Container
    $originalManifest = if ($originalExisted) { @(Get-KbpDirectoryManifest $mods) } else { @() }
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
    $originalBackup = Join-Path $backupRunRoot 'Mods.original'
    $stagedQuarantine = Join-Path $backupRunRoot 'Mods.staged'
    $ownedPackage = Join-Path $backupRunRoot 'package.zip'
    [IO.File]::Copy($package, $ownedPackage)
    $copiedPackage = $true
    $ownedPackageSha256 = Get-KbpSha256 $ownedPackage
    if ($ExpectedPackageSha256 -and $ownedPackageSha256 -cne $ExpectedPackageSha256) {
        Remove-Item -LiteralPath $ownedPackage -Force
        throw "The package changed after admission (admitted $ExpectedPackageSha256, now $ownedPackageSha256); nothing was staged or activated."
    }
    $state = [ordered]@{
        schemaVersion = 1; runId = $RunId; token = $token; status = 'Preparing'; reservationToken = $entryToken
        createdAtUtc = [DateTime]::UtcNow.ToString('o'); packagePath = $package; ownedPackagePath = $ownedPackage
        packageSha256 = $ownedPackageSha256; gameRoot = $game; modsPath = $mods
        originalExisted = $originalExisted; originalManifest = $originalManifest
        originalBackup = $originalBackup; stagedQuarantine = $stagedQuarantine
        stagingRunRoot = $stagingRunRoot; lockPath = $lockPath
        restorationVerified = $false; stagedMutationObserved = $false
        observedStagedManifest = @()
        compatibilityProfileId = if ($null -eq $CompatibilityProfile) { 'native-only' } else { [string]$CompatibilityProfile.profileId }
        compatibilityMods = @()
        externallyStagedMods = @($externallyStaged); externallyStagedModsRestored = $false
        activatedAtUtc = $null; restoredAtUtc = $null; restorationFailure = $null
        obligations = $(if ($null -ne $Obligations) { $Obligations } else { [ordered]@{} })
        evidenceRoot = $runEvidenceRoot; admittedInstallation = $admittedInstallation
        progress = [ordered]@{ format = $script:KbpRunProgressFormat }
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
                if ($copiedPackage -and (Test-Path -LiteralPath $ownedCopy -PathType Leaf)) { Remove-Item -LiteralPath $ownedCopy -Force -ErrorAction Stop }
                elseif (-not $copiedPackage -and (Test-Path -LiteralPath $ownedCopy)) { $cleanupFailures += "package copy $ownedCopy (kept: this entry did not copy it)" }
            }
            catch { $cleanupFailures += "owned package copy $ownedCopy ($($_.Exception.Message))" }
            foreach ($owned in @(@{ Path = $backupRunRoot; Created = $createdBackupRunRoot }, @{ Path = $transactionRoot; Created = $createdTransactionRoot })) {
                try {
                    if (-not $owned.Created) {
                        if (Test-Path -LiteralPath $owned.Path) { $cleanupFailures += "folder $($owned.Path) (kept: it was occupied before this entry could create it)" }
                    }
                    elseif ((Test-Path -LiteralPath $owned.Path -PathType Container) -and @(Get-ChildItem -LiteralPath $owned.Path -Force).Count -eq 0) {
                        Remove-Item -LiteralPath $owned.Path -Force -ErrorAction Stop
                    }
                    elseif (Test-Path -LiteralPath $owned.Path) { $cleanupFailures += "owned folder $($owned.Path) (kept: it holds unexpected contents)" }
                }
                catch { $cleanupFailures += "owned folder $($owned.Path) ($($_.Exception.Message))" }
            }
            $lockFailure = $null
            try { Remove-KbpOwnedLock $lockPath $RunId $token } catch { $lockFailure = $_.Exception.Message }
            # Work removed again is not this run's.
            if ($cleanupFailures.Count -eq 0 -and -not $lockFailure) { $entryProvenance.created = $false }
            if ($cleanupFailures.Count -gt 0 -or $lockFailure) {
                throw ("Runtime entry failed before its state existed (" + $preStateFailure.Exception.Message + ")" +
                    $(if ($lockFailure) { "; its lock could not be released: $lockFailure" } else { '; its lock was released' }) +
                    $(if ($cleanupFailures.Count -gt 0) { '; still to clean up: ' + ($cleanupFailures -join '; ') } else { '' }))
            }
        }
        throw $preStateFailure
    }
    # One latch: a loss (this entry's, or one recorded for the run) stops
    # every later shared step, the automatic rollback included.
    $entryLatch = New-KbpLeaseLatch $RunId $entryToken $StateRoot $leaseTargets
    $leaseCheck = { if (-not (Test-KbpLeaseLatch $entryLatch "entry $($state.status)")) { throw $entryLatch.Lost } }
    $baselineStepStarted = $false
    try {
        if ($null -ne $BeforeStaging) {
            # The caller's baselines, under this run's lock and before staging.
            & $leaseCheck
            $baselineStepStarted = $true
            & $BeforeStaging $transactionRoot | Out-Null
        }
        $mod = Expand-KbpPackageToStaging -PackagePath $ownedPackage -StagingRunRoot $stagingRunRoot -OwnerToken $token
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
                -Attempts $MoveAttempts -DelayMilliseconds $MoveDelayMilliseconds -BeforeAttempt $leaseCheck
        }
        $state.status = 'OriginalMoved'
        $state.originalMoveAttempts = [int]$originalMoveAttempts
        Write-KbpJsonAtomic $statePath $state
        [void](Move-KbpDirectoryWithRetry -Source $stagedMods -Destination $mods `
            -Attempts $MoveAttempts -DelayMilliseconds $MoveDelayMilliseconds -BeforeAttempt $leaseCheck)
        $state.status = 'Active'
        $state.activatedAtUtc = [DateTime]::UtcNow.ToString('o')
        Write-KbpJsonAtomic $statePath $state
        $entrySucceeded = $true
        return $statePath
    }
    catch {
        $entryFailure = $_
        if ($baselineStepStarted -or $null -ne $entryLatch.Lost -or (Test-Path -LiteralPath (Join-Path $transactionRoot 'reservation-incident.json'))) {
            # The caller's baselines may be durable, or the reservation was
            # lost: this run keeps its lock (and its reservation) so that every
            # incurred obligation is settled under it, by the caller's cleanup
            # or by Restore-Local.ps1 under its own admission; nothing is rolled
            # back after a loss.
            throw $entryFailure
        }
        try {
            # Final review C8: the process ids are passed on only when the
            # caller gave them; passing an unbound (null) list would switch
            # off the live running-game check of the restoration.
            $restoreArguments = @{ RunId = $RunId; StateRoot = $StateRoot; FixtureMode = $FixtureMode; BorrowedToken = $entryToken }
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
    finally {
        if ($runMutexHeld) { $runMutex.ReleaseMutex() }
        $runMutex.Dispose()
        # An own reservation of an entry that did not activate goes last,
        # after the local mutex, and only when nothing of the run remains
        # (refused before creating anything, cleaned up, or rolled back and
        # verified); otherwise it stays for the owner.
        if ($ownsLease -and -not $entrySucceeded) {
            if (-not $entryProvenance.created) { Exit-KbpNativeReservation -RunId $RunId -Token $entryToken -StateRoot $StateRoot -Targets $leaseTargets }
            elseif (Test-KbpRunSettled $StateRoot $RunId $StagingRoot $BackupRoot $entryProvenance) {
                Complete-KbpRunReservation -StateRoot $StateRoot -RunId $RunId -Token $entryToken -Targets $leaseTargets
            }
        }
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
        [int]$DelayMilliseconds = 3000,
        # Run before every attempt (the reservation's ownership check); a
        # failure stops the move before it happens.
        [scriptblock]$BeforeAttempt)
    for ($attempt = 1; ; $attempt++) {
        if ($null -ne $BeforeAttempt) { & $BeforeAttempt }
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

function Restore-KbpRuntimeTransaction {
    param(
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$StateRoot,
        [switch]$FixtureMode,
        [int[]]$KnownKingmakerProcessIds,
        # The reservation the calling tool holds for exactly this run (its
        # token must be the journaled one); the caller releases it.
        [string]$BorrowedToken,
        # The destinations and local token the caller admitted (Restore-Local);
        # a journal that names others refuses.
        [hashtable]$Admitted
    )
    if ($PSBoundParameters.ContainsKey('KnownKingmakerProcessIds')) {
        Assert-KbpNotRunning -KnownProcessIds $KnownKingmakerProcessIds
    } else { Assert-KbpNotRunning }
    $statePath = Join-Path $StateRoot ('transactions\' + $RunId + '\transaction.json')
    $state = Read-KbpJson $statePath
    if ($state.schemaVersion -ne 1 -or $state.runId -cne $RunId) { throw 'Runtime transaction state identity is invalid.' }
    if ($null -ne $state.PSObject.Properties['modsRecovery']) {
        throw "Display recovery for $RunId must be finalized through Restore-Local.ps1."
    }
    if ($state.status -ceq 'Restored') { return $state }
    foreach ($field in @('status', 'token', 'lockPath', 'modsPath', 'originalExisted', 'originalBackup', 'stagedQuarantine', 'stagingRunRoot')) {
        if ($null -eq $state.PSObject.Properties[$field]) { throw "Runtime transaction state identity is invalid (no $field)." }
    }
    if ($null -ne $Admitted) {
        foreach ($field in @('lockPath', 'modsPath', 'originalBackup', 'stagedQuarantine', 'stagingRunRoot')) {
            if ([IO.Path]::GetFullPath([string]$state.$field).TrimEnd('\') -ine [string]$Admitted[$field]) { throw "Run $RunId's journal changed its $field after admission; nothing was restored." }
        }
        if ([string]$state.token -cne [string]$Admitted.token) { throw "Run $RunId's journal changed its local token after admission; nothing was restored." }
        # From here on the admitted absolute values are the ones used.
        foreach ($field in @('lockPath', 'modsPath', 'originalBackup', 'stagedQuarantine', 'stagingRunRoot')) { $state.$field = [string]$Admitted[$field] }
    }
    Assert-KbpOwnedLock $state.lockPath $RunId $state.token
    # The Kingmaker native-test reservation: the caller's for exactly this run,
    # the journaled one (a standalone restoration continues only the
    # transaction its record names), or, for a transaction recorded before this
    # lab took part, a free one taken now and journaled. Anything else refuses.
    $leaseTargets = @($StateRoot, [string]$state.modsPath, [string]$state.originalBackup, [string]$state.stagedQuarantine,
        [string]$state.stagingRunRoot, [string]$state.lockPath) | Where-Object { -not [string]::IsNullOrEmpty($_) }
    $journaledToken = Get-KbpStateReservationToken $state
    if ($null -ne $journaledToken -and $journaledToken -cnotmatch '^[0-9a-f]{32}$') { throw "Run $RunId's journaled reservation token is invalid; nothing was restored." }
    $transactionDirectory = Split-Path -Parent $statePath
    $releaseLease = $false
    if (-not [string]::IsNullOrEmpty($BorrowedToken)) {
        # An in-process helper of the tool that holds the reservation.
        if ($journaledToken -cne $BorrowedToken) { throw "Run $RunId's journal does not name the caller's reservation; nothing was restored." }
        $restoreToken = $BorrowedToken
    } elseif ($null -ne $journaledToken) {
        # A separate process recovering the transaction: only once its writer exited.
        Resume-KbpNativeReservation -RunId $RunId -Token $journaledToken -StateRoot $StateRoot -Targets $leaseTargets -IncidentDirectory $transactionDirectory
        $restoreToken = $journaledToken
        $releaseLease = $true
    } else {
        $restoreToken = [string](Enter-KbpNativeReservation -RunId $RunId -Purpose 'runtime-restore' -StateRoot $StateRoot -Targets $leaseTargets).token
        $state | Add-Member -NotePropertyName reservationToken -NotePropertyValue $restoreToken -Force
        Write-KbpJsonAtomic $statePath $state
        $releaseLease = $true
    }
    $restoreLatch = New-KbpLeaseLatch $RunId $restoreToken $StateRoot $leaseTargets
    $leaseCheck = { if (-not (Test-KbpLeaseLatch $restoreLatch "restoration of a $($state.status) transaction")) { throw $restoreLatch.Lost } }
    & $leaseCheck
    # Serialized with the owner's other lab (review C3): this run's Mods
    # folder is never moved while that lab's runtime lease is held.
    if (-not $FixtureMode) { Wait-KbpNoForeignRuntimeLease }
    $mods = [string]$state.modsPath
    $preActivationNoOp = $false
    # The original tree must match the recorded manifest at its current
    # location before any move that would install it.
    $assertBackup = {
        if (-not (Test-Path -LiteralPath $state.originalBackup -PathType Container)) { throw 'Original Mods backup is missing.' }
        if (-not (Test-KbpManifestEqual @($state.originalManifest) @(Get-KbpDirectoryManifest $state.originalBackup))) {
            throw 'Original Mods backup does not match the recorded original manifest; nothing was moved.'
        }
    }
    try {
        if (Test-Path -LiteralPath $mods -PathType Container) {
            $sentinelPath = Join-Path $mods '.kbp-runtime-sentinel.json'
            if (-not (Test-Path -LiteralPath $sentinelPath -PathType Leaf)) {
                $liveManifest = @(Get-KbpDirectoryManifest $mods)
                # Prepared included: the original's move can fail after the
                # staged tree is ready (live run
                # casting-qual-select-20260924-45bff28-01), leaving the
                # original in place and no backup.
                $interruptedBeforeActivation = $state.originalExisted -and
                    -not (Test-Path -LiteralPath $state.originalBackup) -and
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
                $sentinel = Read-KbpJson $sentinelPath
                if ($sentinel.runId -cne $RunId -or $sentinel.token -cne $state.token -or $sentinel.statePath -cne $statePath) {
                    throw 'Live Mods ownership sentinel does not match transaction state.'
                }
                if (Test-Path -LiteralPath $state.stagedQuarantine) { throw 'Staged quarantine already exists.' }
                if ($state.originalExisted) { & $assertBackup }
                $currentStaged = @(Get-KbpDirectoryManifest $mods)
                $state.stagedMutationObserved = -not (Test-KbpManifestEqual @($state.stagedManifest) $currentStaged)
                if ($state.stagedMutationObserved) { $state.observedStagedManifest = $currentStaged }
                [void](Move-KbpDirectoryWithRetry -Source $mods -Destination $state.stagedQuarantine -BeforeAttempt $leaseCheck)
            }
        }

        if ($state.originalExisted) {
            if (-not $preActivationNoOp) {
                & $assertBackup
                if (Test-Path -LiteralPath $mods) { throw 'Mods destination is occupied during restore.' }
                # Every attempt, including retries after a wait, rechecks ownership, the original tree and the destination.
                $installCheck = { & $leaseCheck; & $assertBackup; if (Test-Path -LiteralPath $mods) { throw 'Mods destination is occupied during restore.' } }
                [void](Move-KbpDirectoryWithRetry -Source $state.originalBackup -Destination $mods -BeforeAttempt $installCheck)
                $restoredManifest = @(Get-KbpDirectoryManifest $mods)
                if (-not (Test-KbpManifestEqual @($state.originalManifest) $restoredManifest)) {
                    throw 'Restored Mods manifest/hash mismatch.'
                }
                Assert-KbpExternallyStagedLiveRestored -State $state -ModsPath $mods
            }
        }
        elseif (Test-Path -LiteralPath $mods) { throw 'Mods must remain absent because it was absent before entry.' }

        & $leaseCheck
        if (Test-Path -LiteralPath $state.stagedQuarantine -PathType Container) {
            $quarantineSentinel = Read-KbpJson (Join-Path $state.stagedQuarantine '.kbp-runtime-sentinel.json')
            if ($quarantineSentinel.runId -cne $RunId -or $quarantineSentinel.token -cne $state.token) {
                throw 'Staged quarantine ownership is ambiguous.'
            }
            # A staged tree that changed during the run is evidence (the
            # change may be another lab's): it is kept, never deleted.
            if ([bool]$state.stagedMutationObserved) {
                $state | Add-Member -NotePropertyName stagedQuarantineKept -NotePropertyValue $true -Force
            }
            else { Remove-Item -LiteralPath $state.stagedQuarantine -Recurse -Force }
        }
        # Only the staging folder this run created and marked (its token),
        # never another folder at that name.
        Remove-KbpRunStaging $state $statePath
        & $leaseCheck
        $state.status = 'Restored'
        $state.restorationVerified = $true
        $state.restoredAtUtc = [DateTime]::UtcNow.ToString('o')
        Write-KbpJsonAtomic $statePath $state
        Remove-KbpOwnedLock $state.lockPath $RunId $state.token
        # Released last, after the verified restoration and its lock, and only
        # when the run is settled; a failed restoration (below) or an
        # outstanding obligation keeps it for the owner.
        if ($releaseLease) {
            $unsettled = Get-KbpRunUnsettledReasons $StateRoot $RunId
            if ($unsettled.Count -eq 0) { Complete-KbpRunReservation -StateRoot $StateRoot -RunId $RunId -Token $restoreToken -Targets $leaseTargets }
            else { Write-Warning ("Run $RunId keeps its Kingmaker native-test reservation for the owner: " + ($unsettled -join '; ')) }
        }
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

function Get-KbpTestRegistryKey([string]$LabRoot) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($LabRoot).TrimEnd('\').ToLowerInvariant()))[0..7] | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
    return 'HKCU:\Software\KingmakerBuffPlannerHarnessTest\' + $digest
}

# Offline tests of the public entrypoints only: with a private test
# reservation, KBP_TEST_LAB_ROOT (a harness test folder) stands in for the
# lab's runtime roots and its game folder for the configured installation.
$script:KbpTestGamePath = $null
if (-not [string]::IsNullOrWhiteSpace([string]$env:KBP_TEST_RESERVATION_ROOT) -and -not [string]::IsNullOrWhiteSpace([string]$env:KBP_TEST_LAB_ROOT)) {
    if (-not (Test-KbpHarnessTestPath $env:KBP_TEST_LAB_ROOT)) { throw "KBP_TEST_LAB_ROOT is not inside this checkout's artifacts\runtime-harness-tests: $env:KBP_TEST_LAB_ROOT" }
    $script:KbpLabRoot = [IO.Path]::GetFullPath($env:KBP_TEST_LAB_ROOT).TrimEnd('\')
    $script:KbpRuntimeStateRoot = Join-Path $script:KbpLabRoot 'runtime-state'
    $script:KbpRuntimeStagingRoot = Join-Path $script:KbpLabRoot 'runtime-staging'
    $script:KbpRuntimeBackupRoot = Join-Path $script:KbpLabRoot 'runtime-backups'
    $script:KbpRuntimeEvidenceRoot = Join-Path $script:KbpLabRoot 'runtime-evidence'
    $script:KbpTestGamePath = Join-Path $script:KbpLabRoot 'game'
    # The game registry key becomes this test lab's own inert key.
    $script:KbpGameRegistryKey = Get-KbpTestRegistryKey $script:KbpLabRoot
}

# Offline tests only: with a private test reservation the disposable game
# probes run under an isolated process name (KBP_TEST_GAME_PROCESS_NAME,
# KbpGameProbe...), so no other lab can mistake a probe for the game. The
# probe name is only added: every guard (shared-target ones included) still
# queries the real Kingmaker process.
$script:KbpGameProcessNames = @('Kingmaker')
if (-not [string]::IsNullOrWhiteSpace([string]$env:KBP_TEST_RESERVATION_ROOT) -and [string]$env:KBP_TEST_GAME_PROCESS_NAME -cmatch '^KbpGameProbe[A-Za-z0-9]{0,24}$') {
    if (-not (Test-KbpHarnessTestPath $env:KBP_TEST_RESERVATION_ROOT)) { throw "KBP_TEST_RESERVATION_ROOT is not inside this checkout's artifacts\runtime-harness-tests: $env:KBP_TEST_RESERVATION_ROOT" }
    $script:KbpGameProcessNames = @('Kingmaker', [string]$env:KBP_TEST_GAME_PROCESS_NAME)
}

# The one decision before a protected-save comparison (launcher and
# recovery): a current journal whose progress is unavailable or invalid, or
# whose launch has no known outcome, holds it (nothing is published as clean).
function Get-KbpComparisonHold($Journal) {
    if ($null -eq $Journal) { return 'the run''s journal is unavailable' }
    $current = @('progress', 'obligations', 'evidenceRoot', 'admittedInstallation' | Where-Object { $null -ne $Journal.PSObject.Properties[$_] }).Count -ne 0
    if (-not $current) { return $null }
    $progress = Get-KbpRunProgress $Journal
    if ($null -eq $progress) { return 'its progress record is missing or invalid' }
    if ($progress.Launch -ceq 'indeterminate') { return 'its game launch has no known outcome' }
    return $null
}

# A run-bound receipt is replayed only as its declared obligation at its own
# place; a missing or null obligation map grants no replay (launcher and recovery).
function Test-KbpDeclaredReceipt($Journal, [string]$Name, [string]$Path) {
    if ($null -eq $Journal -or $null -eq $Journal.PSObject.Properties['obligations'] -or $Journal.obligations -isnot [pscustomobject]) { return $false }
    $declared = $Journal.obligations.PSObject.Properties[$Name]
    return $null -ne $declared -and $declared.Value -is [string] -and -not [string]::IsNullOrWhiteSpace([string]$declared.Value) -and
        [IO.Path]::GetFullPath([string]$declared.Value) -ieq [IO.Path]::GetFullPath($Path)
}

# The launcher's per-value write recorder: each value's attempt is journaled,
# then ownership is checked (a loss stops before the write); its completion
# is journaled after the write.
function New-KbpValueRecorder([string]$StatePath, [scriptblock]$OwnershipCheck) {
    return { param([string]$Name, [string]$Phase)
        Set-KbpRunProgress $StatePath 'registryValue' -ValueName $Name -ValueState $Phase
        if ($Phase -ceq 'attempted') { & $OwnershipCheck $Name } }.GetNewClosure()
}
