[CmdletBinding()]
param([string]$Only = '*',
    # Every case has its own lab, so by default eight processes share them;
    # one share alone: -Part 1..8.
    [ValidateRange(0, 8)][int]$Part = 0)

# Recovery touches only what its run owns. Every damaged record goes through
# both entry points: Restore-Local.ps1 and the cleanup the launcher runs
# itself, taken from the launcher's own file. Everything is disposable: a lab
# under artifacts\runtime-harness-tests and a registry key of its own. No game
# is started, and none may run: both entry points refuse then.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Part -eq 0) {
    $logs = Join-Path ([IO.Path]::GetTempPath()) ('kbp-ownership-' + [Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($logs)
    try {
        $parts = @(foreach ($number in 1..8) {
            $process = Start-Process powershell.exe -NoNewWindow -PassThru -RedirectStandardOutput "$logs\$number.out" -RedirectStandardError "$logs\$number.err" `
                -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -Command "& ''' + $PSCommandPath + ''' -Part ' + $number + ' -Only ''' + $Only + '''"')
            [void]$process.Handle
            $process
        })
        $passed = 0; $failures = @()
        foreach ($number in 1..8) {
            $parts[$number - 1].WaitForExit()
            $output = [IO.File]::ReadAllText("$logs\$number.out"); Write-Host $output.TrimEnd()
            $count = [regex]::Match($output, "Recovery ownership part ${number}: PASS=([0-9]+) FAIL=0")
            if ($parts[$number - 1].ExitCode -ne 0 -or -not $count.Success) { $failures += "part ${number}: " + [IO.File]::ReadAllText("$logs\$number.err") }
            else { $passed += [int]$count.Groups[1].Value }
        }
        if ($failures.Count) { throw ('Recovery ownership tests failed. ' + ($failures -join ' ')) }
        if ($passed -eq 0) { throw "No case is named $Only." }
        Write-Host "Recovery ownership: PASS=$passed FAIL=0"
    }
    finally { Remove-Item -LiteralPath $logs -Recurse -Force }
    return
}
. (Join-Path $PSScriptRoot 'RuntimeAutomation.Common.ps1')

$root = Join-Path (Get-KbpRepositoryRoot) ('artifacts\runtime-harness-tests\ownership-' + [Guid]::NewGuid().ToString('N'))
$keyName = 'KbpRecoveryOwnership-' + [Guid]::NewGuid().ToString('N')
$script:KbpGameRegistryKey = "HKCU:\Software\$keyName"
$restoreScript = Join-Path $PSScriptRoot 'Restore-Local.ps1'
# Its own in every share: Restore-Local.ps1 lets one recovery of a run in.
$id = 'run-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$passed = 0; $failed = 0; $number = 0; $counted = 0
$lookalike = $id.Replace('run-', 'run' + [char]0xAD + '-')
$softHyphen = [string][char]0xAD

function Get-KbpGamePath { return $script:game }
function Assert-That($Condition, [string]$Message) { if (-not $Condition) { throw $Message } }

# The launcher's whole finally block, as it stands.
$launcherPath = Join-Path $PSScriptRoot 'Invoke-KingmakerRuntimeTest.ps1'
$parseErrors = $null; $tokens = $null
$launcherAst = [Management.Automation.Language.Parser]::ParseInput([IO.File]::ReadAllText($launcherPath), [ref]$tokens, [ref]$parseErrors)
$cleanup = @($launcherAst.FindAll({ param($node) $node -is [Management.Automation.Language.TryStatementAst] -and $null -ne $node.Finally -and
    $node.Finally.Extent.Text.Contains('Get-KbpRestorationDecision') }, $true))
Assert-That ($cleanup.Count -eq 1) 'The launcher cleanup was not found.'
$cleanupText = @($cleanup[0].Finally.Statements | ForEach-Object { $_.Extent.Text }) -join "`n"
$ownCall = "& (Join-Path `$PSScriptRoot 'Restore-Local.ps1') -RunId `$runId -SkipProtectedSaveComparison -Confirm:`$false"
Assert-That ($cleanupText.Contains($ownCall)) 'The launcher does not restore through Restore-Local.ps1.'
# Only the roots are added: Restore-Local.ps1 would otherwise mean the lab's.
$launcherCleanup = [scriptblock]::Create($cleanupText.Replace($ownCall, '& $restoreScript -RunId $runId -SkipProtectedSaveComparison -Confirm:$false @seams'))

function New-File([string]$Path, [string]$Text) {
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $Path)); [IO.File]::WriteAllText($Path, $Text)
}

function Reset-Lab([switch]$NoMods, [switch]$EmptyMods) {
    $script:number++
    $script:lab = Join-Path $root ([string]$script:number)
    $script:game = Join-Path $lab 'game'
    $script:KbpRuntimeStateRoot = Join-Path $lab 'state'
    $script:KbpRuntimeStagingRoot = Join-Path $lab 'staging'
    $script:KbpRuntimeBackupRoot = Join-Path $lab 'backups'
    $script:KbpRuntimeEvidenceRoot = Join-Path $lab 'evidence'
    $script:evidence = Join-Path $script:KbpRuntimeEvidenceRoot $id
    $script:saves = Join-Path $lab 'saves'
    New-File "$game\Kingmaker.exe" 'fixture'
    if ($EmptyMods) { [void][IO.Directory]::CreateDirectory("$game\Mods") } elseif (-not $NoMods) { New-File "$game\Mods\Owner\settings.txt" 'owner' }
    New-File "$saves\Manual_1_Ordinary.zks" 'ordinary'
    New-File "$evidence\kept.txt" 'evidence'
    # What belongs to somebody else.
    foreach ($path in @('staging\run-b\canary.txt', 'backups\run-b\Mods.original\canary.txt', 'backups\run-b\Mods.staged\canary.txt',
            'state\transactions\run-b\canary.txt', 'elsewhere\canary.txt', 'game-b\Mods\canary.txt')) { New-File "$lab\$path" 'canary' }
    New-File "$lab\game-b\Kingmaker.exe" 'fixture'
    $script:ownerMods = if ($NoMods) { $null } else { @(Get-KbpDirectoryManifest "$game\Mods") }
    $script:statePath = Enter-KbpRuntimeTransaction -PackagePath $package -KingmakerInstallDir $game -StateRoot $script:KbpRuntimeStateRoot `
        -StagingRoot $script:KbpRuntimeStagingRoot -BackupRoot $script:KbpRuntimeBackupRoot -RunId $id -FixtureMode
    $script:directory = Split-Path -Parent $statePath
    $script:registryPath = Join-Path $directory 'display-registry.json'
    $script:displayPath = Join-Path $directory 'display-physical.json'
    $key.SetValue('W', 1920, [Microsoft.Win32.RegistryValueKind]::DWord)
    $key.SetValue('S', 'before', [Microsoft.Win32.RegistryValueKind]::String)
    Save-KbpPhysicalDisplaySnapshotFile -Path $displayPath -Snapshot (Get-KbpSessionDisplaySnapshot) -RunId $id -ExpectedWindowSize '1280x720'
    $script:registryBefore = Get-KbpRegistryValueSnapshot -KeyPath $script:KbpGameRegistryKey
    Save-KbpRegistrySnapshotFile -Path $registryPath -KeyPath $script:KbpGameRegistryKey -Snapshot $registryBefore -RunId $id
    $script:saveSnapshot = Get-KbpSaveFolderSnapshot -SaveRoot $saves
    $script:baselinePath = Save-KbpProtectedSaveBaseline -TransactionDirectory $directory -RunId $id -Scenario 'live-cast-qual' `
        -FixtureFamily 'Automation' -WorkingFileName 'Manual_2_WORKING.zks' -SaveRoot $saves -Snapshot $saveSnapshot
    # What the run itself changed.
    $key.SetValue('W', 1280, [Microsoft.Win32.RegistryValueKind]::DWord)
    $key.SetValue('S', 'during', [Microsoft.Win32.RegistryValueKind]::String)
}

# Its own names must not hide those a change uses.
function Edit-Json([string]$EditedPath, [scriptblock]$Change) {
    $editedRecord = Read-KbpJson $EditedPath; $editedBefore = [IO.File]::ReadAllText($EditedPath)
    & $Change $editedRecord; Write-KbpJsonAtomic $EditedPath $editedRecord
    Assert-That (-not (Test-KbpSameText ([IO.File]::ReadAllText($EditedPath)) $editedBefore)) 'The change did not reach the record.'
}

function Get-Seams {
    $all = @{ StateRoot = $script:KbpRuntimeStateRoot; EvidenceRoot = $script:KbpRuntimeEvidenceRoot; StagingRoot = $script:KbpRuntimeStagingRoot
        BackupRoot = $script:KbpRuntimeBackupRoot; KingmakerInstallDir = $game; RegistryKeyPath = $script:KbpGameRegistryKey }
    $known = (Get-Command $restoreScript).Parameters
    foreach ($name in @($all.psbase.Keys)) { if (-not $known.ContainsKey($name)) { $all.Remove($name) } }
    return $all
}

# Each returns what it refused with, or nothing.
function Invoke-Manual([switch]$CloseUnverifiableComparison) {
    $seams = Get-Seams
    try { & $restoreScript -RunId $id -CloseUnverifiableComparison:$CloseUnverifiableComparison -Confirm:$false @seams *> $null } catch { return $_.Exception.Message }
}
# Whatever a failed fixture preparation left: here only that it was asked for.
function Restore-KbpHeroismWorkingBackup { $script:putBack++ }
function Invoke-Automatic([switch]$FailedPreparation, [switch]$NoBaseline) {
    $seams = Get-Seams
    $runId = $id; $transactionEntered = $true; $process = $null; $runSucceeded = $true; $Scenario = 'live-cast-qual'
    $FixtureFamily = 'Automation'; $savePair = [pscustomobject]@{ working = [pscustomobject]@{ fileName = 'Manual_2_WORKING.zks' } }
    $displayRegistryPath = $registryPath; $displayPhysicalPath = $displayPath; $displaySize = '1280x720'; $DisplayMode = 'windowed-720'
    $screenEvidence = $null; $displayFailure = $null; $restoreFailure = $null; $protectedSaveFailure = $null; $protectedSavesCompared = $false
    $playerPlansBefore = $null; $playerPlanFailure = $null
    $protectedBefore = $saveSnapshot; $protectedBaselinePath = $baselinePath; $protectedSaveRoot = $saves
    $savePair.working | Add-Member -NotePropertyMembers @{ path = "$saves\Manual_2_WORKING.zks"; sha256 = 'fixture' }
    if ($FailedPreparation) { $runSucceeded = $false; $Scenario = 'live-heroism-fixture-prepare' }
    if ($NoBaseline) { $protectedBaselinePath = $null }
    $savePair.working | Add-Member -NotePropertyName gameId -NotePropertyValue 'fixture'
    $savePair | Add-Member -NotePropertyName baseline -NotePropertyValue ([pscustomobject]@{ fileName = 'Manual_1_BASELINE.zks'; sha256 = 'fixture' })
    $CompatibilityProfileId = 'native-only'; $compatibilityProfile = $null; $loaderIdentity = $null; $advancedBinding = $null; $ManualRehearseDone = $false
    $result = [pscustomobject]@{ status = 'PASS' }; $completionFailure = $null; $completionRecord = $null
    $orchestration = [pscustomobject]@{ finalComplete = $null; finalStatus = $null; gameStatus = $null; status = $null; stage = $null }
    . $launcherCleanup *> $null
    return (@($displayFailure, $protectedSaveFailure, $restoreFailure, $completionFailure) | Where-Object { $_ }) -join ' | '
}

function Get-LabBytes {
    # The launcher notes its own refusal in the run's evidence, as new files.
    $noted = @('restoration-failure.txt', 'display-restoration-failure.txt', 'run-completion.json', 'orchestration.json' | ForEach-Object { "evidence\$id\$_" })
    return @(Get-KbpDirectoryManifest $lab | Where-Object { $noted -cnotcontains [string]$_.path }) | ForEach-Object {
        "$($_.path)|$($_.kind)" + $(if ($_.kind -ceq 'file') { "|$($_.sha256)|$($_.lastWriteTimeUtc)" }) }
}
function Get-RegistryNow { return Get-KbpRegistryValueSnapshot -KeyPath $script:KbpGameRegistryKey }

function Test-Case([string]$Name, [scriptblock]$Body) {
    if ($Name -notlike $Only) { return }
    $script:counted++
    if ($script:counted % 8 -ne $Part - 1) { return }
    try { Reset-Lab; & $Body; $script:passed++; Write-Host "PASS recovery-$Name" }
    catch { $script:failed++; Write-Host "FAIL recovery-$Name`: $($_.Exception.Message)" }
    finally {
        if (Test-Path -LiteralPath $lab) {
            foreach ($link in @(Get-ChildItem -LiteralPath $lab -Directory -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })) { [IO.Directory]::Delete($link.FullName) }
            [void](Assert-KbpPathWithin -Path $lab -Root $root); Remove-Item -LiteralPath $lab -Recurse -Force
        }
    }
}

# A damaged record: refused by both, and nothing anywhere is another.
function Test-Refused([string]$Name, [string]$Expected, [scriptblock]$Damage, [string]$ExpectedManual = $Expected) {
    foreach ($entry in @('manual', 'automatic')) {
        Test-Case "$Name-$entry" {
            & $Damage
            $bytes = @(Get-LabBytes); $registry = Get-RegistryNow
            $refusal = if ($entry -ceq 'manual') { Invoke-Manual } else { Invoke-Automatic }
            $changed = @(Compare-Object $bytes @(Get-LabBytes) -CaseSensitive | Sort-Object SideIndicator | ForEach-Object { $_.SideIndicator + $_.InputObject.Split('|')[0] })
            $lost = @($changed | Where-Object { $_ -like '<=*canary*' })
            Assert-That ($lost.Count -eq 0) "somebody else's file is gone: $($lost -join ', ')"
            Assert-That ($changed.Count -eq 0) "changed: $(($changed | Select-Object -First 6) -join ', ') / refusal: $refusal"
            Assert-That (@(Compare-KbpRegistrySnapshot -Before $registry -After (Get-RegistryNow)).Count -eq 0) "registry changed / refusal: $refusal"
            Assert-That ($refusal -like $(if ($entry -ceq 'manual') { $ExpectedManual } else { $Expected })) "refusal: $refusal"
        }
    }
}
function Assert-Neighbours {
    foreach ($path in @('staging\run-b\canary.txt', 'backups\run-b\Mods.original\canary.txt', 'backups\run-b\Mods.staged\canary.txt',
            'state\transactions\run-b\canary.txt', 'elsewhere\canary.txt', 'game-b\Mods\canary.txt', "evidence\$id\kept.txt")) {
        Assert-That (Test-Path -LiteralPath "$lab\$path") "gone: $path"
    }
}
function Assert-Recovered {
    if ($null -eq $ownerMods) { Assert-That (-not (Test-Path -LiteralPath "$game\Mods")) 'There was no Mods folder before.' }
    else { Assert-That (Test-KbpManifestEqual $ownerMods @(Get-KbpDirectoryManifest "$game\Mods")) 'The owner''s Mods are not back.' }
    Assert-That (@(Compare-KbpRegistrySnapshot -Before $registryBefore -After (Get-RegistryNow)).Count -eq 0) 'The registry is not back.'
    $state = Read-KbpJson $statePath
    Assert-That ($state.status -ceq 'Restored' -and $state.restorationVerified) "status $($state.status)"
    Assert-That (-not (Test-Path -LiteralPath "$lab\state\deployment.lock") -and -not (Test-Path -LiteralPath "$lab\staging\$id") -and
        -not (Test-Path -LiteralPath "$lab\backups\$id\Mods.staged")) 'Something of the run is left.'
    Assert-That ((Read-KbpJson $registryPath).restored -and (Read-KbpJson $displayPath).restored -and (Read-KbpJson $baselinePath).compared) 'A record is still open.'
    Assert-Neighbours
}
function Set-Link([string]$Path, [string]$Target) { cmd /c mklink /J "$Path" "$Target" | Out-Null; Assert-That (Test-Path -LiteralPath $Path) 'No junction.' }

$key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("Software\$keyName")
try {
    [void][IO.Directory]::CreateDirectory($root)
    $package = Join-Path $root 'package.zip'
    New-File "$root\package\KingmakerBuffPlanner\Info.json" '{"Id":"KingmakerBuffPlanner"}'
    New-File "$root\package\KingmakerBuffPlanner\KingmakerBuffPlanner.dll" 'fixture'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory("$root\package", $package)

    # Whole recoveries, by both.
    Test-Case 'complete-manual' { $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    Test-Case 'complete-automatic' { $refusal = Invoke-Automatic; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered
        # By the launcher itself, before Restore-Local.ps1 looks at them again.
        $display = Read-KbpJson "$evidence\display-mode.json"
        Assert-That ((Read-KbpJson "$evidence\run-completion.json").complete -and (Read-KbpJson "$evidence\orchestration.json").finalStatus -ceq 'PASS') 'The run is not recorded as complete.'
        Assert-That (((Get-KbpOrdinalSorted @($display.restoredValues)) -join ',') -ceq 'changed:S,changed:W' -and $display.physicalDisplayRestorationVerified) `
            "The launcher restored: $(@($display.restoredValues) -join ',')" }
    Test-Case 'nested-link-is-not-followed' { Set-Link "$lab\staging\$id\link" "$lab\elsewhere"
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }

    # Links the owner keeps inside Mods come back with it.
    Test-Case 'original-with-a-link' {
        Set-Link "$lab\backups\$id\Mods.original\Owner\link" "$lab\elsewhere"
        $listed = @(Get-KbpDirectoryManifest "$lab\backups\$id\Mods.original"); $script:ownerMods = $listed
        Edit-Json $statePath { param($v) $v.originalManifest = $listed }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered
        Assert-That ((Get-Item -LiteralPath "$game\Mods\Owner\link").Attributes -band [IO.FileAttributes]::ReparsePoint) 'The link is gone.' }
    foreach ($entry in @('manual', 'automatic')) {
        Test-Case "no-mods-before-$entry" { Reset-Lab -NoMods
            $refusal = if ($entry -ceq 'manual') { Invoke-Manual } else { Invoke-Automatic }
            Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    }

    # Paths that are not the run's own.
    $notOwn = "*Runtime transaction {0} is not the run's own*"
    foreach ($case in @(
            @('staging-of-another-run', 'stagingRunRoot', { "$lab\staging\run-b" }), @('staging-root-itself', 'stagingRunRoot', { "$lab\staging" }),
            @('staging-elsewhere', 'stagingRunRoot', { "$lab\elsewhere" }), @('staging-by-dots', 'stagingRunRoot', { "$lab\staging\$id\..\run-b" }),
            @('staging-lookalike', 'stagingRunRoot', { New-File "$lab\staging\$lookalike\canary.txt" 'canary'; "$lab\staging\$lookalike" }),
            @('staging-null', 'stagingRunRoot', { $null }), @('staging-list', 'stagingRunRoot', { ,@("$lab\staging\$id") }),
            @('backup-of-another-run', 'originalBackup', { "$lab\backups\run-b\Mods.original" }), @('quarantine-of-another-run', 'stagedQuarantine', { "$lab\backups\run-b\Mods.staged" }),
            @('quarantine-new-elsewhere', 'stagedQuarantine', { "$lab\elsewhere\new" }), @('mods-of-another-game', 'modsPath', { "$lab\game-b\Mods" }),
            @('mods-elsewhere', 'modsPath', { "$lab\elsewhere" }), @('another-game', 'gameRoot', { "$lab\game-b" }),
            @('another-lock', 'lockPath', { Copy-Item "$lab\state\deployment.lock" "$lab\elsewhere\deployment.lock"; "$lab\elsewhere\deployment.lock" }),
            @('another-package', 'ownedPackagePath', { "$lab\elsewhere\canary.txt" }))) {
        Test-Refused $case[0] ($notOwn -f $case[1]) {
            $wrongPath = & $case[2]; Edit-Json $statePath { param($v) $v.($case[1]) = $wrongPath }
            Assert-That (($case[0] -ceq 'staging-null') -eq ($null -eq (Read-KbpJson $statePath).($case[1]))) 'The wrong path is not in the record.' }
    }
    foreach ($field in @('modsPath', 'stagingRunRoot')) {
        Test-Refused "relative-$field" ($notOwn -f $field) {
            Edit-Json $statePath { param($v) $v.$field = $v.$field.Substring((Get-Location).ProviderPath.TrimEnd('\').Length + 1) }
            Assert-That (Test-Path -LiteralPath (Read-KbpJson $statePath).$field) 'The relative path leads nowhere.' }
    }
    Test-Refused 'staging-not-named' ($notOwn -f 'stagingRunRoot') { Edit-Json $statePath { param($v) $v.PSObject.Properties.Remove('stagingRunRoot') } }
    Test-Refused 'staging-is-a-link' '*is a link to somewhere else*' { Remove-Item -LiteralPath "$lab\staging\$id" -Recurse -Force; Set-Link "$lab\staging\$id" "$lab\elsewhere" }
    Test-Refused 'quarantine-is-a-link' '*is a link to somewhere else*' { Set-Link "$lab\backups\$id\Mods.staged" "$lab\elsewhere" }

    Test-Refused 'staging-root-is-a-link' '*is a link to somewhere else*' {
        [IO.Directory]::Move("$lab\staging", "$lab\staging-moved"); Set-Link "$lab\staging" "$lab\evidence" } `
        'Only a harness test names other roots*\staging'
    Test-Refused 'backup-is-a-link' '*is a link to somewhere else*' {
        [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$lab\elsewhere\original"); Set-Link "$lab\backups\$id\Mods.original" "$lab\elsewhere\original" }
    Test-Refused 'mods-are-a-link' '*is a link to somewhere else*' {
        [IO.Directory]::Move("$game\Mods", "$lab\elsewhere\mods"); Set-Link "$game\Mods" "$lab\elsewhere\mods" }

    $written = @('protected-saves.json', 'display-mode.json', 'run-completion.json', 'orchestration.json', 'restoration-failure.txt', 'display-restoration-failure.txt', 'harness-error.txt')
    $linkEvidence = {
        [IO.Directory]::Move($evidence, "$lab\elsewhere\evidence")
        foreach ($name in $written) { New-File "$lab\evidence\run-b\$name" 'canary' }
        Set-Link $evidence "$lab\evidence\run-b" }
    Test-Refused 'evidence-is-a-link' '*is a link to somewhere else*' $linkEvidence
    foreach ($failedRun in @($true, $false)) {
        Test-Case "evidence-is-a-link-every-record-$failedRun" {
            & $linkEvidence; try { throw 'the run failed' } catch { }
            $refusal = Invoke-Automatic -FailedPreparation:$failedRun
            Assert-That ($refusal -like '*completion record not written: the evidence folder is a link*') "refusal: $refusal"
            $lost = @($written | Where-Object { [IO.File]::ReadAllText("$lab\evidence\run-b\$_") -cne 'canary' })
            Assert-That ($lost.Count -eq 0 -and @(Get-ChildItem -LiteralPath "$lab\evidence\run-b" -Force).Count -eq $written.Count) "written into another run's evidence: $($lost -join ', ')" }
    }

    # The candidate this run set aside as evidence, seen once more through staging.
    Test-Refused 'staged-mods-are-a-link' '*is a link to somewhere else*' {
        New-File "$game\Mods\changed.txt" 'by another lab'; [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged")
        Set-Link "$lab\staging\$id\Mods" "$lab\backups\$id\Mods.staged" }

    # Records of another run, or damaged ones.
    foreach ($case in @(
            @('another-run', '*identity is invalid*', { param($v) $v.runId = 'run-b' }), @('run-lookalike', '*identity is invalid*', { param($v) $v.runId = $lookalike }),
            @('schema-as-text', '*identity is invalid*', { param($v) $v.schemaVersion = '1' }), @('another-schema', '*identity is invalid*', { param($v) $v.schemaVersion = 2 }),
            @('status-list', '*has no status*', { param($v) $v.status = @('Active') }), @('unknown-phase', '*phase is not known*', { param($v) $v.status = 'Deployed' }),
            @('phase-lookalike', '*phase is not known*', { param($v) $v.status = "Act$($softHyphen)ive" }),
            @('token-missing', '*token is invalid*', { param($v) $v.token = $null }), @('existed-as-text', '*originalExisted is not*', { param($v) $v.originalExisted = 'false' }),
            @('mutation-as-text', '*stagedMutationObserved is not*', { param($v) $v.stagedMutationObserved = 'false' }),
            @('manifest-missing', '*originalManifest is missing*', { param($v) $v.PSObject.Properties.Remove('originalManifest') }),
            @('manifest-null', '*originalManifest is invalid*', { param($v) $v.originalManifest = $null }),
            @('manifest-empty-object', '*originalManifest is invalid*', { param($v) $v.originalManifest = [pscustomobject]@{} }),
            @('manifest-empty', '*originalManifest is invalid*', { param($v) $v.originalManifest = @() }),
            @('manifest-although-there-was-none', '*originalManifest is invalid*', { param($v) $v.originalExisted = $false }),
            @('manifest-of-files-although-there-was-none', '*originalManifest is invalid*', { param($v) $v.originalExisted = $false
                $v.originalManifest = @($v.originalManifest | Where-Object { $_.kind -ceq 'file' }) }),
            @('manifest-list-of-null', '*originalManifest is invalid*', { param($v) $v.originalManifest = @($null, $null) }),
            @('manifest-list-of-empty', '*originalManifest is invalid*', { param($v) $v.originalManifest = @([pscustomobject]@{}, [pscustomobject]@{}) }),
            @('manifest-of-numbers', '*originalManifest is invalid*', { param($v) $v.originalManifest = @(1, 2) }),
            @('staged-manifest-missing', '*stagedManifest is missing*', { param($v) $v.PSObject.Properties.Remove('stagedManifest') }),
            @('time-field-missing', '*restoredAtUtc is missing*', { param($v) $v.PSObject.Properties.Remove('restoredAtUtc') }))) {
        Test-Refused $case[0] $case[1] { Edit-Json $statePath $case[2] }
    }
    Test-Refused 'registry-of-another-run' '*Registry snapshot file does not belong*' { Edit-Json $registryPath { param($v) $v.runId = 'run-b' } }
    Test-Refused 'registry-of-another-key' '*Registry snapshot file does not belong*' { Edit-Json $registryPath { param($v) $v.keyPath = "HKCU:\Software\$keyName-b" } }
    Test-Refused 'registry-null-string' '*Registry value data is not that of a String*' { Edit-Json $registryPath { param($v) $v.values.S.data = $null } }
    Test-Refused 'display-of-another-run' '*Physical display snapshot file does not belong*' { Edit-Json $displayPath { param($v) $v.runId = 'run-b' } }
    Test-Refused 'display-owner-as-number' '*Physical display snapshot file is invalid*' { Edit-Json $displayPath { param($v) $v.runId = 5 } }
    foreach ($compared in @($true, $false)) {
        Test-Refused "saves-of-another-run-compared-$compared" '*Protected-save baseline file does not belong*' { Edit-Json $baselinePath { param($v) $v.runId = 'run-b'; $v.compared = $compared } }
    }
    Test-Refused 'saves-run-lookalike' '*Protected-save baseline file does not belong*' { Edit-Json $baselinePath { param($v) $v.runId = $lookalike; $v.compared = $true } }
    Test-Case 'saves-of-another-run-block-admission' {
        Edit-Json $baselinePath { param($v) $v.runId = 'run-b'; $v.compared = $true }
        $refusal = ''; try { Assert-KbpNoPendingProtectedSaveComparison $script:KbpRuntimeStateRoot } catch { $refusal = $_.Exception.Message }
        Assert-That ($refusal -like '*does not belong to run *') "refusal: $refusal"
    }
    # The save of a failed fixture preparation is not put back on a damaged record either.
    foreach ($baselineKept in @($true, $false)) {
        Test-Case "failed-preparation-keeps-the-saves-$baselineKept" {
            New-File "$evidence\heroism-preparation-transaction.json" '{}'; $script:putBack = 0
            Edit-Json $statePath { param($v) $v.runId = 'run-b' }
            if (-not $baselineKept) { Remove-Item -LiteralPath $baselinePath }
            $refusal = Invoke-Automatic -FailedPreparation -NoBaseline:(-not $baselineKept)
            Assert-That ($refusal -like '*comparison failed*identity is invalid*' -and $script:putBack -eq 0) "put back $script:putBack / refusal: $refusal"
            Assert-That (-not (Test-Path -LiteralPath "$evidence\protected-saves.json")) 'The saves were compared.' }
    }
    Test-Case 'failed-preparation-puts-the-save-back' {
        New-File "$evidence\heroism-preparation-transaction.json" '{}'; $script:putBack = 0
        $refusal = Invoke-Automatic -FailedPreparation
        Assert-That (-not $refusal -and $script:putBack -eq 1) "put back $script:putBack / refusal: $refusal"; Assert-Recovered }
    # By hand, once the record is sound again: by the real rollback.
    $working = 'Manual_2_KBP_AUTOMATION_WORKING.zks'
    $prepare = {
        New-File "$saves\$working" 'before'; $script:preparation = "$evidence\heroism-preparation-transaction.json"
        $before = Get-KbpSaveFolderSnapshot -SaveRoot $saves
        [void](Save-KbpProtectedSaveBaseline -TransactionDirectory $directory -RunId $id -Scenario 'live-heroism-fixture-prepare' `
            -FixtureFamily 'Automation' -WorkingFileName $working -SaveRoot $saves -Snapshot $before)
        Save-KbpHeroismWorkingBackup -WorkingPath "$saves\$working" -EvidenceDirectory $evidence -ExpectedSha256 $before[$working].sha256 -RunId $id
        New-File "$saves\$working" 'by the run'; $script:putBack = 0 }
    Test-Case 'failed-preparation-is-finished-by-hand' {
        & $prepare
        $sound = [IO.File]::ReadAllText($statePath); Edit-Json $statePath { param($v) $v.token = $null }
        $refusal = Invoke-Automatic -FailedPreparation
        Assert-That ($refusal -like '*token is invalid*' -and $script:putBack -eq 0 -and [IO.File]::ReadAllText("$saves\$working") -ceq 'by the run') "refusal: $refusal"
        [IO.File]::WriteAllText($statePath, $sound)
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered
        Assert-That ([IO.File]::ReadAllText("$saves\$working") -ceq 'before' -and (Read-KbpJson $preparation).status -ceq 'RolledBack') 'The half prepared save is still there.'
        Assert-That (@(Get-ChildItem -LiteralPath $evidence -Filter 'heroism-failed-working-*.zks').Count -eq 1) 'What was replaced was not kept.' }
    Test-Case 'finished-preparation-stays' {
        & $prepare; Edit-Json $preparation { param($v) $v.status = 'Prepared' }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered
        Assert-That ([IO.File]::ReadAllText("$saves\$working") -ceq 'by the run') 'A finished preparation was undone.' }
    foreach ($case in @(@('of-another-run', '*preparation record does not belong*', { Edit-Json $preparation { param($v) $v.runId = 'run-b'; $v.status = 'RolledBack' } }),
            @('compared-as-text', '*does not say whether it was compared*', { Edit-Json $baselinePath { param($v) $v.compared = 'false' } }),
            @('without-a-family', '*is not that of a fixture preparation*', { Edit-Json $baselinePath { param($v) $v.PSObject.Properties.Remove('fixtureFamily') } }),
            @('with-the-intent-of-another-run', '*temporary save ownership is unproven*', {
                Write-KbpJsonAtomic "$evidence\heroism-fixture-preparation.json" ([ordered]@{ schemaVersion = 1; runId = 'run-b'
                    workingSha256Before = (Read-KbpJson $preparation).originalSha256; nativeTemporaryFileName = 'Manual_3_KBP_AUTOMATION_WORKING.zks' }) }),
            @('with-an-intent-of-lists', '*temporary save ownership is unproven*', {
                New-File "$saves\Manual_3_KBP_AUTOMATION_WORKING.zks" 'somebody''s'
                Write-KbpJsonAtomic "$evidence\heroism-fixture-preparation.json" ([ordered]@{ schemaVersion = 1; runId = @($id)
                    workingSha256Before = (Read-KbpJson $preparation).originalSha256; nativeTemporaryFileName = 'Manual_3_KBP_AUTOMATION_WORKING.zks' }) }),
            @('finished-but-not-by-its-status', '*preparation has an unknown state*', { Edit-Json $preparation { param($v) $v | Add-Member -NotePropertyName preparedSha256 -NotePropertyValue ('a' * 64) } }),
            @('in-an-unknown-state', '*preparation has an unknown state*', { Edit-Json $preparation { param($v) $v.status = 'Restored' } }),
            @('behind-a-link', '*is not in the save folder*', { [IO.Directory]::Move($saves, "$lab\elsewhere\saves"); Set-Link $saves "$lab\elsewhere\saves" }),
            @('in-another-folder', '*is not in the save folder*', { Edit-Json $baselinePath { param($v) $v.saveRoot = [IO.Path]::GetTempPath() } }),
            @('by-another-name', '*does not name its working save*', { Edit-Json $baselinePath { param($v) $v.workingFileName = "..\saves\$working" } }))) {
        Test-Case "preparation-$($case[0])" {
            & $prepare; & $case[2]; $refusal = Invoke-Manual
            Assert-That ($refusal -like $case[1] -and $refusal -like '*lock*is kept*') "refusal: $refusal"
            Assert-That ([IO.File]::ReadAllText("$saves\$working") -ceq 'by the run' -and -not (Test-KbpTrue (Read-KbpJson $baselinePath).compared)) 'A save was replaced or compared.' }
    }
    foreach ($lock in @('gone', 'of-another-run', 'of-a-list')) {
        Test-Case "lock-$lock-automatic" {
            if ($lock -ceq 'gone') { Remove-Item -LiteralPath "$lab\state\deployment.lock" }
            else { Edit-Json "$lab\state\deployment.lock" { param($v) $v.runId = if ($lock -ceq 'of-a-list') { ,@($id) } else { 'run-b' } } }
            $registry = Get-RegistryNow
            $refusal = Invoke-Automatic
            Assert-That ($refusal -like '*comparison failed*lock is missing or not this run*withheld*') "refusal: $refusal"
            Assert-That (-not (Read-KbpJson $baselinePath).compared) 'The saves were compared without the lock.'
            $refusal = Invoke-Manual
            if ($lock -ceq 'gone') { Assert-That ($refusal -like '*recorded as unverifiable:lock-not-held*') "refusal: $refusal" }
            else {
                Assert-That ($refusal -like '*game settings are not put back while it stands*') "refusal: $refusal"
                Assert-That (@(Compare-KbpRegistrySnapshot -Before $registry -After (Get-RegistryNow)).Count -eq 0 -and -not (Read-KbpJson $registryPath).restored) 'The registry of the lock''s holder was changed.'
            }
            Assert-Neighbours }
    }
    # The folders themselves: only a harness test names others, and all of them.
    foreach ($seam in @('StagingRoot', 'BackupRoot', 'EvidenceRoot', 'KingmakerInstallDir')) {
        Test-Case "outside-$seam" {
            $outside = Join-Path ([IO.Path]::GetTempPath()) ('kbp-ownership-' + [Guid]::NewGuid().ToString('N'))
            New-File "$outside\$id\canary.txt" 'canary'; New-File "$outside\Kingmaker.exe" 'fixture'
            try {
                $seams = Get-Seams; $seams.$seam = $outside; $refusal = ''
                try { & $restoreScript -RunId $id -Confirm:$false @seams *> $null } catch { $refusal = $_.Exception.Message }
                Assert-That ($refusal -like 'Only a harness test names other roots*') "refusal: $refusal"
                Assert-That (Test-Path -LiteralPath "$outside\$id\canary.txt") 'The canary is gone.'
            }
            finally { Remove-Item -LiteralPath $outside -Recurse -Force }
        }
    }
    # .NET and PowerShell start in different folders here.
    Test-Case 'outside-by-a-relative-path' {
        $outside = Join-Path ([IO.Path]::GetTempPath()) ('kbp-ownership-' + [Guid]::NewGuid().ToString('N'))
        $relative = $script:KbpRuntimeStagingRoot.Substring((Get-KbpRepositoryRoot).TrimEnd('\').Length + 1)
        New-File "$outside\$relative\$id\canary.txt" 'canary'; $current = [Environment]::CurrentDirectory
        try {
            Edit-Json $statePath { param($v) $v.stagingRunRoot = "$outside\$relative\$id" }
            [Environment]::CurrentDirectory = Get-KbpRepositoryRoot; Push-Location -LiteralPath $outside
            $seams = Get-Seams; $seams.StagingRoot = $relative; $refusal = ''
            try { & $restoreScript -RunId $id -Confirm:$false @seams *> $null } catch { $refusal = $_.Exception.Message }
            Assert-That (Test-Path -LiteralPath "$outside\$relative\$id\canary.txt") 'The canary is gone.'
            Assert-That ($refusal -like 'Only a harness test names other roots*') "refusal: $refusal"
        }
        finally { Pop-Location; [Environment]::CurrentDirectory = $current; Remove-Item -LiteralPath $outside -Recurse -Force }
    }
    # A test's folders never reach a registry key that is not a test's.
    foreach ($named in @($null, 'HKCU:\Software\KbpFixtureOfNobody')) {
        Test-Case "registry-key-$(if ($named) { 'of-nobody' } else { 'not-named' })" {
            $seams = Get-Seams; $registry = Get-RegistryNow; $refusal = ''
            if ($named) { $seams.RegistryKeyPath = $named } else { $seams.Remove('RegistryKeyPath') }
            try { & $restoreScript -RunId $id -Confirm:$false @seams *> $null } catch { $refusal = $_.Exception.Message }
            Assert-That ($refusal -like $(if ($named) { '*only a registry key of its own*' } else { '*Registry snapshot file does not belong*' })) "refusal: $refusal"
            Assert-That (@(Compare-KbpRegistrySnapshot -Before $registry -After (Get-RegistryNow)).Count -eq 0) 'The registry was changed.' }
    }
    Test-Case 'the-games-key-from-a-test' {
        # Only the check that comes before any registry access is asked.
        Edit-Json $registryPath { param($v) $v.keyPath = 'HKCU:\Software\Owlcat Games\Pathfinder Kingmaker' }; $refusal = ''
        try { [void](Assert-KbpRecoveryRecords -RunId $id -RegistryKeyPath '') } catch { $refusal = $_.Exception.Message }
        Assert-That ($refusal -like '*Registry snapshot file does not belong*') "refusal: $refusal" }
    # A run that could not be recovered does not start.
    foreach ($bad in @('test.', ('test' + [char]0x130), '..')) {
        Test-Case "deploys-no-run-$([int]$bad[-1])" {
            $refusal = ''
            Remove-Item -LiteralPath $lab -Recurse -Force; New-File "$game\Kingmaker.exe" 'fixture'; New-File "$game\Mods\a.txt" 'a'
            foreach ($folder in 'state', 'staging', 'backups') { [void][IO.Directory]::CreateDirectory("$lab\$folder") }
            $bytes = @(Get-LabBytes)
            try { Enter-KbpRuntimeTransaction -PackagePath $package -KingmakerInstallDir $game -StateRoot "$lab\state" -StagingRoot "$lab\staging" -BackupRoot "$lab\backups" -RunId $bad -FixtureMode | Out-Null }
            catch { $refusal = $_.Exception.Message }
            Assert-That ($refusal -and @(Compare-Object $bytes @(Get-LabBytes) -CaseSensitive).Count -eq 0) "refusal: $refusal" }
    }
    foreach ($linked in @('game\Mods', 'state\protected-save-violations', 'evidence')) {
      Test-Case "deploys-into-no-link-$($linked.Replace('\', '-'))" {
        Remove-Item -LiteralPath $lab -Recurse -Force; New-File "$game\Kingmaker.exe" 'fixture'; [void][IO.Directory]::CreateDirectory("$lab\elsewhere")
        foreach ($folder in 'state', 'staging', 'backups') { [void][IO.Directory]::CreateDirectory("$lab\$folder") }
        Set-Link "$lab\$linked" "$lab\elsewhere"; $refusal = ''
        try { Enter-KbpRuntimeTransaction -PackagePath $package -KingmakerInstallDir $game -StateRoot "$lab\state" -StagingRoot "$lab\staging" -BackupRoot "$lab\backups" -RunId $id -FixtureMode | Out-Null }
        catch { $refusal = $_.Exception.Message }
        Assert-That ($refusal -like '*is a link to somewhere else*' -and -not (Test-Path -LiteralPath "$lab\state\deployment.lock")) "refusal: $refusal" }
    }
    Test-Case 'empty-mods-folder' {
        Remove-Item -LiteralPath $lab -Recurse -Force; Reset-Lab -EmptyMods
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    Test-Case 'compatibility-wrapper-names-the-installation' {
        $wrapper = Join-Path $PSScriptRoot 'compatibility\Restore-KingmakerCompatibilityProfile.ps1'
        Assert-That ((Get-Command $wrapper).Parameters.ContainsKey('KingmakerInstallDir') -and
            [IO.File]::ReadAllText($wrapper).Contains('-KingmakerInstallDir $KingmakerInstallDir')) 'It cannot recover what its counterpart deployed.' }
    foreach ($bad in @('.', '..', "$id.")) {
        Test-Case "run-id-$bad" {
            $bytes = @(Get-LabBytes); $refusal = ''
            try { Restore-KbpRuntimeTransaction -RunId $bad -StateRoot $script:KbpRuntimeStateRoot -FixtureMode | Out-Null } catch { $refusal = $_.Exception.Message }
            Assert-That ($refusal -like 'Invalid run id*' -and @(Compare-Object $bytes @(Get-LabBytes) -CaseSensitive).Count -eq 0) "refusal: $refusal"
        }
    }

    # Interrupted deployments still come back.
    $unstage = { [IO.Directory]::Move("$game\Mods", "$lab\staging\$id\Mods") }
    Test-Case 'interrupted-before-the-first-move' {
        & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods"); Edit-Json $statePath { param($v) $v.status = 'Prepared' }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    Test-Case 'interrupted-while-preparing' {
        & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods")
        Edit-Json $statePath { param($v) $v.status = 'Preparing'; $v.PSObject.Properties.Remove('stagedManifest') }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    foreach ($left in @('without-a-sentinel', 'after-most-of-it-was-deleted')) {
        Test-Case "interrupted-$left" {
            & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods")
            if ($left -ceq 'without-a-sentinel') {
                Remove-Item -LiteralPath "$lab\staging\$id\Mods\.kbp-runtime-sentinel.json"
                Edit-Json $statePath { param($v) $v.status = 'Preparing'; $v.PSObject.Properties.Remove('stagedManifest') }
            } else {
                Remove-Item -LiteralPath "$lab\staging\$id\Mods\KingmakerBuffPlanner" -Recurse -Force; Remove-Item -LiteralPath "$lab\staging\$id\Mods\.kbp-runtime-sentinel.json"
                Edit-Json $statePath { param($v) $v.status = 'Prepared' }
            }
            $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    }
    Test-Case 'interrupted-between-the-moves' {
        & $unstage; Edit-Json $statePath { param($v) $v.status = 'OriginalMoved' }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    Test-Case 'interrupted-restoration' {
        [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged"); Edit-Json $statePath { param($v) $v.status = 'RestorationFailed' }
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    # Stopped right after the changed candidate was set aside: it is evidence.
    Test-Case 'interrupted-with-a-changed-candidate' {
        New-File "$game\Mods\changed.txt" 'by another lab'
        [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged")
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"
        Assert-That (Test-Path -LiteralPath "$lab\backups\$id\Mods.staged\changed.txt") 'The changed candidate was deleted.'
        $state = Read-KbpJson $statePath
        Assert-That ($state.status -ceq 'Restored' -and $state.stagedQuarantineKept -and $state.stagedMutationObserved) "status $($state.status)"
        Assert-That (Test-KbpManifestEqual $ownerMods @(Get-KbpDirectoryManifest "$game\Mods")) 'The owner''s Mods are not back.' }
    # A link that leads nowhere from the quarantine must not keep the owner's Mods away.
    Test-Case 'interrupted-with-a-link-in-the-candidate' {
        [void][IO.Directory]::CreateDirectory("$lab\gone"); Set-Link "$game\Mods\link" "$lab\gone"; [IO.Directory]::Delete("$lab\gone")
        [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged")
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"
        $state = Read-KbpJson $statePath
        Assert-That ($state.status -ceq 'Restored' -and $state.stagedQuarantineKept -and (Test-Path -LiteralPath "$lab\backups\$id\Mods.staged\KingmakerBuffPlanner")) "status $($state.status)"
        Assert-That (Test-KbpManifestEqual $ownerMods @(Get-KbpDirectoryManifest "$game\Mods")) 'The owner''s Mods are not back.' }
    foreach ($known in @($true, $false)) {
        Test-Case "interrupted-with-an-unreadable-candidate-$known" {
            New-File "$game\Mods\changed.log" 'by the game'; [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged")
            Edit-Json $statePath { param($v) $v.status = 'RestorationFailed'; $v.stagedMutationObserved = $known }
            $held = [IO.File]::Open("$lab\backups\$id\Mods.staged\changed.log", 'Open', 'ReadWrite', 'None')
            try { $refusal = Invoke-Manual } finally { $held.Dispose() }
            Assert-That (-not $refusal) "refused: $refusal"
            $state = Read-KbpJson $statePath
            Assert-That ($state.status -ceq 'Restored' -and $state.stagedQuarantineKept -and (Test-Path -LiteralPath "$lab\backups\$id\Mods.staged\changed.log")) "status $($state.status)"
            Assert-That (Test-KbpManifestEqual $ownerMods @(Get-KbpDirectoryManifest "$game\Mods")) 'The owner''s Mods are not back.' }
    }
    Test-Case 'settings-left-after-the-mods' {
        $registry = [IO.File]::ReadAllText($registryPath)
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"
        [IO.File]::WriteAllText($registryPath, $registry); $key.SetValue('W', 1280, [Microsoft.Win32.RegistryValueKind]::DWord)
        $refusal = Invoke-Manual; Assert-That (-not $refusal) "refused: $refusal"; Assert-Recovered }
    # A layout that contradicts the record: no folder is moved.
    foreach ($case in @(@('backup-missing', '*Original Mods backup is missing*', { [IO.Directory]::Delete("$lab\backups\$id\Mods.original", $true) }),
            @('backup-swapped', '*backup does not match its manifest*', { New-File "$lab\backups\$id\Mods.original\Owner\settings.txt" 'other' }),
            @('quarantine-of-another-run-inside', '*quarantine ownership is ambiguous*', {
                [IO.Directory]::Move("$game\Mods", "$lab\backups\$id\Mods.staged"); [void][IO.Directory]::CreateDirectory("$game\Mods"); [IO.Directory]::Delete("$game\Mods")
                Edit-Json "$lab\backups\$id\Mods.staged\.kbp-runtime-sentinel.json" { param($v) $v.runId = 'run-b' } }),
            @('staged-candidate-of-another-run', '*Staged candidate ownership is ambiguous*', {
                & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods"); Edit-Json $statePath { param($v) $v.status = 'Prepared' }
                Edit-Json "$lab\staging\$id\Mods\.kbp-runtime-sentinel.json" { param($v) $v.runId = 'run-b' } }),
            @('staged-candidate-of-nobody', '*Staged candidate ownership is ambiguous*', {
                & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods"); Edit-Json $statePath { param($v) $v.status = 'Prepared' }
                Remove-Item -LiteralPath "$lab\staging\$id\Mods\.kbp-runtime-sentinel.json" }),
            @('staged-candidate-of-nobody-nor-listed', '*Staged candidate ownership is ambiguous*', {
                & $unstage; [IO.Directory]::Move("$lab\backups\$id\Mods.original", "$game\Mods")
                Edit-Json $statePath { param($v) $v.status = 'Prepared'; $v.PSObject.Properties.Remove('stagedManifest') }
                Remove-Item -LiteralPath "$lab\staging\$id\Mods\.kbp-runtime-sentinel.json" }),
            @('sentinel-of-empty-lists', '*sentinel does not match*', { Edit-Json "$game\Mods\.kbp-runtime-sentinel.json" { param($v) $v.runId = @(); $v.token = @(); $v.statePath = @() } }),
            @('sentinel-of-a-list', '*sentinel does not match*', { Edit-Json "$game\Mods\.kbp-runtime-sentinel.json" { param($v) $v.runId = @($id) } }),
            @('backup-against-the-record', '*contradicts the record*', { Edit-Json $statePath { param($v) $v.originalExisted = $false; $v.originalManifest = @() } }),
            @('another-runs-sentinel', '*sentinel does not match*', { Edit-Json "$game\Mods\.kbp-runtime-sentinel.json" { param($v) $v.runId = 'run-b' } }))) {
        Test-Case $case[0] {
            & $case[2]
            $live = @(Get-KbpDirectoryManifest $game); $backups = @(Get-KbpDirectoryManifest "$lab\backups"); $staging = @(Get-KbpDirectoryManifest "$lab\staging")
            # What was refused is refused again.
            foreach ($attempt in 1..2) { $refusal = Invoke-Manual; Assert-That ($refusal -like $case[1]) "refusal ${attempt}: $refusal" }
            Assert-That ((Test-KbpManifestEqual $live @(Get-KbpDirectoryManifest $game)) -and (Test-KbpManifestEqual $backups @(Get-KbpDirectoryManifest "$lab\backups")) -and
                (Test-KbpManifestEqual $staging @(Get-KbpDirectoryManifest "$lab\staging"))) 'A folder was moved.'
            Assert-That (Test-Path -LiteralPath "$lab\state\deployment.lock") 'The lock was released.'
        }
    }
    # A baseline nobody can read stays the owner's to close, as before.
    foreach ($case in @(@('broken', '{ not json'), @('empty', ''), @('without-a-run', '{"schemaVersion":1,"compared":true,"blocking":[]}'))) {
        Test-Case "saves-$($case[0])-automatic" {
            [IO.File]::WriteAllText($baselinePath, $case[1]); $refusal = Invoke-Automatic
            Assert-That ($refusal -like '*comparison failed*cannot be read*withheld*' -and (Test-Path -LiteralPath "$lab\state\deployment.lock")) "refusal: $refusal"
            Assert-That ([IO.File]::ReadAllText($baselinePath) -ceq $case[1]) 'The baseline was replaced.' }
        Test-Case "saves-$($case[0])-closed-by-the-owner" {
            [IO.File]::WriteAllText($baselinePath, $case[1]); $refusal = Invoke-Manual
            Assert-That ($refusal -like '*protected-save comparison of run * failed*lock*is kept*') "refusal: $refusal"
            $refusal = Invoke-Manual -CloseUnverifiableComparison
            Assert-That ($refusal -like '*recorded as unverifiable:baseline-unreadable*') "refusal: $refusal"
            Assert-That (Test-Path -LiteralPath "$lab\state\protected-save-violations\$id.json") 'No record for the owner.'
            Assert-Recovered }
    }
    Test-Case 'saves-changed-manual' {
        New-File "$saves\Manual_1_Ordinary.zks" 'changed'; $refusal = Invoke-Manual
        Assert-That ($refusal -like "Protected saves changed during run ${id}: changed:Manual_1_Ordinary.zks") "refusal: $refusal"; Assert-Recovered }
    Test-Case 'saves-changed-automatic' {
        New-File "$saves\Manual_1_Ordinary.zks" 'changed'; $refusal = Invoke-Automatic
        Assert-That ($refusal -like '*Protected saves changed during the run: changed:Manual_1_Ordinary.zks') "refusal: $refusal"; Assert-Recovered }
}
finally {
    $key.Dispose()
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree("Software\$keyName", $false)
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
Write-Host "Recovery ownership part ${Part}: PASS=$passed FAIL=$failed"
if ($failed -ne 0) { exit 1 }
