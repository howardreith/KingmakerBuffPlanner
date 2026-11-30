# Acid Maw casting target repair

Local development checkpoint, 2026-11-29. Branch
`codex/kingmaker-buff-planner-acid-maw`, based on local `origin/main`
`29e6d14e7fa229be76dd2a94283f28bc4f9351ab`. The separate starting checkout
stayed on `3379d15c986169a525e8d3ab16ca17cd65fa1740`. Initial product and
fixtures `7081624d28f36a89ef50557ef123f23f639cb4bb`, reviewed product
`5e7806f25329fb52a8a90fcd64adea3980cca17a`. Version 0.6.22.

## Casting and plan identity

Native discovery already included Acid Maw. The targeting option used the
companion as the cast target and as the buff recipient. In Kingmaker 2.1.7b,
`ContextActionsOnPet.RunAction` enters the native target's
`Descriptor.Pet` scope, and Acid Maw's Personal anchor admits the owner.
The checked-in catalogue and the local 2.1.7b blueprint dump agree on the
ability and its Pet effect. Call of the Wild marks the spell unshareable
and adds an animal-target exclusion.
[Native catalogue](../planning/NATIVE-BUFF-CATALOG.json) ·
[Call of the Wild targeting source](https://github.com/Holic75/KingmakerRebalance/blob/1332fb0db844b7863f484ca978bea2349fe49769/CallOfTheWild/Features/SharedSpells.cs)

Both planners keep the authored companion as the sole expected and observed
recipient. They route the native submission to the owner and reserve one
ordinary spell-slot charge. The route requires a native Personal owner
anchor with the verified direct pet-buff action and an eligible pet that
still identifies the caster as its master. Both adapters check the live
relationship again immediately before submitting. The animated command
also rechecks before native action or concentration spending, after
queueing. A stale companion blocks the pending cast. Existing-effect checks
and confirmation continue to read the companion. Classic's combined
forecast carries the approved effect on that companion into later routines.

The saved pet assignment keeps its source, caster and recipient. Rebuilding
derives the corrected target. Its canonical projection and saved approval
digest change, so a previously approved pet-targeted cast needs fresh
authorization. Strategy copies preserve the route and Share refuses it.

## Validation and evidence

The original reproduction ran against the base product using a fixture
that admitted only the owner. It failed as expected with `PASS=0 FAIL=1`
because the ranger's native target was `ranger-pet`. See
`artifacts/acid-maw/baseline-reproduction.txt`.

The initial commit passed 44 selected tests in 9.3 seconds. A review
regression on that commit reproduced Classic's missing carried coverage
with `PASS=0 FAIL=1` in `artifacts/acid-maw/forecast-reproduction.txt`.
The second routine reported the pet unfulfilled after the first routine
reserved the sole slot.

The final product passed the focused development selector in 7.9 seconds.
Source validation reported 47 pass and 0 fail, compilation reported 1 pass
and 0 fail, and the selected tests reported 51 pass and 0 fail. Reusing the
same test executable with `--only acid-maw-` reported 13 pass and 0 fail.
Logs are `artifacts/acid-maw/development-final.txt` and
`artifacts/acid-maw/acid-maw-final.txt` within the Acid Maw worktree.

```powershell
$prefixes = @(
    'acid-maw-',
    'scanner-propagates-target-transform',
    'persistent-beneficial-classification-is-branch-and-recipient-aware',
    'explicit-casting-step-conversion',
    'projection-identity-is-complete',
    'confirmation-needs-an-instance-this-attempt-applied',
    'greater-magic-fang-',
    'effective-targeting-is-routine-and-assignment-aware',
    'alchemist-infusion-remains-passive-native-targeting',
    'share-',
    'casting-a05-targeting-modifiers-change-eligibility',
    'review-state-and-material-signatures',
    'casting-workspace-targeting-shapes-and-dirty-state',
    'sequence-forecast-carries-balances-per-selected-routine',
    'forecast-consumes-prepared-tokens-exactly',
    'forecast-projects-only-justified-effects',
    'forecast-caster-effects-land-on-caster',
    'casting-a09-forecast-views-share-budgets-correctly'
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Development.ps1 -Only ($prefixes -join ',')
```

The build used .NET Framework 4.7, C# 7.3, the installed game assemblies
and the verified UMM 0.31.1 and Harmony12 pins. The Release DLL SHA-256
is `456ca274838e068d3ef87fe202f0bde241602995554e70169b84e4b68feb5735`.
The selected test runner SHA-256 is
`7e36d984cbeb5670f4b5aaf4df1099167b3d79cb276da94d1e542034f4baf9c4`.
The installed `Assembly-CSharp.dll` SHA-256 is
`3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb`.
The two checked-in Acid Maw fixture bytes match the local native dump.
The tests exercise native targeting and ownership reads on detached
objects, both planners, saved-plan reload, and both executors through the
production submission guard with simulated game calls. They also invoke
the production animated action override on a detached native command and
assert a stale pet refuses before native cast processing.

## Independent review

Two read-only Codex CLI reviews covered the initial commit and the
correction delta. See `artifacts/acid-maw/independent-review.md` and
`artifacts/acid-maw/independent-followup.md`. The correction carries Pet
coverage into Classic forecasts, centralizes the pre-submission check used
by both adapters, and checks the queued animated command before its native
action or concentration spending.

The follow-up identified an edge after Kingmaker accepts the rule. The
engine queues effect processing and can spend the slot before the action
reads `Descriptor.Pet` again. A change in that interval could deliver
the buff to a replacement. The planner's guard covers the submission
boundary and its confirmation continues to require the planned pet.
The detached regression covers the shared guard and the animated action
override. Production queue, tick and rulebook integration still need a
live run.

## Gameplay status

The repair shipped in 0.6.23 alongside resolution scaling. The release
record identifies the published binary for future gameplay testing.
[Release 0.6.23 record](RELEASE-0.6.23-RECORD.md)

Live gameplay pending. The guarded cast routes require a matching run-bound
allowance and a disposable Acid Maw fixture. The lab has no Acid Maw
allowance for these bytes. No game launch or Mods or save staging occurred.
The next live check is one approved owner-to-companion Acid Maw cast per
mode through the guarded workflow, verifying the native owner target, a
fresh or refreshed companion buff, and one slot spent.
