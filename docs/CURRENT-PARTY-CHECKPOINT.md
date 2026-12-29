# Castings for the current party

Local development checkpoint, 2026-12-28, first review corrected 2026-12-29. Branch
`codex/kingmaker-buff-planner-current-party` from `origin/main` `788ced0`
(0.6.25, version unchanged). Product `57ca702` (current party), `a1dd17b`
(forgotten known spells) and `07d84ae` (review corrections). Merge, version, tag and release are separate tasks.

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

## Evidence (all offline, on DATA)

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

Admission refuses every guarded run while it is `ModsRestoredPendingDisplay`.
A 1920x1080 desktop alone would not complete it. In the order the recovery
procedure checks:

| Requirement | Today |
| --- | --- |
| Deployment lock owned by the run | **First mismatch: `runtime-state/deployment.lock` is absent** |
| Run evidence (`run-completion.json`, `protected-saves.json`) | Absent. The lab's `runtime-evidence` folder no longer exists |
| Protected saves | Match: 95 of 95 files, none new, removed or changed |
| Game registry | 4 values differ: two screen resolution values, two Unity session counters |
| Display | 1920x1200, recorded 1920x1080, one monitor |
| Original Mods manifest | 1134 files then and now. 13 differ, all per-mod settings or `loaded_blueprints.txt` |
| Retained candidate (`runtime-backups/zhcn19-zh-auto-01`) | Absent. `runtime-backups` is empty |

The folder times suggest the lock went on 2026-11-19 and the backups on
2026-12-16. Who removed them is not recorded. The registry and Mods differences
fit ordinary play. Nothing was changed, restored or deleted, and the recovery
command was not run.

The owner has to decide how this transaction is closed. No existing guarded
command can close it without its lock and receipts.

## Not verified in the game

NOT RUN. Nothing was launched, staged or installed. Still to see:

1. A real party transition: full party, one character, full party again, with
   the hidden count, graph and HUD tooltips at each step.
2. The hidden-count button and complete-plan list: text fit, pinned headings,
   scrolling, close and focus return from the first and a later routine, with
   mouse and controller, in both languages, at 1920x1200 and a smaller size.
3. A successful quick run with some castings hidden: measured spending and the
   game log. The locked scenario only proves that nothing is submitted.
4. `live-workspace-removal`, whose expected result changed.
5. The Clear button refusing on screen after a party change.

Existing scenarios do not change the party. Items 1 and 3 need a new guarded
step on `KBP_AUTOMATION_WORKING`, or the owner's own check.

## Rejected approaches

- Per-party profiles, an area check or a setting: the mission rules them out.
- Filtering inside `ExplicitCastingCompiler`: its raw absent-unit and strict
  omission results stay as diagnostics.

## Next action

Owner review of the draft pull request, and an owner decision on closing
`zhcn19-zh-auto-01`. Then the game checks above.
