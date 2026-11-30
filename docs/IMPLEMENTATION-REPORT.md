**Resolution scaling (2026-11-29)** Both planner roots scale automatically
from the active viewport. PR #31's P2 controller reader correction
(`e51cd6b`, version 0.6.22) fits open descriptions after resize before
restoring scroll. The corrected focused run passed 32/0. Native acceptance
is pending. [Checkpoint](RESOLUTION-SCALING-CHECKPOINT.md)

**Missing beneficial buffs (2026-11-21, draft PR #25, unreleased):** the shared classifier now keys the harmful-to-allies veto on hostile reach, reads Personal range as caster-anchored, and admits point-capable spells only as unit-anchored allied bursts; the adapter keeps exact `ContextActionRemoveBuff` targets so the casting compiler refuses stacked mutually exclusive selections. The unverified native unit-centre contract of the point-capable group spells fails closed (offline-tested). After review round 1: the harmful-to-allies flag is set aside only through evidence-backed, graph-preserving `admit-despite-ally-disposition` entries in `NativeEffectOverrides.json`; removal conflicts are judged in execution order from bound expressions (casting-first and Classic); provider admission and anchor/recipient decisions live in game-free `PartyProviderAdmission` / `ProviderTargetingPlanner` called by the live builders. Offline evidence only; in-game checks are owner acceptance by owner decision ([checklist](MANUAL-ACCEPTANCE.md#missing-beneficial-buffs--owner-in-game-acceptance-pending)). [Record](../planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md).

The 0.6.19 candidate fits translated labels, qualifies the Chinese main-menu load caption, admits the controlled startup locale requests and includes the keyboard-navigation and IME controller corrections alongside the [Simplified Chinese interface, saved preference and locale-independent duration policy](LOCALIZATION.md).

> **PR #20 session closed at owner request, 2026-11-06:** frozen runtime 1e1a31200628ade5f19eed1d839624ce5ecb33ea, version 0.6.10 unreleased. Unobservable-owner preflight repair is implemented; focused53/0 and full offline688/0. All required launch components completed by documented resumption; original aggregate FAIL remains FAIL. Fresh native selection85/0 PASS, complete:true. Absent-feat instant gameplay confirmed Heroism plus Mirror Image and both recasts (four paid submissions, pool5→3→1), then FAILED before skip-phase submission because Heroism reserved the last slot. Actual Heroism duration versus planned duration is an unverified leading clue. Latest game exited, Mods/protected saves restored cleanly; no active run. Animated/present-feat and matching new UI/input acceptance remain open. PR stays draft; no merge/release. [Paste-ready handoff, exact evidence and next investigation](PR20-NEXT-SESSION-PROMPT.md). Earlier receipts keep their original identities.

 **PR #20 native checkpoint, 2026-11-05 06:56 UTC:** branch `codex/kingmaker-buff-planner-playtest-repairs`, source `87d15b12ff1d57e876b970ae5201c5ffa301fc53`, version 0.6.10 (unreleased). Mixed-owner repair and guarded real Heroism-plus-successor recipe are complete. Frozen `cee1060` passed focused 66/0 and complete offline C# 684/0; launch prerequisites completed across retained/resumed components. Native selection FAILED safely: Automation has no usable Heroism provider and no Leinna; zero submissions. Native UI at 1920x1080 recorded visible captions and five successful modal action checks, but aggregate FAIL (84/1) from the old one-line log expectation is retained. Both native transactions exited and restored Mods and protected saves cleanly. ZFavoredClass used the exact sealed fixture. The new schema-9 observer correction and both-policy-state captures pass focused 14/0; they are not frozen or natively qualified. Await the pending owner fixture choice, then prepare only the authorized disposable working save, freeze the combined observer candidate and repeat affected native checks. 1920x1200, physical input and Blessed Signet rendered coverage remain open. [Exact inputs, receipts, limitations and next actions](PLAYTEST-REPAIR-REVIEW-CHECKPOINT.md). Earlier records below retain their original identities.

> **2026-11-04 playtest repairs:** frozen product `78ae896f3de28eed57a8ecf8efe70679986158d2`, final test source `a384ba827fc14037b51f8536a4574ea86fae47b4`, version 0.6.10 unreleased. Source repairs and focused 79/0; earlier full offline 676/0. Native H/T/M/W acceptance remains open; no game was launched. [Current checkpoint, guarded draft PR, exact evidence and remaining actions](PLAYTEST-REPAIR-CHECKPOINT.md). Historical qualification below is not candidate acceptance.

> **Stable 0.6.10 published, 2026-11-04:** owner-authorized release after merged PR #19, from product `6c754257b25ebe456a760bc1d413352ac7844de4`. Cast available is the default; format 6.5 resets older availability choices once. Complete offline 671/0, source 47/0, publisher gate 8/0, deterministic builds 3/0 and downloaded package 6/0 pass; public assets, annotated tag and Latest status verified. Native acceptance remains NOT RUN, including Heroism and prepared-slot reuse. [Exact identities, first failed attempt, correction, commands and next action](RELEASE-0.6.10-RECORD.md). Earlier campaign/feature records below remain historical.

> **PR #19 P2 correction, 2026-11-04:** branch `codex/kingmaker-buff-planner-cast-available-default`, product `590a96faccb0492ed494faea24c6b4606bc79b4e`, version 0.6.9 (unreleased). An accepted run now owns its reporting snapshot independently of later no-op/refused attempts. Both-mode reproduction: 2/2 before correction; committed Windows focused checks 48/0, source 47/0, build 1/0, guarded helper 6/0. Native acceptance NOT RUN. [Evidence and exact next action](CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). Earlier receipts below retain their original source identity.

> **Active mission: Cast available default, 2026-11-04.** Branch `codex/kingmaker-buff-planner-cast-available-default`; product `3feceb5087bc7eeb5d85da095cec3841c622f883`, version 0.6.9 (unreleased changes). Format 6.5 migrates the old strict default once. Shared game-log feedback is noninterrupting. Focused 88/0, source 47/0, Release build 1/0; native acceptance NOT RUN. [Exact commands, evidence, limitations and next checks](CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). [Draft PR #19](https://github.com/howardreith/KingmakerBuffPlanner/pull/19) is open through the tested guarded helper (6/0). Next: PR review and separately selected native checks. No merge, release, live install or save change. Earlier campaigns below remain historical.

> **Stable 0.6.9, 2026-11-04:** owner-requested release published as Latest from c206b78. Complete offline 653/0, source 47/0, publisher gate 8/0, deterministic build 3/0 and downloaded package 6/0; public hashes/tag/version match. Native acceptance NOT RUN and the Heroism gameplay report remains open. [Release receipt and source-contract correction](RELEASE-0.6.9-RECORD.md).

> **PR #18 reporting review, 2026-11-04:** tested HEAD e1e35c9 (0.6.8) retains actual native spending/route evidence alongside confirmation diagnostics. Official baseline 0/3; corrected focused 42/0, source 47/0, build 1/0. Heroism gameplay repair remains open; native work first needs an executable Heroism/sentinel recipe and passing frozen-build selection before an allowance. [Correction evidence and handoff](HEROISM-REPEAT-CAST-REPAIR.md#pr-18-review-correction-preserve-spending-route-evidence).

> **Heroism investigation, 2026-11-04:** tested HEAD 5b384ef (0.6.8) corrects misleading absence diagnostics and preserves Animated confirmation detail. Stateful production-path coverage and neighbors pass 39/0; source 47/0, build 1/0. The reporter's gameplay repair remains open; native Heroism rows NOT RUN, exact-candidate allowance absent. [Checkpoint, evidence and next action](HEROISM-REPEAT-CAST-REPAIR.md).

> **PR #17 input review:** product 8de9e8e removes the confirmation navigation-restore conflict and suppresses workspace keyboard input through native description closure. Source 47/0, build 1/0, focused 39/0; native acceptance NOT RUN. [Review checkpoint](CLEAR-PLAN-REVIEW-CHECKPOINT.md).

> **Clear plan, 2026-11-04:** current casting workspace now clears all authored routines through one undoable autosaved edit, with a scoped parchment confirmation and keyboard/controller input guards. Product 4aac21c; source 47/0, build 1/0, focused 69/0. Native acceptance NOT RUN. [Checkpoint and evidence](CLEAR-PLAN-CHECKPOINT.md).

> **Current full-controller assignment:** readable workspace, real native card,
> controller-only authoring/search/recovery are mandatory, not deferred. Local
> product69a48a4/.4 implements these source paths, focused64/0 and deterministic
> packaging PASS. Assignment IN_PROGRESS: F01-F10 NOT_RUN and the guarded no-cast
> controller observer route unfinished. [Receipt](CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.4.md).
> Historical records below keep their own scope/artifacts and qualify no new bytes.
>
> **Current 0.5.1-rc5 preparation:** exact packaged source `ec3d5f8` makes the
> full native planning sequence executable on the three-recipient/one-seed
> fixture and adds the explicit guarded windowed-1920x1200 request with Unity,
> native-record, PNG, game-settings and physical-display correlation. Focused
> results are display 10/0, launcher 28/0 + 8/0, hashing 8/0, selected source
> 43/0/build 1/0/behavior 32/0 and package 4/0. ZIP
> `63c12d519dd49d514f6ddd31ea0514b9a8af5644680aa1dde82ddc77e63bfb03`
> is frozen. The selected first purity prerequisite failed on a newer physical
> 1920x1080 state before launch; no runtime or visual PASS exists. See the
> [rc5 decision receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md).
>
> **Current 0.5.1-rc4 successor:** exact packaged source
> `19e2e777261ff7887f0b8f62c8adcc75161220c5` adds an opaque backing beneath
> the approved Resources PaperSlip and makes the native observer reserve two
> recipients before its continuous-assignment probe. These are the only product/
> observer changes arising from the retained rc3 game run. Focused results are
> source 43/0, build 1/0, native UI 11/0, hash helper 8/0, launcher arguments
> 26/0 and package 4/0. ZIP
> `1a38d33439392a9c1da5202c1537357213177432e8bca174b550c88ab0c68036`
> is frozen and **NOT_RUN**. See the
> [rc4 decision receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC4.md).
>
> **Current 0.5.1-rc3 preparation:** exact packaged source `debd406` corrects
> open-boundary/frame-end attribution, adds targeted Resources timing, and
> extends the guarded shared/Powerful Change qualification through strict then
> remembered Cast-available behavior. Focused results are source 43/0, build
> 1/0, behavior 20/0, reader 7/0, harness 38/0, launcher 26/0 + 8/0 and package
> 4/0. ZIP `0d30c7fa430e618be1b7d871c68bdc894b79206018771b17b90ca9b8d3037e62`
> is **NOT_RUN**. See the [rc3 receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC3.md).
>
> **Current 0.5.1-rc2 review correction:** exact packaged source `e06d803`
> fixes the Resources native layer, separates inspection focus from edit intent,
> closes the same-caster exact-source draft leak, and makes recipient hints use
> the action's exact session decision. Focused results are source 43/0, build
> 1/0 and behavior 47/0; strict package validation is 4/0. ZIP
> `6e6a5822c771514981b4bd788398864c56f98df7fabf96e4479ad84cccbcaa27`
> is **NOT_RUN**, never installed and not published. See the
> [rc2 correction receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC2.md).
>
> **Current 0.5.1-rc1 human-feedback implementation:** exact packaged source
> `a4c4342e1296966cbae1d64eeb53b47f23265627` implements UX-01 through UX-06;
> final affected checks are source 43/0, build 1/0, protocol 101/0 and package
> validation 4/0. ZIP
> `2e4e1a9fe3fd56eaf11eac39f09132be18c3358ebc9aee45f3b6fad8e8d2ffbc`
> is **NOT_RUN**, never installed and not published. Before/after timings,
> architecture, per-UX evidence, limitations and the exact deferred live batch
> are in the [human-feedback receipt](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC1.md).
>
> **Current October 13 native UI result:** exact source `dfbaa5f`, ZIP
> `2e2dbe33cb4ccb65762829042e5f96076882c3030dc3bc24e1df5fff51e31501`,
> and DLL
> `63f5749780fa2e30491318b91b8222e8184f882a2e6de1f4c611d51e3d512bf9`
> completed both selected purity windows and 17 guarded game observations with
> clean restoration. Exact implementation behavior, visual review, RunIds,
> acceptance, and remaining owner observations are in the
> [final evidence record](NATIVE-UI-FINISH-0.5.0-FINAL-EVIDENCE.md). Publisher
> v5 remains INTERRUPTED at a read-only boundary and its aggregate is not claimed.
> The tested ZIP is published as human-review prerelease [v0.5.0-rc.1](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.5.0-rc.1);
> older status banners are historical.
>
> **Active October 12 native UI mission:** the b6016c7 0.5.0 package is validated but NOT_RUN; its exact-byte eleven-action full-history purity is supervised. The earlier 624b5e9 native two-size runs remain historical, and its physical boot request failed before result but was restored cleanly. Acceptance remains PARTIAL. See [current protocol repair checkpoint](NATIVE-UI-FINISH-0.5.0-PROTOCOL-REPAIR-CHECKPOINT.md). Earlier records retain their named inputs.
> Current screenshot repair: clean source 7410f92/version 0.5.0 has a validated
> local package and focused offline capture checks; new game observations remain
> NOT_RUN and receipt stays PARTIAL. Old frozen gate is now recorded FAILED;
> required live-purity cost exceeds the ordinary budget. Exact source/artifact
> provenance, history and next selected observation:
> [capture checkpoint](NATIVE-UI-FINISH-0.5.0-CAPTURE-CHECKPOINT.md).

> October 11 Codex development checkpoint: workflow merged at `0463f553a859ecc195f862fba9632ee91586e08c`;
> native UI observer source `673d1e3a62356af3d1b4d5dcbd19f233fd521734`, version 0.5.0.
> Focused checks pass; new observations are NOT_RUN in game. The fallback below
> remains built from 4dbfa33 with its original PARTIAL receipt. See the
> [current review checkpoint](NATIVE-UI-FINISH-0.5.0-REVIEW-CHECKPOINT.md).

> 0.5.0 native UI finish candidate (unreleased): product `4dbfa33e1b36bf59bc9bb1a4ac3ebde860c52302`, standard package `cf658914130a010d7525ee47bc41a1f5c05f9bcde929852a1e31430ab3be8fcb`. Per-ID statuses, runs, evidence and remaining items: `docs/NATIVE-UI-FINISH-0.5.0-DELIVERY.md`.
> 0.4.2 owner-test candidate (unreleased): product `7a0842f1ee5a343b98e5499ef7726bb321e41f40` (after the PR #7 review corrections), package `0adad29d9d79568efa79fc3c2cb11cdfffe3d7b82384099bbd0cf7fe4ae0d98a`. Evidence, NOT RUN items and the owner test list: `docs/OWNER-FEEDBACK-0.4.2-HANDOFF.md`.
> 0.4.0 owner-review candidate (unreleased): rc4 `009b6ddab80a5e70d7469962986c38222961f4ba`, package `4be8a0b7dbf150d762350a88aa6a00eafac391fe0ac0e541d85dd53618f63adb` (rc3 `c452e01` superseded after the lead review). Packages, evidence and the owner checklist: `docs/REMAINING-WORK-0.4.0-HANDOFF.md`.
> Unreleased WP2A candidate: ordinary blocked runs focus the first blocking casting; HUD refusals open directly to it. Previous/Next navigate current blockers without editing or saving. Repairs recompute through the compiler/gate. Global refusals stay global; Ready Casts Only remains an explicit fallback. Duplicate and Reload leave problem inspection; group summaries identify known origins. Review corrections are implemented and regressed. Qualification belongs to the exact manifest, complete source gate and fresh guarded runtime completion; see the dated checkpoint and required records in [WP2A evidence](../docs/WP2A-NOT-READY-NAVIGATION.md). Historical 0.3.0 evidence below is unchanged.

# Implementation Report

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

## 0.0.19 Instant Share Transmutation integration

The reported path was an Instant routine whose Share-enabled personal
Transmutation spell reached an ally through ordinary animation. The local
baseline confirms why: the Share snapshot set `RequiresNativeCommand=true`,
the Share targeting modifier independently returned
`NativeCommandRequired`, and `HybridCastExecutor` treated either as mandatory
Animated. Directly triggering `RuleCastSpell` was not a valid flag-only fix,
because the provider enrolled Brown-Fur transactions from a
`UnitUseAbility` constructor and later rule hooks only attached to an existing
transaction.

The companion provider now exposes a narrow public version-1 handle. `Validate`
and `Begin` reuse the existing live intent observation and cast policy. Begin
reserves through the existing coordinator and retains Share targeting and
Supremacy scopes before the exact rule is constructed. Harmony rule hooks bind
the exact `AbilityData`, recipient, rule, execution context, and process;
commit uses the existing exact reservoir debit and Powerful Change modifier
path. Process-terminal release performs the same transaction-scoped cleanup.
Pre-rule cancellation rolls back only that reservation; commit rejection blocks
the rule and creates no source-spend suppression residue.

Buff Planner discovers this contract only by bounded reflection and publishes
the direct capability on applicable Share and Powerful Change snapshots. A
complete-set policy prevents stale flags or mixed providers from disagreeing.
Instant execution prepares the native toggles, revalidates, begins the provider
transaction, triggers one rule, calls `CompleteRule`, and only then invokes
native `Spend()` on the original source when provider commit and the established
UMD policy allow it. The provider's reservoir is never planner-debited.

Behavior coverage uses production policy/coordinator models: supported Share
selects Instant direct execution; four recipients get four effects and four
exact spell-source spends; Share-plus-Powerful costs eight reservoir points
across those casts; a fifth ordinary buff still executes; explicit Animated,
self/ordinary Instant, and native/manual provider paths remain unchanged;
legacy provider capability remains Animated; rejection cannot cast or spend;
delayed completion, cancellation, and cleanup failure retain or report state.

Work began from clean primary/provider baselines
`622760c9aeb1d2f583652bb71d391956b4a6576b` and
`6874dc15a27ded132456dbdd480f47c794543a05` on isolated
`codex/share-transmutation-instant` branches. Primary implementation commit is
`95b723da35046f5b1fa1c229ee3e318a0aaedf38`; provider API commit is
`a788d2269fcc4aaa24f8c49f820257ceb9cf7403`. Results are planner 148/148
behavior, 42/42 source, 8/8 harness purity, 4/4 package, and 5/5 deployment
WhatIf; provider 1393/1393 domain, focused source validation, exact-reference
compile, 87/87 compiled-contract inspection, strict package validation, and two
deterministic packages. Final clean Planner artifact identities belong in
`docs/QUALIFICATION.md`; save-backed gameplay is not inferred.

## 0.0.18 public release artifact

Exact release/tag commit `1477979fa8b44e220adc3ece0afc85581a8b5811`
passed the full source aggregate, Debug/Release builds, two deterministic
release builds, strict package validation, install/deployment/runtime WhatIf,
and guarded push policy before public publication. Annotated tag object
`31578aa531a4d49620d6cf3939c1689d366f986b` identifies public release
`https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.18`.

Independently downloaded ZIP SHA-256 is
`b81797f67b7a47b6caa8ee6bca327fdbfbe91571e38dc1ee7ce3486beac4c54f`;
packaged DLL SHA-256/MVID are
`4dec770681762893a77584cf83bc56e7a00d8bbe4e2fcbc6f6d843b2d0ad5f04` /
`2bd9bceb-1aab-4310-be32-34f661c3e3ff`. Publication did not add live-game
evidence: protected save inventory remains baseline=0/working=0 and no install
or launch occurred.

## 0.0.18 repeated sticky-touch execution repair

Mission start was clean `main`
`81df77847487683d1857f0a8f400a1a2781a6244`, version 0.0.17. Fetch proved
`origin/main` identical (ahead/behind 0/0). Work is isolated on
`codex/kingmaker-buff-planner-sticky-touch-instant`. Implementation and
regression commits are `0504474` and `1c0a409` respectively; the exact
pre-version-record HEAD is
`1c0a40948e2dea2c0aa905086db0a9b81a5d513e`.

The old provider builder equated every non-null sticky touch with
`RequiresAnimatedExecution`. Instant profiles therefore routed Freedom of
Movement to a normal queued `UnitUseAbility`. The animated operation observed
only the carrier command, then at most twelve effect frames. Installed
Kingmaker IL proves a non-self sticky carrier creates `UnitPartTouch` and a
second front-queued delivery command; initializing the next carrier removes
any previous held touch. Carrier-only completion could consequently advance
into and replace the prior delivery. That is the confirmed code/assembly cause
of interruption between iterations. No authorized save exists to prove why
the user's observed failure clustered around target three, so that frequency
is retained as runtime uncertainty rather than restated as measured fact.

The repair introduces explicit direct, sticky-delivery, optional animated
fallback, and mandatory native-command strategies. Safe beneficial touch
delivery enters Instant mode, derives the exact delivery `AbilityData`, submits
one `RuleCastSpell`, and invokes one `Spend()` on the exact reserved source.
Prepared resolution rejects unavailable planned slots; spontaneous sources
continue using one shared level pool. Source material/resource components,
conversion/variant/metamagic/spell parameters, UMD behavior, and opposition
links remain native. The executor waits for effect and transaction settlement,
blocks on uncleared residual state, and retains every enhancement lease through
cleanup.

Deliberate Animated execution now identifies the generated delivery command
within the submitted cast, distinguishes self delivery, and waits for carrier,
delivery, effect, and held-state settlement. Disposal interrupts only owned
unfinished commands and removes only the matching held touch. No global hook,
fixed sleep, direct `AddBuff`, inferred debit, blueprint mutation, gameplay-mod
reference, or Freedom-specific production rule was introduced.

Regression coverage added to the custom runner includes structural supported
and unsupported classification; the exact installed MVID/hash/member contract;
the catalog Freedom carrier/delivery/effect canary; Instant/native routing;
four delayed consecutive prepared targets with distinct and opposition-linked
tokens; four spontaneous targets; UMD/no-double-spend policy; complete animated
carrier/delivery/self/failure/timeout lifecycle; residual cleanup; exception
cleanup; and later-routine recovery. Existing ordinary Instant/Animated,
communal, variant, material, Brown Fur, rod, Infusion, and quick-result tests
remain green.

The exact product-bearing candidate commit is
`5111f52d0407e12a5c05614a1f7c6e0fa8378be3`. Final mechanical results are
source validators 42/42, protocol/domain tests 145/145, runtime-harness
filesystem tests 8/8, package checks 4/4, deployment WhatIf checks 5/5,
aggregate 1/1, Debug build 1/1, Release build 1/1, deterministic builds 2/2,
release builder 3/3, and install WhatIf 5/5. The strict validator passed the
exact local-only package 4/4:
`artifacts/release/0.0.18/KingmakerBuffPlanner-0.0.18.zip`, SHA-256
`b47698e66bc8b82ff916abc115b8d712799ab0b941b6525bbca1d60dca525029`.
Its DLL SHA-256/MVID are
`4c81954380b50612d1df65f9590fb4058f733dfa18cffb8905f11eaf0a67c4b0` /
`4659c6e8-41a5-4a11-a996-e64826c37c9d`.

These are not live Freedom of Movement evidence. The guarded no-save runtime
WhatIf passed without mutation; the save-backed Instant preflight stopped
before staging with `Disposable save ambiguity: baseline=0; working=0`. No save
was accessed, no mod was installed, and no game was launched. Candidate
version is 0.0.18 and publication status is local-only.

## 0.0.17 final local artifact

The exact product-bearing qualified commit is
`5976a4b5222c408f0b6c3c8fb3f5314c8db5c54f`. Its deterministic local-only
release ZIP is
`artifacts/release/0.0.17/KingmakerBuffPlanner-0.0.17.zip` with SHA-256
`e8991848e9d11168f2f7a4f6ea67a7ff233661e497e0d8867505f384286f963d`.
The packaged DLL is SHA-256
`0451807d8c0f7431467c2cb3be22ba4e20edc9b552bfb6f66445fd69128e8d01`,
MVID `983a62c2-5e63-4261-b7d0-996cbd836aaa`. Release construction passed
two deterministic builds and strict validation. It was not installed,
launched, pushed, tagged, or published.

Final guarded runtime WhatIf was pure. Save-backed preflight found no exact
baseline or working fixture and stopped before staging. Consequently the source
and contract results establish implementation correctness but do not assert
that Resist Energy, Remove Fear, Good Hope, native Share debit/cancellation, or
Infusion was observed in a live campaign.

## 0.0.17 communal, Share Transmutation, and Infusion update

Starting state was clean `main`
`f9cf2ac35535c8201dea7ef7f5172ebaa051e7ad`, version 0.0.16. Work is isolated
on `codex/kbp-communal-share-transmutation-infusion`; implementation checkpoint
`98d41723cec611a4d2a7528ac801bf7c3654bdb9` contains production code,
contract inspectors, and behavior tests. The reference checkout was verified
read-only at
`C:\Dev\KingmakerGunslingerLab\repo\KingmakerGunslinger`, remote
`git@github.com:howardreith/KingmakerGunslingerAndOtherTabletopRules.git`,
HEAD `06c4d998f160df75ad3be7bfcf3de7e415c631d4`.

### Communal regression diagnosis

The tint/portrait renderer was not missing. Commit
`6a9fab9e00176d62dafc7cd323b7ac211f6bfa34` introduced the still-valid
direct-versus-indirect presentation from planned
`ExpectedRecipientUnitIds`. Commit
`e3287d17d3a80bace0bd7dd6be18c32ec3e042ba` correctly replaced loose
blueprint flags with live `AbilityData.CanTarget` for personal/direct
legality; that safety repair was retained.

The first failing stage in the current real-provider pipeline was
`KingmakerProviderOptionBuilder`, not discovery, grouping, planning, or
rendering. The null-geometry/direct-target fallthrough first appeared in
`932da35cb6633031d4077e43df65ab659bc9bd84` when area grouping was
introduced. Commit `90e5f43ed0c3447a3f73ca799706d653aa4a67f7`
carried it into the current per-anchor map, which asked
`KingmakerAreaCoverageResolver` only about the selected
`AbilityData.Blueprint`. If a concrete selected variant carried its delivery
graph while the unambiguous `AbilityTargetsAround` geometry lived on its
declared source (or the graph was unreadable/contradictory), the resolver
returned null. The builder's subsequent generic `else` silently treated the
same structurally allied-area expression as ordinary direct
`AbilityData.CanTarget`. The resulting option had direct anchors and no
`RecipientIdsByAnchor`; consequently the planner produced only the selected
unit in `ExpectedRecipientUnitIds`, and the intact presentation had nobody
else to mark `COVERED`. Earlier tests injected already-normalized coverage
maps, so they bypassed this adapter failure.

The repair resolves the exact declared base blueprint as well as the selected
variant, proves their parent/variant relationship, and accepts exactly one
allied radius across those related graphs. Party actions still cover all valid
party members. Structurally allied areas compute distance per legal anchor.
Dead, hostile, untargetable, out-of-radius, hostile-area, ambiguous-area, and
conflicting-radius cases fail closed. There is no spell-name or communal-GUID
production rule. Exact catalog canaries—Resist Energy, Communal; Remove Fear;
Good Hope; and Protection from Arrows, Communal—are assertions on structural
evidence only.

### Effective targeting and enhancements

`EffectiveProviderOptionResolver` and `ICastTargetingModifier` are the new
authoritative application seam. The UI, persisted-target pruning, preview,
provider selection, and plan creation all resolve the active routine's exact
assignment and enhancement set. Execution resolves the immutable planned
provider again, acquires its native activation lease, and performs final
`AbilityData` availability/material/target validation under that lease. A
rejected preflight never creates a command and never redirects a Personal spell
to self.

Enhancement compatibility no longer means “different categories.” Explicit
groups enforce one metamagic rod and one Powerful Change score while allowing a
rod plus class feature and Share plus one Powerful Change choice. Usage is
grouped by `UsagePoolId`, summed by `UsageUnitsPerCast`, compared before any
reservation, and subtracted once from the plan-local forecast. The same
aggregate check is repeated against live values at execution. A one-point
reservoir cannot accept a two-point Share-plus-Powerful cast and no ledger can
become negative.

### Optional Share contract

The standalone assembly has no reference to KingmakerGunslinger, Tabletop Added
Rules, or Call of the Wild. The bounded compatibility adapter requires exactly
one loaded `KingmakerGunslinger` assembly with the expected native intent,
targeting, commit/debit, and Harmony patch surfaces. It then proves exact Share
feature `b7e929dac874cd22d173ee8f4fe0bfa4`, activatable
`8641e6c39ff133ad71f669e35e1ee688`, marker
`215a03a25c8ff8b76114bf7513869d6c`, and Arcane Reservoir
`3b775ee982444493b3de8f7bc31bd872` identities plus the feature grant,
empty marker, single never-spend resource component, activation type/group, and
caster ownership. It accepts only a genuine spellbook spell whose live
blueprint is Personal Transmutation and whose native pending-Share patch changes
`TargetAnchor` to Unit.

Share is an independent checkbox-style choice and defaults off. With it on,
native `CanTarget` decides willing relationships, dead/hostile rejection,
touch delivery, and Transmutation Supremacy's exact 30-foot boundary. Share
sets native-command-required and shares the reservoir forecast with Powerful
Change. The planner never invokes the provider's commit path while probing and
never subtracts reservoir points. On execution the provider's own transaction
spends one point for Share and one additional point for Powerful Change only
after successful commit. Per-activation-group cleanup avoids resurrecting a
consumed one-shot or suppressing restoration of an unrelated group.

### Alchemist Infusion and rejected theories

Exact Kingmaker IL confirms `IsAlchemistSpell`,
`AlchemistInfusion`, `TargetAnchor`, and
`CanTarget(TargetWrapper)` already implement passive Infusion targeting.
The planner had been suppressing that result by forcing every Caster-only
expression to self. The base option builder now permits live native target
enumeration only for the exact Alchemist+Infusion shape. There is no toggle,
enhancement ID, migration, or extra resource; the extract slot is reserved
once.

Rejected approaches were: changing the existing portrait tint; reverting
personal-target validation; matching localized “Communal”; maintaining a spell
GUID allowlist; opening all Personal spells; approximating Share willingness or
range; directly spending Arcane Reservoir; adding an Infusion toggle; adding a
gameplay-mod reference; or flattening conditional branches. Live save-backed
claims remain unverified because both required KBP automation saves are absent.

## 0.0.16 catalog/native-HUD maintenance release

The duplicate Arcanist provider defect originated before the UI: snapshot
enumeration accepted every `UnitDescriptor.Spellbooks` entry. The new optional
adapter proves the Call of the Wild preparation/casting relationship from the
installed component field contracts and filters only a `CanNotUseSpells` book
whose relationship resolves to another spellbook owned by the same unit. The
actual spontaneous companion remains keyed by its own spellbook GUID, including
when exhausted; ordinary Wizard/Cleric/Druid-style prepared books and legitimate
multiclass books are unchanged. Execution refuses a structurally excluded key
as a second boundary.

The catalog previously treated any discovered `ContextActionApplyBuff` leaf as
enough, allowing a temporary technical marker to make reactive recovery appear
as a planner buff. Discovery now emits explicit restorative action nodes for
the installed healing/restoration/removal/resurrection/dispel action families.
The classifier retains conditional paths and rejects only a restorative branch
without substantive safe persistence, emitting deterministic reasons including
`instantaneous-restoration-without-substantive-buff` and
`reactive-restoration-marker-only`. Therefore Lay on Hands is rejected for its
shape rather than its name, class, or GUID; a restorative adjunct followed by
real protection remains eligible.

The reported communal gaps were propagation gaps: broad targets were not
represented as anchor-specific recipient sets in the planning option. The
conservative area adapter and `RecipientIdsByAnchor` mapping now drive setup
portrait coverage and mass grouping together. Protection from Arrows, Communal
and Good Hope are regression fixtures, not production conditions.

Routine card overlap is presented from existing saved assignments as compact
L/I/S chips. The active routine is emphasized and other configured routines are
visible with textual hover explanations; removing a routine's final target
immediately removes its chip.

The HUD no longer invents a brown tile, bright-gold baked icon, inner frame,
lower accent, or black tooltip. It captures and applies the exact native
formation-button visual contract, tints white alpha-mask glyphs through the
native icon treatment, uses the native parchment `TooltipTrigger`, and plays
the inspected `UISoundManager` `CharacterScreenOpen` path only through the
successful setup transition gate. Runtime evidence now validates those native
contracts instead of the retired visual constants.

Initial source `90e5f43ed0c3447a3f73ca799706d653aa4a67f7` passed deterministic
builds 2/2 and release builder 3/3. The guarded publisher then rebuilt exact
merge commit `2628738dbae09051ebce467fd35c2da6dd27f58d`, repeated the source
suite and deterministic release, pushed annotated `v0.0.16`, and published
`https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.16`.
The published ZIP/DLL/MVID are
`0f46a16cd7210a9be4d92138bad5135b32f5017b5c270b353309f7036f8a44f6` /
`4c7249ad7a953522ea755e8bb46c5b89b136b9479a7360440526f417fb171597` /
`49488746-8fa8-46b0-827e-7a73cc00f1af`; an independent download matched. Guarded
install `published-0.0.16-final-install-20260831` installed those exact bytes,
preserved planner settings, and verified all other mods unchanged. No game was
launched; the absent exact guarded save pair still blocks live acceptance.

## 0.0.15 release preparation

The completed buff-catalog/caster-controls maintenance is packaged as 0.0.15
because 0.0.14 is already public. This is a product-version and release-notes
advance over the implementation described below; it adds no persistence schema
change or dependency. The exact-provider policy continues to use schema 4
`Banned`, `Priority`, and `MaximumCasts` fields.

The owner explicitly authorized final commit, merge to `main`, guarded push,
and a new public release. Preflight found synchronized local/remote main at
`011a57ff0565b5954745a8b0e742726a74b4315f`, authenticated owner
`howardreith`, and no existing v0.0.15 tag or release. The release process will
retain the documented baseline=0/working=0 save-backed qualification boundary.

## 0.0.14 buff catalog/caster-controls maintenance

Implementation checkpoint:
`ec718fa96ae1cbbb1feeb5b3acd1900e867b699a` on
`codex/buff-catalog-caster-controls`. Final qualified implementation/record
HEAD is `ce7099b089440e40716cbbd39c4e377c4fbe21c2`; the subsequent handoff
record commit is documentation-only.

The lower-left result was produced by an owned `Feedback` Text created by
`BuffPlannerHudButtonController` and fed by
`BuffPlannerUiRoot.PresentQuickResult`. That object, its root, timer,
presentation method, timeout polling, and composition-root call are removed.
The complete `QuickExecutionResult`, callback instrumentation, planner-local
footer, and `Routine UI result` UMM diagnostic remain.

Unowned children appeared because every declared
`BlueprintAbility.Variants` child was marked eligible once a parent source
was owned. Exact Kingmaker 2.1.7b action-bar IL instead constructs child
`AbilityData` from the parent context and calls `IsVisible()`. Discovery and
execution now share that exact native visibility gate. Direct concrete sources
remain owned. Exhausted slots/resources remain cataloged but unavailable
because `IsAvailableForCast` and `GetAvailableForCastCount` are deliberately
not ownership tests.

Non-buff false positives came from erasing area disposition and allowing a
non-harmful persistent marker to rescue offensive actions. The action graph
now preserves allied/enemy/ambiguous areas, damage actions, delivery
components, and action paths. Only a persistent beneficial payload on a proven
safe recipient branch qualifies. Hidden carrier/activation/cleanup markers do
not rescue damage or hostile delivery; a structurally substantive hidden
self-buff remains supported.

The selected panel now has a clickable Caster Policy summary and a blocked,
scrolling modal with one row per exact provider. Rows show portrait, caster,
spellbook/source identity, spell level, casts remaining/At will, transient
unavailability, enabled state, order, and maximum per run. Buttons provide
Use/Do not use, Earlier, Later, Unlimited/1/2/etc., Reset Automatic, and Close.
Changes save immediately and regenerate the preview. With selected targets the
summary reports actual planned caster counts; otherwise it reports configured
policy. All-disabled or insufficient-cap plans remain unfulfilled and emit
structured policy-refusal diagnostics. A preferred provider may also be
capped, and a Blur cap cannot affect the same caster's different ability.

The existing provider-preference fields and schema 4 are retained. Nullable
Automatic/Unlimited values now deserialize explicitly, positive numeric values
are validated, and stale provider keys remain exact ignored data.

Regression coverage grew from 112 to 119 protocol/domain tests. Current
implementation-checkpoint gates are source 38/38, protocol/domain 119/119,
runtime filesystem 8/8, package fixture 4/4, deployment WhatIf 5/5, aggregate
1/1, Release build 1/1, deterministic builds 2/2, and release builder 3/3.
Final qualified local-only ZIP/DLL/MVID are
`239eb9de3657de030c88dabfffeaa3fab344ec01e8d561e6649281d7a9cf0571` /
`6fe6d6837f5155b5ad1b1cdd1e64d47974cadbab44a824efa42dc0edea48b4d6` /
`80732098-e9da-45b2-b402-7b4ca6f52752`.
Full evidence and rejected approaches are in
`planning/BUFF-CATALOG-CASTER-CONTROLS-EVIDENCE.md`.

## 0.0.14 release result

The qualified implementation was merged without history rewriting and released
from exact commit `1ad148780d801d63d7ab40e52bba94b7c4627b47` as annotated tag
`v0.0.14`. Public ZIP/DLL/MVID are
`a319a7f18aa7a20e47282fdf5b10dfee0adafd355677cf870a7fbb065028484b` /
`4602cfe124470f5b5e5d336018ddc51a474cd931b2327e58d58eac299e4bc5bf` /
`9f2db5b0-f61b-41c5-a3f7-54bc0296e3fe`. The remote asset digest, checksum file,
and independent download agree; the downloaded package validates 4/4. Release:
`https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.14`.
This publication does not claim the save-backed manual rows documented below.

## 0.0.14 complete spell names and selectable variants

The prior variant expansion called `AbilityData.Variants`. Reflection-only IL
inspection of the exact installed Kingmaker 2.1.7b assembly proves that getter
returns `null` and `InitVariants()` is empty in this build. The parent blueprint
does expose its declared `AbilityVariants.Variants` array. The game-supported
child constructor copies caster, fact/spellbook, and metamagic context and sets
`ConvertedFrom` to the parent data; spell level, cast availability, and
`SpendFromSpellbook()` delegate through that parent. This disproved the prior
assumption that runtime variant data would be pre-expanded by the game.

The implementation adds a central game adapter for parent/child materialization
and exact resolution, a Unity-free variant catalog/formatter, and a stable
variant aggregation identity. Spellbook known/custom/prepared enumeration and
fact/resource enumeration now expand declared children in blueprint order and
run every child through the existing structural buff discovery. The parent
container is suppressed. Animated and Instant paths resolve the requested child
from the matching parent spell/fact context and never select the first sibling;
native `AbilityData.Spend()` still executes once.

The exact local native catalog establishes five useful children for each of
`Resist Energy` and `Resist Energy, Communal`, including Sonic. Their declared
orders differ and are preserved. Communal children carry
`AbilityTargetsAround`; this is normalized as area recipients and planned as
one mass cast from a valid caster anchor. No spell name or energy-name allowlist
drives inclusion.

The presentation layer now renders names such as `Protection from Arrows,
Communal` without abbreviation. Catalog cards measure wrapped localized text,
grow only the affected row, and reflow availability/configuration controls.
Selection and description names wrap and retain the same complete model text.
Search matches both complete parent text and concrete distinguishing text.

The behavior suite adds 17 regression cases covering full-name layout,
ordinary and five-child expansion, parent suppression, stable identity,
deduplication/order, Communal distinction, search, persistence, ambiguous legacy
loading, parent-backed availability, exact-child planning, single consumption,
non-variant behavior, icon fallback, and non-English formatting. Current
engineering gates are source `34/34`, protocol/domain `112/112`, runtime
filesystem `8/8`, package fixture `4/4`, deployment WhatIf `5/5`, aggregate
`1/1`, and Release build `1/1`. Feature checkpoint is
`932da35cb6633031d4077e43df65ab659bc9bd84`; clean release-source checkpoint is
`a78869c329e39734cd77f4b587d3d97b05fede70`. Two clean-head builds reproduced
the exact DLL and ZIP. The local-only release ZIP SHA-256 is
`182a597b899875851bd4f6e125a7222018a86bdf7688d455bcf750a512f4e5cd`;
DLL SHA-256 is
`7c6ce2b7bf79fd24625d0d6263d36803a4ec1cd7a873be211fa569d877811fae`;
MVID is `9896cd99-f01e-44c5-afe3-980ca1d043b9`.

## 0.0.13 Brown-Fur Powerful Change compatibility repair

The exact `Enhancement: None available` result was produced before the view:
`KingmakerCastEnhancementAdapter` discovered only `MetamagicRodMechanics`, and
`CastEnhancementSnapshot.IsApplicable` rejected every non-rod category. No
Powerful Change capability, qualified spell, option, or runtime toggle ever
entered the model. Persistence, deduplication, resource filtering, and the view
were not removing a previously discovered option.

Read-only inspection of the installed environment established that Call of the
Wild supplies the Arcanist contracts, while a separately optional module
publishes Brown-Fur and its stable blueprints. The live implementation uses one
level-3 feature, six native score activatables, marker buffs, and one shared
Arcane Reservoir. Its cast engine qualifies genuine Transmutation spells from
the exact Arcanist spellbook by positive ability-score carrier semantics and
starts its transaction at native `UnitUseAbility` construction.

The repair adds a fail-soft compatibility profile and live contract validation,
structural buff-component classification, class-feature applicability and
rejection reasons, shared usage-pool allocation, native toggle preparation,
mandatory command routing, one-shot cleanup, and focused
`[KBP][Enhancement]` diagnostics. Bull's Strength qualifies through its native
`AddStatBonus` Strength +4 Enhancement carrier; no spell name or spell GUID is
hard-coded. Other ability-score transmutations and supported polymorph carriers
follow the same policy.

Implementation/test checkpoint commit:
`650605aaf2c1c1f7272893074b5e7ad7ed9a9224`. Release version: `0.0.13`.
Exact release/tag commit:
`3c329cfff3530fe8397012565c238a81d55cec1d`. The published package
is `artifacts/release/0.0.13/KingmakerBuffPlanner-0.0.13.zip`; ZIP SHA-256 is
`67768176032d6d980f09b708a636dfa8f07e5b052530deb327d833e8e4882d96`,
DLL SHA-256 is
`b41f31da57f9b7ee69a4e693792bf4bb1a6f7e5ea7dbff0e723c72f24d02bf86`,
and MVID is `995ed895-bb45-412c-b626-692816b1f833`. Cross-mod numerical behavior
remains an explicit in-game acceptance item rather than an automated claim.
The guarded local installer replaced the earlier diagnostic UMM binary with
these exact published bytes, preserving settings and verifying every unrelated
mod unchanged. Public release:
`https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.13`.

## 0.0.12 HUD lifecycle repair

The 0.0.11 performance fix correctly replaced per-frame global discovery with
one-shot invalidation, but `ObserveHost` consumed that request before it knew the
result of `TryInstall()`. The Boolean result conflated temporary native readiness,
a newly created provisional row, a pending row, and stable installation. The
candidate's later 120-frame self-expiry could therefore remove all four buttons
without notifying the unchanged outer HUD gate.

The repair keeps invalidation-driven scoped discovery and replaces the Boolean
contract with typed attempt and candidate outcomes. Retryable inner readiness is
paced at one attempt per 30 frames while the known outer HUD remains active.
Candidate creation suppresses redispatch until validation reports installed,
expired, or stale. Expiry and stale-anchor outcomes re-arm the same-host request
after the settling interval. Unload and disable suspend host observation until an
explicit load or enable resume, closing the log-proven path that constructed a
candidate after `OnAreaBeginUnloading`.

Installed state now validates the complete held hosting chain against the current
`StaticCanvas.HUDController`: owned root existence, parent, activity and exact
native-cluster parent; inner controller and cluster existence/activity; outer HUD
existence/activity; hierarchy membership; and raycaster activity. The check is
constant-time and never calls a hierarchy search. If it fails, only Buff Planner
objects, sprites, textures, listeners, and pointer registrations are released.
The next bounded attempt locates the current inner controller beneath the already
known active outer host.

Deferred placement/glyph/raycast validation is retained. A pure 120-frame
validation gate makes expiry deterministic; the first failing predicate is no
longer overwritten by later successful checks, and changing geometry values do
not cause per-frame log spam. Root diagnostics now report lifecycle state,
request/retry/dispatch counts, host/anchor/cluster identities and activity,
attempt/candidate outcomes, hosting failure, and last validation failure.

Source-only checkpoint after implementation: source 34/34, behavior/protocol
91/91, runtime-harness filesystem 8/8, package 4/4, deployment WhatIf 5/5, and
aggregate 1/1. Exact source `083dfbfcf651d44bb01b302ccbbabac823e236e9`
passes deterministic release packaging 2/2 with ZIP
`eabb4785be75129cbc6cffcab030afc9e4afac32957fb7b82af2c16b0e0ac72a`, DLL
`6db3693e0ba38b3672bd0eac36b06df6e5965de29a3e78f9b97513c6accfe9e1`, and
MVID `920b3246-e7f7-4818-92f4-e54294ef2db0`.

Fresh no-save performance passes 9/9 at 50.493/88.780/90.896 FPS with all 18
moving-camera samples at 90.710-90.896 FPS, zero global HUD searches, zero
absent-HUD installation dispatches, and 2.715 microseconds of steady
`UiRoot.Tick` work per frame. Native and Call of the Wild catalog/Harmony runs
pass 12/12 and 26/26 and restore exactly. An unchanged repetition is retained as
an honest first-startup-bucket threshold miss at 49.810 FPS; every moving sample
remained at least 88.940 FPS and the threshold was not changed.

Guarded save-backed automation remains unavailable because the exact authorized
inventory is baseline=0 and working=0. The owner subsequently tested the exact
guarded-installed build in a campaign and accepted the repair. Its fresh log
shows one candidate staying pending while the loading screen owned the raycast,
then the same candidate installing with four buttons/four listeners after 57
validation frames; Setup presentation also validated and opened. This is the
missing human lifecycle proof, while unexecuted automation rows remain honestly
unexecuted. Exact evidence is recorded in
`planning/HUD-LIFECYCLE-0.0.12-HUMAN-ACCEPTANCE.md`.

The accepted repair was merged and released from
`a48bfae2185a50f1c50d9151666e0b5ce0a0bc3e` as `v0.0.12`. The guarded
publisher repeated every source/package gate and two deterministic builds. The
published ZIP SHA-256 is
`1cbb2b215a78ab4dea2af5c99ebae211fe21e1f3532eb1865af3420a90ea8494`;
the DLL SHA-256 and MVID are
`1964b0220fd0ddd4a15009900a30ee3ec3af83c4d90b022eebb87d27cde03cac`
and `3947e19e-fd3b-4b11-95d8-8a1b360cf9a4`. A fresh downloaded asset passes
strict package validation and the exact published bytes are guarded-installed
with settings and non-planner mods preserved. See
`planning/HUD-LIFECYCLE-0.0.12-RELEASE.md`.

## 0.0.11 test-process crash correction and release

The popup was not a production-mod failure or an orphan process. The source-only executable reused `RuntimeTestProtocol.EvidenceRoot` for disposable protocol fixtures, then called `Directory.CreateDirectory` before its test/cleanup exception boundary. A restricted direct launch therefore let `UnauthorizedAccessException` escape `Program.Main`, which Windows surfaced as CLR exception `0xe0434352`. The same exact binary passed when allowed to access that external root, and no asynchronous, child-process, finalizer, duplicate-binary, or stale-worktree path existed.

Commit `f6bbe648e0311e8b0022ec9810b533fc66cc6502` adds a test-only injected root beneath a unique temporary boundary while leaving the production root and its containment checks unchanged. It adds a production-boundary regression, completes resolver and filesystem cleanup before printing PASS, and catches only the entry-point infrastructure boundary to report stderr and exit 2. An intentional unwritable-temp check exits 2 without a Windows popup; it is neither swallowed nor converted to success.

Current remote-main work was integrated without redesigning the human-qualified performance fix. Release/tag commit `3661f5c31a1060bca67758c2369b2ef361a339c9` passed 86/86 protocol tests and the complete guarded publisher with no new crash events. Published identity is ZIP `89cbebd2a1eb594d2307c4388c19588e1d4ea9c845284d36081c3e72d492795c`, DLL `95f484907f9a1008798e3557e46212faa1e41406bccf9d109d78e1921e9d46c6`, MVID `bf949174-0601-4822-a121-9c9d9c14597f`.

## 0.0.11 runtime performance repair

Version 0.0.10's retained root called `BuffPlannerHudButtonController.TryInstall()` from every `Main.OnUpdate`, even while all planner windows were closed. With no campaign HUD, `TryInstall()` called `UnityEngine.Object.FindObjectOfType<IngameMenuController>()` globally on every frame. The exact unfixed diagnostic build spent 18,874.614 ms in 228 searches over 20.080 seconds and averaged 11.358 FPS. Suppressing only HUD discovery in the same DLL produced 1,787 frames and 89.234 average FPS.

Commit `f23a07b7560b2aa4cd7b3d1635436c3abffd575a` replaces that loop with dirty invalidation and exact-host observation, then bounds the lookup below `StaticCanvas.HUDController`. Fixed normal-path runs averaged 89.236 and 88.671 FPS under the local 90 FPS cap, with zero HUD searches during 18 moving-camera samples. A later exact checkpoint repeated 89.237 FPS average and exact restoration.

The static audit rejected frame/timing mutations, catalog/provider polling, full-screen UI construction, file/profile IO, infinite coroutines, and pointer/camera Harmony patches as causes. The runtime values stayed target 90, vSync 0, time scale 1, fixed delta 0.02, maximum delta 0.04, and capture framerate 0. Pointer/camera patch invocation counts were zero in the menu; hotkey isolation was negligible relative to the 82.78 ms average global search.

Deterministic gates pass 32/32 source, 78/78 behavior/protocol, 8/8 filesystem, 4/4 package, and 5/5 deployment WhatIf. Native discovery passes 12/12 and Call of the Wild passes 26/26 with zero KBP Harmony overlap. Exact evidence, rejected experiments, and remaining save-backed boundary are recorded in `planning/PERFORMANCE-REGRESSION-ROOT-CAUSE.md` and `docs/QUALIFICATION.md`.

No 0.0.10 artifact was changed and no public release/install action was taken.

## 0.0.10 visual clarity and plan communication — guarded-installed for human acceptance

Final release source/package/DLL/MVID are `14719e816c31d4efadf829733d499774c6f5e741` / `46d741b7dd16120e5687069c215a5cc270b9ec1e8430fd764dd36a2bdb05f013` / `bcd6ed91e4d6898dec74e69f501389adb15728cd03fe0a0915522e5a1a18c55e` / `8bb28075-83cf-41d2-ad3d-e883886c4961`. Exact-source Animated and Instant passed 77/77 each; native passed 12/12; Call of the Wild passed 26/26; all four transactions restored exactly. Deterministic release packaging reproduced both ZIP and DLL twice. Guarded install `ui-clarity-0.0.10-final-install` preserved settings, verified all non-planner mods unchanged, and installed the exact release DLL/MVID. No merge, push, or public release occurred.

The 0.0.9 mechanics remain frozen. This pass adds plan provenance and expected recipients to immutable planning results, then maps the selected consolidated card to five explicit portrait states. Strong green `SELECTED`, amber unavailable, light-green `COVERED`, red invalid, and neutral are deterministic and carry exact tooltips. Single-target and caster-centered negative cases are covered. The one-member authorized save cannot physically display a second covered portrait, so no automated multi-portrait cosmetic claim is made.

The selected-buff panel now shows `Available:` and `Planned:` for that buff, keeps both lines visible, and removes ambiguous coverage fractions/generic blocked counts. Prepared, pooled, at-will, and multiple-caster availability use existing provider/resource state. Effect-semantic consolidation and saved aggregate assignments are unchanged.

HUD row placement is derived from the native lower-left button cluster, and all glyph transforms use one centered safe-area contract plus centralized optical correction from sprite alpha bounds. Production hitboxes/listeners/input behavior were not changed. Text forensics removed the planner-only scaler and bound fixed-size legacy text to the native Arial/UI-Default path with unit transforms and post-layout pixel snapping.

Exact release source `14719e816c31d4efadf829733d499774c6f5e741` passed source 32/32, behavior 75/75, filesystem 8/8, package 4/4, and deployment WhatIf 5/5. Fresh-process exact runs passed Animated 77/77, Instant 77/77, native 12/12, and Call of the Wild 26/26; all restored exactly. Runtime diagnostics at the active 1280x720 configuration report native row alignment, all glyphs centered, zero native activations, zero nested planner scalers, zero fractional rendered text/card transforms, and Arial/UI-Default. Human visual acceptance remains mandatory.

## 0.0.9 UI polish and duplicate-source consolidation — installed for human visual acceptance

Final local-only release identity is source `f026a4a9974af8e4191ff7fb104e472f11c2016f`; package `471e86e0043b47bc899322b640fb448105bfc1689f796b56611ed5d980d4bbe8`; DLL `d66edcacedcfe9d862e5cd433e2e58166abbc5a5a5404b9b7c5d6fd39ae898a1`; MVID `174e2e17-9006-4667-b06d-85d372a2bb77`. Exact-source Animated and Instant runs passed 74/74 each; native passed 12/12; Call of the Wild passed 26/26; all four transactions restored exactly. The deterministic release reproduced the runtime ZIP byte-for-byte. Guarded install `ui-polish-0.0.9-final-install` preserved settings and verified every non-planner mod unchanged.

The accepted 0.0.8 screen and all execution/input contracts are frozen. The implementation begins with an effect-semantic aggregate card model: normalized effect GUID/kind/target/branch structure defines visible identity, while provider/caster/spellbook/resource and wrapper ability identity do not. Empty effects never merge and display names are not treated as mechanical identity. Earlier exact-source assignments will be rebound and unioned at catalog binding; the existing provider ranking will receive all member ability keys without adding provider UI.

The aggregate implementation retains every eligible ability key per card and extends only the request-to-provider match; the established provider order and shared resource ledger are unchanged. Catalog binding rekeys and unions legacy assignments once, while unsupported assignments survive untouched. Deterministic coverage proves one card for two provider-backed Resistance-style abilities, valid implicit alternate-provider choice, merged-target persistence round trip, and semantic non-merging of distinct mechanics.

Portraits now use explicit direct/indirect/neutral/invalid/unfulfillable tokens. Direct selections receive a dark-green surface, bright 4px green frame, portrait tint, full overlay, and `SELECTED` label; indirect party/area recipients use a lighter green surface/overlay and `COVERED` label. The grid uses symmetric 20px inner margins and 14px gaps. The HUD retains exact root/button geometry and actions while adding one non-raycast native-framed cluster backing, native button skins, inset antique-gold frames/accents, and more icon breathing room. Final deterministic gates are source validation 30/30, behavior 72/72, filesystem 8/8, package 4/4, and deployment WhatIf 5/5. Physical screenshots prove the direct state, balanced four-column geometry, and functional HUD treatment; the one-member fixture cannot show a multi-portrait indirect state, so that appearance and the overall cosmetic verdict remain human-gated.

## 0.0.8 four-column routine planner — implementation complete, human verdict pending

Final release source/package/DLL/MVID are `6e5d02b21e587db84f2c7e7d2a34a63bace3e942` / `22ce0c0e44c6f6b1f895199e58fe1afe5f639e6b38443e062fd6f4204ec8dbb2` / `593db3bb0ce76316840f94e52d4698c7cd2353bc2aa31610608368478bcdda4b` / `a8265c4e-e37d-4f54-a3e4-ee6578fdefa6`. Exact final Animated and Instant runs passed 72/72 each; native passed 12/12; Call of the Wild passed 26/26; all restored. The guarded final install preserved settings and every other mod.

The full-screen presentation was replaced rather than layered over 0.0.7. The production hierarchy now has top Long/Important/Short tabs, the allowed search/category/Selected only controls, a broad pooled four-column icon grid, a compact selected-buff/portrait/plan panel, one Settings surface, and one Apply action. Target portraits directly create or remove the selected buff assignment in the active routine; removing the last target removes that routine assignment. No alternate old layout, Add-to-routine listener, hidden-entry control, provider editor, technical filter, or duplicate mode control remains.

The automatic provider/planning and Animated/Instant engines were not redesigned. Schema 3 reveals legacy hidden entries and migrates F10 to configurable Ctrl+Shift+B. Exact Kingmaker input inspection identified `KeyboardAccess.Binding.InputMatched()`; the planner chord is polled by the existing update path and its B primary is suppressed from native bindings only for the exact Ctrl+Shift chord. HUD visuals return to the earlier dark tile/antique-gold treatment without geometry or lifecycle changes.

BubbleBuffs commit `f4871f763a23251284422ef0945a85e9f3fb788e` informed only the information design: icon-first multi-column browsing, selected-buff portrait targeting, routine readiness, and search/category hierarchy. No source, asset, shader, texture, or Wrath hierarchy path was copied.

Candidate physical evidence reached 72 assertions with real All=11, Spells=2, Abilities=9, Other=0 and routine-local Selected only Long=1, Important=0, Long=1. A sampled generated glyph stores the authored 0.960 red channel as the expected 8-bit 0.961. Exact release-source reruns and guarded installation are recorded in the final qualification checkpoint.

## 0.0.7 Kingmaker-native presentation refinement — automation complete, human verdict pending

Final release source is `2f125f9f1024692d83a1b2570209d1858d62eff1`; deterministic package/DLL/MVID are `9feed6dffa668812ed826c75b743d72892e6e8371b0f81585fb557aea8fcf453` / `bf8c72874377d56f91bcdb6daedaa8b28b340a948aee06583a32954d61b38927` / `966b7d8f-bd5f-46b9-beda-62774f82ccac`. The guarded 0.0.6-to-0.0.7 replacement preserved settings and verified every other mod unchanged. No merge, push, or public release occurred.

The successful 0.0.6 mechanics were frozen. Four independently regressed UI phases added: a centralized parchment theme; actual blueprint-icon cards; portrait-first target editing; and simplified filters, Settings, and Casting Source disclosure. No persistence schema/identity, discovery/classification, planning/resource, Animated/Instant, confirmed-effect, HUD isolation, modal lease, or live transaction behavior was redesigned.

The first campaign screenshot exposed unsafe stretching of otherwise correct native sprites. Large panels/cards now use centralized translucent parchment fills and restrained borders, while exact native buttons, portrait chrome, background, and font remain resolved with fallbacks. The corrected run shows 11/11 real icons, no fallback icons, one Casting mode control, no retired primary labels, readable Bless target/plan state, and advanced provider controls only after disclosure.

Versioned physical runs `ui-polish-0.0.7-animated-1` and `ui-polish-0.0.7-instant-1` each passed 71/71 in fresh processes, planned/submitted/confirmed Bless `1/1/1`, captured all five presentation states, preserved the profile assignment across reload, completed 20 reopen cycles, and restored Mods exactly. Native `ui-polish-0.0.7-native-final` passed 12/12; Call of the Wild `ui-polish-0.0.7-cotw-final` passed 26/26 with no planner Harmony overlap. Human visual acceptance remains authoritative.

## 0.0.6 live row rendering and Bless material correction — complete

The human-tested 0.0.5 screen proved discovery was populated but showed no list or details pixels. An independent same-Content canary also disappeared despite a live CanvasRenderer, valid geometry, alpha 1, Arial, the default UI shader, and correct canvas/sibling state. Both panes shared a `Mask` whose hidden source Image used alpha 0.001 with alpha clipping enabled; it did not reliably write the stencil required by child graphics. Keeping `showMaskGraphic=false` while making the source opaque restores the stencil without drawing the mask itself.

The existing row renderer already matched the mission fallback: fresh programmatic Unity `Button`, `Image`, `Text`, and `LayoutElement` components, a proven Arial font, readable opaque colors, and no custom shader. It was retained. Layout now applies the preferred height to the RectTransform and lets the vertical group control child height, yielding ten compact readable rows. The temporary canary was removed. Runtime qualification captures a real PNG and records the first five names and rectangles, selection/title, renderer cull/alpha/font/material/mask evidence, screenshot hash, and independent pixel-region measurements.

Bless exposed an unrelated generic validation bug. Kingmaker's native contract short-circuits `HasEnoughMaterialComponent` unless `RequireMaterialComponent` is true; the planner evaluated sufficiency unconditionally. Exact live Bless data is `require=False,item=none,count=1,hasEnough=False`. The new policy does not evaluate a non-required component and is covered by a deterministic callback test. In both final live runs Bless submitted, started, spent one prepared slot, and confirmed the expected effect.

Final identity and gates: source `e656812572adea8bc312419372b61ee8c4834e5a`; package `ce7492b2...`; DLL `6144256c...`; MVID `bff11809-aa53-42c2-8ab7-ef3564450e61`; source 30/30; behavior 62/62; two physical visual campaigns 71/71 each; native 12/12; Call of the Wild 26/26; deterministic release 2/2; package 4/4. Guarded installation preserved settings and all non-planner mods. No merge or public release occurred.

## 0.0.5 catalog, HUD input, quick action, and tooltip repair — complete

The authoritative human verdict was a partial pass: live bootstrap and the opaque F10 planner worked, but no catalog rows/details rendered, HUD clicks leaked into world input, quick actions lacked useful outcomes, and the tooltip flickered/offscreen. The repair preserved the bootstrap/modal and changed the four bounded failure paths only.

The populated live model was not stale: 18 raw sources produced 11 beneficial normalized entries and 11 providers. The earliest missing stage was post-binding scroll geometry. Explicit layout/content sizing plus separate filter/view-model/GameObject/active/visible diagnostics now prove 10 available rows, non-zero content and row bounds, and bound details. Binding failures are visible and logged; filtered and genuine empty states have distinct reasons and recovery actions.

The tooltip and feedback labels had participated in the HUD `HorizontalLayoutGroup`, shifting the hovered controls and causing enter/exit oscillation. They now ignore layout; the single tooltip is non-raycastable, bounded, wrapped, inward placed, and clamped. Exact 2.1.7b inspection showed world click and edge scrolling bypass Unity UI raycast consumption, so scoped pointer ownership intercepts only native pointer ticks and mouse-edge camera shift while the cursor is over registered KBP regions.

Quick actions now prove pointer receipt, one listener invocation, group/profile/configuration resolution, plan refresh, validation, execution/refusal, confirmation, and visible presentation. An unexpected coroutine boundary clears executing state and displays the full failure. The final controlled Bless run correctly reported `material-component-unavailable` before submission; it did not claim application.

Final gates: source 28/28; behavior/protocol 61/61; harness 7/7; package 4/4; deployment WhatIf 5/5; two physical campaign runs 69/69; native 12/12; Call of the Wild 26/26; deterministic release builds 2/2. Qualified source `390bb8b`; package `3eba3158...`; DLL `69992840...`; MVID `d2fed415-...`. Guarded install preserved settings and every non-planner mod.

## 0.0.4 live bootstrap recovery — complete

The installed 0.0.3 DLL was byte-identical to its release and UMM did invoke `Main.Load`, `OnToggle(true)`, and `OnUpdate`; production used zero Harmony patches. The earliest shared defect was same-frame EventSystem ownership validation immediately after constructing HUD/modal graphics. Real-campaign qualification then exposed two additional exact HUD boundaries: native layout participation overrode the row anchor, and world coordinates were supplied to a screen-space pointer hit test. Version 0.0.4 defers readiness, excludes only the KBP row from native layout, converts centers through the native raycaster event camera, and keeps failed candidates retryable with exact diagnostics.

F10 is now armed and polled directly by the UMM `Main.OnUpdate` callback before HUD work. One static `DontDestroyOnLoad` controller subscribes once to scene/area EventBus lifecycle signals. HUD failure cannot disable F10, and modal input is acquired only after two-phase visible presentation validation. The guarded live protocol accounts for UMM 0.28.2's configured ShowOnStart blocker with a physical Escape, then delivers physical F10 and exercises 20 additional open/close cycles.

Release source `5b96f3b4e713489ce677db3ac5acb83a10f80f01` passed two real-campaign fresh processes at 65/65 each plus native 12/12 and Call of the Wild 26/26 regressions. Deterministic package/DLL/MVID are `cb3799e799f641b1a9f7d79eb71942025b5df71a8de956e17369b24fe2f14d16` / `6f72c38ef7e445121291ff2f17f207d49210ea30a2e07fe1105595133b706f1c` / `305a8a6c-2b49-4e3b-a365-286638cbfafa`. The guarded installer replaced only 0.0.3, preserved settings, and verified all non-planner mods unchanged. No merge or public release occurred.

## 0.0.3 R2 correction

Direct human testing invalidated the 0.0.2 HUD and modal result. The current correction removes native `ButtonPF` cloning, requires fresh retained-mode button hitboxes to own the top EventSystem raycast, anchors the exact Setup/Long/Important/Short row above the native cluster, and validates that native sentinel listeners remain unchanged. Modal opening now constructs, lays out, renders, and validates a dedicated opaque screen before `FullScreenUi` acquisition, with complete rollback on every failure path. Execution no longer exposes “fired” as success: only confirmed expected facts count, while queued/submitted/started/resource and terminal failure states remain distinct. The exact installed profile preserved Long → Bless and its target without migration; provider choice is automatic and will be recorded from the next live party plan.

Final automated gates: source validation 21/21, behavior/protocol 57/57, runtime harness 6/6, package allowlist 4/4, deployment WhatIf 5/5, installer WhatIf 5/5, and warning-free exact-reference deterministic build 2/2. Exact release identity is package `42f823d6b8454ffe4497f4f652752a07d50738d5990c5a5243d091ba92d363e0`, DLL `5d95368ee237e658e06b4948209f805568a417ea150eb36c3023df9b155f0950`, MVID `f3f691a4-d691-4112-90a4-7beb9f06aad2`, source commit `d5a20aa7ddbb2ec7d131a4bed44f1ca65ecaaa65`. Native 12/12 and Call of the Wild 26/26 each repeated twice with exact restoration. The campaign UI gate returned explicit `BLOCKED` because no authorized campaign fixture exists. The validated 0.0.3 replacement is installed with profiles preserved and non-planner mods unchanged; authoritative human retest remains pending.

Status: 0.0.3 INSTALLED FOR HUMAN R2 RETEST; campaign/save-backed acceptance pending

The 0.0.1 and 0.0.2 UI claims below are historical and invalidated by human playtesting. Version 0.0.3 is the installed correction described above. The corrected campaign UI runtime gate no longer runs as part of `final-no-save-core` and reports `BLOCKED` when only the main menu is available. Final human visual/input acceptance is pending playtest, not installation.

Phase 9 now has an exact player-accessibility index, schema-4 generated audit, component/polarity evidence, branch-preserving exact-array adapters, explicit summoning exclusion, Magic Fang/enchantment handling, structural classifier, and strict packaged override registry. The 974 candidates reconcile to 413 included, 561 excluded, and zero unsupported/unclassified; the behavior suite is 43/43. Two guarded native-only runs from `fba6e24` produced byte-identical catalog SHA-256 `1c2881de5c600c430709fac075e0f4fb223d0e050ba52d07bfa7451cf97be0fa`. Structural classification is complete; included-source runtime equivalence remains deferred for lack of an authorized `KBP_` save.

Phase 0 intake is complete. Phase 1 now has a standalone net47/C# 7.3 classic project, UMM 0.28.2 entry point, versioned metadata, strict opt-in runtime request/result skeleton, atomic evidence writer, deterministic build metadata, source validator, project-owned protocol test runner, build script, deterministic package builder, and package allowlist validator.

The first source-only qualification produced 14/14 source assertions, 11/11 protocol tests, a warning-free Release build, and 4/4 package assertions. Two consecutive local package builds produced identical SHA-256 `f109c51b8afcd0af931c556ad5999ea62c1b88f951178da8d563253c18de4d21`. Runtime load qualification has not yet been claimed.

The guarded runtime boundary now includes whole-directory transactional staging, owned lock/token/state/sentinel records, crash-aware restoration, exact original-manifest verification, staged-mutation recording, public `-WhatIf` purity, current-session Steam offline/cloud checks, exact build-manifest linkage, and a Steam App ID 640820 launch/result orchestrator. Synthetic filesystem integration tests pass 5/5 and public deployment purity passes across five compared roots. Hashes above are superseded after this implementation is checkpointed and rebuilt.

Phase 1 is complete at clean runtime commit `d3f4dc1fec9970b1c3c8eed5100052edd996c870`: two fresh-process mod-load scenarios passed with exact package/DLL/MVID/platform identities and exact original `Mods` restoration. See `docs/QUALIFICATION.md` for run IDs and hashes.

Phase 2 is complete at runtime-qualified commit `07dc2380abbac74228eed88ce73113aeeabe61db`. The implementation now has a normalized branch-preserving effect expression, depth/reference/GUID guards, sticky-touch and variant normalization, exact adapters for required Kingmaker actions, cached deterministic exact-`ActionList` reflection, structured unknown diagnostics, action-path provenance, and a generated catalog exporter. A serialization defect discovered by inspecting the first evidence file was repaired with explicit JSON contracts and runtime reconciliation; the rejected `{}` files are retained only as diagnostic evidence. The two final runs produced byte-identical 4.41 MB catalogs with 1,722 abilities, 1,353 preliminary candidates, 1,095 effect-bearing graphs, and zero scanner exceptions.

Phases 3–5 now have source-qualified implementations. Commit `18776f1a650e311c4400c22d0f2764665cc6b046` added immutable party/provider/resource snapshots and exact Kingmaker adapters. Commit `5cbc9bb86fe9fcb79c16f8297c5a8754f34eda05` added deterministic planning, mass grouping, provider controls, resource/material reservations, and typed existing-effect evaluation. Commit `40b233a52aebf1f87d9fc671ae24d9cf86f7150e` added versioned external per-campaign profiles, atomic replacement, three valid backups, recovery, and schema migration. The source-only suite is 37/37. Save-backed runtime gates remain `DEFER — EVIDENCED` because no project-owned `KBP_` fixture exists; these phases are not mislabeled fully qualified.

Phase 6 has a persistent project-owned Unity overlay and separate setup model: search/filter, stable-ID party/pet targets, active/invalid states, Long/Important/Short assignment, provider priority/ban/cap controls, overwrite policy, hidden sources, preview, and scale. Guarded run `20260811T2036033407315Z-ui-root-smoke` proved two open/close cycles, 12 rendered frames, singleton lifecycle, and 2560x1440 resolution with exact restoration. Campaign interaction, scene-transition reconstruction, and the other resolution rows remain open.

Phases 7–8 have source implementations behind `ICastExecutor`. Animated execution queues only the mod-created native `UnitUseAbility` command and polls that scoped command. Instant execution revalidates, triggers one `RuleCastSpell`, then calls one native `AbilityData.Spend()` when UMD did not fail, in bounded batches. The 41/41 suite proves invalid casts do not fire in either engine, batching, reports, and effect/resource record separation. No save-backed execution PASS is claimed.

Phase 10 now has a composed routine service with one shared ledger across sources, structurally filtered live providers, Long/Important/Short HUD execution, full preview/result counters, provider/resource diagnostics, required filters/sorts, bounded clear confirmation, and per-step animated fallback for sticky-touch sources in instant mode. The suite is 46/46. Two consecutive guarded runs from `cfce05c` passed 15/15 assertions apiece, including forced root reconstruction, three layout profiles, zero blockers, and zero event subscriptions. Save-backed configured routine execution is still deferred rather than inferred.

Phase 11 has strict schema-1 compatibility profiles, exact directory/file identity validation, transaction-owned optional-mod staging, profile-bound request/result contracts, exact blueprint ownership, representative optional assertions, strict UMM ID/version and duplicate identity checks, and deterministic ordered Harmony patch inventories. On commit `57ed740`, native-only passed twice at 12/12 and exact Call of the Wild 1.14.4c-2.1 passed twice at 26/26. The optional catalog has 7,342 owned abilities, 4,937 candidates, 2,096 included, and zero unsupported. Tabletop Added Rules and the combined profile are explicitly unavailable locally; save-backed compatibility execution remains deferred because no authorized `KBP_` fixture exists.

Phase 12 adds clean-head deterministic release packaging, a lab-local guarded push policy with a mutation-free repository test, current install/use documentation, draft local-only release notes, and a composed no-save core scenario. Commit `3af45f3` passed that scenario twice at 22/22 with byte-identical catalog and Harmony evidence plus the complete UI lifecycle/layout gate. The exhaustive Definition-of-Done matrix retains every missing save-backed core row as unmet.


## Z native-assignments mission — 2026-09-18

Implemented on branch `codex/kingmaker-buff-planner-z-native-assignments` from
the pushed diagnosis HEAD `164737e` (preserving its Share diagnostics work),
with `main` at the mission anchor `fd0e6dc`. Version bumped from actual
repository metadata: 0.0.19 to 0.1.0.

- Checkpoint A: enhancement and caster-policy chooser overflow repaired by
  giving each chooser's scroll content exactly one height owner
  (`ChooserScrollLayoutContract`), wiring an optional right-gutter scrollbar
  into the shared factory without changing the BuffGrid/DescriptionModal
  contracts, preserving offsets across toggle rebuilds, and revealing the
  first selected row on fresh open.
- Checkpoint B: Buff-Planner-owned native theme capability layer
  (`NativeThemeModel/DonorLookup/Resolver/Recovery`, `ControlCaptionFit`,
  `PlannerNativeTheme`, `PlannerNativeThemeSurface`): proven StaticCanvas
  paths for paper/buttons/ornament, bounded structural scans for the rest,
  per-capability accept/reject with locator provenance, stale donor discard,
  bounded recovery, full-state-only SpriteSwap borrowing, one native
  click-sound route, and grow-only caption fit at rebuild boundaries.
- Checkpoint C: schema-5 child casting assignments with stable identity,
  explicit routine-wide order, hard pins, ordered targets, and
  required-by-default enhancement selections; allocation in explicit order
  with one authoritative per-pool accounting and assignment traces;
  lossless v4 migration with an out-of-rotation archive of the exact
  original; no silent pruning of configured intent; assignment-level editing
  APIs on `PlannerSetupModel`.
- Checkpoint D: `PartialExecutionGate` shared by planner Apply and HUD
  quick-run; explicit Apply Ready Casts Only; Casting Order & Resources view
  (numbered rows, Earlier/Later, per-pool lines with competing demand,
  combined one-run-per-routine forecast with stated assumptions).
- Checkpoint E: owned spellbook button with bounded single-path discovery,
  out-of-layout attachment, handoff through the spellbook's own close
  affordance, pure bounded state machine, and rollback.
- Gates: source 42/42, protocol 159/159, harness 8/8, package 4/4,
  deployment WhatIf 5/5, deterministic Release build PASS. Live runtime,
  visual, and spellbook lanes are BLOCKED on the absent `KBP_AUTOMATION`
  fixture pair and are not claimed anywhere.

## Everyday-use v1.2 (2026-10-02 stopping point)

Implemented and source-qualified (protocol suite 390/390 at commit
3c1c5d4, full gate PASS): casting-first default with autosave-only
persistence, one-click HUD runs, continuous parchment scroll, native
right-click spell inspect, the allowance-bound single-use grant chain
for the physical cold-moon run (CastingFirstPlanDigest /
CastingFirstCastGrant / CastingFirstAllowance /
AllowanceBoundCastingDispatchBoundary, launcher -CfAllowancePath and
-PhysicalExpectation, allowance kind cf-physical, jobs
ui-phys-select -> allow-phys -> ui-phys-cast), Share Transmutation end
to end with isolation judges, meaningful-enhancement relevance, and the
v1.2 physical launcher judge (six cf-* actions, conditional pre-steps,
both moon expectations).

Seven defects were found and repaired across the r6-r12 qualification
cycles, each with a source regression: the stale-dismissal Escape veil
(physical close loop), the UIWindow activeInHierarchy false-positive
(IsShow probe), the missing allowance route for the moon press (grant
chain), the invisible seeded chip (source selection at seed time), the
unlisted request member that rejected every physical boot
(live-save-parameters), the stale pre-v1.2 launcher judge, and the
RDP-denied foreground activation (owner-authorized AttachThreadInput
route; every caller still verifies the foreground target).

Live evidence so far: the full windowed/advanced/reload UI
qualifications, the physical selection contract run
(beta-f0cf4f16r11-phys-sel-01, zero violations: veil closed, seed
applied and durable, chip inspected, press refused BY THE LOCK), and
the reload reconstruction on the r12 candidate. The r13 batch on the
frozen 3c1c5d4 candidate completes the remaining native cells of
docs/E01-E27-ACCEPTANCE-MATRIX.md before private delivery.

## Everyday-use v1.2 completion (2026-10-03, Claude takeover)

Delivered candidate `8d7681d03752f3f7170f25f7d45029f71c46a884` (records
commits follow, documentation only). Changes since the 3c1c5d4 stopping point,
each with a regression test:

- Everyday-use surfaces (e185cc4): the mod settings page offers only a
  one-way switch from a stored Classic choice; footer, HUD tooltips and
  refusal messages describe autosave and one-click runs with no Save/Accept
  ceremony; a live save status (Saved / Saving... / Not saved) with Retry save
  or Reload as the exceptional recovery; the gear opens the planner; the Run
  caption names the selected routine.
- Escape (d49f15a): the Escape that closes the planner or its description is
  suppressed from the game's own EscPressed binding.
- Share qualification chain (45c46c6): the shared recipes can be selected,
  allowed and cast by the existing harness with typed Share evidence
  (preview, persistence, exact spend, witness, shortage).
- Cold moon (0ee5fa0): the physical run presses the moon before any planner
  session exists, from a plan stored by an earlier session.
- Import (fe82855): ambiguity is judged and the import is reconstructed from
  disk by a fresh session, at open and after close.
- Right-click description (268e291): the panel had never rendered (point
  anchor with edge insets); rebuilt on the standard scroll view and judged as
  seen (size, native text, long-text scroll, graph isolation).
- Physical input (9b788e8): aspect-preserving cursor mapping for a
  letterboxed surface.
- Physical run evidence (648608f): native spell title; the graph is seeded to
  overflow and must scroll under the physical wheel; the cf-physical
  allowance reads the cold-seed evidence; the single-use grant cap is exactly
  Long's castings.
- Allowance purposes (8d7681d): the shared-personal purpose fits the
  launcher's 400-character bound, guarded at writing time.

Lab tooling outside the repository: `dispatch\build-jobs.ps1` now gives
allowance jobs batch-unique run ids (H5) and labels the 1920x1080 job as
fullscreen.

Native evidence: batch r15, 41/41 jobs done and verified on the delivered
candidate (see `docs/QUALIFICATION.md` and `docs/E01-E27-ACCEPTANCE-MATRIX.md`).

## Limited-use source/report repair - 2026-10-26

Tested source/test HEAD `eafb950a886c7ede741f0541d37b2140d9d4b500`, v0.6.6;
focused 17/0, source 47/0, build 1/0. Native-method fixtures establish the resource-less
finite-item contradiction and exercise five-cast finite/unlimited runs through
production planning/executors/reporting with simulated rule/command/effect edges.
Exact live-item binding, shared charge budgets, stale-source refusal, cleanup and
truthful observed-use reporting are implemented. Item selection after reload is
safely unresolved, not persistent item tracking. Reporter identity and live native
acceptance remain unverified. [Review, hashes, commands, counts, R1-R7, limitations
and next action](LIMITED-USE-REPAIR-CHECKPOINT.md). No release or installation.

## 0.6.7 published release

Owner-authorized PR #15 merge and stable publication completed from product
`e60917511232c20f57bc833b8216222d7b07b081`. Complete release suite 602/0;
source 47/0, publisher 8/0, deterministic builds and strict package checks pass.
The release correction preserves Animated qualification evidence order/detail
and observed spending when an effect reader fails; five previously failing
qualification cases and their affected neighbors pass 19/0. The mission mirror
is synchronized. Native acceptance remains NOT_RUN. [Exact commands, hashes,
original failures, publication and next action](RELEASE-0.6.7-RECORD.md).


## Duplicate-item development checkpoint - 2026-11-04

Canonical catalogue membership preserves every exact available item copy and its expression/pool. Stale nonspell inspection remains unresolved; numbered top removal and focus-change scroll reset preserve exact deletion/Undo semantics. Official Windows focused tests 127/0; native rendering, mouse/controller and live spending NOT RUN. [Current evidence and exact next native checks](ITEM-SOURCE-PR-CHECKPOINT.md).


## PR #16 review correction - 2026-11-04

Source-ID producers now prefer published canonical catalogue membership while retaining legacy fallback. Reproduced 0/2; official Windows gate on 8ff524d passed source 47/0, build 1/0 and tests 149/0. Historical counts above retain their original provenance. Native rendering/input/gameplay remain NOT RUN. [Current review checkpoint and evidence](SOURCE-ID-REVIEW-CHECKPOINT.md).


## Selected ability expression review correction - 2026-11-04

Canonical source identity is retained for authoring while exact discovered ability expressions drive structural checks/projection. Reproduction 0/2; Windows gate on d904c1e passes 151/0 plus converter neighbors 6/0. Foreign references still refuse; native acceptance remains NOT RUN. Full-PR baseline-log whitespace was corrected while preserving original bytes in the new evidence. [Current correction evidence and next action](ABILITY-EXPRESSION-REVIEW-CHECKPOINT.md).


## Stable release 0.6.8 - 2026-11-04

Published owner-authorized pre-runtime release from main product 30cda65691f65dea91e6c3eeca993e73e6e4cddf. Complete offline C#614/0, source47/0, publisher8/0, deterministic builds and package6/0; public ZIP, checksum, digest, DLL and annotated tag independently verified. Native rendering/input/gameplay NOT RUN. [Release identity, commands, evidence and next action](RELEASE-0.6.8-RECORD.md).
