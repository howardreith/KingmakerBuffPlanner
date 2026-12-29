# Castings for the current party

Local development checkpoint, 2026-12-28. Branch
`codex/kingmaker-buff-planner-current-party` from `origin/main` `788ced0`
(0.6.25, version unchanged). Product `57ca702` (current party) and `a1dd17b`
(forgotten known spells). Merge, version, tag and release are separate tasks.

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

## Evidence (all offline, on DATA)

| Check | Result |
| --- | --- |
| Capital example on `788ced0` | FAIL as reported: 45 in the tab, 5 of 45, lines #12 and #13, a "Needs a caster" row, click asks which casting |
| Complete offline suite at `a1dd17b` | 941 passed, 0 failed |
| Focused prefixes through `Test-Development.ps1` | 201 passed, 0 failed, every mission prefix matched |
| Source validation, package validation, guarded push self-test | 47/0, 13/0, 6/0 |
| Launcher meta-test, scratch copy | Outcome layers pass. The three layers that start the launcher were not run (lab lock) |

Clean build at `a1dd17b`: DLL
`599679bafa9058df0332db2461cb73a532f5304c0598c27acba16551c587106c`, MVID
`3531eb8c-999e-48c7-be6a-f9cb5717302a`, package
`f145b5a465a5bf882c8276b229532c9fc899f4db28230da134e9e75325454920`.

`Test-DevelopmentSelector.ps1` fails here because its copied fixture lacks
`Assert-KbpLocalBuildConfiguration`. This branch changes neither the test nor
`Build.ps1`.

## Not verified in the game

NOT RUN. The launcher refuses every guarded run while
`zhcn19-zh-auto-01` is `ModsRestoredPendingDisplay`. That needs the original
single 1920x1080 desktop; the session measured 1920x1200. Nothing was
launched, staged or installed.

Still to see in the game:

1. A party transition: the hidden count, the graph and the HUD tooltips
   before and after someone leaves and returns.
2. The hidden-count button beside the routine tabs, and the list's text fit,
   scrolling, Escape and focus return, with mouse and controller, in English
   and Simplified Chinese, at 1920x1200 and a smaller size.
3. A quick run with some castings hidden: spending and the game log.
4. `live-workspace-removal`, whose expected result changed.

Existing scenarios do not change the party. Items 1 and 3 need a new guarded
step on `KBP_AUTOMATION_WORKING`, or the owner's own check.

## Rejected approaches

- Per-party profiles, an area check or a setting: the mission rules them out.
- Filtering inside `ExplicitCastingCompiler`: its raw absent-unit and strict
  omission results stay as diagnostics.

## Next action

Owner review of the draft pull request. Then recover `zhcn19-zh-auto-01` at
1920x1080 as described in [LOCALIZATION.md](LOCALIZATION.md), and run the
checks above.
