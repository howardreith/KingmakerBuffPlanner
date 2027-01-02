# Saved plans kept across updates

Local development checkpoint, 2026-12-31. Branch
`codex/kingmaker-buff-planner-profile-safety` from `origin/main` `eedd0ee`
(0.6.26, version unchanged). Reproductions `34464a7`, product change in the
commit "fix: keep saved plans outside the replaceable mod folder". Merge,
version, release, Nexus upload and the [advisory](UPGRADE-ADVISORY-DRAFT.md)
are the owner's decisions; none has been done.

## Report

A campaign with 45 Long castings under 0.6.25 opened empty under 0.6.26. The
log said `load=Absent` and `legacyImport=LegacyAbsent`.

## Established

- 0.6.26 looked at the right campaign key and found neither a casting plan, nor
  a usable backup of it, nor a classic plan. `Absent` is not an unreadable
  file, an empty saved plan or castings hidden by the party filter; those give
  other states.
- The code that names, reads and writes plan files is byte-identical in 0.6.25,
  0.6.26 and `eedd0ee`. The update did not change a name, key or format.
- All plans lived in the mod folder. The release ZIPs contain no `UserSettings`.
- In the pinned Unity Mod Manager source, Install and Update unpack over the
  folder; Uninstall deletes the folder; Revert does both, so it deletes too.

## Not established

Who or what removed the file. Replacing the folder, Uninstall and Revert all
fit the log, and so would other causes. No personal folder was examined.

## Defects reproduced before the change

Three tests failed on the unchanged production code (0 PASS, 3 FAIL):

- a plans folder that could not be read was treated as a new campaign;
- a classic plan with only its backups left was treated as no plan;
- a plan file changed on disk was overwritten by the open session.

Losing the plans with the mod folder needed no defect in the code: they were in
the folder that was deleted.

## What changed

See "Saved plans" in [ARCHITECTURE.md](ARCHITECTURE.md) and the player steps in
[Installation and Use](INSTALLATION-AND-USE.md).

## Independent review

A read-only Codex review of `eedd0ee..6ee0e0f` found three blockers and nine
important defects. Twelve tests (`profile-review-*`) failed on that code (0
PASS, 12 FAIL) and pass now:

- a locked plan could be replaced by its older backup;
- two running games could both save over the same plan;
- failed saves, and a damaged backup, used up the good backups;
- Classic saves did not notice another writer;
- a confirmed question could replace a newer plan than it named;
- a locked old plan was forgotten once the mod folder was replaced;
- a rejected old plan could return after the stored one was lost;
- unsaved work could be saved over a plan that waits for the player;
- an interrupted upgrade left out the backups;
- a choice that could not be recorded was reported as done;
- a log line could contain a personal path.

A second review, of these fixes (`6ee0e0f..0682a71`), confirmed the sequences
above and found three rarer blockers and six important defects around a crash or
a second running game during a replacement, an upgrade stopped before the mod
folder was replaced, and backups that stay locked. Seven more tests failed on
that code and pass now.

A third review, of `0682a71..b4991b5`, found no blocker. It named four important
and two minor defects, all in narrower windows of the same operations or in
Classic saving. They are fixed, and the tests were extended to cover them. The
last corrections were tested but not reviewed again.

An interrupted replacement is now finished or undone at the next start. Two
minor points stay as they are: the test launcher compares names, sizes and times
of the player's plan folder (never contents) to prove that a run left it alone,
and two guarded lab scenarios log the ID of their disposable campaign.

## Evidence and its limits

- Fixtures were written by the released 0.0.19, 0.6.25 and 0.6.26 DLLs. 0.6.25
  and 0.6.26 wrote identical bytes, which are stored once.
- Manual overlay, manager update, uninstall and reinstall, revert and
  delete-and-replace are **simulated on disk** from the published manager
  source. The manager application was not run.
- The capital round trip uses a **simulated roster**. It was not a visit to the
  capital in the game.
- The review tests build the state a crash would leave. The game process itself
  was not killed in the middle of a write.
- The owner tested 0.6.27-alpha.1 (`2fa36af`, the same code) by hand in the game
  on 2027-01-01 and reported that all six steps passed: update, compare, capital
  visit with an edit, full party and restart, and replacing the whole mod folder.
  The steps are in the alpha's release notes. No logs or files were collected.
- No guarded native run: launches are refused until the owner closes the
  transaction `zhcn19-zh-auto-01`. The launcher self-test and the full release
  gate also wait for it.

## Limits for players

- A plan whose only copy was deleted before the first start of the new version
  cannot be restored.
- A plan that was stored and then lost is noticed only while the planner's own
  notes, its recovery copies or traces of an earlier conversion still exist.
- An older version does not see the new folder.
- The language choice belongs to Unity Mod Manager, stays in the mod folder and
  is lost when the folder is replaced.

## Rejected theories

- A changed file name, campaign key or schema in 0.6.26: the code is identical.
- The party filter of 0.6.26: it reports a loaded plan with hidden castings.

## Checks

Recorded for the frozen candidate in pull request 40, and for the release in its
release record.
