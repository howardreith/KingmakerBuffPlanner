# Castings for the current party

Local development checkpoint, 2026-12-28, both reviews corrected 2026-12-29. Branch
`codex/kingmaker-buff-planner-current-party` from `origin/main` `788ced0`
(0.6.25, version unchanged). Product `57ca702` (current party), `a1dd17b`
(forgotten known spells), `07d84ae` (first review) and `340440a` (second
review). `e64d234` adds a runtime scenario and changes no player behaviour.
Merge, version, tag and release are separate tasks.

## Player report

With one character alone in the capital, the planner showed the whole
party's plan and a red "Needs a caster" for castings whose casters were away.

## Cause

A casting with no caster and a casting whose caster had left were drawn the
same way. Every count, forecast, run check and duplicate check read the
complete saved plan.

## What changed (`57ca702`)

- `Planning/CurrentPartyPlanView.cs` is the one filter. It compares each
  casting's caster, direct target and chosen centre with the unit IDs of the
  fresh party snapshot. It runs before forecasting and admission. Resources,
  health, range and known spells never hide a casting.
- The saved document stays the authority for edits, persistence and Undo. The
  filtered copy is never saved. Moves and removals go to the saved plan by ID.
- An empty snapshot, or one taken while loading, hides nothing and refuses
  the run (`party-membership-unavailable`). A routine with only hidden
  castings refuses with `no-castings-for-party` and submits nothing.
- The graph, header, tabs, badges, inspector, Resources, HUD tooltips and
  controller menu count the current party. The HUD tooltip is re-read on
  hover from unit IDs only, without discovery.
- "N hidden (outside party)" opens a read-only list of the whole plan in the
  Resources dialog. Clear plan names the hidden castings and its question
  expires if the party changes.
- Spellbook reconciliation leaves hidden castings until they return.

## Policy change (`a1dd17b`)

A confirmed forgotten spell of a spontaneous caster no longer deletes its
castings. They stay, blocked with "the caster no longer knows this spell".
`spellbook-removal-known-spell-forgotten` failed on `57ca702` (the casting was
removed) and passes on `a1dd17b`. Un-preparing the last prepared copy still
removes its in-scope castings with the archive, notice and Undo.

The guarded removal scenario and the launcher's own re-check now require
every casting to be kept.

## First review of PR #36 (`07d84ae`)

| Finding on `8a1e8ee` | Now |
| --- | --- |
| Every idle HUD frame read the party and filtered the plan three times | Per frame, only button state and a reference comparison. Text is written on pointer entry and when the plan, campaign, language, run state or a result changes, with one count-only pass (`HudTooltips.cs`, `CurrentPartyCounts`) |
| Clear plan compared the question with the same cached snapshot | The press reads live member and pet IDs. A difference or a failed read edits nothing, refreshes the screen and needs a new question |
| The complete-plan list said "saved" and hid a failed save | Neutral wording. The list shows the save problem and its recovery, and a successful retry clears it |
| The open controller menu kept its first counts | Recounted after every run attempt and whenever the plan changed, never while drawing a row |
| The selected buff could be one the list no longer offers | Checked before each draw, repair entries included; else the first listed buff, or none |
| Column headings scrolled away; the frame check counted resource pools | Headings pinned above the list; the list has its own check of rows, headings and layer. Resources checks unchanged |
| A missing metamagic version read as a forgotten spell | Own wording. The casting stays and needs an explicit repair |
| Removal evidence accepted any text containing the reason | Both readers require `Blocked:spell-no-longer-known:<caster>` at the press's own gate and in later compiles of Long and Important |

Idle HUD work over 300 frames after warm-up (45 castings; counted, not timed):

| Party | Reviewed call pattern: reads / views / renumbered copies | Now |
| --- | --- | --- |
| Full | 900 / 900 / 0 | 0 / 0 / 0 |
| One bard | 900 / 900 / 900 | 0 / 0 / 0 |

The "reviewed" row replays that revision's three calls per frame on the same
fixture. The "now" row drives the HUD's extracted refresh class. A source
check ties the controller's frame path to it, because Unity objects cannot run
offline.

## Second review of PR #36 (`340440a`)

| Finding on `cd78dae` | Now |
| --- | --- |
| Clear plan read the party afresh for its question, but Cancel left the older graph on screen. The next click followed the new party | `WorkspaceDisplaySnapshot` owns what is drawn. A fresh party is drawn before the dialog covers the graph and again when the dialog ends. Every click is decided by the drawn snapshot |
| If discovery failed, Clear plan's own recovery read it again and threw | The last picture stays for reading. No question opens, no edit goes through, the notice says why, and the next successful read asks anew. Undo, save recovery and closing still work |
| Removing the last repair entry after a refused run left the deleted buff selected | The selection settles after problem navigation ends, in the same draw |
| A failed save in the complete-plan list said to close "Resources" | "Close this window to ...", in both languages |
| The HUD tooltip kept the old casting mode until hover | The mode is part of the compared state |

## Evidence for the second review (offline, on DATA)

| Check | Result |
| --- | --- |
| New regressions on `cd78dae` | Failed as reported: Cancel, Escape and an expired question left line #12 undrawn; "Discovery has not produced a party model yet."; the deleted buff still selected; "Close Resources to Retry save."; "instant mode" kept. A refused confirmation already redrew and passed |
| Complete offline suite at `e64d234` | 962 passed, 0 failed |
| `Test-Development.ps1` at `e64d234` | 260 passed, 0 failed. Per prefix: `current-party-` 40, `clear-` 17, `autosave-` 4, `controller-` 52, `hud-` 7, `catalog-` 11, `blocked-navigation-` 20, `localization-` 14, `persistence-` 1, `spellbook-` 30, `settings-page-` 1, `footer-` 12, `planner-escape-` 1, `casting-workspace-` 12, `workspace-` 8, `native-ui` 13, `native-hud` 3, `policy-` 2, `player-facing` 2, `acknowledge-` 1, `failed-flush` 1, `physical-` 8. `catalogue-` and `problem-navigation-` match no test; `catalog-` and `blocked-navigation-` are the registered names |
| Source and package validation | 47/0, 13/0 |
| Localization catalogs | 1128 keys in each language, no errors |
| Runtime harness, display recovery, launcher arguments | 38/0, 16/0, 40/0 |
| Launcher meta-test, scratch copy | Partial. The checks it reached passed at `e64d234`, including 14 launcher refusals and one accepted and 16 refused `live-workspace-party` records. Three layers that start the launcher were skipped because of the lab transaction: `-File -WhatIf`, the refused `-File` run and the selection-only probe `-WhatIf`. Its closing "PASS=13" line does not account for them |
| `Test-DevelopmentSelector.ps1` | Still fails: its copied fixture lacks `Assert-KbpLocalBuildConfiguration`. Same script as on main |

Clean build at `e64d234`: DLL
`fe3d3464030475ee4e9eb86805638c39483c02a79b28384cd15e88cd99663eef`, MVID
`3440c500-626f-40ea-979f-86b92cdfac65`, package
`0410158d08351620859be45af46f510eb0a93e30ed6a167d983e3ecc78ef5d6f`.

Cancel, Escape and Back share one method. The offline test drives the session,
the snapshot and the input gate; a source check ties the screen to them,
because Unity objects cannot run offline.

## Evidence for the first review (offline, on DATA)

| Check | Result |
| --- | --- |
| Capital example on `788ced0` | FAIL as reported: 45 in the tab, 5 of 45, lines #12 and #13, a "Needs a caster" row, click asks which casting |
| New review regressions against `8a1e8ee` | 6 failed as the review predicted: controller counts, two selection cases, metamagic wording, removal evidence, "saved" wording. The HUD, Clear, save-warning and frame-check regressions use new code and cannot run there |
| Complete offline suite, same sources as `07d84ae` | 952 passed, 0 failed |
| `Test-Development.ps1` at `07d84ae` | 204 passed, 0 failed. Prefixes: `current-party-`, `spellbook-`, `clear-`, `autosave-`, `controller-`, `hud-`, `native-hud`, `native-ui`, `casting-workspace-`, `workspace-`, `policy-`, `localization-`, `player-facing`, `acknowledge-`, `failed-flush`, `physical-`. `everyday-` was also given and matches no test |
| Source and package validation | 47/0, 13/0 |
| Localization catalogs | 1126 keys in each language, no errors |
| Display recovery self-test | 16/0 |
| Launcher meta-test, scratch copy | Outcome checks pass at `07d84ae`, with four new tampered-evidence cases (false Ready, wrong caster, not omitted at the gate, Important not blocked). The three layers that start the launcher were not run (lab transaction), so the script's own "13 passed" line overstates it |

Clean build at `07d84ae`: DLL
`9a3fe2550cbaf907a9debf43943bab3c15a88200d295817a789a8d9a539eb9f0`, MVID
`ad60de9a-5015-47e9-8a35-819ab87a86ae`, package
`1d2e009ea0bb556eb5954081742675f6b337e524f18baa97d213d22dd49f2e86`.

`Test-DevelopmentSelector.ps1` still fails because its copied fixture lacks
`Assert-KbpLocalBuildConfiguration`. This branch changes neither the test nor
`Build.ps1`. It is a separate baseline issue.

## Lab transaction `zhcn19-zh-auto-01`, read-only comparison 2026-12-29

Admission refuses every guarded run while it is `ModsRestoredPendingDisplay`,
and it can no longer be completed: its deployment lock, receipts and retained
candidate are gone. Who removed them is not recorded. Draft PR #37 proposes a
reviewed administrative closure and holds the full comparison
(`docs/LAB-ADMINISTRATIVE-CLOSURE.md` on that branch). Nothing was closed,
restored or deleted.

## Not verified in the game

NOT RUN. Nothing was launched, staged or installed. Once guarded runs are
admitted again:

| To see | Prepared | Still by hand |
| --- | --- | --- |
| 1. Party shrinks and forms again | `live-workspace-party` | A real visit to the capital |
| 2. A successful cast with hidden castings: measured spending and log | Offline only (`current-party-run-casts-only-here-*`). The guarded casting runs accept fixed recipes with an owner allowance, and none has hidden castings | Full party, note slots, leave one caster behind, run Long. Only the present castings' slots drop, the log names no absent caster, and the hidden count stays |
| 3. The complete-plan list | `live-workspace-party` opens it, checks its four rows and closes it with Escape | Mouse and controller, both languages, 1920x1200 and 1280x720: text fit, pinned headings, scrolling a long plan, focus return |
| 4. Clear plan after a party change | `live-workspace-party` cancels it twice, each asked in the frame of the change | Escape, Back and a refused confirmation on screen. Failed discovery stays offline only: the game offers no safe way to cause it |
| 5. `live-workspace-removal` | Exists; its expected result changed in this PR | |

`live-workspace-party` runs on `KBP_AUTOMATION_WORKING` only, without input,
casts or saves, and leaves the save folder unchanged. **Its party change is a
stand-in**, not a capital visit: the game's own `DetachPartyMember`,
`AttachPartyMember` and `InvalidateCharacterLists`, in memory. It needs two
characters who know the same free spellbook buff, which the fixture's bard and
sorcerer do. Its rules are tested offline in C# and in the launcher; the
sequence itself has never run.

```powershell
.\scripts\Invoke-KingmakerRuntimeTest.ps1 -Scenario live-workspace-party -TimeoutSeconds 600 -WhatIf
```

## Rejected approaches

- Per-party profiles, an area check or a setting: the mission rules them out.
- Filtering inside `ExplicitCastingCompiler`: its raw absent-unit and strict
  omission results stay as diagnostics.

## Next action

Owner review of draft PRs #36 and #37. Then a separate owner decision on
closing `zhcn19-zh-auto-01`, and the game checks above.
