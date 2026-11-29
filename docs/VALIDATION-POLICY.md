# Validation policy

Owner directive of October 11, 2026. This document governs validation frequency
for development, review, packaging, runtime wrappers and release work. Earlier
mission/handoff chronology describes its original campaign; it cannot silently
select a broad campaign for an ordinary checkpoint.

1. Ordinary fixes end at a reviewable development checkpoint: inspect the diff,
   compile affected production code when needed, and test changed behavior and
   actual dependencies. State the focused pass's limits. Documentation changes
   need relevant text/link checks, without a DLL, package or acceptance ledger.
2. Review the coherent change before broad qualification. A review correction
   gets the failing reproduction and affected neighbors first. Batch related
   corrections before an expensive candidate build. Broaden only for an
   identified shared dependency, unresolved regression risk, or selected release
   or milestone qualification.
3. Full compatibility, historical replay, whole-roster persistence, live-lab
   purity and release reproducibility belong to a frozen candidate or justified
   broad task. They are not prerequisites for every edit, commit or review.
   Inspect nested child calls; a wrapper must not silently broaden the scope.
4. Build an unchanged candidate once and reuse its verified artifact. Distinguish
   product source, DLL/package hashes, harness/reader/fixture versions, environment
   and documentation provenance. Keep evidence bound to its original inputs;
   never label old PASS as execution on changed bytes. Documentation updates
   preserve a qualified artifact, using its frozen worktree when identity guards
   require it, rather than rebuilding to stamp a newer documentation HEAD.
5. A reader-only correction may re-evaluate immutable raw evidence only when all
   needed observations exist. Retain old and new verdicts. A changed observer or
   fixture needs its affected native scenario again. Observer/diagnostic code
   compiled into the product changes the binary identity.
6. Preserve per-transaction locks, current installation and save protection,
   package validation, controlled staging, rollback and exact restoration. Never
   kill an active transaction or omit cleanup for a time budget. Safety changes
   need focused positive and negative behavior checks before live use.
7. Ordinary validation has a 15-minute planning target and 30-minute ceiling,
   excluding necessary safe completion/restoration already in progress. If a
   selected check will exceed the ceiling, do not automatically launch broad work.
   Report useful evidence and the precise remaining check. Explicit release campaigns have
   separately declared budgets. These are workflow limits, not measured speeds.
8. Prefer behavior and stable contracts; reuse existing infrastructure. Add tests
   for concrete risks, not implementation text, cosmetic edits, arbitrary counts
   or prose wording unless wording is the contract. Reject zero-test selections.
   Reproduce a suspected baseline failure once under matched conditions, classify
   it accurately and retain it. Do not repeatedly rerun unrelated suites or
   convert known failures to PASS.
9. Use one supervised invocation with captured logs and a concise completion
   summary; preserve required child-process isolation and resumable receipts for
   unchanged inputs. Avoid repeated polling/restarts. Report tier/scope, changes,
   actual commands/durations, pass/fail counts, deferred release coverage and
   artifact identity where relevant. A focused pass is not full qualification.

## Selected entry points

The ordinary offline selector compiles production with Build.ps1, compiles the
current C# runner, sets KBP_TEST_GAME_PATH through the existing helper, runs
explicit name prefixes, rejects zero matches and restores its environment:

```powershell
# Local presentation/padding work: relevant view inspection remains separate.
.\scripts\Test-Development.ps1 -Only 'presentation-view-models'
# Catalogue ownership/removal: affected integration tests and relevant native case.
.\scripts\Test-Development.ps1 -Only 'optional-blueprint-ownership,variant-membership'
```

Choose prefixes for the actual change; full layout/resolution matrices belong to
substantial layout/input changes or final acceptance. The selector's optional
checks are existing bounded filesystem harness or evidence-reader tests. It
cannot select deployment, launcher live purity, restore-install or publisher.
`-Check RuntimeHarness` explicitly runs the existing bounded harness test and
requires its already built, matching local package; the selector does not
silently package a product to satisfy that prerequisite.
`-Check PhysicalSearchEvidence` runs the bounded physical-search record reader
against its positive and negative contract cases without launching Kingmaker.

For launcher arguments, `scripts/Test-RuntimeLauncherArguments.ps1` exercises
bounded direct invocation. A -File consumer repair also uses
`scripts/Test-RuntimeLauncherFileArguments.ps1`: the shared real child-process
refusal assertion runs before external imports for the native UI cases, without
starting the broad gate's preceding live-purity windows. Both are focused checks
and provide no live-purity or runtime qualification receipt.

Broad routes remain explicit:

```powershell
.\scripts\Test-SourceOnly.ps1
.\scripts\Test-RuntimeLauncherFileWhatIf.ps1
.\scripts\Test-RestoreInstallLocal.ps1
.\scripts\Test-PublishReleaseGate.ps1
```

Test-SourceOnly is an explicit broad diagnostic/qualification aggregate, not the
development default. Every real launch still follows the existing safety,
ownership, current Mods/save checks, lock, rollback and restoration path.
Dependency-bound live-purity reuse is not established by this patch; its guards
and whole-history audits remain intact on the explicit live route. Cheap refusal
checks run before its expensive purity windows.

Build.ps1 stamps product Git HEAD; existing runtime identity guards remain. Use
the frozen candidate/worktree and separate documentation provenance for later
reporting. The publisher still runs its own aggregate and release builds; this
patch neither supplies a publisher reuse receipt nor claims it consumes one.
Frozen 0.4.2 evidence remains attributed to its recorded bytes; no new game
coverage or 0.4.3 qualification is inferred from this workflow patch.

## Kingmaker native-test reservation

Every native-test tool of this lab takes part in the machine-wide Kingmaker
native-test reservation (`docs/NATIVE-RESERVATION.md`, protocol 1, lab
identity `KingmakerBuffPlanner`), implemented here on its own in
`scripts/RuntimeHarness.Common.ps1`. It is a convention, not a dependency: no
other lab's repository, installation, folders or scripts are needed, and this
lab acquires and releases it the same way when installed alone.

### The rule (deliberately small; it fails closed)

1. A participating tool acquires the reservation as its first action after
   argument and WhatIf handling, before any mutable read (saves, installation,
   display, Steam, run-ID availability, this lab's state) and before this
   lab's own lock or per-run mutex; only configuration (GamePath.props) names
   its targets. WhatIf never reserves.
2. The record binds lab, token, run, state root and its writer process (PID
   and start instant). An in-process helper (the launcher's Deploy-Local and
   Restore-Local, an entry's own rollback) borrows the reservation only for
   exactly that run, token, state root and writer. A separate process
   continues a journaled reservation only after its writer has exited (an
   inconclusive check counts as alive), re-registering the same token to
   itself under the mutex; a live writer is refused byte-for-byte.
3. The tool checks ownership afresh before each shared change: every attempt
   of a live Mods rename (the restore rename also rechecks the original tree
   and its destination), the game launch, every physical input, the game
   registry and WORKING restoration after waits, the windowed settings writes,
   and every fixture publication and individual deletion (teardown and
   rollback). A lost, replaced or unreadable record stops it there for every
   later shared step, keeps the first incident (`reservation-incident.json`,
   an unreadable record's hash recorded as unavailable) beside the run, and
   leaves the new record alone. The record is read strictly: one valid JSON
   object with double-quoted, escaped-correct names and no repeated name
   (after decoding), before any conversion.
4. It retires the reservation last - after its lock and mutex - and only after
   its own verification, decided by one settlement rule
   (`Get-KbpRunUnsettledReasons`): the run Restored and verified, no lock or
   owned path the invocation created left (a pre-existing path of the same
   run is not its residue), and the obligation map journaled with the
   transaction's first state (`obligations` in `transaction.json`) complete
   and reconciled with the actual run-bound receipts - each declared
   obligation a known kind at its own location (a sidecar beside the journal;
   the Heroism preparation in the evidence root the journal names, never a
   caller's), each receipt there declared - with typed evidence once its
   mutation started (journaled progress in its identified format: the
   write-ahead intent for the exact game settings (with its empty per-value
   state), each value's actual write (attempted, then completed - ownership
   rechecked at each value), their completion, the launch dispatch and
   its outcome - observed, definitely failed, or indeterminate; a receipt
   whose mutation never started is closed without replay, an uncaptured one
   keeps nothing). A progress record that is malformed or whose markers,
   recorded writes and declared obligations contradict one another (in
   either direction: a settings write without its declared game registry
   obligation, or a declared one whose launch lacks the completed write) is
   an explicit hold reason: no registry dispatch, no retirement; so is an
   interrupted write without per-value states (it grants no value), a
   missing obligation map (no replay authority) and a current journal whose
   progress is missing or invalid (no ordinary cleanup either). An
   indeterminate launch (dispatched, no game process observed) is a hold
   reason for every unsafe step - the protected-save comparison, the Mods restoration and retirement, in
   the launcher's cleanup and in standalone recovery alike, whatever
   sidecars exist: the staged tree, lock and reservation stay for the owner. Only a receipt present when it was admitted, with
   exactly the bytes admitted, is ever replayed or closed; one that appears
   later is preserved; every admitted sidecar is checked unchanged before
   anything (a pending comparison included) is decided from it; the
   physical display baseline is verified from the admitted bytes, and every
   receipt update is swapped in over exactly the bytes consumed (displaced
   other bytes go back, nothing is certified); the launcher's borrowed
   recovery compares its decisions with the very buffers admitted, and the
   launcher carries forward the identity of the update it actually wrote. Before the launch
   only the values the launcher actually wrote (or was writing when
   interrupted) are restored; an unattempted value's independent change is
   left alone. Of those values, only the ones the launcher wrote,
   still as it wrote them, are restored; a value changed since is recorded as
   a conflict and left alone. The registry writer consumes exactly the receipt
   bytes admitted (a changed receipt is preserved): protected-save comparison clean or an
   acknowledged change the owner resolved, game registry restored, physical
   display verified, Heroism preparation settled. A missing, partial or
   contradictory map (recorded before this lab took part, or interrupted) is
   never settled by a tool. Retirement is non-interactive, verified and
   journaled with recoverable progress, per attempt: pending
   (`reservationRetiringToken` and a fresh `reservationRetirementAttempt`),
   disposed (`reservationRetirementDisposed`, journaled once the verified
   record's deletion disposition is set, while its handle is held - the
   record then goes even if the process dies), then
   `reservationReleasedAtUtc`; the next recovery journals a pending
   retirement as completed only with that attempt's disposition evidence and
   its record gone or now another reservation (ownership proven before an
   interruption concludes nothing) (an earlier incident of the run is kept, and does not prevent
   it), and a failure to journal a completed removal is reported as such; a
   refused removal (the reservation lost) is journaled as refused for its
   attempt and never repaired into a completed one; a repair is serialized
   with the retirer under the mutex. A bound retirement needs its readable
   journal and a successful pending write before the record is removed.
   Release verifies and removes the record through one exclusive handle. A
   takeover verifies it through a handle that admits no other writer, then
   swaps in a complete new record failure-atomically (a temporary file and
   `File.Replace` with a backup), so the public path always holds a
   complete record; the displaced file must be the verified one (its file
   identity), otherwise the successor is put back and recorded as an
   incident; a backup an interrupted takeover left behind is removed only
   as the verified predecessor (this run's record), otherwise it is kept,
   recorded, and the recovery stops. A reservation loss
   any tool or borrowed helper detects is latched in-process first (shared
   with every operation of that reservation already under way), then
   recorded as an incident, whose failure never hides it; an ownership loss
   inside a cleanup step is terminal for every later step; a reader meeting a momentary exclusive
   holder waits briefly before counting the record unreadable. A refusal before any
   shared change releases a reservation the tool took fresh; an adopted
   reservation is released only by an affirmatively verified recovery;
   anything unresolved keeps it and fails the command. A tool's every early
   exit settles from what it actually created and removed (its lock first,
   the reservation once, after its local mutex).
5. Recovery continues only journal-bound reservations: Restore-Local for a
   runtime run (including a run whose retirement was interrupted after the
   Restored write: it reconciles the run's own lock, then retires), and
   `New-KbpAutomationFixture.ps1 -Recover` for a fixture run (its journal
   records the reservation and the protected-save inventory). A missing record
   for a journaled, unreleased reservation is ambiguous and refuses.

### Participating tools

- `Invoke-KingmakerRuntimeTest.ps1` (single process): reserves first (a run
  without `-RunId` reserves under the ID it generates and keeps it); checks
  the bound WORKING bytes and display fit, journals its obligations with the
  transaction's first state, and has the transaction take every restoration
  baseline (protected saves with the WORKING bytes re-read, the Heroism
  preimage, display, registry) under this run's lock before staging; the
  in-process `Deploy-Local.ps1` and `Restore-Local.ps1` borrow the reservation
  (`-ReservationToken`). A transaction that fails after its baseline step
  does not roll back by itself: it keeps the run's lock, and the launcher's
  cleanup (or Restore-Local.ps1) settles every incurred obligation under that
  lock before the Mods restoration releases it. A reservation loss - its own,
  or one a borrowed helper recorded as the run's incident - stops every later
  cleanup step (one latch). It retires the reservation after its final
  process observation - only an entered transaction (its provenance) counts
  as this run's work; a kept or failed retirement is recorded in the
  completion record's own `reservationFailure` field (never in
  `restorationFailure`, which the display recovery reads), and an unreadable
  journal still yields both terminal records (`Write-KbpRunTerminalRecords`).
  It passes its pinned installation to the deployment, which checks it
  against the borrowed record; registry writes check ownership at their
  dispatch, after any wait. A standalone `Deploy-Local.ps1` deploys only the installation it reserved. An allowance-bound scenario
  without `-RunId` refuses before anything is reserved.
- `Deploy-Local.ps1` standalone (and `compatibility\Enter-KingmakerCompatibilityProfile.ps1`):
  validates a forwarded reservation first, or reserves first; the entry
  journals the token and holds the per-run restore mutex while it runs, and
  reports what it created (its provenance: each pre-journal folder and the
  package copy count as the run's only once it created them; one occupied
  before, or a folder still holding anything, is kept, named and keeps the
  run's guards); it refuses an
  installation other than the one the reservation was admitted for and
  journals that installation for later verification; the reservation stays with the
  active transaction and is retired if the entry created nothing or rolled
  back verified with nothing of it left.
- `Restore-Local.ps1` (and `compatibility\Restore-KingmakerCompatibilityProfile.ps1`,
  display recovery): after confirmation, claims the journal-bound reservation
  (valid journal and phase, well-formed token, a consistent retirement
  marker), then takes the per-run mutex, and only then rereads and admits the
  journal, every transaction path it uses, the run-bound sidecars, the private
  boundary (per-run transaction and evidence folders included) and its local
  lock, each transaction path a value of its own kind and bound to its
  installation and lab roots (no two roles aliasing), every destination
  absolute and normalized (a relative one is refused; the admitted values are
  the ones used throughout, retries and the lock removal included), the
  installation the reservation was admitted for (the journal's admitted
  installation, consistent with the record, which is read only as this
  recovery's verified reservation: a missing, replaced or unreadable record
  is a loss with its incident), the evidence root the journal names (a
  present but invalid one refuses; only a journal recorded before it was
  journaled uses the caller's; settlement uses the admitted root and holds
  a journal that changed it), and the
  destinations and local token it acts on rebuilt from that read and passed
  to the helpers that move Mods and remove the lock; a staging folder is
  removed only as the folder the run created and marked, in one journaled,
  retryable step (a mark naming another run, or anything else occupying the
  mark's pathname, is preserved with its folder). A current-format display
  recovery (a journal with progress, obligations or its evidence root; a
  damaged one refuses) needs valid progress, both display obligations and an
  observed launch, and is given the admitted destinations, local token and
  sidecar bytes, which it enforces; it verifies the original backup again
  immediately before the second rename. Only an established legacy journal
  keeps the display recovery's own chronology. Registry dispatch is bound
  to the admitted phase, local lock and token (a phase change needs a fresh
  admission). Shared writes need the run's own lock; a
  Restored run only restores the exact registry receipt its obligation names
  (the game's key), never once its retirement is journaled. A run whose
  retirement is journaled is only verified - never rebound or changed. A
  fresh reservation for a transaction recorded before this lab took part is
  bound to the journal in one atomic write before any work and released on
  an earlier refusal. It records the owner's
  resolution of an acknowledged protected-save change, releases the mutex,
  then retires the reservation when the run is settled; otherwise the command
  fails with the reservation kept (the Mods-only intermediate result of a
  display recovery excepted).
- `New-KbpAutomationFixture.ps1` (single process): bootstrap and teardown
  reserve first; teardown rereads the manifest and revalidates both files
  under its lock (bootstrap validates every seed field it journals before
  locking, and publishes each file only into the journaled save folder under
  its exact lock, verifying both together before completion; the sealed
  identities journaled before publication decide whether a rollback owns a
  published file and whether a Completed bootstrap settles (an older
  journal's seals come only from its validated, transaction-bound manifest;
  without either, the file and reservation are kept) - a mismatch is kept
  with both guards; a finished, retired run is diagnosed as such on retry; any journal
  carrying its reservation, a rollback's included, binds its release),
  journals its ownership, the consented pair and the
  protected-save inventory (`teardown.json`) before the first deletion,
  deletes non-interactively and verifies each file absent and the inventory
  unchanged before removing its lock; bootstrap enumerates the save folder
  again before reporting success (a change, removal or addition is journaled
  drift that keeps both guards), verifies the inventory after a rollback
  apart from the artifacts (an incomplete comparison keeps the lock), and
  removes only the lock it took; its reservation follows the actual results
  (a lock it could not remove keeps it; a fully verified rollback releases
  it). `-Recover` continues the journaled reservation (an unfinished
  teardown's first; a fresh one for an older journal is bound before any
  rollback), resolves each root once to its effective absolute path and
  recovers only the journaled save folder (its path and volume and file
  identity, rechecked before each deletion and at verification), verifies a
  rolled-back run only (with or without its lock), finishes a teardown from its journaled save root and pair
  only (a deleted file that is back, or a fixture lock that disappeared, is an
  incident; a completed teardown is only verified), settles a rollback only
  with every published file verified absent together, tolerates cleanup an earlier attempt finished, and retires a
  finished run's reservation only after comparing its journaled inventory
  again (the verification bound to that inventory's digest).

Offline private-mode probes: with a private test reservation the disposable
game probes run under an isolated process name (`KBP_TEST_GAME_PROCESS_NAME`,
`KbpGameProbe...`), so no other lab's process check can mistake them for the
game; the probe name is only added - every guard, shared-target ones
included, still queries the real `Kingmaker` process.

Receipt updates are provisional until proven: a marker names the expected
and written identities before the swap, and an interrupted update is
completed only when the displaced bytes are the expected ones (otherwise
both are kept and the receipt and run are held; settlement never consumes
it). Baseline writers' digests are those of the bytes they serialized, and
the launcher keeps them. One shared decision (`Get-KbpComparisonHold`)
holds the protected-save comparison in the launcher and in recovery when a
current journal's progress is unavailable, invalid or its launch
undecidable; the save dispatch uses the admitted phase, local lock and
token and the admitted baseline bytes; the comparison, closure and
resolution helpers themselves take and enforce the expected baseline hash
and report the hash they wrote, and settlement is decided only over the
receipt bytes the recovery admitted or verified. A lock is reconciled only
for a Restored journal with its restoration proof (verified, with its
restoration time); an externally changed phase needs a fresh admission. The
launcher and recovery share one declared-obligation decision
(`Test-KbpDeclaredReceipt`). The launcher replays the registry
only as the declared obligation, checks ownership at the launch dispatch
and each value (the production `New-KbpValueRecorder`), and settles with
its pinned evidence root; the fixture checks ownership inside each
publication; a registry rollback checks it before each value. An
interrupted takeover's backup is removed only as this run's record whose
writer has exited; a fixture's fallback seals come only from the
transaction's own archive manifest with matching archive provenance. The launcher's
preflights, deployment and entry use the pinned installation, a borrowed
deployment or entry reading it from the same record read that verifies the
holder.

Not participating, with their data boundaries:

- `Install-Local.ps1` and `Restore-InstallLocal.ps1` install or roll back a
  release in the owner's own game at the owner's request (they are denied to
  automated agents): owner activity, not native-test automation.
- `compatibility\Copy-KbpSealedCompatibilityFixture.ps1` copies verified bytes
  from this lab's `runtime-backups` into this lab's sealed fixture folder
  (`examples`); it never writes the live installation or a save.
- `New-KbpRunAllowance.ps1` writes owner-authorized allowance records into this
  lab's private `approvals` folder only.
- `Confirm-KbpProtectedSaveReview.ps1` records the owner's acknowledgement of a
  protected-save violation in this lab's state; it changes no save.
- Read-only scripts (`Collect-KbpLiveBootstrapDiagnostics.ps1`, inspectors).

### Owner procedure for a kept reservation

A kept reservation means a run stopped after a shared change, lost its
reservation, or the record is unreadable. Every participating lab refuses
until it is resolved:

1. Read `%ProgramData%\KingmakerNativeTest\reservation.v1.json` (lab, runId,
   holderProcessId) and note its SHA-256 (`Get-FileHash -Algorithm SHA256`).
   If it names another lab, resolve it there.
2. Wait until no Kingmaker process and no process of that run is running.
3. For a run of this lab, use its recovery, which continues the journaled
   reservation and retires it itself once the run is verified:
   `Restore-Local.ps1 -RunId <run>` for a runtime run, or
   `New-KbpAutomationFixture.ps1 -Recover -RunId <run>` for a fixture run
   (it also finishes an interrupted teardown); clear recorded fixture drift
   only after inspecting the save folder. The procedure ends when the
   recovery reports success: the record is gone. Do not delete it afterwards.
4. A protected-save violation: review it and acknowledge it
   (`Confirm-KbpProtectedSaveReview.ps1 -RunId <run>`), restore the changed
   saves to the run's baseline (`protected-saves-before.json`), then run
   `Restore-Local.ps1 -RunId <run>`: it checks the exact acknowledgement and
   that the save folder matches the baseline again, records that resolution
   beside the first comparison (which is kept), and retires the reservation.
   If the owner keeps the changed saves instead, the run stays unsettled and
   step 5 applies.
5. Any other case - an ambiguous record (unreadable, or naming a run whose
   journal no longer exists), a run recorded before this lab took part, or a
   resolution the owner decides by hand - is retired only through
   `scripts\Clear-KbpNativeReservation.ps1 -RecordSha256 <sha256 from step 1>`,
   after the owner has resolved what it reserved. Under the reservation
   mutex it opens the record without any sharing, hashes the bytes read from
   that handle and deletes through the same handle, only while they have
   exactly that SHA-256 and the record is either unreadable (ambiguous) or
   this lab's own whose writer has conclusively exited (PID and start
   instant). A different record (a successor), a peer's record and a live
   writer's record are kept. Never delete the file by hand.

### Tests

Offline tests never use the machine-wide reservation. The test seam
`KBP_TEST_RESERVATION_ROOT` (never set by a production entrypoint) names a
private reservation folder inside this checkout's
`artifacts\runtime-harness-tests`; private mode is refused unless every
mutable target of the operation - including the journal's lock path and the
run's transaction and incident folders - lies in a harness test root, and a
run that restores a game registry key is refused in private mode. Tests set
it and restore it in `finally`. In private mode only, `KBP_TEST_LAB_ROOT` (a
harness test folder) stands in for the lab roots and the configured game
folder, and its own inert key under
`HKCU:\Software\KingmakerBuffPlannerHarnessTest` for the game registry key -
the launcher then always stops at its test boundary, right after reserving,
before any installation, save, display, registry or Steam access - and a test
can hold a public entrypoint at a named point
(`Invoke-KbpTestPause`: `pause-<name>.request` in the private folder).
`Test-RuntimeHarness.ps1`, `Test-DisplayModsRecovery.ps1` and
`Test-LoaderBaseline.ps1` run their transaction cases in such boundaries.

`scripts/Test-NativeReservation.ps1` is the focused gate: separate processes
run the actual entry, restoration, `Restore-Local.ps1`, fixture, launcher
admission and retirement-command scripts against disposable stand-ins
(arrival orders, simultaneous arrivals, strict parsing on admission, recovery
and release, run binding, loss during a blocked move and between rollback
deletions, backup verification, refusal versus kept reservations, the per-run
mutex, public recovery admission and its order, settlement and protected-save
resolution, teardown journaling and recovery, delayed teardown confirmation,
bootstrap lock replacement, and the launcher's reservation before its first
read and under a generated run ID). It runs
`Test-DisplayModsRecovery.ps1`, `Test-RuntimeHarness.ps1` and the
loader-baseline transaction cases with their output in the log, and observes
the machine-wide record before and after. A required case that cannot run
makes the gate incomplete (exit 2), never a pass.
