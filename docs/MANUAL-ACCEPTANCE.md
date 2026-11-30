## Resolution scaling

Both planner modes need rendered and input acceptance. Start with the
720p guarded run after the lab clears the prior display transaction. Record
the actual rendered size and scale from the candidate log or native UI
evidence. [Matrix and owner checklist](RESOLUTION-SCALING-CHECKPOINT.md#native-acceptance-matrix)

## Greater Magic Fang — owner in-game acceptance (pending)

Draft PR from branch `codex/kingmaker-buff-planner-greater-magic-fang`,
unreleased. **None of these checks has run.** No approved automated fixture
has a Druid and pets of two masters. Offline evidence:
[record](GREATER-MAGIC-FANG-REPAIR.md). Use a normal-play save with the PR
build. Note the Druid's caster level and the run report text for any failure.

| # | Check | Proves | A failure means |
|---|---|---|---|
| 1 | A Druid of caster level 8+ who knows Greater Magic Fang; the Druid's animal companion and another character's pet (e.g. a ranger's or a hunter's) nearby. Plan Greater Magic Fang on the Druid's pet first, then on the other pet. Run it. | Both casts happen and both are reported as done; two 3rd-level slots (or prepared copies) are spent. | Only the first cast happens: the confirmation still fails in the game. |
| 2 | Repeat check 1 with the other pet first. | The order does not matter. | The second cast is stopped. |
| 3 | After either run, inspect both pets' natural attacks (character sheet / tooltip). | Each pet's natural weapons carry the enhancement for the Druid's level (+2 at 8–11, +3 at 12–15, +4 at 16–19, +5 at 20) and Greater Magic Fang is listed. | Wrong or missing bonus: the tier binding does not match the game. |
| 4 | Plan Greater Magic Fang on a party member with empty hands (or under a polymorph with natural attacks). Run it. | The cast is reported as done. | "Unconfirmed": the empty-hand or limb weapon is still not observed. |
| 5 | Ordinary Magic Fang on both pets in one run. | Unchanged: both casts happen and are reported as done. | A regression in ordinary Magic Fang. |

## Missing beneficial buffs — owner in-game acceptance (pending)

Draft PR #25, unreleased. By owner decision of 2026-11-21 (mission §9) these
checks are the owner's; **none has been run** and no automated native check
covers them. Offline evidence and the candidate audit:
[record](../planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md). Use a normal-play
save with the PR build; note the party, positions and the run report text for
any failure.

Status 2026-11-22: implementation updated after review round 12 (product
`75e5f41`, direct implementation, owner instruction; all twelve open findings
repaired with offline evidence, see the
[recovery ledger](../planning/MISSING-BENEFICIAL-BUFFS-RECOVERY-LEDGER.md)).
**Ready for manual code review; in-game acceptance pending.** None of the
checks below has run. What changed for them:

- Good Hope plans no area when its selector has a condition of its own (the
  native one has none).
- An ally whose distance cannot be read is never claimed as covered.
- A second caster's Firebrand, or a weaker recast, makes a later Firebrand
  request cast again unless a sufficient replacement was planned.

| # | Check | Proves | A failure means |
|---|---|---|---|
| 1 | Level-7 bard who knows Good Hope and Haste: open the planner. Both appear among castable buffs. | The harmful-to-allies veto no longer hides Good Hope in the running game; Haste is unaffected. | Good Hope missing: the loaded blueprint differs from the 2.1.7b dump or another rule excludes it (send the planner diagnostics). Haste missing: regression. |
| 2 | Plan Good Hope as a group cast on a legal target (the bard or an ally), with one ally standing more than 15 ft from that centre. The plan predicts only allies within 15 ft. Run it. | The native 15-ft allied area, one invocation and the planner's resource accounting match the game. | More than one cast, more than one level-3 spell use spent, Good Hope on (or claimed for) the distant ally, or an in-radius ally missing it: area/resource accounting is wrong. |
| 3 | *If you can arrange it:* an ally under Crushing Despair is inside the Good Hope area. Run Good Hope. | The native branch (Despair removed, Good Hope not applied on that cast) is reported truthfully. | The report says that ally received Good Hope, or the run silently casts Good Hope again: confirmation is untruthful. A later run planning Good Hope for that ally is correct. |
| 4 | A caster who knows Firebelly: Firebelly is listed (caster-only). After casting, the caster has Firebelly and its fire-breath ability; the breath is never listed as a planner buff. | The beneficial caster buff is admitted while its separately granted damaging breath stays excluded. | Firebelly missing: admission failed natively. Breath listed: an offensive ability leaked into the catalogue. |
| 5 | Wizard with the Abjuration school: all five Resistance selections (Acid, Cold, Electricity, Fire, Sonic) are listed. Plan Fire alone and run it: one use of the 1-per-day resource, Fire resistance active. | Personal targeting and the native resource cost are honoured. | A selection missing, offered on another unit, or a different cost: the personal contract or resource is wrong. |
| 6 | With Fire active, run a routine containing Fire again. | Re-selecting the current choice is already satisfied: no cast, no use. | A cast or a spent use: recast decisions ignore the permanent selection. |
| 7 | With a use available (e.g. after rest) and Fire active, run a routine containing Cold. Then plan Fire and Cold together in one routine; and, with Fire active, Cold followed by Fire. | Switching casts once, spends one use and removes the previous resistance; the planner never treats the choices as stackable ("these choices replace each other"), and never counts Fire as already active after a planned switch to Cold. | Both resistances active, two uses spent, both castings Ready, or Fire shown as skipped after Cold: mutually exclusive selections are being stacked. |
| 8 | Plan Feather Step, Mass (or Blessing of Luck and Resolve Mass, Firebrand, Heroic Invocation) centred on a party member, with another ally outside the radius (15 ft for Feather Step; 30 ft for the others). Run it. | Native `CanTarget` admits a unit centre for these point-capable spells (**unverified offline**), and the centre, radius, recipients and one-slot cost match the game. | The planner refuses every centre ("the group spell cannot be centred there") or the run fails with `target-invalid`: the game refuses a unit centre, so the planner correctly fails closed and the spell stays unplannable (report it; no ground point is ever chosen). Buff on the distant ally, a different centre, or more than one slot: geometry/resource bug. |
| 9 | Close and reopen the planner, rest, then save and reload: entries 1–8 stay listed and saved plans keep their castings. | Discovery and persistence survive a refresh. | Entries disappear: refresh-dependent discovery. |
| 10 | Two casters who know Firebrand (any two arcane casters). With caster A's Firebrand active on the party, plan caster B's Firebrand over the same allies and then A's Firebrand (skip if active). Run it, then check the planner's verdict for A's next Firebrand. | Overlapping Firebrand instances from different casters are planned conservatively. A's existing Firebrand is not trusted after B's cast or a weaker recast. Each caster's immunity is to its own fire. | A's Firebrand shown as already active right after B's overlapping cast: stale evidence. Both instances visibly coexist and stay effective in game: the planner is conservative (it casts again), not wrong; report it, as coexistence is unverified offline. |

Optional, same rules: Physical Enhancement selections (transmuter) behave like
checks 5–7; Enlarge/Reduce Person, Mass behave like check 8 on an unmodded
game, and planning both on the same allies in one routine is refused (with
Call of the Wild installed they are not offered: its patched buffs run an
action the planner does not classify). After levelling within the same
resistance tier, re-selecting the active Abjuration resistance costs no use.
With two wizards, one wizard's active Firebrand never makes the other's
Firebrand casting free (its immunity is to its own caster's fire), and after
the second wizard's Firebrand on the same allies the first wizard's repeat
casts again; a run confirms a wizard's Firebrand only from that wizard's own
instance. Selecting the same Abjuration resistance twice in one routine spends
one use. Prayer (an existing spell whose
coverage now reads the native ally/enemy check, review round 6): planned
caster-centred, every in-radius party member friendly to the caster is
predicted and receives Prayer's buff, never its penalty, and the run confirms
delivery only from that buff. A party member the game treats as hostile to the
caster (for example while confused or charmed) is affected by the penalty
branch but is never predicted or confirmed as a beneficiary (review rounds 9
and 10). A failure means the native relation read differs from the offline
model. Ally-only bursts (Feather Step, Mass; Firebrand) likewise never predict
a party member the game does not treat as allied to the caster.

Use the [Chinese-player review guide](LOCALIZATION.md#glossary-and-player-review) and [guarded candidate procedure](LOCALIZATION.md#runtime-acceptance) for localization acceptance.

> **Durable item-source selection, 2026-11-08:** branch `codex/kingmaker-buff-planner-durable-item-source` from main `5122e3a`; product `472e2f5502ec798f3e86ef9a45aade2e21b77a0d`, version 0.6.13 unchanged (unreleased). Saved item castings now use an explicit equipped-item rule instead of a per-object session token. Reproduced before (0/1), source 47/0, complete offline 727/0, DLL `f7ca13e5...91e4`. Native NOT RUN. Next: owner review, then the native steps in the [checkpoint](DURABLE-ITEM-SOURCE-CHECKPOINT.md).

> **PR #20 session closed at owner request, 2026-11-06:** frozen runtime 1e1a31200628ade5f19eed1d839624ce5ecb33ea, version 0.6.10 unreleased. Unobservable-owner preflight repair is implemented; focused53/0 and full offline688/0. All required launch components completed by documented resumption; original aggregate FAIL remains FAIL. Fresh native selection85/0 PASS, complete:true. Absent-feat instant gameplay confirmed Heroism plus Mirror Image and both recasts (four paid submissions, pool5→3→1), then FAILED before skip-phase submission because Heroism reserved the last slot. Actual Heroism duration versus planned duration is an unverified leading clue. Latest game exited, Mods/protected saves restored cleanly; no active run. Animated/present-feat and matching new UI/input acceptance remain open. PR stays draft; no merge/release. [Paste-ready handoff, exact evidence and next investigation](PR20-NEXT-SESSION-PROMPT.md). Earlier receipts keep their original identities.

 **PR #20 native checkpoint, 2026-11-05 06:56 UTC:** branch `codex/kingmaker-buff-planner-playtest-repairs`, source `87d15b12ff1d57e876b970ae5201c5ffa301fc53`, version 0.6.10 (unreleased). Mixed-owner repair and guarded real Heroism-plus-successor recipe are complete. Frozen `cee1060` passed focused 66/0 and complete offline C# 684/0; launch prerequisites completed across retained/resumed components. Native selection FAILED safely: Automation has no usable Heroism provider and no Leinna; zero submissions. Native UI at 1920x1080 recorded visible captions and five successful modal action checks, but aggregate FAIL (84/1) from the old one-line log expectation is retained. Both native transactions exited and restored Mods and protected saves cleanly. ZFavoredClass used the exact sealed fixture. The new schema-9 observer correction and both-policy-state captures pass focused 14/0; they are not frozen or natively qualified. Await the pending owner fixture choice, then prepare only the authorized disposable working save, freeze the combined observer candidate and repeat affected native checks. 1920x1200, physical input and Blessed Signet rendered coverage remain open. [Exact inputs, receipts, limitations and next actions](PLAYTEST-REPAIR-REVIEW-CHECKPOINT.md). Earlier records below retain their original identities.

> **2026-11-04 playtest repairs:** frozen product `78ae896f3de28eed57a8ecf8efe70679986158d2`, final test source `a384ba827fc14037b51f8536a4574ea86fae47b4`, version 0.6.10 unreleased. Source repairs and focused 79/0; earlier full offline 676/0. Native H/T/M/W acceptance remains open; no game was launched. [Current checkpoint, guarded draft PR, exact evidence and remaining actions](PLAYTEST-REPAIR-CHECKPOINT.md). Historical qualification below is not candidate acceptance.

> **Stable 0.6.10 published, 2026-11-04:** owner-authorized release after merged PR #19, from product `6c754257b25ebe456a760bc1d413352ac7844de4`. Cast available is the default; format 6.5 resets older availability choices once. Complete offline 671/0, source 47/0, publisher gate 8/0, deterministic builds 3/0 and downloaded package 6/0 pass; public assets, annotated tag and Latest status verified. Native acceptance remains NOT RUN, including Heroism and prepared-slot reuse. [Exact identities, first failed attempt, correction, commands and next action](RELEASE-0.6.10-RECORD.md). Earlier campaign/feature records below remain historical.

> **PR #19 P2 correction, 2026-11-04:** branch `codex/kingmaker-buff-planner-cast-available-default`, product `590a96faccb0492ed494faea24c6b4606bc79b4e`, version 0.6.9 (unreleased). An accepted run now owns its reporting snapshot independently of later no-op/refused attempts. Both-mode reproduction: 2/2 before correction; committed Windows focused checks 48/0, source 47/0, build 1/0, guarded helper 6/0. Native acceptance NOT RUN. [Evidence and exact next action](CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). Earlier receipts below retain their original source identity.

> **Active mission: Cast available default, 2026-11-04.** Branch `codex/kingmaker-buff-planner-cast-available-default`; product `3feceb5087bc7eeb5d85da095cec3841c622f883`, version 0.6.9 (unreleased changes). Format 6.5 migrates the old strict default once. Shared game-log feedback is noninterrupting. Focused 88/0, source 47/0, Release build 1/0; native acceptance NOT RUN. [Exact commands, evidence, limitations and next checks](CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). [Draft PR #19](https://github.com/howardreith/KingmakerBuffPlanner/pull/19) is open through the tested guarded helper (6/0). Next: PR review and separately selected native checks. No merge, release, live install or save change. Earlier campaigns below remain historical.

> **PR #17 input corrections pending native acceptance:** verify alt-tab teardown with Clear plan open and during release wait restores native navigation; verify a native spell description blocks underlying semantic keyboard input and consumes its closing edge. Offline production-path regressions pass; these game interactions remain NOT RUN. [Exact steps](CLEAR-PLAN-REVIEW-CHECKPOINT.md).

> **Clear plan acceptance pending, 2026-11-04:** run the complete cancel/clear/empty/Undo interaction with mouse/keyboard and controller alone at normal 1920x1200 and compact 1280x720, including held Confirm, filtered/all-routine scope and focus restoration. Native observations NOT RUN. [Exact guarded prerequisites and remaining steps](CLEAR-PLAN-CHECKPOINT.md#pending-native-acceptance).

> **Current full-controller acceptance:** [F01-F10](CONTROLLER-UI-ACCEPTANCE.md)
> require readable workspace, actual native card and entirely controller-operated
> authoring/search/autosave/recovery before completion. Mouse-only authoring is no
> longer sufficient. First guarded native stage is no-cast card -> author -> save
> -> return, both book/menu origins, first/settled1920x1200 and compact frames.
> Current .4 has no new native evidence; prior C/E/A records stay historical.
>
> **Current 0.5.1-rc5 human-feedback acceptance:** exact candidate `ec3d5f8`
> is focused-tested, packaged and frozen but **NOT_RUN**. The first selected
> purity prerequisite failed when the physical display changed from 1920x1200
> to 1920x1080; no rc5 screenshot exists. The smallest owner action is to
> restore and hold the supported physical 1920x1200 mode through the next first
> purity/run/review checkpoint, then explicitly authorize one fresh batch. The
> two-size Resources/planning/timing review and actual strict/permissive policy
> cast remain unchanged and are specified in the
> [rc5 receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md).
>
> **Current 0.5.1-rc3 human-feedback acceptance:** exact candidate `debd406`
> is **NOT_RUN**. At owner 1920x1200 and compact 1280x720, inspect actual
> Resources cells/scope/reopen/clipping/input, continuous assignment/hints/
> explicit edits/draft resets, policy and Run labels, and correlated cold-open,
> buff-switch and Resources frame timings. The separate Advanced policy run
> must prove strict no-spend refusal and the ordered affordable subset from raw
> execution evidence. Exact commands and cost are in the
> [rc3 receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC3.md).
>
> **Current 0.5.1-rc2 human-feedback acceptance:** exact local candidate
> `e06d803` is **NOT_RUN**. At owner 1920x1200 and compact 1280x720, require
> visible useful Resources cells on first open, selected/all/selected scope
> changes and reopen; correct assignment actions/hints and draft resets; policy
> and Run captions; input ownership/clipping; and input-to-first-correct-frame
> timing separated from calculation/persistence/layout stages. Policy execution
> additionally needs an allowance-bound guarded cast proving strict refusal and
> the permissive authored-order subset; a caption is not execution evidence.
> See the [rc2 correction receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC2.md).
>
> **Current 0.5.1-rc1 human-feedback acceptance:** exact local candidate
> `a4c4342` is **NOT_RUN**. After its full-history purity prerequisite passes,
> the selected guarded batch must render owner 1920x1200 and compact 1280x720.
> Inspect selected/all Resources tables for opaque paper, bounded clipping and
> no overlap; capture normal multi-recipient/add/remove and explicit-edit state;
> confirm Require full plan / Cast available plus Run Long casing; compare
> `[KBP-WORKSPACE-PERF]` calculation completion with the first correct frame;
> then verify exact restoration and every protected save. The procedure,
> expected PNGs and hashes are in the
> [human-feedback receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC1.md).
>
> **Current October 13 owner-only remainder:** the exact `dfbaa5f` candidate has
> completed the independently actionable game and visual work. The smallest
> remaining list is: (1) an organic long/localized spell popup in a real
> campaign; (2) a custom remapped native window key; and (3) UI scale above
> 100% with a genuinely long catalogue, including first/last rows and hover.
> These map to UI-01, UI-02, UI-03, and UI-06. Exact evidence and procedure are
> in the [final record](NATIVE-UI-FINISH-0.5.0-FINAL-EVIDENCE.md). Older manual
> lists below remain useful background but include states now observed.
>
> **Active October 12 completion:** product `b6016c710c24a6118d4e92eb391bdb0b1c036488`,
> version 0.5.0, has a validated local ZIP but is **NOT_RUN** in Kingmaker.
> The earlier 624b5e9 two-size native pictures remain attributed to those bytes;
> its physical Spellbook boot request FAILED and was fully restored after a
> verified graceful game exit. The exact new-source eleven-action full-history
> purity is supervised, PID 26120, since 2026-10-12T10:54:47Z, one
> attempt, 120-second lease wait, all five original targets. Preserve its watched
> paths and launch no conflicting runtime route. Acceptance stays **PARTIAL**.
> Continue the authorized observations, local delivery, and guarded push after
> the actual prerequisite result. The 24-hour total forecast is a plan, not a
> stop timer. [Exact protocol repair and current evidence](NATIVE-UI-FINISH-0.5.0-PROTOCOL-REPAIR-CHECKPOINT.md).

> Current selected completion mission: product `96b2f4b6396d3c9a961cc2dc6bd4b6a8327d9f18`,
> version 0.5.0, validated clean local package **NOT_RUN**; acceptance **PARTIAL**.
> The owned eleven-action full-target purity window is supervised; actual native
> 1920x1080/1280x720, physical search/paused switching/authoring/blocker routes,
> group/enhancement plans and genuine finite-resource observations are selected.
> A separate later six-action prerequisite also includes the existing read-only
> Advanced workspace at 1280x720 for genuine longer/prepared catalogue content.
> Every Advanced save stays unchanged. NativeUI/Advanced remains refused.
> These are continuing independently actionable tasks, not owner-only deferrals.
> Existing 2c40f06 native two-size, zero-cost casting and physical select evidence
> remains historical: its 720p footer defect and missing structured casting fields
> are repaired in current source but still require current-byte game evidence.
> The physical foreground route succeeded in later original 2c runs; the two
> earlier spellbook failures and their restoration records are not relabeled.
> Follow [the current completion record](NATIVE-UI-FINISH-0.5.0-COMPLETION.md).
> All older receipts and manual lists below retain their original candidate scope.

> Current screenshot repair: clean source 7410f92/version 0.5.0 has a validated
> local package and focused offline capture checks; new game observations remain
> NOT_RUN and receipt stays PARTIAL. Old frozen gate is now recorded FAILED;
> required live-purity cost exceeds the ordinary budget. Exact source/artifact
> provenance, history and next selected observation:
> [capture checkpoint](NATIVE-UI-FINISH-0.5.0-CAPTURE-CHECKPOINT.md).

> October 11 native UI continuation uses [VALIDATION-POLICY.md](VALIDATION-POLICY.md).
> Workflow merge `0463f553a859ecc195f862fba9632ee91586e08c`; observer source
> `a652441b07bb1f427c42e3036b10e67d8e9163d1`, version 0.5.0. New schema-2
> observations have not run in game; all older native evidence retains its
> original binary attribution. [Development checkpoint](NATIVE-UI-FINISH-0.5.0-DEVELOPMENT-CHECKPOINT.md).

Current remaining native/manual acceptance list (historical records follow):

- Run caption fit, casting-card popup/caster identity, filter tabs and changed-caster
  capture on the new candidate at 1920x1080 and 1280x720 after the old gate exits,
  with all launcher safety/source/WhatIf prerequisites satisfied.
- Physical right-click and keyboard dispatch, remapped window actions, typing in
  focused search, pause preservation and close/reopen. Binding callbacks prove
  the callback route only. Add the bounded paused-switch observation first.
- Genuine active Will skip / Will recast, unavailable recipient/provider and card
  hover; groups, enhancement scope and alternative providers need applicable
  guarded fixtures. Native UI still refuses Advanced; do not widen that guard.
- Genuine long descriptions/list content and their scrolling, long names, larger
  UI scale and the owner's 1920x1200 configuration when available. A short fixture
  or structural fit cannot establish those states or rendered quality.
- HUD disabled treatment while the real session IsExecuting condition holds,
  preserving native controls' independent availability. A forced disabled
  appearance does not prove this condition.
- METAMAGIC's native action and independent BUFF PLANNER action, including a
  relevant state where Metamagic is unavailable. Current pair captures remain
  attributed to 4dbfa33.

> 0.5.0 native UI finish candidate (unreleased): product `4dbfa33e1b36bf59bc9bb1a4ac3ebde860c52302`, standard package `cf658914130a010d7525ee47bc41a1f5c05f9bcde929852a1e31430ab3be8fcb`. Per-ID statuses, runs, evidence and remaining items: `docs/NATIVE-UI-FINISH-0.5.0-DELIVERY.md`.
> 0.4.2 owner-test candidate (unreleased): product `7a0842f1ee5a343b98e5499ef7726bb321e41f40` (after the PR #7 review corrections), package `0adad29d9d79568efa79fc3c2cb11cdfffe3d7b82384099bbd0cf7fe4ae0d98a`. Evidence, NOT RUN items and the owner test list: `docs/OWNER-FEEDBACK-0.4.2-HANDOFF.md`.
> 0.4.0 owner-review candidate (unreleased): rc4 `009b6ddab80a5e70d7469962986c38222961f4ba`, package `4be8a0b7dbf150d762350a88aa6a00eafac391fe0ac0e541d85dd53618f63adb` (rc3 `c452e01` superseded after the lead review). Packages, evidence and the owner checklist: `docs/REMAINING-WORK-0.4.0-HANDOFF.md`.
> Unreleased WP2A candidate: ordinary blocked runs focus the first blocking casting; HUD refusals open directly to it. Previous/Next navigate current blockers without editing or saving. Repairs recompute through the compiler/gate. Global refusals stay global; Ready Casts Only remains an explicit fallback. Duplicate and Reload leave problem inspection; group summaries identify known origins. Review corrections are implemented and regressed. Qualification belongs to the exact manifest, complete source gate and fresh guarded runtime completion; see the dated checkpoint and required records in [WP2A evidence](../docs/WP2A-NOT-READY-NAVIGATION.md). Historical 0.3.0 evidence below is unchanged.

# Manual Acceptance

## 2026-09-06 failed human validation: routing diagnosis

Product-bearing checkpoint: `de57d90b38711c4c641d470900339bd8815a3fa8`.
Final candidate ZIP/DLL/MVID and exact command counts are recorded in the
investigation report's delivery checkpoint. The package remains diagnostic-only;
final bridge 21/21, exact metadata 87/87, deterministic builds 2/2, candidate
deployment purity 5/5 and release installer purity 5/5 all pass. No gameplay
coverage is promoted. The reproducing-machine cast log remains the next action.

Instant Share remains unresolved; gameplay **NOT VERIFIED**. On local machine
DATA the installed Planner 0.0.19 / Gunslinger 0.0.115 DLLs match both released
hashes and MVIDs. Executing the real production bridge accepts that pair and
rejects the actual older 0.0.114 provider. No affected casting log or running
game is available; the exact Kingmaker save root is absent.

Active branch: `codex/kingmaker-buff-planner-instant-share-routing-diagnosis`;
starting/audited HEAD: `fd0e6dc1c32dfc929a56dbc575163e641b150746`;
version remains 0.0.19. Diagnostic-only source adds pre-cast routing evidence,
loaded-pair identity, provider-direct phase records and visible fallback
outcomes. The native transaction and resource policies are unchanged.
Focused gates: source 42/42, behavior 150/150, harness 8/8, package 4/4,
deployment WhatIf 5/5; candidate production bridge 21/21 assertions in 3/3
processes. No failed checks are counted as passes.

Commands, exact identity tables, evidence under
`artifacts/instant-share-diagnosis/`, rejected theories, and limits are in
[the investigation report](INSTANT-SHARE-FAILED-VALIDATION.md). This supersedes any interpretation of the historical public
release records below as proof that Instant Share worked in Howie's game.
Exact next action: capture one affected cast from the reproducing machine and
identify its capability/selected-executor/Fire discriminator. A diagnostic
candidate is not a gameplay fix or authorization trigger for a new public release.

## 0.0.19 Share Transmutation Instant routine

Status: REQUIRED FOR LIVE GAMEPLAY CLAIM; NOT RUN. Use only an authorized
`KBP_AUTOMATION_WORKING` save derived from the immutable matching baseline.

1. Record candidate Planner/provider DLL hashes and MVIDs, Felix's exact
   `AbilityData`/spellbook/variant identity, current Resinous Skin uses, Arcane
   Reservoir total, Share/Powerful toggle state, party recipient IDs, and that
   combat is inactive.
2. Configure a routine as Instant. Select Share Transmutation for Resinous Skin
   and select four legal other party members in a stable order. Leave Powerful
   Change off for the first pass.
3. Execute once. For all four steps, including the third and fourth, require
   configured mode `instant`, strategy `ProviderDirectRuleCast`, reason
   `share-transmutation-provider-direct-cast-v1` or the combined provider-direct
   reason, one rule submission, no ordinary `UnitUseAbility` casting sequence,
   and the normal Resinous Skin effect on only the intended recipient.
4. After each cast verify the exact spell source loses one normal use and Arcane
   Reservoir loses exactly one Share point. At routine end require four effects,
   four spell uses, four reservoir points, no active provider transaction,
   no selected one-shot toggle, and no residual targeting/modifier state.
5. Add and execute an ordinary unrelated Instant buff immediately afterward.
   Require its normal effect and source cost, no animation, no reservoir debit,
   and no stale spend suppression or Share target redirection.
6. Restore the Working save and repeat with Share plus a qualifying Powerful
   Change score. Require both normal Share delivery and the provider's adjusted
   ability-score enhancement on each recipient, one spell use, and exactly two
   reservoir points per cast. If passive Transmutation Supremacy applies, also
   verify its native range/duration behavior and terminal cleanup.
7. Restore again, select explicit Animated mode, and repeat one Share cast.
   Require the ordinary native animation/command and unchanged costs/effects.
   Then cast manually outside Buff Planner and require the same native behavior.
8. Exercise a self-cast with Share unselected and an ordinary non-Brown-Fur
   Instant routine. Both must retain their prior targeting, costs, effects, and
   execution strategies.

Stop and retain logs on any provider rejection, unexpected Steam/account/cloud
UI, missing effect, wrong target, wrong spell/reservoir delta, third/fourth cast
failure, full casting delay in Instant mode, or residual transaction. Never
substitute another save or infer success from an effect icon alone.

## 0.0.18 repeated Freedom of Movement execution

Status: REQUIRED FOR LIVE GAMEPLAY CLAIM; NOT RUN. The protected environment
still reports `KBP_AUTOMATION_BASELINE=0` and
`KBP_AUTOMATION_WORKING=0`. Do not rename, clone, or substitute any ordinary
or other-product save.

For every run, capture candidate ZIP/DLL hashes and MVID, routine ID, step
index, provider canonical key, caster/target unit IDs, carrier/delivery GUIDs,
source/execution `AbilityData` identities, reservation pool and exact tokens,
configured mode, selected strategy/reason, rule flags, `Spend()` invocation,
available count before/after, active expected effect, carrier/delivery command
stages, and held-touch state.

1. Restore an authorized Working save containing a real provider with Freedom
   of Movement and at least four legal casts. Configure Instant mode with no
   enhancement and assign four eligible party members.
2. Execute once. Confirm all four steps select
   `StickyTouchDeliveryRuleCast`, submit `RuleCastSpell`, create no carrier or
   delivery `UnitUseAbility`, require no full casting animation, confirm the
   actual Freedom buff on each intended recipient, and consume exactly four
   correct slots/shared uses. Prepared casts must list four distinct primary
   reservation tokens and preserve linked opposition behavior.
3. After every target and at routine end, prove there is no matching
   `UnitPartTouch`, held cursor/charge, queued/generated delivery command, or
   outstanding transaction. Confirm target three is not interrupted or skipped
   and no source or delivery is double charged.
4. Restore or otherwise return to an equivalent valid Working state and repeat
   the four-target Instant run. Compare resource and execution records to rule
   out accidental preexisting effects.
5. Repeat with one spontaneous provider: four successful recipients must
   reduce the one shared spell-level pool by exactly four.
6. Exercise a legal delayed effect observation. Confirm the next target is not
   submitted until effect and transaction state settle; no fixed multi-second
   delay is acceptable evidence.
7. Select deliberate Animated mode. For an ally, prove carrier start/end,
   generated delivery identification/start/end, effect confirmation, one
   resource delta, and no held state before the next step. Repeat self-target
   delivery and confirm the structurally valid no-second-command case.
8. If an exact supported native-command enhancement is available, repeat
   Animated Freedom or another safe sticky-touch canary with Share, Powerful
   Change, and one metamagic rod separately as applicable. Prove activation
   remains leased through delivery and restores in failure/cancel/timeout
   paths; native one-shot consumption must not be rearmed.
9. Force or safely observe carrier failure, delivery failure, timeout, and
   cancellation. Confirm precise failed records, scoped cleanup, UI execution
   release, and successful start of a later unrelated routine.
10. Re-run ordinary Instant/Animated direct buffs, one communal buff, one
    variant, a prepared/spontaneous source, a material-component cast,
    Alchemist Infusion, and quick execution reporting to establish no
    regression.

Use only repository-owned guarded staging/launch tooling. Restore the live Mods
transaction and Working save afterward, then verify the immutable Baseline and
every protected/non-planner path exactly match pre-run hashes.

## 0.0.17 communal, Share Transmutation, and Infusion

Status: REQUIRED FOR IN-GAME CLAIM; NOT RUN. The guarded save resolver reports
`KBP_AUTOMATION_BASELINE=0` and `KBP_AUTOMATION_WORKING=0`. Create or import
an explicitly authorized pair through the repository workflow before using the
runtime harness. Never rename, copy, or substitute an ordinary/KMG/other save.

For every row, record exact candidate ZIP/DLL hashes and MVID, profile before
and after, selected provider key, base and selected variant GUID, action path,
grouping/radius, legal anchors, covered recipients, cast count, spell/extract
slots, Arcane Reservoir, native toggle states, active buffs, UMM/game logs, and
full-resolution screenshots.

1. Select one legal anchor for Resist Energy, Communal. Confirm exactly that
   portrait is selected, all and only actual allied recipients show the light
   `COVERED` state, the anchor is absent from the indirect collection, preview
   and `ExpectedRecipientUnitIds` agree, and one cast consumes one slot.
2. Repeat the complete coverage check for Remove Fear, Good Hope, Protection
   from Arrows, Communal, one other party-member-action buff, and one other
   allied-radius buff. Move the anchor and prove coverage changes by actual
   geometry. Verify dead, hostile, unavailable, and out-of-radius units never
   highlight. Close/reopen and reload to prove persisted reconstruction.
3. Verify ordinary Resist Energy and another direct single-target buff remain
   per-target. Verify unmodified Personal Shield remains self-only. Verify a
   hostile or ambiguous area source does not produce allied coverage.
4. With the optional provider absent or disabled in an authorized transaction,
   open the same profile: Buff Planner must load, Share must not appear, and
   Personal spells must remain self-only with no missing-type/assembly error.
5. With an eligible Brown Fur caster, inspect Personal Transmutation and
   controls: Share is a separate unchecked checkbox; one Powerful Change score
   remains a separate selection; both can be active; the summary lists both and
   reports Arcane Reservoir 2 per cast against current remaining points.
6. Share OFF: only the caster is legal. Share ON: every native-accepted
   planner-controlled willing unit becomes legal while enemy, hostile-neutral,
   friendly-attackable, dead, unsupported, and other rejected units remain
   illegal. Share OFF again must immediately remove expanded highlights and
   stale persisted ally targets. Other routines must remain unchanged.
7. Below level 20, issue a Share cast and prove native touch approach/delivery.
   With Transmutation Supremacy, prove a target at or within exactly 30 feet is
   accepted and one beyond 30 feet is rejected. Do not accept a planner
   approximation as evidence; capture native target/preflight result.
8. With one reservoir point, successfully cast Share only: one spell slot and
   exactly one reservoir point change. With two points, cast Share plus
   Powerful Change: one spell slot and exactly two points change; verify the
   expected Powerful Change result and that both native one-shots are consumed.
   Confirm Buff Planner performs no second debit.
9. With one point, attempt Share plus Powerful Change: preview/preflight must
   reject before command creation. With one point across two Share assignments,
   only one may plan. With three points across two combined assignments, only
   one may plan. Reservoir must never become negative.
10. Cancel Share target selection, invalidate the target before command, and
    exercise a rejected/failed command. Confirm no reservoir or completed-cast
    spell-slot debit and exact prior toggle restoration. After a successful
    consumed one-shot, confirm the lease does not reactivate it and an unrelated
    activation group restores independently.
11. For a qualifying Personal Alchemist extract without Infusion, confirm self
    only. Acquire Infusion through the authorized fixture and refresh: all and
    only native-legal party targets appear automatically, with no Infusion
    toggle/ID/surcharge; one successful cast consumes exactly one normal extract
    slot. A non-Alchemist Personal spell remains unchanged.
12. Exercise a saved zero-enhancement assignment, legacy single enhancement,
    new Share+Powerful assignment, and profile containing an absent optional
    Share ID. Confirm deterministic round trip, unavailable fail-closed display,
    no target broadening, and no crash.

Restore the working save and live Mods directory through the guarded
transaction, then verify the immutable baseline hash and all non-planner mods
exactly match their pre-run state.

## 0.0.16 catalog semantics and native HUD

Status: REQUIRED FOR IN-GAME CLAIM; NOT RUN. The guarded resolver currently
reports `baseline=0; working=0`. Use only the exact authorized
`KBP_AUTOMATION_BASELINE` / `KBP_AUTOMATION_WORKING` pair; do not substitute an
ordinary save.

The exact published 0.0.16 package is guarded-installed at the local UMM path
by `published-0.0.16-final-install-20260831`, with settings preserved and other
mods verified unchanged. This is not an in-game acceptance result: no game
process was launched and no screenshots or live audio/cast evidence exist yet.

1. Load an Arcanist with its Call of the Wild preparation/casting pair. Open a
   spell-backed card's Caster Policy and confirm one actual casting spellbook
   entry, not a preparation companion. Confirm an ordinary prepared caster,
   spontaneous caster, multiclass pair, and exhausted casting book remain
   visible according to their real capability.
2. Search for Lay on Hands and confirm it is absent. Confirm a genuine self,
   ally, pet, communal, and resource-backed persistent buff remain. Record the
   `[KBP-CATALOG]` reason/action-path diagnostics for any unexpected entry.
3. Put a buff only in Long, switch to Short, and confirm its L chip is visible.
   Add Short and confirm both chips display with Short emphasized. Repeat for
   every combination, remove the last Long target, search/filter, close/reopen,
   and reload to confirm chips follow persisted assignments without overlap
   deletion.
4. Select one legal anchor for Protection from Arrows, Communal and then Good
   Hope. Confirm the anchor remains directly selected while legal allies/pets
   inside the proven recipient set show indirect coverage. Reopen and confirm
   reconstruction from the saved anchor; verify the plan uses one group cast,
   not a cast per covered unit. Check a single-target, caster-only, enemy-area,
   and ambiguous-area control do not mark everyone covered.
5. Compare all four lower-left buttons with their adjacent native controls at
   normal, hover, pointer-down/up, disabled, and controller-selected states.
   Confirm dark native surfaces, muted native-tinted glyphs, no inner/lower
   custom chrome, and no underlying native activation. Capture normal/hover/
   pressed screenshots at supported resolutions/scales.
6. Hover each button and confirm a native parchment/scroll tooltip with title
   and body, correct edge clamping, no raycast interception, and disappearance
   on exit, HUD rebuild, pause, and screen teardown. Confirm no duplicate
   listeners/roots/tooltips after repeated rebuilds.
7. Open Setup once by clicking and once by the configured hotkey. Confirm the
   native opening sound occurs exactly once for each hidden-to-visible opening,
   not when already open, rejected, or during Long/Important/Short quick runs.
   Record `[KBP-HUD-SOUND]` and native style/tooltip diagnostics.

Capture full-resolution screenshots, profile JSON before/after reload, exact
provider keys, planned groups, active effects, resource/slot deltas, and UMM
log slices. Restore the working fixture through the guarded transaction and
verify the immutable baseline hash.

## 0.0.14 buff catalog and caster controls

Status: REQUIRED FOR IN-GAME CLAIM; NOT RUN. The guarded resolver returned
`Disposable save ambiguity: baseline=0; working=0.` Use only an explicitly
authorized `KBP_AUTOMATION_BASELINE` / `KBP_AUTOMATION_WORKING` pair. Never
substitute an ordinary campaign save.

Exact qualified implementation/record HEAD is
`ce7099b089440e40716cbbd39c4e377c4fbe21c2`. Local-only ZIP/DLL/MVID are
`239eb9de3657de030c88dabfffeaa3fab344ec01e8d561e6649281d7a9cf0571` /
`6fe6d6837f5155b5ad1b1cdd1e64d47974cadbab44a824efa42dc0edea48b4d6` /
`80732098-e9da-45b2-b402-7b4ca6f52752`.

1. Load the representative party and run Long when all twelve configured buffs
   are active. Confirm no lower-left floating result, no bottom-right/common/
   combat/event-log message, and a UMM result with `skipped=12` and
   `unfulfilled=0`. Confirm Setup, Long, Important, Short, hover tooltips, and
   running-state button disabling still work.
2. Open the full planner and press APPLY. The planner footer may show the
   complete result. Close the planner and confirm no floating result remains.
3. With no investigator and no learned Flying Kick, confirm Effortless Aid and
   Flying Kick concrete options are absent. Capture the UMM variant-eligibility
   reasons and exact parent/child keys.
4. Inspect the catalog. Confirm Alchemist's Fire, Channel Positive Energy -
   Damage Undead, and its quick/damage sibling are absent while genuine
   personal, friend, party, pet, communal, worn-item, and substantive hidden
   buffs remain.
5. Verify valid Resist Energy choices. Select Fire and prove Fire, not the
   first sibling, is applied with one slot/resource debit. Verify Communal uses
   actual allied recipients and one debit. Record parent/child/provider keys,
   active buff, and before/after resources.
6. Configure Blur with Felix enabled/first/max 1 and Akasa enabled/second/
   Unlimited. Select enough targets for multiple casts. Confirm preview shows
   Felix 1 and Akasa the remainder; execution matches; Felix casts Blur once;
   and Felix's unrelated level-two Bulls Strength allocation remains governed
   by its own exact provider/resource state.
7. Close/reopen, return through the main menu where safe, and reload the
   campaign. Confirm order, enabled states, and caps persist, including for a
   temporarily depleted provider that remains visible/configured.
8. Disable every Blur provider. Confirm the preview marks casts unfulfilled,
   execution uses none, `[KBP-PLAN-DIAGNOSTIC]` reports
   `provider-policy-refusal`, and no floating/native-log result appears.

Capture full-resolution screenshots, relevant UMM slices, exact source/provider
keys, profile JSON before/after reload, active-effect evidence, and resource
deltas. Restore the working fixture through the guarded transaction and verify
the immutable baseline hash.

## 0.0.14 complete names and concrete variants

Status: REQUIRED FOR IN-GAME CLAIM; NOT RUN because the guarded resolver reports
`baseline=0; working=0`. Use only a repository-authorized
`KBP_AUTOMATION_BASELINE` / `KBP_AUTOMATION_WORKING` pair. Do not substitute an
ordinary campaign save.

Exact published test artifact is
`artifacts/release/0.0.14/KingmakerBuffPlanner-0.0.14.zip`, released from
`1ad148780d801d63d7ab40e52bba94b7c4627b47`; ZIP SHA-256 is
`a319a7f18aa7a20e47282fdf5b10dfee0adafd355677cf870a7fbb065028484b`.
Release URL is
`https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.14`.

1. Open Setup and verify `Protection from Arrows, Communal` is present in full
   on its selectable card, selected detail, and description view. Check one
   ordinary short name remains compact and adjacent controls do not overlap.
2. Verify Resist Energy exposes exactly its blueprint-supported concrete
   choices and no unresolved parent card. Repeat for Resist Energy, Communal.
   Confirm parent siblings are adjacent and in declared blueprint order.
3. Search the complete parent name and verify every child remains visible;
   search Fire and Cold independently and verify the corresponding concrete
   entries.
4. With a prepared caster, select Fire, execute once, and confirm the Fire buff
   rather than the first child. Record the exact prepared slot before/after and
   confirm one slot is consumed. Repeat Cold from a restored working fixture.
5. Repeat one choice with a spontaneous caster and any locally supported
   innate/resource source. Confirm parent ownership establishes availability,
   the concrete child effect is submitted, and the pool/charge changes once.
6. Execute a Communal child on a representative party configuration. Confirm
   actual `AbilityTargetsAround` recipients, one cast/resource debit, and no
   unresolved variant-selection window or stall.
7. Save a plan containing a concrete child, close/reopen Setup, return through
   the main menu, and restart/reload where supported. Confirm the same parent
   and child GUIDs and visible name return.
8. Load a copied legacy parent-only plan. Confirm no child is invented; the UI
   reports that the complete parent requires reselection. Also execute one
   ordinary non-variant buff as a regression control.

Capture the planner log, exact parent/child GUIDs, before/after slot/resource
state, active buff GUID, and screenshots for every executed choice.

## 0.0.13 Powerful Change post-release verification

Status: RECOMMENDED DIAGNOSTIC FOLLOW-UP. The owner accepted the exact installed
candidate and authorized publication on 2026-08-27. That acceptance authorizes
the release but does not manufacture numerical in-game evidence; use this
checklist to verify the remaining cross-mod runtime boundary. It never
authorizes modification of another mod.

Exact artifact: `artifacts/release/0.0.13/KingmakerBuffPlanner-0.0.13.zip`;
release/tag commit `3c329cfff3530fe8397012565c238a81d55cec1d`;
ZIP SHA-256
`67768176032d6d980f09b708a636dfa8f07e5b052530deb327d833e8e4882d96`;
DLL SHA-256
`b41f31da57f9b7ee69a4e693792bf4bb1a6f7e5ea7dbff0e723c72f24d02bf86`;
MVID `995ed895-bb45-412c-b626-692816b1f833`. These are the exact published and
guarded-installed bytes.

1. Load a campaign containing a Brown-Fur Transmuter who owns Powerful Change,
   knows Bull's Strength in the CotW Arcanist casting spellbook, and has at least
   four Arcane Reservoir points. Record caster level and whether Transmutation
   Supremacy is present.
2. Open Setup, select Bull's Strength, and inspect Enhancement. Confirm
   `Powerful Change: Strength` is available. Capture the corresponding
   `[KBP][Enhancement]` line; it must report the expected caster, ability/buff,
   `School=Transmutation`, feature detected, `MatchedScores=[Strength]`,
   qualification true, no rejection reason, and the option in the available
   list.
3. With no enhancement selected, cast Bull's Strength on a clean target. Confirm
   the native Enhancement modifier is +4 and the reservoir does not change.
4. Remove/expire that buff. Record the reservoir, select Powerful Change:
   Strength, and execute the routine. Confirm exactly one point is spent, the
   toggle is consumed, the resulting Enhancement modifier is +6 (or +8 at level
   20 with Transmutation Supremacy), and the execution log names the selected
   enhancement and a successful native command.
5. Recast with Powerful Change after removing/expiring the prior buff. Confirm
   one point is spent per selected successful cast and there is one normal buff
   instance/modifier rather than duplicated or stacked enhancement entries.
6. Execute once with Powerful Change unselected after an enhanced cast. Confirm
   the result returns to +4 and no prior score toggle was silently rearmed.
7. Repeat a representative related spell, preferably Cat's Grace or Bear's
   Endurance, using its matching score. Confirm the matching option appears and
   a nonmatching score does not. Select an unrelated nonqualifying spell and
   confirm no Powerful Change option appears.
8. Where practical, inspect an ordinary wizard and a multiclass spell copy from
   a non-Arcanist spellbook. Neither may receive the option. Restart without the
   optional Brown-Fur provider and confirm Buff Planner initializes normally
   with no Powerful Change entries.

Report the full `[KBP][Enhancement]`, `[KBP-ENHANCEMENT-OPTION]`, routine-plan,
routine-outcome, and optional provider transaction lines for any failure, plus
before/after reservoir values and the target's modifier breakdown.

## 0.0.12 HUD lifecycle hotfix gate

Status: PASS. The owner accepted the guarded-installed 0.0.12 repair on
2026-08-24. The accepted log proves a loading-screen-blocked candidate remained
pending and then installed as four buttons/four listeners after 57 validation
frames; Setup presentation also validated and opened. Exact evidence is in
`planning/HUD-LIFECYCLE-0.0.12-HUMAN-ACCEPTANCE.md`.

The authorized save inventory remains baseline=0 and working=0, so the guarded
harness did not independently execute the campaign checklist. The checklist is
retained for future regression testing; do not substitute another automation
save.

1. Start a fresh process and load an existing campaign. Watch the lower-left
   Setup/Long/Important/Short row from first appearance through full HUD settlement
   and for at least 10 seconds—materially longer than the former 120-frame window.
   Record the final `[KBP-BOOT]` snapshot and confirm `hudState=Installed`.
2. Start or enter a new campaign area where practical. Repeat the settlement wait
   and verify exactly four controls remain visible and clickable.
3. Click all four controls. Setup must open the planner; Long/Important/Short must
   report their real configured result. No click may activate a native button
   underneath, and native lower-left controls must still work independently.
4. Open and close Setup through both its HUD button and Ctrl+Shift+B. After closing,
   camera, selection, game mode, and native input must be restored.
5. Perform an area transition. During unload no candidate should be created; after
   load, the row should create once, validate, and remain installed. Capture host,
   anchor, candidate, dispatch, and retry identities from the transition log.
6. Exercise a reproducible opening-camera or cutscene segment, world-map
   presentation, and settled gameplay. Compare with the accepted 0.0.11 behavior:
   there must be no severe approximately 11–17 FPS ceiling, no continuous
   absent-HUD discovery, and no continuous stable-installed discovery.
7. If a candidate expires or an inner anchor becomes stale, confirm the log reports
   `Expired` or `Stale`, a bounded retry re-arm, a later candidate creation, and
   final `Installed` without an outer-HUD identity change.

Report game area/save category, screen resolution, UI scale, configured FPS cap,
wait duration, relevant `[KBP-BOOT]` lines, and full-resolution evidence for any
future failure. The owner separately authorized merge, tag, and publication of
0.0.12 after this acceptance.

## 0.0.11 performance-repair completion gate

Status: PASS. The repository owner confirmed through human runtime testing that the severe approximately 16 FPS regression is gone. The checklist below records the accepted coverage and remains useful for later compatibility retesting:

1. With only the declared comparison mod set, record the configured cap and FPS throughout the opening book/camera approach and after settlement. The former approximately 16-17 FPS KBP-specific ceiling must be absent.
2. Load an ordinary gameplay area. Confirm the Setup/Long/Important/Short HUD row appears once, is aligned and clickable, and ordinary gameplay remains at the same-scene no-KBP frame rate.
3. Open/close Setup with the HUD and Ctrl+Shift+B. Confirm full-screen input isolation, target-state display, profile round trip, and restoration of camera/selection/mode.
4. Execute one configured Long routine in Animated mode and one in Instant mode. Confirm expected effects and exact resource outcomes; include metamagic-rod/enhancement behavior if configured.
5. Record a safely reproducible cutscene and world-map movement segment with and without KBP. Severe KBP-specific judder must be absent.

Exact published identity: tag commit `3661f5c31a1060bca67758c2369b2ef361a339c9`; ZIP `89cbebd2a1eb594d2307c4388c19588e1d4ea9c845284d36081c3e72d492795c`; DLL `95f484907f9a1008798e3557e46212faa1e41406bccf9d109d78e1921e9d46c6`; MVID `bf949174-0601-4822-a121-9c9d9c14597f`. Release publication was separately authorized and completed at `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.11`.

## 0.0.10 clarity and alignment visual gate

Status: REQUIRED. Exact 0.0.10 is guarded-installed. Automation proves mechanics and captures rendered evidence; it does not grant cosmetic acceptance.

Installed identity: source `14719e816c31d4efadf829733d499774c6f5e741`; package `46d741b7dd16120e5687069c215a5cc270b9ec1e8430fd764dd36a2bdb05f013`; DLL `bcd6ed91e4d6898dec74e69f501389adb15728cd03fe0a0915522e5a1a18c55e`; MVID `8bb28075-83cf-41d2-ad3d-e883886c4961`.

Compare the installed build with `runtime-evidence/ui-clarity-0.0.10-final-animated-1/`:

1. At the active UI scale, confirm the four-button row's left edge aligns with the native lower-left grid and every antique-gold glyph looks centered inside its unchanged hitbox. Recheck at 1920x1080 and 1600x900.
2. Confirm planner text is as sharp as nearby native service-window text. There must be no soft rescaled appearance, clipping, or fuzzy fractional placement.
3. Select Bless or another configured buff. A fulfilled explicit portrait must be unmistakably full green with a strong frame and `SELECTED`; selected-but-unavailable must be amber; invalid must be red and explain why.
4. In a multi-member party, select one recipient for a normalized party/area effect. Additional expected recipients must be lighter green with `COVERED` and the tooltip `Also affected by the planned cast.` Single-target spells must not mark unrelated portraits.
5. The selected-buff panel must visibly show `Available:` and `Planned:` lines. No unexplained coverage fraction or generic blocked count may appear.
6. Bless, Resistance, Light, and similar entries must remain consolidated. Animated, Instant, automatic provider selection, routine persistence, Ctrl+Shift+B isolation, HUD clicks/tooltips, and modal close/restore must remain unchanged.

Report resolution, UI scale, selected buff, party composition, and a full-resolution screenshot for any failed item. No merge, push, or public release is authorized by this checklist.

## 0.0.9 polish and consolidation visual gate

Status: REQUIRED. Exact 0.0.9 is guarded-installed; automation proves behavior and rendered evidence, not the final cosmetic verdict.

Installed identity: source `f026a4a9974af8e4191ff7fb104e472f11c2016f`; package `471e86e0043b47bc899322b640fb448105bfc1689f796b56611ed5d980d4bbe8`; DLL `d66edcacedcfe9d862e5cd433e2e58166abbc5a5a5404b9b7c5d6fd39ae898a1`; MVID `174e2e17-9006-4667-b06d-85d372a2bb77`.

Compare the installed build against `runtime-evidence/ui-polish-0.0.9-release-animated/`:

1. The four dark/gold HUD buttons read as one framed cluster immediately above the native lower-left block. Confirm their screen-edge spacing, native skin, inset frame/accent, and inward-padded glyphs feel integrated; clicks, tooltips, anchors, and quick actions must remain unchanged.
2. The grid remains exactly four columns without horizontal scrolling. Symmetric inner margins and wider gaps should feel balanced; Bless and Resistance should each appear once.
3. Bless should say `At will · multiple sources` in the fixture while retaining automatic provider choice. No provider-management interface or provider-specific duplicate card should appear.
4. Clicking a valid portrait must produce the strong full green tint/overlay, bright frame, and `SELECTED` label. Amber and invalid red/muted states must remain distinct.
5. In a multi-member party with Remove Fear or another normalized Party/AreaRecipients effect, directly select one target. Other legal beneficiaries should receive the lighter green `COVERED` state, clearly distinct from direct selection. The one-member automation save cannot visually demonstrate this multi-portrait case.
6. Long/Important/Short, Search/categories/Selected only, direct target toggles, one Apply action, Animated, Instant, Ctrl+Shift+B isolation, close/restore, and persistence should behave exactly as in 0.0.8.

Report the exact resolution and screenshots for any failed item. No merge or public release is authorized by this checklist.

## 0.0.8 four-column planner visual gate

Status: REQUIRED after guarded installation. Automation has not granted cosmetic acceptance.

Installed final identity: source `6e5d02b21e587db84f2c7e7d2a34a63bace3e942`; package `22ce0c0e44c6f6b1f895199e58fe1afe5f639e6b38443e062fd6f4204ec8dbb2`; DLL `593db3bb0ce76316840f94e52d4698c7cd2353bc2aa31610608368478bcdda4b`; MVID `a8265c4e-e37d-4f54-a3e4-ee6578fdefa6`. Compare against screenshots under `runtime-evidence/ui-grid-0.0.8-final-animated/`.

1. The four HUD buttons retain their established anchors/hitboxes/tooltips but use dark brown tiles with antique-gold glyphs; no bright white HUD treatment remains.
2. Ctrl+Shift+B opens/closes the planner without triggering native B. F10 does nothing for the planner. Settings can toggle the hotkey to Ctrl+Shift+P and back.
3. Long, Important, and Short clearly define edit context. The broad catalog is exactly four cards across at 1920x1080, vertically scrolls, and has readable actual icons, names, availability, badges, and restrained status accents.
4. The only normal catalog controls are Search, All, Spells, Abilities, Other, and Selected only. Selected only follows the active routine. There is no Hide/Show hidden, Add to routine, Casting Source/provider editor, technical source/resource text, Advanced Filters, or duplicate Mode.
5. Select Bless, click a portrait under Long, switch to Important, and return to Long. The click itself adds/removes the target; routines remain independent; Select All Valid and Clear Targets behave immediately.
6. The lower area keeps icon/name/source/duration/description/portraits/plan compact. Settings contains one casting mode. Apply Long/Important/Short is the single planner action.
7. Animated and Instant each confirm the expected effect/resource outcome; close/Escape/hotkey restores HUD, selection, camera, and mode without duplicate UI.
8. Judge native feel, contrast, text clipping, scroll response, portrait-state clarity, and information density. Report the exact resolution and a screenshot for any failed item.

No merge or public release is authorized by this checklist.

## 0.0.7 parchment UI visual gate

Status: exact 0.0.7 is guarded-installed; automated mechanics/presentation evidence PASS; human visual acceptance REQUIRED. Do not treat installation as cosmetic acceptance.

Installed identity: source `2f125f9f1024692d83a1b2570209d1858d62eff1`; package `9feed6dffa668812ed826c75b743d72892e6e8371b0f81585fb557aea8fcf453`; DLL `bf8c72874377d56f91bcdb6daedaa8b28b340a948aee06583a32954d61b38927`; MVID `966b7d8f-bd5f-46b9-beda-62774f82ccac`; CLR 0.0.7.0.

Load a campaign and inspect Setup/F10 against the final automated screenshots under `runtime-evidence/ui-polish-0.0.7-release-instant/`:

1. The screen reads as a Kingmaker service window rather than a debug tool: warm parchment, burgundy rules, antique gold, brown text, restrained borders, and readable contrast.
2. Every buff card has a recognizable spell/ability icon; the name, availability, routine badge, selected state, and neutral/ready/partial/blocked state are legible without crowding.
3. Portrait targeting is immediately understandable: neutral means unselected, green/check means selected and fulfillable, amber means partial/unavailable, red/cross means illegal, and the lighter secondary mark means indirect benefit.
4. Search, Configured only, Show hidden, Reset, and Advanced Filters require no guessing; the old CONFIG/DURATION/SOURCE/SORT/HIDDEN/AVAIL row is absent.
5. Long/Important/Short readiness means fulfilled requested targets / all requested targets.
6. Casting Source is understandable while collapsed. Advanced Casting Source exposes priority, disablement, spellbook, availability, and caps without dominating normal setup.
7. Settings contains the only Animated/Instant control. Footer actions are Refresh, Close, and Apply Current Routine.
8. No text is clipped, cramped, blurred, or too low-contrast at the actual resolution; card and portrait clicks feel responsive.
9. Animated and Instant still produce the already-confirmed result; HUD icons/tooltips, click isolation, F10, close, and restored input remain unchanged.

Human verdict is authoritative. Report a screenshot and exact resolution for any failed item. No merge or public release is authorized.

## 0.0.6 installed handoff

Status: automated production screenshot/runtime acceptance PASS twice; 0.0.6 is guarded-installed for final human confirmation.

Installed identity: source `e656812572adea8bc312419372b61ee8c4834e5a`; package `ce7492b262f01a9afb5a7666fe7e4bda9be1821395eb00244f5898b6882208e9`; DLL `6144256c6a0623e908c3d9e821a1b87ee5800195759fbfabb1e587eaf9be1d9b`; MVID `bff11809-aa53-42c2-8ab7-ef3564450e61`; CLR 0.0.6.0.

Please load the same campaign and confirm:

1. The accepted four HUD icons/tooltips/pointer isolation remain unchanged.
2. Setup or F10 opens the opaque planner with ten readable list rows and selected Bless details, matching screenshot SHA-256 `cb234368...` in both final automated runs.
3. Search/filter/reset and row selection update the visible list/details normally; the header says `10 matched | 10 rows bound`, not that internal models were “shown.”
4. No magenta diagnostic canary appears.
5. Long applies the configured prepared Bless and reports a confirmed effect; it must not refuse for a material component. A later attempt may correctly report the spent resource pool exhausted.
6. Close/Escape/F10 restores HUD, selection, camera, pause, and mode without duplicates.

If anything differs, provide a screenshot plus the exact installed identity above. No public release has been made.

## 0.0.5 installed handoff

Status: automated catalog/HUD/input/tooltip acceptance PASS twice; 0.0.5 is guarded-installed for authoritative human visual confirmation.

Installed identity: source `390bb8b5f514a38edf1c553962813e29a1b526fd`; package `3eba3158aa92a6b66e249ec35aa297500eb4c5decdf73974c26992219922349c`; DLL `6999284085bd6898f6bd871900783f6f81343a6f801b2d2c95acd208c6513b56`; MVID `d2fed415-bfa2-47a7-90ba-f50fa8d1c7de`; CLR 0.0.5.0.

Please retest in a real campaign:

1. Confirm exactly one visible Setup/Long/Important/Short row remains in the accepted position.
2. Hover every icon for at least five seconds. Tooltip text should remain steady, wrapped, entirely onscreen, and should not move the row.
3. Click each HUD icon. The party must not move, selection/camera must not change, and no underlying native control should activate.
4. Open Setup and confirm the default catalog contains rows and selected details. Bless should be visible for the tested prepared Cleric state.
5. Exercise search/filter controls, confirm their labels show active state, force an empty result, then use Reset Filters.
6. Confirm Long/Important/Short always show an exact result. A Bless refusal for missing material is expected for the current disposable configuration and must not be reported as applied.
7. Close and reopen through F10 and the normal close control; HUD, selection, camera, pause, and game mode should restore cleanly with no duplicate UI.

Report the exact text and a screenshot for any remaining failure. Automated runs prove the underlying row geometry, physical input isolation, continuous five-second tooltip stability, explicit quick outcomes, and 21-cycle cleanup; human visual smoothness remains authoritative.

## 0.0.4 installed handoff

Status: automated live-bootstrap acceptance PASS twice; 0.0.4 is guarded-installed for optional human visual confirmation.

Installed identity: source `5b96f3b4e713489ce677db3ac5acb83a10f80f01`; package `cb3799e799f641b1a9f7d79eb71942025b5df71a8de956e17369b24fe2f14d16`; DLL `6f72c38ef7e445121291ff2f17f207d49210ea30a2e07fe1105595133b706f1c`; MVID `305a8a6c-2b49-4e3b-a365-286638cbfafa`.

Runs `bootstrap-0.0.4-human-live-6` and `bootstrap-0.0.4-human-live-7` already prove, in distinct fresh processes, the exact four-button row, physical F10, visible/opaque planner, clean close/input restoration, no duplicates after 21 total cycles, and no click-through/world input. A human check should now focus on appearance and ordinary use, not re-prove bootstrap existence:

- load the same campaign and confirm one readable Setup/Long/Important/Short row above the native lower-left cluster;
- confirm Setup and F10 show the opaque planner and Escape/F10/close return cleanly to gameplay;
- confirm no visible overlap or unexpected native activation;
- report any visual scaling or content issue with the installed identity above.

Do not treat older 0.0.3 instructions or results as current acceptance evidence.

Status: 0.0.3 IS INSTALLED; REQUIRED FOR R2 VERDICT. The installed 0.0.2 verdict is FAIL.

Installed identity: DLL SHA-256 `5d95368ee237e658e06b4948209f805568a417ea150eb36c3023df9b155f0950`, MVID `f3f691a4-d691-4112-90a4-7beb9f06aad2`. The preserved profile contains Long → Bless and one target; no provider preference was stored, so the result must identify the provider selected from the live party.

With validated 0.0.3 installed, load the same campaign and verify:

- one horizontal row appears directly above the native bottom-left cluster in exact order: Setup, Long, Important, Short;
- no planner icon or tooltip overlaps a native control/tooltip region;
- clicking any planner icon never activates turn-based mode, pause/hourglass, a world command, selection, ability, camera drag, or camera zoom;
- Setup and F10 both open the same visible, opaque, full-screen `BUFF PLANNER` root;
- F10 never hides the HUD or locks gameplay unless that visible root was constructed and validated first;
- Escape, close, and F10 restore the prior gameplay/HUD/input state;
- Long visibly resolves the preserved Bless assignment, reports the chosen caster/spellbook/target and queued/submitted/started state, and only reports success if `BlessBuff` is confirmed;
- if Bless cannot apply, the visible result names the exact validation, submission, execution, resource, or unconfirmed-effect failure;
- Important and Short visibly report their configured/empty state;
- 20 close/reopen cycles leave one HUD row, no hidden modal root, and no retained input lock.

The historical 0.0.2 checklist below is superseded by this R2 checklist.

Status: REQUIRED FOR 0.0.2 UI VERDICT; save-backed execution remains deferred pending an authorized `KBP_AUTOMATION_WORKING` fixture

Human playtesting is authoritative for the visual and interaction repair. With 0.0.2 installed, load a campaign and verify:

- the lower-left HUD has one native-looking setup icon and adjacent Long, Important, and Short icons;
- no floating `Buff Planner (F10)`/routine text strip remains;
- the setup icon opens a distinct, fully opaque full-screen `BUFF PLANNER` window;
- the world is not readable or interactive behind it;
- empty-background and control clicks never move a character, change world selection, interact, or activate an ability;
- list scrolling does not zoom the world and dragging does not drag the camera;
- Long, Important, and Short group tabs visibly change selection;
- each HUD quick icon visibly reports success, refusal, or its exact unavailable reason;
- an empty Long routine reports `No Long buffs are configured.` instead of doing nothing;
- the close button, Escape, and F10 all close through the same clean lifecycle;
- repeated close/reopen works without duplicate buttons or roots;
- the layout is readable at the actual resolution and target portraits/provider controls are legible;
- tooltips identify setup/F10 and each quick routine clearly.

When an authorized `KBP_AUTOMATION_WORKING` fixture is available, also verify:

- standalone install/load and clean uninstall;
- F10/setup/HUD lifecycle through an area transition;
- search, filters, sorting, hidden and unsupported visibility;
- Long/Important/Short editing, target matrix, provider priority/ban/cap, and bounded clear confirmation;
- caster level, remaining resource, material, rejection, skip/overwrite, and unfulfilled presentation;
- animated execution, instant execution, sticky-touch fallback allowed/blocked, and combat policy;
- pre/post counts against visible effects and exact slots/resources/components;
- profile survival after party reorder and save reload;
- native-only and optional-mod source visibility without duplicate or foreign dependencies.

The no-save native-only and exact Call of the Wild load/catalog/Harmony portions above are already automated and passed twice. Manual acceptance remains limited to the save-backed rows requiring an authorized `KBP_AUTOMATION_WORKING` fixture; Tabletop Added Rules is unavailable locally.


## 0.1.0 manual acceptance checklist (pending live fixture)

1. Open the enhancement chooser on a buff with more options than fit: scroll
   by wheel and by dragging the scrollbar to the final row; toggle an option
   and confirm the position survives the refresh.
2. Configure the mixed-caster example (one source; Leinna self; Felix self;
   Felix pinned for Tias+Raine with Share): Casting Order shows four numbered
   assignments and the preview reports four casts with Share on exactly the
   two non-self targets.
3. Force a charge shortage (nine enhanced single-target casts, three charges
   remaining): the resource line reads requested 9 / available 3 / allocated
   3 / unmet 6; Apply refuses with the summary; Apply Ready Casts Only runs
   the three ready casts and reports the six unmet targets.
4. Reorder assignments with Earlier/Later and confirm the allocated targets
   change accordingly; sort/filter the catalog and confirm they do not.
5. Pin a caster who is unconscious or absent: the row stays, reports the pin,
   and the target is removable.
6. Open the planner from the spellbook button; close without casting; verify
   usable navigation in both directions, no duplicate buttons after repeated
   opens, and HUD/hotkey still working.
7. Load a pre-0.1.0 profile: configuration survives verbatim; the original is
   archived as `kbp-pre-schema-<id>.orig`; reloading does not regenerate IDs.

## Everyday-use v1.2 private preview — self-paced owner trial (pending)

Build: source commit `8d7681d03752f3f7170f25f7d45029f71c46a884`, package
`5b24e2eafee69b18898894b6e9a5cfb9b2c8e625a561494cb2234766097d8d17`, DLL
`deee7b1de54daee9e890f6680c8e0d4db09674b12c394e2d2d6c2d3e460cf65b`, MVID
`1e762004-8200-430e-853e-d61456a627ae`. Nothing below has been performed by
the owner yet; the guarded runs that cover each step are listed in
`docs/E01-E27-ACCEPTANCE-MATRIX.md`.

1. Archive the current `Mods\KingmakerBuffPlanner` (with `UserSettings`)
   outside `Mods`, install the preview ZIP, copy `UserSettings` back, and
   confirm the UMM log's `[KBP-BOOT]` line names commit `8d7681d0`.
2. Open the planner (gear button or Ctrl+Shift+B) in the default Instant
   mode and scroll the casting area: one continuous parchment, no fold.
3. Right-click a buff (list row, header or casting card): the full game
   description of that exact spell opens; the wheel scrolls it; Escape
   closes it, then Escape closes the planner without opening the game menu.
4. With the Brown-Fur Transmuter: pick the exact caster and source, choose
   "Share with an ally" before the target, then click an ally.
5. Add an enhanced personal transmutation for that ally (for example
   Powerful Change) and read the combined cost in the footer.
6. Change a setting or a casting, then close the planner. There is no Save
   or Accept step; the footer said "Saved".
7. Restart the game (or reload the save) and reopen: the plan is exactly as
   left.
8. Close the planner and click the moon once: Long runs - only Long, once -
   with the planner closed; check the effects and the spent resources
   against the footer's numbers; nothing else changes afterwards.
9. Repeat the moon: castings whose buff is still active are skipped.
10. Roll back by restoring the archived folder; the earlier plans return,
    and the preview's plans remain recoverable from its archived
    `UserSettings`.

Report anything that feels like a ceremony step, any wrong cost, any
effect on the wrong unit, or any leftover Share state as a defect.

## Unreleased WP2A candidate trial

Use only the candidate named in docs/WP2A-NOT-READY-NAVIGATION.md.

1. Deliberately leave a casting Not Ready, for example a saved Draft.
2. Close the planner.
3. Press that routine's moon/diamond/sun HUD button.
4. Verify the planner opens at the blocked casting, with its buff, visible
   card, actionable reason and Problem 1 of N.
5. If several problems exist, use Next Problem and Previous Problem.
6. Repair the focused casting; verify it disappears from the problem list
   and the next current problem is revealed. After the last repair the
   navigator disappears and the routine reports ready.

Problem navigation itself edits and saves nothing. Global explanations stay
global. Ready Casts Only remains an explicit fallback; required choices and
enhancements retain their existing policy. This trial is owner acceptance
pending, separate from historical 0.3.0 qualification below/above.

## 0.5.0 native UI finish — owner checks

The [current review checkpoint](NATIVE-UI-FINISH-0.5.0-REVIEW-CHECKPOINT.md)
prepares new observations at source 673d1e3, still NOT_RUN in Kingmaker. Key-route
preconditions are read-only callback evidence; they do not establish physical
keys or a paused switch. The Metamagic observation uses its already available
native control; the hidden-Metamagic character's independent planner action
remains an acceptance item. Genuine execution-disabled HUD availability, long
content and fixture-specific states also remain separate.

The historical guarded runs exercised their recorded controls through handlers
on the automation party. These checks address unobserved interactions and states
(statuses in `docs/NATIVE-UI-FINISH-0.5.0-DELIVERY.md`):

1. HUD: hover and press each of the four buttons with the mouse; each lights
   like the native buttons beside it and keeps its tooltip. Start Long and
   check the buttons while it runs (Long stops it).
2. Spellbook: METAMAGIC still opens the metamagic mixer; BUFF PLANNER
   closes the spellbook and opens the planner.
3. Right-click a buff, the selected buff's header and a casting card: the
   game's description window opens (a casting card shows its caster's own
   spell). Scroll a long description; close it with Escape and with its
   close button.
4. With the planner open, press I, C, B (or your remapped keys) and the
   journal key: each closes the planner and shows that window; reopening
   shows the same buff. Type those letters in the planner's search: nothing
   else opens.
5. Pause the game, open the planner, switch to the inventory and back: the
   pause is unchanged.
6. On a real campaign: a casting whose buff is already active reads "Active ·
   Will skip" (or "Will recast" with Recast if active ticked); a group buff,
   an enhancement and a second provider show in Casting options; a long
   catalogue scrolls to its first and last buff.
7. Run Long, Important and Short: one line each in the game's log; hover the
   line for the full result.
8. At 1920x1200 (and any larger interface scale you use) the planner, HUD
   row and spellbook pair look as in the evidence captures.

## Limited-use repair native acceptance (pending, 2026-10-26)

For source `eafb950a886c7ede741f0541d37b2140d9d4b500`, all native rows are
NOT_RUN. [Acceptance matrix, exact offline evidence and prerequisite reason](LIMITED-USE-REPAIR-CHECKPOINT.md).
At a separately budgeted guarded qualification boundary, use only
KBP_AUTOMATION_WORKING: matched legal five-cast Instant routines through physical
controller Run Long and mouse, finite use/effects/reporting, normal Animated and
mismatch refusal, known shortage with zero submissions, genuine unlimited with
independent costs. Include a supported single-item source or clearly document its
absence; distinguish session-only identity from persistence across reload. Keep
baseline/all other saves protected and verify transactional exact restoration.

## Published 0.6.7 trial boundary

Use the exact [published 0.6.7 ZIP](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.7)
for the pending limited-use acceptance rows. Product commit
`e60917511232c20f57bc833b8216222d7b07b081`; all native rows remain NOT_RUN.
[Release checks, hashes, source-selection limitations and trial scope](RELEASE-0.6.7-RECORD.md).
Offline release qualification does not replace the guarded native safety/purity
prerequisite or authorize changes to baseline/other saves.


## Duplicate-item development checkpoint - 2026-11-04

Canonical catalogue membership preserves every exact available item copy and its expression/pool. Stale nonspell inspection remains unresolved; numbered top removal and focus-change scroll reset preserve exact deletion/Undo semantics. Official Windows focused tests 127/0; native rendering, mouse/controller and live spending NOT RUN. [Current evidence and exact next native checks](ITEM-SOURCE-PR-CHECKPOINT.md).
