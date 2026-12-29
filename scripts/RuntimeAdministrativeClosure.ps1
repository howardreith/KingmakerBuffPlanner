# The owner's administrative closure of a transaction that can no longer be
# verified (docs/LAB-ADMINISTRATIVE-CLOSURE.md): what is left of it, what
# contradicts it, and the one record that closes it. Which run may be closed
# and when a record is accepted: RuntimeHarness.Common.ps1. The caller
# dot-sources RuntimeAutomation.Common.ps1 and RuntimeDisplayRecovery.ps1.

# Written by Unity Mod Manager and the mods themselves whenever the game is
# started; a later change to them is ordinary use.
$script:KbpClosureOrdinaryFiles = @('Settings.xml', 'Settings.json', 'loaded_blueprints.txt')
# Written by the game at every start (its window size and session counter).
$script:KbpClosureOrdinaryRegistry = '^(unity\.player_session_count|unity\.player_sessionid|ScreenResolution|Screenmanager Resolution (Width|Height|Use Native))_h[0-9]+$'

# Every other unresolved matter in the lab's whole history. Takes longest.
function Get-KbpClosureHistoryBlocker([string]$RunId) {
    $stateRoot = $script:KbpRuntimeStateRoot
    foreach ($guard in @({ Assert-KbpNoPendingProtectedSaveComparison $stateRoot },
            { Assert-KbpNoUnacknowledgedSaveViolation $stateRoot }, { Assert-KbpNoUnknownClosureRecord $stateRoot })) {
        try { & $guard | Out-Null } catch { $_.Exception.Message }
    }
    try {
        $own = 0
        foreach ($entry in @(Get-KbpUnresolvedTransactions $stateRoot)) {
            if ((Get-KbpClosableRunOf $stateRoot $entry) -ceq $RunId) { $own++ } else { $entry.message }
        }
        if ($own -ne 2) { 'The run is not blocked by exactly its own transaction and its own physical snapshot.' }
    }
    catch { $_.Exception.Message }
}

# Someone else's activity, read at once.
function Get-KbpClosureActivity {
    $stateRoot = $script:KbpRuntimeStateRoot
    if (Test-Path -LiteralPath (Join-Path $stateRoot 'deployment.lock')) {
        'A deployment lock exists. If it is this run''s own, Restore-Local.ps1 finishes the run; otherwise another operation is active.'
    }
    foreach ($guard in @({ Assert-KbpFixtureLockAbsent (Get-KbpDefaultFixtureLockPath $stateRoot) },
            { Assert-KbpNoForeignRuntimeLease }, { Assert-KbpNotRunning })) {
        try { & $guard | Out-Null } catch { $_.Exception.Message }
    }
}

# What the comparison looks at, by names, sizes and times instead of
# contents, and the other lab's activity: two equal ones say that nothing
# moved between them, also when whoever did it is gone again. Never shown and
# not part of the digest the owner approves. The other lab comes last.
function Get-KbpClosureWindow([string]$RunId, [string]$ModsPath, [string]$SaveRoot, [string]$RegistryKey) {
    $window = [ordered]@{}
    $window['display'] = Get-KbpClosureDisplayDigest (Get-KbpSessionDisplaySnapshot)
    $window['registry'] = Get-KbpClosureRegistryDigest (Get-KbpRegistryValueSnapshot $RegistryKey)
    # The closure's own folder is where its unfinished record lies.
    $own = Join-Path $script:KbpRuntimeStateRoot 'administrative-closures'
    foreach ($place in @(@('live Mods', $ModsPath), @('saves', $SaveRoot), @('runtime state', $script:KbpRuntimeStateRoot),
            @('receipts', (Join-Path $script:KbpRuntimeEvidenceRoot $RunId)), @('backups', (Join-Path $script:KbpRuntimeBackupRoot $RunId)),
            @('staged files', (Join-Path $script:KbpRuntimeStagingRoot $RunId)))) {
        $window[$place[0]] = if (-not (Test-Path -LiteralPath $place[1])) { 'missing' } else {
            Get-KbpTextSha256 ((Get-KbpOrdinalSorted @(Get-ChildItem -LiteralPath $place[1] -Recurse -Force -ErrorAction Stop | Where-Object {
                -not [string]::Equals($_.FullName, $own, [StringComparison]::OrdinalIgnoreCase) -and
                -not $_.FullName.StartsWith($own + '\', [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
                if ($_.PSIsContainer) { $_.FullName } else { $_.FullName + '|' + $_.Length + '|' + $_.LastWriteTimeUtc.Ticks }
            })) -join "`n")
        }
    }
    $window['another project'] = Get-KbpTextSha256 (Get-KbpForeignActivitySignature)
    return $window
}

# What changed or became active since the first signatures were taken; nothing
# when nothing did. Asked after the comparison, and once more just before the
# record. The long search comes first and the quick looks last, so that each
# also sees what happened during those before it.
function Get-KbpClosureInterference([string]$RunId, $Before, [object[]]$Places) {
    Get-KbpClosureHistoryBlocker $RunId
    $after = Get-KbpClosureWindow @Places
    foreach ($name in $Before.Keys) {
        if ($Before[$name] -cne $after[$name]) { "Something changed during the check: $name." }
    }
    # Also what lies between the first look at the identity and the first of
    # these signatures.
    Get-KbpClosureIdentityBlocker $RunId
    Get-KbpClosureActivity
}

function Get-KbpClosureIdentityBlocker([string]$RunId) {
    $problem = $null
    try { $problem = Get-KbpClosureIdentityProblems $script:KbpRuntimeStateRoot $RunId } catch { $problem = $_.Exception.Message }
    if ($problem) { "Not the recorded transaction: $problem." }
}

function Get-KbpClosureRegistryDigest($Snapshot) {
    return (Get-KbpTextSha256 ((Get-KbpOrdinalSorted @($Snapshot.psbase.Keys | ForEach-Object { $_ + '=' + $Snapshot[$_].canonical })) -join "`n"))
}

function Get-KbpClosureDisplayDigest($Snapshot) {
    return (Get-KbpTextSha256 (Get-KbpPhysicalDisplaySnapshotValues $Snapshot | ConvertTo-Json -Compress))
}

function Get-KbpClosureHarnessCommit {
    $commit = git -C (Get-KbpRepositoryRoot) rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $commit -cnotmatch '^[0-9a-f]{40}$') { throw 'The harness has no commit identity.' }
    return $commit
}

# Reads everything, writes nothing.
function Get-KbpClosureAssessment([string]$RunId) {
    # So it reads under -WhatIf too, where cmdlets would only pretend to.
    $WhatIfPreference = $false
    $stateRoot = $script:KbpRuntimeStateRoot
    $verified = New-Object System.Collections.Generic.List[string]
    $missing = New-Object System.Collections.Generic.List[string]
    $differences = New-Object System.Collections.Generic.List[string]
    $blockers = New-Object System.Collections.Generic.List[string]
    $comparisons = [ordered]@{}
    $evidence = [ordered]@{}
    $status = 'unknown'
    # Digests of everything compared, as it was seen: the summary above can
    # stay the same while what it summarizes changes.
    $observed = [ordered]@{}
    $window = $null
    foreach ($blocker in @(Get-KbpClosureHistoryBlocker $RunId) + @(Get-KbpClosureActivity)) { $blockers.Add($blocker) }
    $problem = Get-KbpClosureIdentityBlocker $RunId
    if ($problem) { $blockers.Add($problem) }
    else {
        try {
            $pin = $script:KbpClosableTransactions[$RunId]
            $directory = Join-Path $stateRoot ('transactions\' + $RunId)
            $evidence = Get-KbpClosureEvidenceHashes $stateRoot $RunId
            $state = Read-KbpJson (Join-Path $directory 'transaction.json')
            $status = [string]$state.status
            $verified.Add('The transaction, its phase and its paths are those of the recorded recovery.')
            $verified.Add('Both copies of the physical display snapshot are the recorded one, still unverified.')

            # The recorded manifests, recomputed from their entries.
            if (@($state.originalManifest).Count -ne $pin.originalEntries -or
                (Get-KbpRecoveryManifestDigest $state.originalManifest) -cne $pin.originalManifestSha256) { $blockers.Add('The original Mods manifest is not the recorded one.') }
            else { $verified.Add("The original Mods manifest ($($pin.originalEntries) entries) has the recorded digest.") }
            if (@($state.observedStagedManifest).Count -ne $pin.candidateEntries -or
                (Get-KbpRecoveryManifestDigest $state.observedStagedManifest) -cne $pin.candidateManifestSha256 -or
                @($state.observedStagedManifest | Where-Object path -ceq '.kbp-runtime-sentinel.json').Count -ne 1) { $blockers.Add('The candidate Mods manifest is not the recorded one.') }
            else { $verified.Add("The candidate Mods manifest ($($pin.candidateEntries) entries, with its sentinel) has the recorded digest.") }

            $registryPath = Join-Path $directory 'display-registry.json'
            $registry = Read-KbpRegistrySnapshotFile $registryPath
            $baseline = Read-KbpJson (Join-Path $directory 'protected-saves-before.json')
            $display = Read-KbpPhysicalDisplaySnapshotFile (Join-Path $directory 'display-physical.json')
            if ($registry.runId -cne $RunId -or $baseline.runId -cne $RunId -or $display.runId -cne $RunId) { $blockers.Add('A snapshot names another run.') }
            if (-not $registry.restored) { $blockers.Add('The game registry snapshot was not restored.') }
            else { $verified.Add('The registry and protected-save snapshots are the files the recovery was proved with.') }
            $settled = [DateTimeOffset]::Parse($pin.modsRestoredBeforeUtc, [Globalization.CultureInfo]::InvariantCulture)
            $observed['harnessCommit'] = Get-KbpClosureHarnessCommit
            $observed['gameInstallation'] = Get-KbpTextSha256 ([IO.Path]::GetFullPath($state.gameRoot).TrimEnd('\').ToLowerInvariant())
            $places = @($RunId, $state.modsPath, $baseline.saveRoot, $registry.keyPath)
            $window = Get-KbpClosureWindow @places
            # What was read above is what the signatures now stand for.
            if (-not (Test-KbpSameText ($evidence | ConvertTo-Json) (Get-KbpClosureEvidenceHashes $stateRoot $RunId | ConvertTo-Json))) {
                $blockers.Add('Something changed during the check: the evidence.')
            }

            # Mods and saves: later ordinary use is told apart from a change
            # nobody can explain.
            $live = @(Get-KbpDirectoryManifest $state.modsPath)
            $observed['liveMods'] = Get-KbpManifestEntriesSha256 $live
            $before = New-KbpNameMap; foreach ($entry in $state.originalManifest) { $before.Add([string]$entry.path, $entry) }
            $after = New-KbpNameMap; foreach ($entry in $live) { $after.Add([string]$entry['path'], $entry) }
            $ordinary = 0
            foreach ($path in @(Get-KbpOrdinalSorted @(@($before.psbase.Keys) + @($after.psbase.Keys | Where-Object { -not $before.Contains($_) })))) {
                if (-not $after.Contains($path)) { $blockers.Add("Live Mods lacks $path."); continue }
                if (-not $before.Contains($path)) { $blockers.Add("Live Mods has an unrecorded $path."); continue }
                $old = $before[$path]; $new = $after[$path]
                if (Test-KbpSameText ($old | ConvertTo-Json -Compress) ($new | ConvertTo-Json -Compress)) { continue }
                $isFile = $old.kind -ceq 'file' -and $new['kind'] -ceq 'file'
                if ($isFile -and $script:KbpClosureOrdinaryFiles -ccontains (Split-Path -Leaf $path) -and
                    [DateTimeOffset]$new['lastWriteTimeUtc'] -gt $settled) {
                    $ordinary++
                    $what = if ($old.sha256 -ceq $new['sha256']) { 'rewritten with the same content' } else { 'changed' }
                    $differences.Add("mods: $path $what after the recovery")
                }
                else { $blockers.Add("Live Mods has an unexplained change: $path.") }
            }
            $comparisons['mods'] = "$($live.Count) entries now, $($pin.originalEntries) recorded, $ordinary settings or log files written later"

            if (-not (Test-KbpTrue $baseline.compared) -or @($baseline.blocking).Count -ne 0 -or @($baseline.files).Count -ne $pin.protectedSaves) { $blockers.Add('The protected-save comparison of the run was not clean.') }
            $recorded = New-KbpNameMap; foreach ($file in $baseline.files) { $recorded.Add([string]$file.name, $file) }
            $newSaves = 0; $sameSaves = $recorded.psbase.Count
            $saves = Get-KbpSaveFolderSnapshot $baseline.saveRoot
            foreach ($kind in @('protectedSaves', 'newerSaves')) {
                $observed[$kind] = Get-KbpTextSha256 ((Get-KbpOrdinalSorted @($saves.psbase.Keys | Where-Object { $recorded.Contains($_) -eq ($kind -ceq 'protectedSaves') } |
                    ForEach-Object { $_ + '|' + $saves[$_].length + '|' + $saves[$_].sha256 + '|' +
                        (Get-Item -LiteralPath (Join-Path $baseline.saveRoot $_) -Force).LastWriteTimeUtc.Ticks })) -join "`n")
            }
            foreach ($violation in (Compare-KbpSaveFolderSnapshot $recorded $saves)) {
                $kind, $name = $violation -split ':', 2
                if ($kind -ceq 'new' -and [DateTimeOffset](Get-Item -LiteralPath (Join-Path $baseline.saveRoot $name) -Force).LastWriteTimeUtc -gt
                    [DateTimeOffset]$baseline.comparedAtUtc) { $newSaves++ }
                else { if ($kind -cne 'new') { $sameSaves-- }; $blockers.Add("A protected save is unresolved ($kind).") }
            }
            if ($newSaves) { $differences.Add("saves: $newSaves made after the run") }
            $comparisons['saves'] = "$sameSaves of $($recorded.psbase.Count) protected saves are byte-identical, $newSaves newer files"

            $values = Get-KbpRegistryValueSnapshot $registry.keyPath
            $observed['registry'] = Get-KbpClosureRegistryDigest $values
            $changes = @(Compare-KbpRegistrySnapshot $registry.snapshot $values)
            foreach ($change in $changes) {
                $name = $change.Substring($change.IndexOf(':') + 1)
                if ($change.StartsWith('changed:') -and $name -cmatch $script:KbpClosureOrdinaryRegistry) { $differences.Add("registry: $($name -replace '_h[0-9]+$', '') written by a later start of the game") }
                else { $blockers.Add("The game registry has an unexplained change: $($name -replace '_h[0-9]+$', '').") }
            }
            $comparisons['registry'] = "$(@($changes).Count) of $($registry.snapshot.psbase.Count) values differ now"

            $now = Get-KbpSessionDisplaySnapshot
            $observed['display'] = Get-KbpClosureDisplayDigest $now
            $shown = @(Compare-KbpPhysicalDisplaySnapshot $display.original $now)
            foreach ($change in $shown) { $differences.Add("display: $change") }
            $comparisons['display'] = if ($shown.Count) { "differs from the snapshot in $($shown.Count) values" } else { 'equals the snapshot now; that does not prove what the run left' }

            # Never rebuilt, only named.
            $missing.Add('runtime-state\deployment.lock (the run''s own lock)')
            foreach ($name in @('run-completion.json', 'protected-saves.json', 'mods-recovery.json')) {
                $path = Join-Path $script:KbpRuntimeEvidenceRoot "$RunId\$name"
                $observed[$name] = if (Test-Path -LiteralPath $path) { Get-KbpSha256 $path } else { 'missing' }
                if ($observed[$name] -ceq 'missing') { $missing.Add("runtime-evidence\$RunId\$name") }
                else { $verified.Add("$name is the recorded one.") }
            }
            # Contradicting ones are refused with the identity, now and again
            # below; bound is what lies there.
            $observed['keptCandidate'] = if (Test-Path -LiteralPath $state.stagedQuarantine) {
                Get-KbpManifestEntriesSha256 @(Get-KbpDirectoryManifest $state.stagedQuarantine) } else { 'missing' }
            if ($observed['keptCandidate'] -ceq 'missing') { $missing.Add("runtime-backups\$RunId\Mods.staged (the kept candidate)") }
            else { $verified.Add('The kept candidate matches its manifest.') }

            # The comparison took a while: who is here now, and did anything
            # it had already read change behind it?
            foreach ($blocker in @(Get-KbpClosureInterference $RunId $window $places)) {
                if (-not $blockers.Contains($blocker)) { $blockers.Add($blocker) }
            }
        }
        catch { $blockers.Add("The evidence cannot be read: $($_.Exception.Message)") }
    }
    $record = 'none'
    if (Test-Path -LiteralPath (Get-KbpClosureRecordPath $stateRoot $RunId)) {
        $problem = Get-KbpClosureRecordProblem $stateRoot $RunId
        $record = if ($problem) { "conflicting: $problem" } else { 'accepted' }
        if ($problem) { $blockers.Add("A closure record already exists and is not accepted: $problem.") }
    }
    $stable = [ordered]@{ runId = $RunId; status = $status; evidence = $evidence; missingEvidence = @($missing)
        differences = @($differences); comparisons = $comparisons; observed = $observed; blockers = @($blockers) }
    return [pscustomobject]@{
        runId = $RunId; status = $status; eligible = $blockers.Count -eq 0; closureRecord = $record
        evidence = $evidence; verified = @($verified); missingEvidence = @($missing); differences = @($differences)
        comparisons = $comparisons; observed = $observed; window = $window; places = $(if ($window) { $places } else { @() })
        blockers = @($blockers); proposedDisposition = 'ClosedUnverifiable'
        wouldWrite = @('runtime-state\administrative-closures\' + $RunId + '.json')
        previewSha256 = Get-KbpTextSha256 ($stable | ConvertTo-Json -Depth 8 -Compress)
    }
}

function Write-KbpClosurePreview($Assessment) {
    Write-Host "Administrative closure preview (nothing was written): run=$($Assessment.runId) phase=$($Assessment.status)"
    foreach ($section in @(@('Checked now against the recorded recovery', $Assessment.verified),
            @('Missing, not rebuilt', $Assessment.missingEvidence), @('Different from the recorded state, ordinary later use', $Assessment.differences),
            @('Blocking', $Assessment.blockers))) {
        Write-Host ($section[0] + ': ' + @($section[1]).Count)
        foreach ($line in @($section[1])) { Write-Host "  - $line" }
    }
    foreach ($name in $Assessment.comparisons.Keys) { Write-Host "Now, ${name}: $($Assessment.comparisons[$name])" }
    foreach ($name in $Assessment.evidence.Keys) { Write-Host "Evidence $name $($Assessment.evidence[$name])" }
    foreach ($name in $Assessment.observed.Keys) { Write-Host "Observed $name $($Assessment.observed[$name])" }
    Write-Host "Closure record: $($Assessment.closureRecord)"
    Write-Host "Proposed: $($Assessment.proposedDisposition). $script:KbpClosureStatement"
    Write-Host "A closure would write only: $($Assessment.wouldWrite -join ', ')"
    Write-Host 'Later runs would then start only while that record, this evidence and every other guard stay as they are.'
    Write-Host 'Still unknown: the physical display after the run, and who removed the lock, receipts and backups and why.'
    Write-Host "Eligible: $($Assessment.eligible) previewSha256=$($Assessment.previewSha256)"
}

# At the lab itself the owner types the run id at the keyboard; only a
# disposable harness fixture goes without.
function Assert-KbpClosureTyped([string]$RunId) {
    if (Test-KbpHarnessTestPath $script:KbpRuntimeStateRoot) { return }
    if ([Console]::IsInputRedirected) { throw 'The closure is typed by the owner at the keyboard; redirected input is refused.' }
    if (-not (Test-KbpSameText (Read-Host "Type the run id $RunId to accept that its original state stays unverified") $RunId)) {
        throw 'The typed run id does not match; nothing was closed.'
    }
}

# Complete or absent: written beside its place, then renamed there. An
# existing record is never replaced. LastCheck runs between the two and
# refuses by throwing; then nothing stays behind, a new folder included.
function Write-KbpClosureRecord([string]$Path, $Record, [scriptblock]$LastCheck) {
    $folder = Split-Path -Parent $Path
    $newFolder = -not (Test-Path -LiteralPath $folder)
    [void][IO.Directory]::CreateDirectory($folder)
    $temporary = Join-Path $folder ('.' + [Guid]::NewGuid().ToString('N') + '.closure.tmp')
    try {
        $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($Record | ConvertTo-Json -Depth 20) + [Environment]::NewLine)
        $stream = [IO.File]::Open($temporary, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
        & $LastCheck
        Move-KbpClosureRecord $temporary $Path
    }
    finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force }
        if ($newFolder -and @(Get-ChildItem -LiteralPath $folder -Force).Count -eq 0) { [IO.Directory]::Delete($folder) }
    }
}

function Move-KbpClosureRecord([string]$Temporary, [string]$Path) { [IO.File]::Move($Temporary, $Path) }

function Invoke-KbpAdministrativeClosure {
    [CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
    param(
        [Parameter(Mandatory = $true)][string]$RunId,
        [Parameter(Mandatory = $true)][string]$PreviewSha256,
        [Parameter(Mandatory = $true)][string]$ReviewedBy,
        [Parameter(Mandatory = $true)][string]$Note)
    if ([string]::IsNullOrWhiteSpace($ReviewedBy) -or [string]::IsNullOrWhiteSpace($Note)) { throw 'Name the owner who reviewed it and say what was reviewed.' }
    if ($RunId -cnotmatch '^[A-Za-z0-9._-]{1,100}$') { throw 'Invalid run id.' }
    # The mutex of Restore-Local.ps1: recovery and closure exclude each other.
    $mutex = [Threading.Mutex]::new($false, ('Global\KbpRestore-' + $RunId.ToLowerInvariant()))
    $held = $false
    try {
        try { $held = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held = $true }
        if (-not $held) { throw "Another restore or closure is active for $RunId." }
        $path = Get-KbpClosureRecordPath $script:KbpRuntimeStateRoot $RunId
        $assessment = Get-KbpClosureAssessment $RunId
        if (-not $assessment.eligible) { throw ('The transaction cannot be closed: ' + ($assessment.blockers -join ' | ')) }
        if ($assessment.closureRecord -ceq 'accepted') { return (Read-KbpJson $path) }
        if (-not (Test-KbpSameText $assessment.previewSha256 $PreviewSha256)) { throw 'The state is not the one that was previewed; review a new preview.' }
        if (-not $PSCmdlet.ShouldProcess($RunId, 'close the unverifiable transaction administratively (writes one record)')) { return }
        Assert-KbpClosureTyped $RunId
        # Everything again: the owner may have taken their time.
        $assessment = Get-KbpClosureAssessment $RunId
        if (-not $assessment.eligible -or -not (Test-KbpSameText $assessment.previewSha256 $PreviewSha256)) {
            throw ('The state changed during the confirmation; nothing was closed. ' + ($assessment.blockers -join ' | '))
        }
        $now = [DateTime]::UtcNow.ToString('o')
        $record = [ordered]@{
            schemaVersion = 1; kind = 'kbp-administrative-closure'; disposition = 'ClosedUnverifiable'; runId = $RunId
            statement = $script:KbpClosureStatement; testPassed = $false; restorationVerified = $false; physicalDisplayVerified = $false
            transactionStatus = $assessment.status; evidence = $assessment.evidence; missingEvidence = $assessment.missingEvidence
            differences = $assessment.differences; comparisons = $assessment.comparisons; observed = $assessment.observed; previewSha256 = $assessment.previewSha256
            harnessCommit = $assessment.observed.harnessCommit; closedAtUtc = $now
            acknowledgement = [ordered]@{ runId = $RunId; statement = $script:KbpClosureStatement; reviewedBy = $ReviewedBy; note = $Note; acknowledgedAtUtc = $now }
        }
        $record['contentSha256'] = Get-KbpClosureContentSha256 $record
        # No lock is taken: the run's own is gone and stays gone. Whoever
        # starts after this last look finds a finished comparison.
        $places = $assessment.places
        Write-KbpClosureRecord $path $record {
            $interference = @(Get-KbpClosureInterference $RunId $assessment.window $places)
            if ($interference.Count) { throw ('Something became active during the last check; nothing was closed: ' + ($interference -join ' | ')) }
        }
        $problem = Get-KbpClosureRecordProblem $script:KbpRuntimeStateRoot $RunId
        if ($problem) { throw "The closure record was written but is not accepted: $problem." }
        return (Read-KbpJson $path)
    }
    finally {
        if ($held) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
}
