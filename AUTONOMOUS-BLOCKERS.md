> **Ordinary recovery hardening, 2026-12-29: MERGED in PR #38.** Five rare interruption or locked-file cases that `main` already had are listed there as follow-ups. As recorded before: Found by the independent review of PR #37, already on `main` before it, and separate from the closure of `zhcn19-zh-auto-01`. Before any restoration, validate the transaction schema, the exact run identity and that the registry snapshot belongs to that run; validate registry payload types before converting them. Regressions needed: a null String payload and a mismatched run ID; a refused recovery changes no registry value and marks no snapshot restored.

> **Lab transaction `zhcn19-zh-auto-01`, 2026-12-29:** a 1920×1080 desktop alone no longer completes it. Its deployment lock, run evidence and retained candidate are absent, 4 registry values and 13 Mods settings files differ, and the 95 protected saves match. Admission still refuses every guarded launch. It needs an owner decision; the merged PR #37 adds a reviewed administrative closure, which the owner applies personally; not applied yet. This replaces the statements below that the lock is still held. [Comparison](docs/CURRENT-PARTY-CHECKPOINT.md#lab-transaction-zhcn19-zh-auto-01-read-only-comparison-2026-12-29)

> **Resolution scaling native acceptance, PR #31:** NOT RUN. Transaction `zhcn19-zh-auto-01` still reports `ModsRestoredPendingDisplay` at the controller reader correction. The initial display admission snapshot reported 1920×1200. [Matrix and recovery route](docs/RESOLUTION-SCALING-CHECKPOINT.md#native-acceptance-matrix)

> **Missing beneficial buffs controller block, 2026-11-22: ENDED by owner decision.** The enrollment stopped `BLOCKED` after review round 12 ("no progress" on four findings). The owner moved the ticket to direct implementation with manual review (mission §10); the idle enrollment was cancelled through its pinned package with records preserved. No blocker remains for the offline work (see [ledger](planning/MISSING-BENEFICIAL-BUFFS-RECOVERY-LEDGER.md)); in-game acceptance stays with the owner (§9); the `zhcn19-zh-auto-01` lab lock is unchanged and separate.

> **Missing beneficial buffs native checks, 2026-11-21: SUPERSEDED by owner decision (mission §9, option B).** Not run. The blocker was (1) the `zhcn19-zh-auto-01` lock below refusing every guarded launch and (2) an automation fixture with none of the repaired spells. The owner moved the in-game checks to owner acceptance: [checklist](docs/MANUAL-ACCEPTANCE.md#missing-beneficial-buffs--owner-in-game-acceptance-pending), [record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#native-checks-owner-acceptance). The `zhcn19-zh-auto-01` lock itself remains a separate, still-open lab item (below).

**History, do not follow:** the lock and receipts this needed are gone, so an ordinary recovery can no longer finish the run ([state and proposal](docs/LAB-ADMINISTRATIVE-CLOSURE.md)). As it was in November: The original Mods tree is live and verified. Transaction `zhcn19-zh-auto-01` still owns the lock because the current single 1920×1200 desktop differs from the original 1920×1080 snapshot. Full display verification blocks every further game launch. Actual IME, controller and Extend checks also have independent prerequisites. [Recovery and remaining observations](docs/LOCALIZATION.md#mods-recovery-for-zhcn19-zh-auto-01).

> **PR #20 session closed at owner request, 2026-11-06:** frozen runtime 1e1a31200628ade5f19eed1d839624ce5ecb33ea, version 0.6.10 unreleased. Unobservable-owner preflight repair is implemented; focused53/0 and full offline688/0. All required launch components completed by documented resumption; original aggregate FAIL remains FAIL. Fresh native selection85/0 PASS, complete:true. Absent-feat instant gameplay confirmed Heroism plus Mirror Image and both recasts (four paid submissions, pool5→3→1), then FAILED before skip-phase submission because Heroism reserved the last slot. Actual Heroism duration versus planned duration is an unverified leading clue. Latest game exited, Mods/protected saves restored cleanly; no active run. Animated/present-feat and matching new UI/input acceptance remain open. PR stays draft; no merge/release. [Paste-ready handoff, exact evidence and next investigation](docs/PR20-NEXT-SESSION-PROMPT.md). Earlier receipts keep their original identities.

 **PR #20 native checkpoint, 2026-11-05 06:56 UTC:** branch `codex/kingmaker-buff-planner-playtest-repairs`, source `87d15b12ff1d57e876b970ae5201c5ffa301fc53`, version 0.6.10 (unreleased). Mixed-owner repair and guarded real Heroism-plus-successor recipe are complete. Frozen `cee1060` passed focused 66/0 and complete offline C# 684/0; launch prerequisites completed across retained/resumed components. Native selection FAILED safely: Automation has no usable Heroism provider and no Leinna; zero submissions. Native UI at 1920x1080 recorded visible captions and five successful modal action checks, but aggregate FAIL (84/1) from the old one-line log expectation is retained. Both native transactions exited and restored Mods and protected saves cleanly. ZFavoredClass used the exact sealed fixture. The new schema-9 observer correction and both-policy-state captures pass focused 14/0; they are not frozen or natively qualified. Await the pending owner fixture choice, then prepare only the authorized disposable working save, freeze the combined observer candidate and repeat affected native checks. 1920x1200, physical input and Blessed Signet rendered coverage remain open. [Exact inputs, receipts, limitations and next actions](docs/PLAYTEST-REPAIR-REVIEW-CHECKPOINT.md). Earlier records below retain their original identities.

> **Stable 0.6.10 published, 2026-11-04:** owner-authorized release after merged PR #19, from product `6c754257b25ebe456a760bc1d413352ac7844de4`. Cast available is the default; format 6.5 resets older availability choices once. Complete offline 671/0, source 47/0, publisher gate 8/0, deterministic builds 3/0 and downloaded package 6/0 pass; public assets, annotated tag and Latest status verified. Native acceptance remains NOT RUN, including Heroism and prepared-slot reuse. [Exact identities, first failed attempt, correction, commands and next action](docs/RELEASE-0.6.10-RECORD.md). Earlier campaign/feature records below remain historical.

> **PR #19 P2 correction, 2026-11-04:** branch `codex/kingmaker-buff-planner-cast-available-default`, product `590a96faccb0492ed494faea24c6b4606bc79b4e`, version 0.6.9 (unreleased). An accepted run now owns its reporting snapshot independently of later no-op/refused attempts. Both-mode reproduction: 2/2 before correction; committed Windows focused checks 48/0, source 47/0, build 1/0, guarded helper 6/0. Native acceptance NOT RUN. [Evidence and exact next action](docs/CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). Earlier receipts below retain their original source identity.

> **Active mission: Cast available default, 2026-11-04.** Branch `codex/kingmaker-buff-planner-cast-available-default`; product `3feceb5087bc7eeb5d85da095cec3841c622f883`, version 0.6.9 (unreleased changes). Format 6.5 migrates the old strict default once. Shared game-log feedback is noninterrupting. Focused 88/0, source 47/0, Release build 1/0; native acceptance NOT RUN. [Exact commands, evidence, limitations and next checks](docs/CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). [Draft PR #19](https://github.com/howardreith/KingmakerBuffPlanner/pull/19) is open through the tested guarded helper (6/0). Next: PR review and separately selected native checks. No merge, release, live install or save change. Earlier campaigns below remain historical.

## Published 0.6.9: native verification remains open — 2026-11-04

Stable Latest `v0.6.9` is published from frozen product
`c206b78aa36255d569cd90cf574ec20c8c4eaaa6` using the owner-authorized pre-runtime
route. Complete offline 653/0, deterministic build 3/0 and public asset identity
checks passed. Native Heroism/UI/input and Linux acceptance remain NOT RUN;
publication does not close the player report. Next: executable Heroism plus
distinct sentinel recipe, freeze, completed guarded selection, bound allowance,
then guarded native casts with existing protections.
[Release identity, commands, evidence and limits](docs/RELEASE-0.6.9-RECORD.md).

## Heroism gameplay repair remains unverified — 2026-11-04

At review-corrected `e1e35c9edbc6fe853a5e45dde66aa5cf05c1e523` on
`codex/kingmaker-buff-planner-heroism-repeat-cast` (version 0.6.8), source 47/0,
build 1/0 and focused tests 42/0 qualify the diagnostic development checkpoint.
The player report's cause is not established. The owner confirmed no current
native casting allowance or reporter log/save exists. Old allowances bind older
artifacts. No native Heroism row ran and no benign-retention continuation policy
was introduced. Next: prepare an executable Heroism-plus-distinct-sentinel
recipe, freeze/package it, run guarded selection, create the selection-bound
allowance, then observe guarded native casts before selecting a gameplay repair.
[Evidence, limits and exact next native rows](docs/HEROISM-REPEAT-CAST-REPAIR.md).
Published through the tested guarded helper; [draft PR #18](https://github.com/howardreith/KingmakerBuffPlanner/pull/18)
is an investigation checkpoint, not closure of the player report.

## PR #17 input review corrections — 2026-11-04

Branch `codex/kingmaker-buff-planner-clear-plan`; reviewed HEAD
`502df08c3a8a765f0663de7fb65b99cf1efe2a34`; corrected product/test
`8de9e8ec0894e3bcce51329d9b541fdd660b250a`, unchanged version 0.6.8.
Removed the confirmation's redundant navigation-state restoration and blocked
workspace input through native descriptions and their closing release edge.
Production-path regressions reproduce both findings; final Windows source 47/0,
build 1/0 and focused tests 39/0, including six new compiled-view/lifecycle cases.
Native rendering, mouse and physical-controller acceptance remain **NOT RUN**.
[Exact reproduction limits, commands, counts, hashes and remaining native steps](docs/CLEAR-PLAN-REVIEW-CHECKPOINT.md).
Guarded push checks 6/0 and remote verification passed; draft PR #17 and its description are updated. Next: review and the recorded native boundary.

## Clear plan development checkpoint — 2026-11-04

Branch `codex/kingmaker-buff-planner-clear-plan`; product/test commit
`4aac21c759c3c6d505d25f7c7f4a0d961df500cd`, unchanged version 0.6.8, from
current origin/main `38f777aac4b9946ef674a1fb316f07b2925268f4`.
All-routine Clear plan uses a native parchment confirmation and one autosaved,
undoable compound edit; semantic controller/keyboard scope and input-edge guards.
Official Windows source 47/0, build 1/0, focused tests 69/0 (new cases 9/0).
Native mouse/controller/normal+compact visual acceptance **NOT RUN**; the current
launcher purity/package prerequisites remain a separate guarded boundary.
[Exact commands, hashes, rejected approaches, evidence and remaining native steps](docs/CLEAR-PLAN-CHECKPOINT.md).
Guarded push tests 6/0; [draft PR #17](https://github.com/howardreith/KingmakerBuffPlanner/pull/17) is open. Next: PR review and the recorded guarded native flow.

## Stable 0.6.8 published and independently verified - 2026-11-04

Owner-approved PR #16 merged at 2d591cd. Default-branch version increased from
0.6.7 to 0.6.8; frozen published product `30cda65691f65dea91e6c3eeca993e73e6e4cddf`.
Stable GitHub Latest v0.6.8 published 2026-11-04T14:31:33Z; annotated tag,
downloaded ZIP/checksum, published digest and DLL identity verified.
Existing OwnerAuthorizedPreRuntime route: complete offline C#614/0, source47/0,
publisher8/0, two deterministic builds and package6/0; guarded push6/0.
ZIP SHA256 `c846b37bd4574607e580ab71889061c29ec1979ca9e02429d2b086334ac33205`.
Native rendering/mouse/controller/scrolling/gameplay spending NOT RUN. No game,
installation, Mods or save mutation. Original evidence and worktrees preserved.
This later documentation HEAD does not change the frozen product/source stamp.
Exact release commands, hashes, refusal, evidence and next native action:
[0.6.8 release record](docs/RELEASE-0.6.8-RECORD.md).

## PR #16 exact ability-expression correction - 2026-11-04

Branch `codex/kingmaker-buff-planner-duplicate-items-stale-castings-pr`,
tested product/test commit `d904c1e2974fe908806ab0be8938d819971ac42c`, version 0.6.7.
Keep canonical catalogue IDs for authoring; validate/project the selected
ability's own discovered graph, with explicit legacy fallback only if absent.
Real scanner/catalogue/compiler/gate/probe and qualification regressions
reproduced 0/2; official Windows gate now passes source 47/0, build 1/0,
tests 151/0 plus converter/projection neighbors 6/0. Foreign references still
refuse. Baseline log whitespace normalized with original bytes/hash preserved.
Native rendering, physical input/scrolling and gameplay spending NOT RUN.
Exact evidence, hashes, limitations and next action: [current correction
checkpoint](docs/ABILITY-EXPRESSION-REVIEW-CHECKPOINT.md).

## PR #16 source-ID compatibility correction - 2026-11-04

Branch `codex/kingmaker-buff-planner-duplicate-items-stale-castings-pr`;
tested product/test commit `8ff524d81c79fc393a6082338497a70fd6b82244`,
version unchanged at 0.6.7. Reproduced review regression: 0 PASS / 2 FAIL.
The shared probe source-ID helper now prefers a published canonical catalogue
identity and retains legacy aliases/raw fallback without a normalized entry.
Real catalogue -> shared selector -> selection-only driver regression passes.
Official Windows gate: source 47/0, build 1/0, focused tests 149/0.
Native rendering, physical input/scrolling and live spending remain NOT RUN.
Exact commands, hashes, evidence, limitations and next review/native actions:
[source-ID correction checkpoint](docs/SOURCE-ID-REVIEW-CHECKPOINT.md).

## Duplicate-item PR preparation - 2026-11-04

Current-main PR branch `codex/kingmaker-buff-planner-duplicate-items-stale-castings-pr`,
base `76c030511f6d44bda5acb82f90fbe0167b4d060c`, tested product/test commit
`e1f8c916613b4d015d8022b1195f403d9498307d`, unchanged version 0.6.7.
Official Windows gate: source 47/0, build 1/0, focused tests 127/0.
Duplicate item choices and stale inspectors are repaired; native rendering,
mouse/controller interaction and gameplay spending remain NOT RUN.
Next action: PR review, then the guarded native checks and prerequisites in
[the current checkpoint](docs/ITEM-SOURCE-PR-CHECKPOINT.md).
Earlier b8237a4-based development work and evidence remain on their original
local branch; this current-main PR preserves newer controller/resource changes.

## 0.6.7 release complete; native acceptance pending

PR #15 merged and stable v0.6.7 is Latest from product
`e60917511232c20f57bc833b8216222d7b07b081`. Offline release qualification passes
602/0 C# tests, source 47/0, publisher 8/0, deterministic builds and package
checks. [Full release record](docs/RELEASE-0.6.7-RECORD.md).
Remaining limits: exact reporter source/configuration unknown; item selections
are session-bound and retained unresolved after save reload until reselected;
all native acceptance rows NOT_RUN. Public release was explicitly authorized
without native acceptance. No publishing blocker remains. Next: disposable
published-ZIP trial or separately budgeted guarded native qualification, with
full casting log capture and protected save/installation restoration.

## Limited-use repair limits, 2026-10-26

Local implementation checkpoint is complete on source `eafb950a886c7ede741f0541d37b2140d9d4b500`
(0.6.6); focused 17/0, source 47/0, build 1/0. [Exact branch/base/hash/commands and
acceptance matrix](docs/LIMITED-USE-REPAIR-CHECKPOINT.md).
Missing reporter log/plan/profile prevents identifying the original source.
Native acceptance is NOT_RUN because mandatory current-product purity needs a
separate qualification budget (historical 112-154 minutes, ordinary ceiling 30),
not because the installed lab or protected save pair is absent. No launch or
live mutation occurred. ItemEntity has no persistent instance ID: finite item
support is session-bound, with saved intent retained unresolved after reload.
Persistent item tracking is not implemented or claimed. Next action is the
separately budgeted guarded native boundary described in the checkpoint.

## Linux 2.1.5d acceptance

The full `v0.6.2` release is published and GitHub Latest, but native Linux
2.1.5d runtime acceptance is **NOT RUN**: no authorized installation or exact
managed assemblies were available in the lab. The Linux user should test the
exact 0.6.2 ZIP on a disposable campaign and provide the first failure/logs.
The separate manifest-only diagnostic remains available for lab comparison.
See [the release record](docs/RELEASE-0.6.2-RECORD.md) and
[trial procedure](docs/LINUX-2.1.5D-CANDIDATE.md) for hashes,
manual steps, logs, and the first-failure decision point. No controller
contract absence or gameplay compatibility is inferred.

## 0.6.0 publication authority and native boundary

Publication is DONE: PR10 merged; product c98b434, v0.6.0 Latest02:52:33Z,
downloaded assets verified. Offline579/0, source47/0, publisher8/0 and two
deterministic builds/package checks PASS. Native F01-F10 remain NOT_RUN, not
a failed publication. [Final receipt](docs/RELEASE-0.6.0-RECORD.md).

Owner explicitly authorizes merge/push/full release with a new version. Existing
OwnerAuthorizedPreRuntime route is selected; human/native acceptance is not
asserted. Native gaps below are qualification gaps, not a claim publication is
unauthorized. Keep old artifacts, occupied worktrees and active Alpha4 purity
process untouched. [Current release record](docs/RELEASE-0.6.0-RECORD.md).

## Historical full-controller native boundary

Alpha4 published for manual testing. Subsequent broad check stopped577/1 on
baseline brittle Classic source adjacency before purity. Matched Alpha3 fails
too. Compiled-order correction focused39/0; extended exact-product source/safety
sequence selected with separate harness identity. [Record](docs/CONTROLLER-ALPHA4-PUBLICATION.md).
No original FAIL promoted to PASS; no new product/native qualification.
ef63e54 corrected reader579/0; combined scratch-filesystem cleanup FAIL, then
isolated unchanged filesystem suite38/0. Remaining safety children RUNNING since
02:31:31Z, owned WindowsPS5.1 PID26124/exec83416; buffered remaining-safety-stages.log.
Do not duplicate it. Original frozen source reader failure still blocks claiming
a full source aggregate PASS or silently bypassing the runtime launcher's gate.

Owner has now authorized the extended checks and requested an alpha first.
Publication of frozen .4/69a48a4 is DONE; no full publisher rebuild or native claim.
Finish the controller route before
live use, retaining mandatory source/WhatIf/Steam/save/lease/restoration guards.

Local .4 implementation is source-tested, not mission-complete. F01-F10 all
NOT_RUN; physical authoring/card activation/layout/execution and mouse regression
must not inherit Alpha 3 results. Owner NOW confirmed DATA free. Existing Steam,
lease/transaction/review and Automation-pair checks PASS, no launch. Mandatory
full-history purity forecast exceeds the ordinary ceiling (~4h27m for one
two-inventory sampled subset, complete sequence longer): owner subsequently
authorized the extended window, now in progress. See
[exact preflight and unfinished controller route](docs/CONTROLLER-NATIVE-PREFLIGHT-2026-10-17.md).
The latest attributed screenshot remains unavailable. Installed DATA KBP is old
0.1.1-rc3, not evidence of the owner's .3 screen. No game/foreign lease at intake
does not authorize desktop takeover. Controller-specific guarded no-cast
observer/launcher support still needs implementation/review before automation;
existing mouse-workspace routes are not equivalent. Preserve full safety/source,
WhatIf/Steam/lease/fixture/restoration guards; no broad historical campaign selected.
Frozen product69a48a4 passed focused64/0 in7.3s and deterministic packaging;
[exact local .4 identity](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.4.md).
No remaining compile/test failure.
No runtime transaction occurred; restoration NOT_RUN, not PASS. No release/tag,
push/PR mutation, main merge or permanent install authorized for this larger scope.

## Historical access/Alpha handoffs (not current authority)

> **Current access/layout repair:**
> **ACTIVE full-controller assignment:** [mission](planning/KBP-FULL-CONTROLLER-MISSION.md).
> Native card, full semantic authoring/text entry and actual workspace rendering
> are required, not optional. IN_PROGRESS; no completion/native PASS claimed.
> .3 fixes are published as owner-requested non-Latest test alpha; draft PR #10
> updated. Frozen product 7a7faec, 62/0 and deterministic package PASS. See
> [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.3.md). Actual no-cast
> Configure/author/save/return/render/input qualification remains NOT_RUN.
> .3 review fixes have no source/build blocker (focused 38/0); owner now requests
> alpha publication and PR update. Existing native authoring/rendering gaps
> remain explicit and must not be promoted by the test release.
> Owner subsequently requested the PR: guarded feature-branch push/update of
> existing draft #10 is now authorized (helper WhatIf 6/0). Native gaps below
> do not block publishing source for review; release/merge/install stay separate.
> Frozen candidate .2 is available: product 32f6385, focused 60/0 and deterministic
> package PASS. See [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.2.md).
> No source/build blocker; actual authoring/pointer/layout and new native book
> path are unqualified. This is not a controller-support-complete handoff.
>
> Source implementation follows the
> [corrected mission](planning/KBP-CONTROLLER-ACCESS-REPAIR-MISSION.md); do not
> revert to execution-only acceptance. Native qualification is NOT_RUN: foreign
> Kingmaker PID 22596 / KMG compatibility lease observed 2026-10-17T23:50Z and
> left untouched. Existing guarded scenarios do not establish this cold-controller
> mixed-input authoring route; no substitute mouse scenario was launched.
> Need exclusive guarded entry/editor/return, rendered 1920x1200 then compact,
> real text/click/scroll and input-restoration observations, before finite-resource
> casts. Native card and safe book-context reconstruction remain deferred; full
> controller graph editing is not implemented. Published alpha 1 is unchanged.
> All three owner photos were inspected; the clipped old quick panel is confirmed,
> not a native rendering PASS for this candidate. See receipt for image hashes.
>
> **Historical October 17 alpha:** owner-authorized artifact-only
> [Controller Alpha 1](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.5.4-controller.1)
> is published for testing on another PC. No tests/rebuilds or local runtime
> actions were selected. [Receipt](docs/evidence/controller-alpha-0.5.4-controller.1.md).
> Native qualification remains unproved; await entry/exit-first owner feedback.
> PR stays draft; no stable release, main merge or permanent installation.
>
> **Previous October 17 PR review handoff:** three P2 fixes committed at
> `8e4677ba2bb92969a30037875d3bf041f380ab9c`; main integrated at frozen product
> `9aec44e374b26b3561fa4402912c77a23a4e08ac`, 0.5.4-controller.1. Focused 45/0,
> deterministic local package PASS; [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.1.md).
> Live qualification is BLOCKED on the controller-specific guarded observer
> route and separately selected safety/purity budget/exclusive window. No game
> or foreign lease at the 19:51:18Z audit; no unresolved transaction/save review.
> That transient observation is not permission to take over the desktop. First
> observation is entry/exit only, no casting; [precise preparation](docs/CONTROLLER-ENTRY-EXIT-PLAN.md).
> PR stays draft; full editor deferred; release/permanent install unauthorized.
>
> **Initial October 17 controller qualification gap:** the execution candidate
> is source-tested; cold-controller startup, actual mapped input, rendered layout,
> native effects/resources and lifecycle/restoration remain unqualified. Windows
> sees the owner's USB Xbox 360 controller. A foreign game/lease was observed and
> left untouched, then cleared; it is not a permanent hardware blocker. Existing
> mouse-oriented live scenarios cannot qualify this path without a scoped guarded
> controller observer/allowance extension. See the exact remaining procedure in
> [controller acceptance](docs/CONTROLLER-UI-ACCEPTANCE.md). Do not restart old
> full-source/live campaigns, change loader settings or permanently install.
> Local candidate is preserved at product
> `d04c1a781770194966fa55df15000d627e14662d`, version 0.5.2-controller.1,
> focused 38/0 with deterministic validated ZIP; packaging is not blocked.
> [Identity/commands](docs/CONTROLLER-UI-CANDIDATE-0.5.2-CONTROLLER.1.md).
> The reviewed defects have source fixes and regressions; the original ZIP is
> historical, not the next live candidate. Main integration uses distinct local
> candidate 0.5.4-controller.1. Native entry/exit handoff must pass before casts.
>
> **Current October 14 release status:** no release-engineering blocker remains.
> Stable `v0.5.2` is merged, public, non-prerelease, Latest, checksummed and
> independently downloaded/validated. At the owner's explicit request the
> multi-hour aggregate and game campaign were not rerun. Ordinary owner testing
> therefore remains the evidence path for the new Resources, assignment,
> permissive-policy execution and populated-plan latency behavior; it is a
> disclosed qualification limit, not a publication blocker. See the
> [0.5.2 release receipt](docs/evidence/release-0.5.2-receipt.md).
>
> **Current October 14 rc5 blocker:** independently actionable source, focused
> regression, package, freeze and cleanup work is complete. The selected first
> five-target purity window **FAILED** before its first WhatIf could pass because
> the physical display changed from the preflight's 1920x1200 to 1920x1080.
> Nothing was deployed or launched; the post-failure audit found no transaction,
> RunId path, allowance, Kingmaker process or save violation. Do not retry or
> reuse `kbphf-rc5-20261014-01`. The owner must restore and hold physical
> 1920x1200 and explicitly authorize a fresh approximately 7 h 30 m batch. Exact
> evidence, path-bound product-checkout requirement and scope are in the
> [rc5 receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md).
>
> **Current October 14 human-feedback blocker:** no independent source,
> observer, hashing, focused-test, package or freeze work remains. Exact rc4
> product `19e2e777261ff7887f0b8f62c8adcc75161220c5` is **NOT_RUN**. Its next
> batch cannot reuse rc3 purity because compiled bytes changed. Before launch,
> the owner-display guard must prove and transactionally restore 1920x1200;
> rc3 actually rendered at 1920x1080. Then run the two five-target windows and
> four serial game routes described in the
> [rc4 receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC4.md), approximately
> 7 h 30 m. Do not retry the retained rc3 FAIL or claim its skipped policy and
> assignment steps.
>
> **Current October 14 human-feedback blocker:** no independently actionable
> source, observer, driver, reader, focused-check or local-package work remains.
> Exact 0.5.1-rc3 product `debd40674ed2a6ed9f6e3423671f6ec2180bead0`
> is validated but **NOT_RUN**. The remaining UI + policy batch needs two
> five-target purity windows because the cast allowance exists only after its
> selection, four guarded game runs, restoration review and two-size visual/
> timing review: about 7 h 30 m. The matching existing Advanced inspection may
> serve if its guard still passes. Exact commands and fallback are in the
> [rc3 receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC3.md).
>
> **Current October 13 human-feedback correction blocker:** exact 0.5.1-rc2
> product `e06d803400893f4cd68d0066ae2421d0085db243` is validated but
> **NOT_RUN**. The selected five-target purity prerequisite is forecast at
> roughly 2 hours 35 minutes from comparable completed windows (101 minutes is
> the two-inventory estimate alone), above the ordinary ceiling. It must use
> `-Attempts 1 -LeaseWaitSeconds 120`, then owner 1920x1200 and compact
> 1280x720 runs proceed serially with fresh RunIds/restoration. Separately, the
> existing strict-only casting qualification record needs a bounded policy-aware
> step before it can prove actual `Cast available` subset execution. Exact
> acceptance and commands are in the
> [rc2 correction receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC2.md).
>
> **Current October 13 human-feedback blocker:** no source, focused-check,
> observer or local-package work is blocked. Exact 0.5.1-rc1 product
> `a4c4342e1296966cbae1d64eeb53b47f23265627` is validated but **NOT_RUN**.
> The one remaining runtime/visual batch requires the unchanged full-history
> purity window first; 374,395 current files and an 8.410868-second/1,038-file
> sample estimate about 101 minutes for its two inventories, over the ordinary
> 30-minute ceiling. After it passes, run owner 1920x1200 and compact 1280x720
> native qualification serially and inspect Resources/assignment/policy/Run
> PNGs. Exact commands and artifact hashes are in the
> [human-feedback receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC1.md).
>
> **Current October 13 blockers:** no independently actionable implementation,
> restoration, packaging, integration, or prerelease-publication blocker remains.
> `v0.5.0-rc.1` is the exact tested human-review artifact and remains PARTIAL.
> Owner review still needs: an organic long/localized spell; one supported
> custom remapping with switching/pause preservation; and enlarged UI scale with
> long real catalogue first/last/hover review. The interrupted stable publisher
> remains INTERRUPTED and no replacement campaign is selected. See the
> [final evidence record](docs/NATIVE-UI-FINISH-0.5.0-FINAL-EVIDENCE.md).
> Older blocker text below retains historical inputs only.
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
> stop timer. [Exact protocol repair and current evidence](docs/NATIVE-UI-FINISH-0.5.0-PROTOCOL-REPAIR-CHECKPOINT.md).

> Current continuous mission: clean product `624b5e929eb24a8d31ef9fe50cb4520d6fa2445d`,
> version 0.5.0 in owned NUICZ; validated installable local archive **NOT_RUN**.
> Selected-source pictures now focus the enhanced casting and its hover; the group
> recipe already selected its group source. Explicit copy/source/focused-sidebar
> metadata permits strict visible-row checks while retaining complete mixed-recipe
> identities. No additional cast or manufactured availability is introduced.
> Focused C#10/0, selected-context reader32/0, finite reader14/0 and eight parsers passed.
> The owned prior 96b2f4b scan remains PID25996/session79092; preserve its watched
> paths through safe natural completion and retain its original-input numeric result.
> Current 624b5e9 prerequisite and game routes are NOT_RUN; do not reuse the older scan.
> Eleven-action full-target prerequisite, native1080/720, physical and read-only
> Advanced selections remain selected; the later six-action prerequisite uses fresh
> mechanical zero-cost/Classic/finite allowances and includes genuine Advanced720 content.
> Every Advanced save stays unchanged; NativeUI/Advanced remains refused.
> Revised **twenty-hour** forecast is 2026-10-12T14:28:29Z, allowing the required
> changed-byte prerequisite and safe completion of the old one. It is not a stop timer.
> Continue actual observations, pictures, exact restoration, local delivery and
> guarded push. Acceptance PARTIAL. Earlier banners retain chronology and original inputs.

> Current continuous mission: clean product `96b2f4b6396d3c9a961cc2dc6bd4b6a8327d9f18`,
> version 0.5.0 in owned `KingmakerBuffPlanner-NUICY`; validated local ZIP **NOT_RUN**.
> Reused bounded observers now hold actual selected group/enhancement plan pictures
> and observe genuine spent finite prepared resources after an approved qualification.
> They restore temporary plan edits through Undo and submit no additional casts.
> Physical search and deliberately paused Planner-to-Spellbook B dispatch remain selected.
> Old 3b5a2d7 prerequisite completed **PASS, exit 0, 6534.7207909 seconds** with
> all five inventory targets, six WhatIf calls, Attempts 1 and lease wait 120.
> It establishes no purity or game evidence for these changed compiled bytes.
> Current eleven-action selection/physical prerequisite and sixteen actual routes
> are selected, followed by a five-action casting prerequisite with fresh mechanical
> allowances: zero-cost instant, one-plan animated Classic, existing finite-direct-mixed
> instant, physical authoring and blocker navigation. Every Advanced save, including
> both fixture copies, must remain unchanged; unsupported NativeUI/Advanced remains refused.
> New candidate runtime **NOT_RUN**, acceptance **PARTIAL** until actual runs and PNG review.
> Continue the authorized longer milestone through restoration, pictures, local delivery
> and guarded push. Eighteen-hour planning estimate remains a forecast, not a deadline.
> Earlier banners below retain chronology and their original source attribution.

> Current continuous milestone: clean product `bad10d978b8e3c79bead55bb4e8969e6126769c2`,
> version 0.5.0 in owned NUICW; local package validated, **NOT_RUN**.
> Physical search uses real OS typing. Spellbook schema 2 now requires an
> actual B press from the deliberately paused open Planner, native window
> shown/planner dismissed/lease released, physical Escape and original pause
> restoration. All ten spellbook PNGs hold state through the shared ten-second
> capture boundary. Historical schema 1 retains its original interpretation.
> Focused C# 13/0, spellbook reader 50/0, search reader 14/0, direct 24/0
> and real -File 8/0 passed, exit 0 in 10.3245286 seconds. Clean package
> built once in 4.5511808 seconds. 95cb40b is preserved validated NOT_RUN.
> The unchanged 3b5a2d7 six-action purity is still owned by PID 26140.
> Its final result retains those inputs; preserve all watched runtime paths.
> New bad10d9 eight-action purity and actual native 1080/720, physical and
> read-only Advanced observations remain selected, followed by fresh exact
> casting allowances and their four-action prerequisite. No Advanced save
> mutation or unsupported NativeUI fixture is selected. Continue through
> actual pictures, restoration, local delivery and guarded push. Receipt PARTIAL.
> Eighteen-hour planning estimate remains a forecast, not a stop deadline.
> Earlier banners below are chronological evidence for their named inputs.

> Current continuous milestone: clean product source `95cb40b229a2aee954cfcecf8de2bb9c16ab5d2c`,
> version 0.5.0, owned NUICQ. Local ZIP/DLL are validated and **NOT_RUN**.
> Physical select schema 2 adds actual guarded search typing, B containment,
> active-row membership and two held captures; callback cleanup remains separate.
> Focused C# 11/0, raw-state reader 14/0, launcher direct 24/0 and actual -File
> 8/0 passed, exit 0 in 7.2342248 seconds. Clean local build completed once
> in 4.1396548 seconds after a preserved pre-compilation local-properties refusal.
> The unchanged 3b5a2d7 six-action purity remains owned by PID 26140; preserve
> its freeze and watched runtime paths. Its result will retain its original inputs.
> The new candidate's eight-action purity is NOT_RUN: native two sizes, both
> selections, physical spellbook/search, and existing approved read-only Advanced
> inspect/workspace. Advanced routes compare every save unchanged; NativeUI still
> refuses Advanced. No new casting allowance or save-mutation authority is inferred.
> Continue through actual new-byte native/input/casting pictures and local delivery.
> Eighteen-hour planning estimate is not a stopping deadline. Receipt PARTIAL.
> Earlier banners below are chronological evidence for their named inputs.

> Current continuous milestone: clean product source
> `3b5a2d747da8cd69de66d7459218af0fac99e915`, version 0.5.0, NUICV.
> The new-byte six-action purity is supervised (PID 26140), Attempts 1 /
> LeaseWaitSeconds 120, all five targets; both native resolutions stay inside
> this same required window. Preserve watched runtime directories and freeze.
> New local package is validated, NOT_RUN. No earlier PASS is relabeled.
> Physical input now works through the guard: earlier 2c40f06 selection passed
> 83/0 in 276.4977708 seconds, exit 0, with full protected-save restoration.
> Spellbook delivered all twelve real actions but retained FAIL 82/1 because
> both readers required retired placement prose; source 3b5a2d7 validates the
> actual visible footer geometry. Focused C# 6/0 and consumer 34/0 passed.
> Continue the authorized final native/physical/casting observations and actual
> pictures. Sixteen-hour planning estimate is not a stop deadline. Receipt PARTIAL.
> Earlier banners below are chronological evidence for their named inputs.

> Current continuous milestone (October 12): clean product source
> `10557953311bef81d5d85c693500e1c459b97981` preserves the 720p footer repair,
> the held native success-log picture and explicit casting/HUD JSON state.
> Its NUICS 0.5.0 local package is validated, NOT_RUN. Prior archives remain intact.
> The 2c40f06 casting purity completed PASS, exit 0, 6711.8549948 seconds;
> its instant game qualification passed 85/0, exit 0, 293.8677189 seconds,
> with installation/protected-save restoration verified. Three actual active
> screenshots were reviewed; its omitted casting JSON fields are not evidence.
> Focused snapshot correction: C# 10/0, source 43/0, build 1/0; strict raw-state
> reader 11/0 and helper parsers 4/0. Existing old Classic grant remains unused;
> final genuine availability will be observed on repaired bytes, without extra casts.
> Actual foreground access was observed during the cast; fresh guarded physical
> spellbook retry `kbpnui-complete-spellbook-02` is supervised, with no guard bypass.
> The revised sixteen-hour estimate is approximately 2026-10-12T10:28:29Z:
> two measured ~112-minute final-input prerequisites plus feasible observations
> and visual review. It is not a cancellation deadline. Receipt remains PARTIAL.
> Historical banners below describe their original inputs and times.

> October 12 current candidate: source 354aed5 includes the footer repair and
> one bounded native success-log picture after releasing the planner; clean
> NUICG local ZIP validated, NOT_RUN. See [continuous milestone](docs/NATIVE-UI-FINISH-0.5.0-COMPLETION.md).
> The owned 2c40f06 casting purity still runs with Attempts 1 / lease wait 120;
> preserve its five watched targets and complete its cleanup before game writes.
> Physical input remains limited by actual foreground refusal; original
> restoration/protected saves are verified. Fourteen-hour estimate is not a
> cancellation deadline. Keep current-policy focused corrections and continue.

> October 12 continuous work: see [current completion record](docs/NATIVE-UI-FINISH-0.5.0-COMPLETION.md).
> Source eb36973 repairs an actual 720p save-message defect, has a validated
> local ZIP, and remains NOT_RUN. The earlier 2c40f06 native runs passed 85/0
> at both sizes; all 74 original pictures were reviewed. Its owned casting
> purity remains supervised (PID 8964; Attempts 1, LeaseWaitSeconds 120).
> Physical spellbook failed before key delivery (82/1, exit 1), with original
> installation/protected-save restoration verified. Foreground access is an
> observed environment limitation; do not assume a historical console cause.
> The revised fourteen-hour estimate is not a cancellation deadline. Continue
> useful work and current-policy focused corrections; do not resume old gates.

> Current milestone state: clean source `2c40f0633079248072c2f23a754905d665ef41d6`
> and its unchanged 0.5.0 package passed native UI qualify at 1920x1080
> and 1280x720: 85/0 assertions, 37 completed captures and nine ordinary/paused
> switches in each run; original pause state, game exit, registry/mod restoration
> and protected-save checks are verified. The full six-action purity window
> passed with exit 0 in 5902.4443505 seconds (one attempt, lease wait 120).
> Visual review has begun on original PNGs. Casting selection, genuine active
> and disabled availability observations, physical routes and their remaining
> pictures are still in progress; acceptance remains PARTIAL.
> Revised eleven-hour planning estimate remains approximately 2026-10-12T05:28:29Z;
> this estimate is not a cancellation deadline. Earlier candidates and failures
> below retain their original inputs and chronology.

> Follow the [current milestone](docs/NATIVE-UI-FINISH-0.5.0-COMPLETION.md).

> Current capture checkpoint (October 11, after review of 9dd8997): source 7410f92
> fixes asynchronous screenshot sequencing; focused C# 9/0, source 43/0,
> package validation 4/0. New package/observations NOT_RUN; receipt PARTIAL.
> Old frozen gate exited FAILED at its older decision-refusal assertion; numeric
> exit unrecorded, locks absent and 495 transaction records Restored at 17:56Z.
> Required whole-history live-purity estimate is about 101 minutes, outside the
> ordinary 30-minute ceiling. The two-size batch is deferred without receipt
> reuse or weakened guards. [Current checkpoint](docs/NATIVE-UI-FINISH-0.5.0-CAPTURE-CHECKPOINT.md)
> gives exact candidate bytes and next route. Earlier status notes below are historical.

> Current review checkpoint: launcher consumer repaired at `3af7171`, observer
> source `673d1e3` adds schema-3 native Metamagic and key-route diagnostics. Focused
> checks pass; game observations remain NOT_RUN. Receipt stays PARTIAL. See the
> [current checkpoint](docs/NATIVE-UI-FINISH-0.5.0-REVIEW-CHECKPOINT.md) for the
> specific physical, paused-switch, real-availability and fixture/manual list.
> The old gate's completion remains unobserved; its prior audit is preserved below.

> Observer source `a652441b07bb1f427c42e3036b10e67d8e9163d1` has focused offline
> coverage only; new schema-2 measurements/captures are NOT_RUN in game. Current
> [manual list](docs/MANUAL-ACCEPTANCE.md) distinguishes observation gaps from fixture
> limits. Active buffs may be inspected after a deliberately selected guarded cast;
> the older blanket fixture claim below is historical. No Advanced native UI route
> or forced-disabled availability check is authorized by this checkpoint.

> Current native UI continuation: the October 11 validation policy governs.
> The frozen `4dbfa33` source-only gate was ACTIVE at the one-time 16:08Z audit;
> preserve its worktree and watched runtime paths. It does not block independent
> development in NUI. No gate rerun or conflicting live run is selected here.
> Receipt remains PARTIAL; the dated observations below are historical, and
> proposed probe changes do not turn missing evidence into PASS.

# Autonomous blockers — 0.5.0 native UI finish candidate, 2026-10-11

Open items (details in `docs/NATIVE-UI-FINISH-0.5.0-DELIVERY.md`): owner
acceptance; no physical-input run (the harness refuses synthetic OS input and
the game cannot take the foreground from a console window); the automation
party cannot show active-state cards, groups, enhancements, alternative
providers, long descriptions or long lists; the HUD's disabled state occurs
only during classic-mode executions; the session display changed from the
owner's 1920x1200 to 1920x1080 after `kbpnui-facts-06`, outside the harness.
The 0.4.2 section below is historical.
> October 11 workflow task: follow [validation policy](docs/VALIDATION-POLICY.md)
> and [current handoff](docs/WORKFLOW-RESET-HANDOFF.md). The dated candidate gaps
> below are retained evidence, not instructions to restart acceptance/release.
> Later publication records do not convert earlier NOT RUN checks into coverage
> on newer bytes; preserve each record's original provenance.

# Autonomous blockers — 0.4.2 owner-test candidate, 2026-10-10

Open items (details in `docs/OWNER-FEEDBACK-0.4.2-HANDOFF.md`): owner
acceptance of the candidate; no fixture has a Ninja (native Shadow Clone cast)
or a mutable prepared caster (native prepared-spell removal, spend, pending
rest); the automation fixture knows no level 1+ spontaneous buff (native
exhaustion of a buff's own pool); OS-input physical runs cannot take the game
foreground while a console window owns it (the harness refuses synthetic
input; `live-workspace-removal` proves the reconciliation without input);
audible verification of the opening sound. The 0.4.0 section below is
historical.

# Autonomous blockers — 0.4.0 owner-review candidate, 2026-10-09

Open items for rc4 (details in `docs/REMAINING-WORK-0.4.0-HANDOFF.md`):
owner acceptance of every package; whether Light and Daylight (utility light)
belong in the catalogue (owner's product-scope decision); the
human-reproduction compatibility profile's BagOfTricks fixture identity no
longer matches (owner decision); no native run is possible for the
strict-Instant blocker (no animated-only source in any guarded fixture), group
re-centring or Share visibility (not in the physical fixture); OS-input
physical runs need the desktop idle (Windows refuses the game foreground
activation while the desktop is in use). The WP2A snapshot below is
historical.

# Autonomous blockers — WP2A qualification freeze, 2026-10-08T22:37Z

Dated pre-qualification snapshot. Check artifacts/wp2a-running-checkpoint.json
and the exact candidate-bound gate/runtime records for any later outcome.

Review corrections P2/P3 are committed and guarded-pushed at checkpoint HEAD
adbddd14d66861e26247ebb7e4f39158a2db7c6e on
codex/kbp-not-ready-deep-linking-2026-10-07; version remains 0.3.0.
Focused regressions 20/0, complete C# 418/0, source validation 42/0, push-helper
checks 6/0; no compiler warnings. Five new regressions failed before the fix.
Duplicate/Reload exit mode; active navigator and inspector align through
canonical focus; known group origins appear. See the detailed WP2A report.

External blocker: the other lab repeatedly uses the shared installation.
Owner explicitly answered "Keep waiting for the other lab to finish."
At 22:37 UTC no lease/game was present, but completion was not confirmed.
Brief gaps have repeatedly ended in another launch, including after a
twenty-minute quiet interval. The unchanged full gate takes about six hours;
do not start it between those gaps or weaken its archive/purity checks.

The adbddd14 clean prerequisite is frozen in
artifacts/prerequisite-wp2a-adbddd1; it is not final qualification.
This documentation checkpoint changes HEAD and requires a matching clean
prerequisite. Final source gate, post-gate build and fresh physical run must
share one frozen clean commit. Planned gate log:
artifacts/wp2a-source-gate-11.log; final evidence directory:
artifacts/qualified-wp2a-review-final; unused fresh trial:
wp2a-review-final-problems-02. Write final measured evidence there rather
than changing the qualified source commit afterwards.

Prior wp2a-783af83-problems-01 has positive, independently rechecked game
evidence but a preserved FAILED outer completion. Fresh complete successful
orchestration is mandatory. Its install restoration/protected-save comparison
passed; all 399 own transactions were Restored at the 18:37 audit. No new
WP2A live staging, input or save mutation in this correction.

Do not touch the foreign lease/processes or protected/ordinary owner saves.
Measured input idle >=180 seconds is required; "Use the next idle window"
remains authorized. After lab completion, finish the unchanged full gate,
build/freeze the final exact candidate, run the guarded physical problems
trial, verify all restoration/claims/save evidence, and hand off a clean
guarded-pushed branch. No PR/merge/tag/release/permanent install/later package.
Exact procedure and evidence contracts: AUTONOMOUS-RESUME.md.
