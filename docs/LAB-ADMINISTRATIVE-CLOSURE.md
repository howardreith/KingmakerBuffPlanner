# Administrative closure of `zhcn19-zh-auto-01`

**Status: reviewed and merged (PR #37). Not applied to the lab. The owner has acknowledged
nothing, and no closure record exists.**

## Why

The run failed on 2026-11-19 because the Windows display changed while it was
active. Its Mods folder was put back and verified under the run's lock
([record](LOCALIZATION.md#mods-recovery-for-zhcn19-zh-auto-01)). Finishing it
still needed one display check. Since then the run's deployment lock, its
receipts and its kept candidate copy have gone, and nobody recorded who removed
them. Ordinary restoration requires them, so it can never finish. Admission
therefore refuses every guarded run, deployment and local install.

## What a closure is

`ClosedUnverifiable` is the owner's statement that the original state can no
longer be verified and that they accept what stays unknown. It is one new file,
`runtime-state/administrative-closures/zhcn19-zh-auto-01.json`.

It is not a restoration, a passed test or an acceptance. The transaction keeps
its status and `restorationVerified=false`, and the display snapshot stays
unverified. Nothing is deleted, rebuilt or edited.

It is not a rule for missing locks. `$script:KbpClosableTransactions` in
`scripts/RuntimeHarness.Common.ps1` names this one run by the hashes and counts
reported in November. Any other unfinished run needs a reviewed code change.

## When it is possible

`scripts/Close-KbpUnverifiableTransaction.ps1 -RunId zhcn19-zh-auto-01` checks
all of this and writes nothing. Every line must hold.

| Subject | Requirement |
| --- | --- |
| Identity | Exact run, lab roots, recorded paths and phase, no symbolic links or junctions in the lab paths or among the surviving evidence |
| Surviving evidence | Transaction, both copies of the display snapshot, registry snapshot and save baseline are present and carry the recorded hashes. Both manifests are recomputed from their entries |
| Missing evidence | Listed as missing. If a receipt or the kept candidate reappears, it must be the recorded one, otherwise it is a conflict |
| Installation | The transaction's game folder is the one in `GamePath.props`, with no link in its path. If that cannot be established, nothing is closed |
| Layout | No original Mods backup waiting, no staged files, no test candidate in the live Mods folder |
| Live Mods | Every recorded file, no others. Only `Settings.xml`, `Settings.json` and `loaded_blueprints.txt` may differ, and only if written after 15:55 UTC on 19 November, the end of the minute in which the recovery put the folder back |
| Protected saves | All recorded saves byte-identical. Saves made after the run are allowed and counted |
| Game registry | Snapshot restored. Only the game's own window size and session counters may differ |
| Everything else, before the comparison, after it, and just before the record appears | No game, lock, fixture lock, foreign lease, pending save comparison, unreviewed save change, other unfinished run, other display or registry snapshot, or install rollback |

A protected save the player later overwrote blocks the closure. That is
deliberate: the tool cannot tell it from damage.

## Closing

Only the owner does this, after reading a preview:

```powershell
.\scripts\Close-KbpUnverifiableTransaction.ps1 -RunId zhcn19-zh-auto-01
.\scripts\Close-KbpUnverifiableTransaction.ps1 -RunId zhcn19-zh-auto-01 -Close `
    -PreviewSha256 <from that preview> -ReviewedBy <name> -Note <what was reviewed>
```

The digest covers what was seen, not only its summary. Besides the lists in the
preview it binds digests of the live Mods manifest (paths, sizes, times,
contents), the recorded and the newer saves (names, sizes, times, contents),
every value of the game's registry key, the display, each receipt, the kept
candidate, the installation and the harness commit. It does not depend on the
Windows language. A second change of an already reported kind therefore
needs a new preview. The preview prints these digests and no contents.

The run id must be typed at the keyboard; redirected input is refused. After
that everything is compared again, and the result must have the same digest.

The record is written beside its place and renamed there, so it is complete or
absent, and an existing record is never replaced. Repeating the command changes
nothing.

### Activity during the check

The comparison takes a while. Two things guard it:

- After the comparison, and once more between writing the unfinished record and
  renaming it, four things are asked in this order: the lab's history, which
  takes longest to search, a light signature, the identity, and last the locks,
  the lease and the game. Each also sees what happened during those before it.
- The signature is compared with the one from before the comparison: names, sizes and times of the
  live Mods, the saves, `runtime-state` and this run's own receipts, backups and
  staged files, the registry values, the display,
  and the other project's lease, state folder and running games
  (`Get-KbpForeignActivitySignature`). It shows most work that came and went.

If either finds something, the unfinished record is deleted and nothing is
closed.

This is not a lock. The closure takes no deployment lock, because the run's own
lock is lost and must not be replaced. Somebody can still start while the last
of these looks and the rename follow one another, or change a file behind the
signature without holding a lock. The comparison is then already finished, and
what they do is ordinary later activity. A game that started and ended
between two looks without changing any of the places above goes unnoticed.

## What admission does with it

`Assert-KbpNoUnresolvedTransaction` checks a closure record whenever one
exists, even if nothing is listed as unresolved any more. The record must be
complete, unaltered and acknowledged. The five evidence files must still have
the hashes it names, and everything under Identity, Installation and Layout
above must still hold. Otherwise nothing starts.

Paths, names and digests are compared by their characters. The operators of
Windows PowerShell would take a name with an invisible character for the same
one. Files marked hidden count like any other, and a folder under
`runtime-state` that cannot be read refuses.

| After the closure | Admission |
| --- | --- |
| The transaction folder, or any of the five evidence files, is removed, moved, changed or marked as restored | Refuses |
| Only the record is left | Refuses |
| A record names a run that is not closable | Refuses |
| `GamePath.props`, or the target of a deployment, install or rollback, is another installation | Refuses. The closure says nothing about that one. A rollback whose record names any other `Mods` folder than its target's is refused as well |
| `Mods.staged` reappears empty, changed, from another run or as a file | Refuses |
| `Mods.staged` reappears exactly as recorded | Accepts. This reads the whole candidate each time; while it is absent nothing is read |
| Mods settings, newer saves, registry counters or the display change | Accepts. That is ordinary play; the digests record what was seen on that day |

Only then are two entries skipped: this run's transaction and its own pending
display snapshot. All other checks run as before.

If somebody deletes both the record and the whole transaction folder, nothing
is left to notice. The lab then looks like one that never had the run, as it
would have before closures existed.

## Order of the next steps

Each step needs the one before it. The first three are done; the closure itself
is not authorized.

1. Independent review of pull request 37.
2. The owner's separate authorization to merge it.
3. The accepted harness is taken into the branch of pull request 36.
4. A new read-only preview that is eligible.
5. The owner's separate, explicit approval of the live disposition.
6. The reviewed closure alone, through the script above.
7. Checking that admission really accepts it.
8. The three launcher layers that were skipped because of this run.
9. The remaining guarded runtime checks.

## Example record

Illustrative. No such record exists, and nobody acknowledged this one.

```json
{
  "schemaVersion": 1,
  "kind": "kbp-administrative-closure",
  "disposition": "ClosedUnverifiable",
  "runId": "EXAMPLE-FIXTURE-RUN",
  "statement": "The recorded original state of this run can no longer be verified. ...",
  "testPassed": false,
  "restorationVerified": false,
  "physicalDisplayVerified": false,
  "transactionStatus": "ModsRestoredPendingDisplay",
  "evidence": {
    "transaction.json": "<sha256>",
    "display-physical.json": "<sha256>",
    "display-physical.original.json": "<sha256>",
    "display-registry.json": "<sha256>",
    "protected-saves-before.json": "<sha256>"
  },
  "missingEvidence": ["runtime-state\\deployment.lock (the run's own lock)", "..."],
  "differences": ["mods: ExampleMod\\Settings.xml rewritten with the same content after the recovery", "..."],
  "comparisons": { "mods": "...", "saves": "...", "registry": "...", "display": "..." },
  "observed": {
    "harnessCommit": "<commit>",
    "gameInstallation": "<sha256>",
    "liveMods": "<sha256>",
    "protectedSaves": "<sha256>",
    "newerSaves": "<sha256>",
    "registry": "<sha256>",
    "display": "<sha256>",
    "run-completion.json": "missing",
    "protected-saves.json": "missing",
    "mods-recovery.json": "missing",
    "keptCandidate": "missing"
  },
  "previewSha256": "<sha256>",
  "harnessCommit": "<commit>",
  "closedAtUtc": "<time>",
  "acknowledgement": {
    "runId": "EXAMPLE-FIXTURE-RUN",
    "statement": "The recorded original state of this run can no longer be verified. ...",
    "reviewedBy": "EXAMPLE, NOT A PERSON",
    "note": "EXAMPLE, NOT AN ACKNOWLEDGEMENT",
    "acknowledgedAtUtc": "<time>"
  },
  "contentSha256": "<sha256 of all other fields>"
}
```

## Read-only preview of the lab, 2026-12-29, on DATA

Made with the earlier harness `936c934`. It cannot be used for a closure: the
digest has changed its meaning since. With the corrected harness only the
identity and installation part was read from the lab, and it holds.

The run was not eligible at that moment for two temporary reasons: Kingmaker
was running and the other project held its lease. Nothing else blocked. An
inventory of `runtime-state`, `runtime-staging` and `runtime-backups` was
identical before and after.

- Verified: identity and phase, both display snapshots, both manifests (1,134
  and 1,116 entries), registry snapshot and save baseline.
- Missing: the lock, three receipts and the kept candidate.
- Live Mods: 1,134 entries. 13 settings or `loaded_blueprints.txt` files were
  written on 2026-11-26; one changed content.
- Saves: 95 of 95 byte-identical, none newer.
- Registry: the two session counters differ.
- Display: 1920x1200 now, 1920x1080 in the snapshot.

## What stays unknown

- What the display was after the run, and who removed the lock, receipts and
  backups, and why. The person who can explain it should do so before closing.
- The lost receipts cannot be re-read. Only their hashes are left: that of
  `run-completion.json` in the transaction and in this repository, that of
  `mods-recovery.json` in this repository, that of `protected-saves.json` in the
  transaction.
- The content digest detects damage and careless edits. It is no signature:
  someone who can write to the lab could forge a record, as they could a lock.

## Tests

`scripts/Test-AdministrativeClosure.ps1` builds a run in a disposable folder
with the production recovery code, removes what the lab lost, and exercises
closing, admission and a complete following transaction. It never uses the lab.
The refusal cases check that the fixture stays byte-identical, or, where the
test itself changes the fixture during the closing, that no record is left. Those
tests start other activity at four moments: the first look at the display, the
last comparison, the look after it, and the look just before the record, and
once more during the last search of the history. Each must have happened, and
must be refused for its own reason.
