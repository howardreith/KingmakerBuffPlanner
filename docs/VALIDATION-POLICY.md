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
   registry and WORKING restoration after waits, and fixture publication,
   deletion and rollback. A lost, replaced or unreadable record stops it there,
   keeps the first incident (`reservation-incident.json`) beside the run, and
   leaves the new record alone.
4. It retires the reservation last - after its lock and mutex - and only after
   its own verification: the run Restored and verified, no lock or owned path
   of the run left, and every obligation the launcher journaled
   (`obligations` in `transaction.json`: protected-save comparison made with
   no blocking change, game registry restored, physical display verified,
   Heroism preparation settled) with run-bound, typed evidence. Retirement is
   non-interactive, verified, and journaled (`reservationReleasedAtUtc`). A
   refusal before any shared change releases it; anything unresolved keeps it.
5. Recovery continues only journal-bound reservations: Restore-Local for a
   runtime run (including a run whose retirement was interrupted after the
   Restored write: it reconciles the run's own lock, then retires), and
   `New-KbpAutomationFixture.ps1 -Recover` for a fixture run (its journal
   records the reservation and the protected-save inventory). A missing record
   for a journaled, unreleased reservation is ambiguous and refuses.

### Participating tools

- `Invoke-KingmakerRuntimeTest.ps1` (single process): reserves first; takes
  every restoration baseline (protected saves, display, registry) under the
  reservation before deployment changes anything, and journals them (and the
  Heroism backup) as obligations once the transaction exists; the in-process
  `Deploy-Local.ps1` and `Restore-Local.ps1` borrow the reservation
  (`-ReservationToken`); it retires it after its final process observation and
  before the completion record, which carries a retained or failed outcome.
- `Deploy-Local.ps1` standalone (and `compatibility\Enter-KingmakerCompatibilityProfile.ps1`):
  validates a forwarded reservation first, or reserves first; the entry
  journals the token and holds the per-run restore mutex while it runs; the
  reservation stays with the active transaction and is retired if the
  deployment was refused or rolled back verified with nothing of it left.
- `Restore-Local.ps1` (and `compatibility\Restore-KingmakerCompatibilityProfile.ps1`,
  display recovery): after confirmation, admits recovery first (valid journal
  and phase, including the display-recovery phases; a verified Restored
  journal; well-formed token; run-bound sidecars; bounded per-run
  destinations), then takes the per-run mutex, decides on the save comparison
  from the sidecars as they are, and acts. Without its own lock a run only
  records an unverifiable comparison. It releases the mutex, then retires the
  reservation when the run is settled.
- `New-KbpAutomationFixture.ps1` (single process): bootstrap and teardown
  reserve first; teardown rereads the manifest and revalidates both files
  under its lock; bootstrap enumerates the save folder again before reporting
  success (a change, removal or addition is journaled drift that keeps both
  guards), removes only the lock it took, and checks ownership afresh before
  any rollback. `-Recover` continues the journaled reservation, tolerates
  cleanup an earlier attempt finished, verifies the journaled inventory, and
  retires the reservation of a finished run.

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
   holderProcessId). If it names another lab, resolve it there.
2. Wait until no Kingmaker process and no process of that run is running.
3. For a run of this lab, use its recovery, which continues the journaled
   reservation and retires it itself once the run is verified:
   `Restore-Local.ps1 -RunId <run>` for a runtime run, or
   `New-KbpAutomationFixture.ps1 -Recover -RunId <run>` for a fixture run;
   review any protected-save violation first (`Confirm-KbpProtectedSaveReview.ps1`)
   or clear recorded fixture drift after inspecting the save folder. The
   procedure ends when the recovery reports success: the record is gone. Do
   not delete it afterwards.
4. Only for a genuinely ambiguous record (unreadable, or naming a run whose
   journal no longer exists) may the owner clear it by hand, and only after
   checking - while no lab runs - that the file still has exactly the bytes
   (SHA-256) inspected in step 1; a different record belongs to a successor
   and is left alone.

### Tests

Offline tests never use the machine-wide reservation. The test seam
`KBP_TEST_RESERVATION_ROOT` (never set by a production entrypoint) names a
private reservation folder inside this checkout's
`artifacts\runtime-harness-tests`; private mode is refused unless every
mutable target of the operation - including the journal's lock path - lies in
a harness test root, and a run that restores a game registry key is refused
in private mode. Tests set it and restore it in `finally`.
`Test-RuntimeHarness.ps1`, `Test-DisplayModsRecovery.ps1` and
`Test-LoaderBaseline.ps1` run their transaction cases in such boundaries.

`scripts/Test-NativeReservation.ps1` is the focused gate: separate processes
run the actual entry, restoration, `Restore-Local.ps1` and fixture scripts
against disposable stand-ins (arrival orders, simultaneous arrivals, parsing,
run binding, loss during a blocked move, backup verification, refusal versus
kept reservations, the per-run mutex, public recovery admission, the fixture
script, and the launcher's and deployment's order). It runs
`Test-DisplayModsRecovery.ps1`, `Test-RuntimeHarness.ps1` and the
loader-baseline transaction cases with their output in the log, and observes
the machine-wide record before and after. A required case that cannot run
makes the gate incomplete (exit 2), never a pass.
