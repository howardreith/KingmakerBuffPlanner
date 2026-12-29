# Administrative closure of `zhcn19-zh-auto-01`

**Status: for review. Not applied to the lab. The owner has acknowledged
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
| Identity | Exact run, lab roots, recorded paths and phase, no links in the lab paths |
| Surviving evidence | Transaction, both copies of the display snapshot, registry snapshot and save baseline are present and carry the recorded hashes. Both manifests are recomputed from their entries |
| Missing evidence | Listed as missing. If a receipt or the kept candidate reappears, it must be the recorded one, otherwise it is a conflict |
| Layout | No original Mods backup waiting, no staged files, no test candidate in the live Mods folder |
| Live Mods | Every recorded file, no others. Only `Settings.xml`, `Settings.json` and `loaded_blueprints.txt` may differ, and only if written after the recovery |
| Protected saves | All recorded saves byte-identical. Saves made after the run are allowed and counted |
| Game registry | Snapshot restored. Only the game's own window size and session counters may differ |
| Everything else | No game, lock, fixture lock, foreign lease, pending save comparison, unreviewed save change, other unfinished run, other display or registry snapshot, or install rollback |

A protected save the player later overwrote blocks the closure. That is
deliberate: the tool cannot tell it from damage.

## Closing

Only the owner does this, after reading a preview:

```powershell
.\scripts\Close-KbpUnverifiableTransaction.ps1 -RunId zhcn19-zh-auto-01
.\scripts\Close-KbpUnverifiableTransaction.ps1 -RunId zhcn19-zh-auto-01 -Close `
    -PreviewSha256 <from that preview> -ReviewedBy <name> -Note <what was reviewed>
```

The digest ties the closure to the state in the preview. The run id must be
typed at the keyboard; redirected input is refused. Everything is checked again
after that. The record is written beside its place and renamed there, so it is
complete or absent, and an existing record is never replaced. Repeating the
command changes nothing.

## What admission does with it

`Assert-KbpNoUnresolvedTransaction` skips two entries, this run's transaction
and this run's own pending display snapshot, and only while the record is
complete, unaltered, acknowledged, bound to this run and lab root, and the five
evidence files still have the hashes it names. Any later change to them blocks
again. All other checks run as before, in the same order.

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
- The lost receipts cannot be re-read. Their hashes match the November record,
  but only through copies kept in the transaction and in this repository.
- The content digest detects damage and careless edits. It is no signature:
  someone who can write to the lab could forge a record, as they could a lock.

## Tests

`scripts/Test-AdministrativeClosure.ps1` builds a run in a disposable folder
with the production recovery code, removes what the lab lost, and exercises
closing, admission and a complete following transaction. It never uses the lab.
Every refusal is checked to leave the fixture byte-identical.
