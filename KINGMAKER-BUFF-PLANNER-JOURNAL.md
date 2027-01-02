2027-01-01 · 0.6.27 published on the owner's authorization after the owner's hand test of 0.6.27-alpha.1: PR #40 (`908dae8`), PR #41, tag target `1e3dfe1`. Offline 1024/0. ZIP `d9fc1f3a...2ab0`, DLL `bb6e20cb...124a`. Guarded runs, launcher self-test and full gate not run. [Record](docs/RELEASE-0.6.27-RECORD.md). Next: the owner's closure of `zhcn19-zh-auto-01`, then those checks.

2026-12-31 · Saved plans move out of the mod folder on `codex/kingmaker-buff-planner-profile-safety` from `eedd0ee` (0.6.26 unchanged, unreleased). Old files are preserved and copied at the first start; missing, unreadable or foreign plans are held for the player's choice; backups are imported from the mod settings; test runs never use the player's folder. Native check still blocked by `zhcn19-zh-auto-01`. Next: owner review of the draft PR. [Checkpoint](docs/PROFILE-SAFETY-CHECKPOINT.md)

2026-12-29 · 0.6.26 published on the owner's authorization, pre-runtime: PR #38 (`f11f5d9`), PR #36 (`93caaba`), PR #39, tag target `fa7d18d`. Merged tree tested before the merge: offline 983/0, recovery ownership 183/0, closure 190/0, harness 38/0. ZIP `39289420...95c8`, DLL `2fb39beb...f142`. Native NOT RUN; three launcher layers and both loader suites not run. [Record](docs/RELEASE-0.6.26-RECORD.md). Next: the owner's closure of `zhcn19-zh-auto-01`, then those checks.

2026-12-29 · Independent review done. The closure preview now refuses unknown closure records as admission does (`e3ad7a7`, regression fails without it); PR #37 merged on the owner's authorization (`853489b`) and taken into PR #36 (`2184bf4`): offline 983/0, closure 190/0, harness 38/0. Ordinary recovery hardening is tracked in AUTONOMOUS-BLOCKERS. The closure is not applied. Next: the owner's decision on it.

2026-12-29 · Self-review and five Codex rounds on PR #36 (`63b8d7c`, `1968c2d`, `b8b7a12`, `76b3165`, `5ca1ed9`): every party command, Resources and the saved plan read the member list first; the party scenario ends within bounds, returns each member once, names who is missing and writes its result when switched off. Offline 983/0, focused 281/0, harness 38/0 at `e011e46`, DLL `e0c5d4cc...0594`. Codex approved `e6f1b8f`. Native NOT RUN; three launcher layers not run. [Details](docs/CURRENT-PARTY-CHECKPOINT.md). Separately, draft PR #37: eight Codex rounds, approved at `89c3f41`; closure suite 188/0, harness 38/0. Not applied to the lab; nobody has acknowledged anything. Next: owner review of both.

2026-12-29 · Third PR #36 review of `c692499` corrected: an unreadable party makes the planner's picture for looking at only (`d19c3df`), and `live-workspace-party` has one cleanup for every ending, finished screenshots and one strict judge shared with the launcher (`575e117`, never run). Offline 973/0, focused 271/0, DLL `a6dffb22...f52c`. Runtime harness 38/0 on both branches. Native NOT RUN; three launcher layers not run. [Details](docs/CURRENT-PARTY-CHECKPOINT.md). Separately, draft PR #37 corrected in `a4bbe8f` and `4b64a9f` (branch `codex/kingmaker-buff-planner-lab-closeout`): closure bound to the observed state, checked whenever its record exists, tied to one installation, activity checked up to the rename. Closure suite 131/0. Not applied to the lab; nobody has acknowledged anything. Next: independent review of both.

2026-12-29 · Second PR #36 review of `cd78dae` corrected in `340440a`: a dismissed Clear dialog no longer leaves an older party on screen, failed discovery is handled, the buff selection settles after a repair, neutral recovery wording, HUD casting mode. `e64d234` adds the guarded scenario `live-workspace-party` (labelled stand-in, never run). Offline 962/0, focused 260/0, DLL `fe3d3464...3eef`. Native NOT RUN. [Details](docs/CURRENT-PARTY-CHECKPOINT.md). Separately, draft PR #37 (`936c934`, branch `codex/kingmaker-buff-planner-lab-closeout`) proposes a reviewed administrative closure of `zhcn19-zh-auto-01`; nothing was applied to the lab and the owner has acknowledged nothing.

2026-12-29 · First PR #36 review of `8a1e8ee` corrected in `07d84ae`: idle HUD frames do no party work (900 reads and 900 views in 300 frames before, 0 now), Clear plan re-reads the live party at the press, neutral complete-plan wording with the save warning, controller recounts, catalogue-valid selection, pinned headings and own frame check, separate missing-metamagic reason, exact removal evidence in both readers. Offline 952/0, focused 204/0. Native NOT RUN: `zhcn19-zh-auto-01` cannot be completed, its lock and receipts are gone. [Details](docs/CURRENT-PARTY-CHECKPOINT.md)

2026-12-28 · Castings for the current party on `codex/kingmaker-buff-planner-current-party` from `788ced0` (0.6.25 unchanged). Castings that need someone outside the party are hidden from the graph, counts, forecast and run, and stay saved (`57ca702`). Policy change: a forgotten spontaneous spell keeps its castings, blocked with the reason (`a1dd17b`). Reported case reproduced on the old source; complete offline 941/0, focused 201/0, DLL `599679ba...106c`. Native NOT RUN: guarded launches are refused while `zhcn19-zh-auto-01` waits for its 1920x1080 desktop. [Checkpoint](docs/CURRENT-PARTY-CHECKPOINT.md).

2026-12-06 · Fourth PR #33 review of `d8154c8`: fixed in `8063a75`. A one-slot prepared recast that also consumed another spell's slot continued, because the spend rule trusted the cast count for any one-unit reservation; every prepared-slot reservation now needs the slot proof. `cast-available-foreign-slot-loss-halts-*` fails in both modes with the correction reverted; the exact one-slot spend still continues. Clean `8063a75`: offline program 919 passed, 0 failed; evidence 20 passed, 0 failed; focused 94 passed, 0 failed; DLL `82e320513718f1405f38933cb4308921226d9ecba4f0c0d12cc8fd20c5aa41bb`. No game run.

2026-12-06 · Third PR #33 review of `3099fee`: fixed in `b366318`. Prepared spells prove a multi-slot spend in slots (exactly one valid preparation, linked slots included, consumed), so an exact opposition-school recast no longer stops the routine; point-cost abilities keep the raw balance. A withheld casting now names the failures it may rest on. Each correction's case fails with it reverted. Clean `b366318`: offline program 917 passed, 0 failed; evidence 20 passed, 0 failed; focused 92 passed, 0 failed; DLL `a4434657e075afbf40ee5f60da36339955be260ebd2e6f97f85507356915049c`. No game run.

2026-12-06 · Second PR #33 review of `cc68787`: three reproduced findings fixed in `3190e5e` (per-recipient binding for dependency footprints, so an undead ally neither Mass Blessing can affect no longer withholds the second; a multi-point reservation needs the raw resource balance to fall by exactly its units; a touch delivered just before the frame limit completes its observation window). Each correction's case fails with it reverted. Clean `3190e5e`: offline program 912 passed, 0 failed; evidence 20 passed, 0 failed; focused 87 passed, 0 failed; DLL `25c2d0dd09914dc20c90f9332ff7b488a5d99a741a2aa9b0c36961823a48cddc`. No game run; the player's native spend and retained buff still need evidence.

2026-12-06 · PR #33 review of `9795235`: four reproduced findings fixed in `916eacb` (exact single-cast count before continuing; projection carries the planner's group reach so Good Hope's cleared ally is a dependency; tests no longer withhold, only changes do; a finished Animated touch is a completed command, not a timeout). Each correction's own case fails with it reverted. Clean `916eacb`: offline program 907 passed, 0 failed; evidence 20 passed, 0 failed; focused 82 passed, 0 failed; DLL `12b54d9c775b5a519eb5abc222670a892a166f6df96b203f58415d877b367882`. Call of the Wild's size-buff immunity makes a wand-then-slot Reduce Person a settled retained cast. Corrected native Haste check in [the record](docs/CASTING-INTERRUPTION-REPAIR.md). No game run.

2026-12-06 · Casting interruption and item-name repair on `codex/kingmaker-buff-planner-casting-interruptions` from `f0eb85d` (0.6.23 unchanged). Reviewed names patch applied as `a769619`/`2e81d17`; Cast available continues past a settled, confined failure (`629c7aa`); same-named item rows select their own provider (`1e59808`). New regressions: 4 passed, 4 failed on the old execution code, 8 passed, 0 failed on the fix. Clean `1e59808`: offline program 900 passed, 0 failed; physical-search evidence 20 passed, 0 failed; casting/catalogue selection 75 passed, 0 failed; source validation 47 passed, 0 failed; DLL `309c48fdb05afa95e4d8bd6acedac1c07bcbfc67c9bd7fd26f54f5f91851c30b`. No game run (the fixture has no wand or retained-buff recast). Next: reporter's `[KBP-CF-RUN]` terminal and first Failed casting lines, or the native Prolong-recast check in [the record](docs/CASTING-INTERRUPTION-REPAIR.md).

2026-11-29 · Published 0.6.23 with resolution scaling (PR #31) and Acid Maw (PR #32). Owner-authorized pre-runtime release from `0c6dbeed2167fb9bdd759615646805e12b10172f`. Integration 36/0, source 47/0, complete offline 893/0, publisher gates 8/0, deterministic build 3/0 and package validation 13/0. Verified the latest stable release and downloaded assets. Native checks remain NOT RUN. [Release record](docs/RELEASE-0.6.23-RECORD.md).

2026-11-29 · Acid Maw local development checkpoint on `codex/kingmaker-buff-planner-acid-maw`, version 0.6.22. Fix and native fixtures `7081624d28f36a89ef50557ef123f23f639cb4bb`, review corrections `5e7806f25329fb52a8a90fcd64adea3980cca17a`. The companion stays the beneficiary while the caster becomes the native target. Original reproduction 0/1 as expected, focused validation 51/0 with 13 Acid Maw tests and source checks 47/0, game-assembly build 1/0. Independent read-only review and follow-up completed. Live gameplay pending a matching run allowance. [Commands, evidence and remaining live check](docs/ACID-MAW-REPAIR.md).

2026-11-29 · PR #31 review correction in `e51cd6bc35c9f0f2a8d01a33d3ad4dcc78a2ce9a` (0.6.22). The open controller reader remeasures wrapped text before scroll restoration and keeps its return-focus key. Detached reproduction 0/1 before correction, focused 32/0, source 47/0 and Release build 1/0 after correction. Native checks remain NOT RUN. [Review disposition and evidence](docs/RESOLUTION-SCALING-CHECKPOINT.md#controller-reader-review-correction).

2026-11-29 · Initial resolution scaling candidate `35d7a86b6ee835efa16b099a10436d284917a0b2`, 0.6.22, on `codex/kingmaker-buff-planner-resolution-scaling`. Both planner roots use the active viewport. Focused 67/0, reader 25/0, source 47/0 and Release build 1/0. Native checks NOT RUN. [Commands, identity and next actions](docs/RESOLUTION-SCALING-CHECKPOINT.md).

2026-11-26 · Released 0.6.22 (owner-authorized pre-runtime release): PR #29 accepted at `beff969`, merged by fast-forwarding `main` to the release-preparation commit `82db191` through the guarded helper. `v0.6.22` (tag object `9515eef7`), ZIP `236c4561…`, DLL `598953fd…`, MVID `b63194f1…`. Publisher: source 47/47, offline 871/871, gates 8/8, deterministic builds 3/3, package 13/13 locally and on the downloaded ZIP; the downloaded assets match the local ZIP, the GitHub digest and `SHA256SUMS.txt`. Native NOT RUN. [Release record](docs/RELEASE-0.6.22-RECORD.md).

2026-11-26 · Greater Magic Fang repair, review round 4 (owner-supplied review of `df7e1ca`, one P2 finding, fixed in `3b2c537`): the new weapon reader swallowed read failures, so a pre-cast baseline could omit an existing enchantment that, once readable, looked freshly applied and confirmed a cast of another tier. Cast confirmation now uses `KingmakerEnchantedItems.ReadComplete`, which throws so `ReadBaseline` refuses and a failed later read confirms nothing; the planning view keeps the best-effort read (an omission there only causes a cast). Regression on detached native objects (native `UnitBody.PrimaryHand` throws when polymorphed without a polymorph hand set): 13/1 before the fix, 14/0 after. A read-only Codex check found nothing blocking; its should-fix (a buff-only cast refused over an unreadable weapon) is fixed in `741a881`, which reads items only for steps expecting an enchantment (13/1 with the guard disabled, 14/0 with it). `main` 0.6.21 (`ef45874`) merged cleanly in `7a71cb1`. Complete offline 872/0 and source 47/0 on the final clean HEAD (DLL hash in the PR description). Identity claim limited to covered configurations; the recast's slot cost stated. Native NOT RUN. [Record](docs/GREATER-MAGIC-FANG-REPAIR.md).

2026-11-26 · Greater Magic Fang repair (branch `codex/kingmaker-buff-planner-greater-magic-fang` from `9137987`, 0.6.20 unchanged; final product `8a1a15b`): discovery required all five MagicFang enhancement tiers at once, so no Greater Magic Fang cast was ever confirmed and the run stopped after the first pet (reproduced at the baseline on both planners: `TimedOutUnconfirmed`, second casting halted). The tier is bound to each provider's caster level from the native rank contract (array order kept; Call of the Wild replacements follow; saved identity unchanged), must be freshly applied to confirm, and the readers observe the empty-hand, polymorph-hand and limb weapons native MagicFang enchants. Three read-only Codex review rounds: 15 findings fixed after reproduction plus a test nit, 1 moot, 7 recorded as follow-ups (round 3: no blocking issue). Final: Greater Magic Fang regressions 13/0, complete offline 871/0, source 47/0; baseline 4/9 as expected; native NOT RUN (no approved Druid two-pet fixture). [Record](docs/GREATER-MAGIC-FANG-REPAIR.md).

2026-11-22 · Missing beneficial buffs, direct implementation after review round 12 (owner instruction; controller enrollment cancelled while idle, records preserved). Twelve open findings reproduced on `fb075cb` (0/12, every failure on the asserted behavior; isolated worktree) and repaired in `75e5f41`. Batch A: monotonic Firebrand evidence with projected replacements (R8-F1); possibly reached units, i.e. unread relation or unmeasured distance, give only possible changes (R10-F1, R9-F5); Classic binds the known routine-point state (R9-F4); narrowed Ready rows are re-assessed (R12-F2). Batch C: bans before skips (R12-F3); best single-cast centre per provider (R11-F2). Batch B: references need on-cast proof (R11-F1); selector contract for every allied area (R12-F4); imposed conditions and automatic restorations refuse whole-cast admissions (R12-F5, R12-F6); exports serialize classification diagnostics, marked (R12-F1). Offline 108/0 focused, 12/0 recovery, 857/0 complete, audit 2/0 (16 / 38, rows unchanged, historical exports labelled as lacking on-cast facts). Native NOT RUN. [Ledger](planning/MISSING-BENEFICIAL-BUFFS-RECOVERY-LEDGER.md).

2026-11-21 · Missing beneficial buffs, review round 11 (five new findings on `de20c98` plus re-opened R10-F1/F3, R8-F1, R9-F4/F5, all fixed in `c64a34f`): possible Ally-selector membership never becomes definite; Firebrand invalidation uses landing units and refreshes Ready rows; relation eligibility follows the selected path; Classic voids possibly replaced Firebrand instances; on-cast actions refuse the exceptions; Classic picks the centre covering most targets; saved Prayer forecasts use the complete expression; personal casts need the live owner verdict; coverage uses the exact radius. Prepared Firebelly regression with the native cleric book. Baseline 87/9 on `de20c98`; audit unchanged (16 / 38). Offline 96/0 focused, 845/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-11).

2026-11-21 · Missing beneficial buffs, review round 10 (four new findings on `6d6acc3` plus re-opened R8-F1/F2/F3/F6 and R9-F1/F3/F4/F5, all fixed in `3df014f`): native Ally selectors are honoured per unit; offensive delivery components refuse the whole-cast exceptions; neutral-disposition Personal rescues are judged on the whole cast; another caster's Firebrand voids earlier live evidence; Classic keeps inherited coverage, skips permanent repeats, confirms Prayer on its friendly buff, needs effective instances and replaces stale Firebrand instances; reachable relation predicates only; non-finite geometry refused; Firebelly covered through the catalogue. Baseline 76/11 on `6d6acc3`; audit unchanged (16 / 38). Offline 87/0 focused, 836/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-10).

2026-11-21 · Missing beneficial buffs, review round 9 (six new findings on `4cda586` plus re-opened R7-F1, R8-F1/F2/F3/F4/F6; code fixed in `9b7dc1c`, the report finding in the handoff): unread buff records refuse the whole-cast exceptions; a caster-directed Personal application is judged on the whole cast; another caster's Firebrand invalidates an earlier caster's free repeat; an initially satisfied group cast is re-assessed when earlier casts widen its recipients (Classic too); Classic skips protect only their branch and need a read friendly relation; anchors come only from completed measurements; a repeated permanent selection in one routine costs one use; Firebrand confirmation needs the submitted caster; a hostile-relation member is never a beneficiary; an unreachable predicate no longer suppresses coverage; Classic Firebrand uses effective instances. Baseline 65/11 on `4cda586`; audit unchanged (16 / 38). Offline 76/0 focused, 825/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-9).

2026-11-21 · Missing beneficial buffs, review round 8 (six new findings on `6c4d9af` plus re-opened R7-F1, all fixed): incomplete scans and uninspected automatic chains refuse both exceptions; Firebrand is satisfied only by its own caster's instance (live origin read, caster-relative grants and Classic skips; native component pinned by IL); a Personal-range rescue is judged on the whole cast; a routine's own earlier castings update later group coverage in every view; Classic skips follow every applicable provider's branch; presence and confirmation follow an empty checker's true branch; an unreadable centre is not a legal anchor. Audit unchanged (16 / 38). Offline 65/0 focused, 814/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-8).

2026-11-21 · Missing beneficial buffs, review round 7 (six findings on `bead27a`, all fixed): both narrow exceptions refuse unclassified gameplay actions (a kill action on any branch); a Personal-range rescue no longer admits a penalty payload; Abjuration resistance reselection within a strength tier is free (native rank progression, verified against `ApplyProgression`); Prayer's enemy penalty never covers a friend; an empty checker's unreachable removal is no conflict; a sequential recipient state lets later group casts narrow or widen (Good Hope after an earlier Good Hope removed Despair). Full-user audit 48 → 38 (Enlarge/Reduce Mass refused under Call of the Wild's unclassified buff action). Offline 58/0 focused, 807/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-7).

2026-11-21 · Missing beneficial buffs, review round 6 (three new findings on `0f253aa` plus re-opened R5-F1/F2/F5/F6, all fixed): penalty-only payloads (exporter `modifierSigns`) are refused in point bursts; the ally waiver requires every automatic application to be approved; an empty sequential projection stores no beneficiaries; initially refused rows get not-running notes; Prayer's ally/enemy check and Good Hope's buff check are modelled and read with the exact native predicates (assembly-backed IL contract test, no launch); empty native checkers follow their true branch. Offline 51/0 focused, 800/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-6).

2026-11-21 · Missing beneficial buffs, review round 5 (six new findings on `1fa270d` plus re-opened R4-F6, all fixed): a point-capable burst that also applies a harmful buff is refused; the ally exception also reads debuffs a payload applies on activation; unmodelled conditionals (a checker mixing caster and recipient facts) withhold area coverage, with `ContextConditionHasBuff` now a modelled recipient gate; a skip protects only its beneficiaries' effects; one-pass and Classic sequential forecasts narrow later group beneficiaries by what earlier routines may have changed; a ledger-refused mixed casting's notes no longer promise a cast; the R3-F4 defect observed directly on `1bfc198` with an isolated reproduction. Offline 43/0 focused, 792/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-5).

2026-11-21 · Missing beneficial buffs, review round 4 (six findings on `bac569e`, all fixed): point-capable allied admission refuses an offensive action on any branch; the ally exception also reads offensive payload fact actions (activation damage); fixed recipient facts (creature types) bind conflict analysis, so an unaffected animal companion creates no Enlarge/Reduce conflict; a blocked mixed group casting no longer says it runs or may shorten an effect; a caster fact as the only gate controls area coverage; both round-3 and round-4 reproductions executed against the old production code (25/5 and 30/5). Offline 35/0 focused, 784/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-4).

2026-11-21 · Missing beneficial buffs, review round 3 (seven findings on `1bfc198`, all fixed): removal-only allies inside a burst are analyzed (Mass Reduce on an enlarged ally); unread caster facts withhold Mass Blessing undead coverage; the ally exception also refuses offensive branches; the Classic forecast projects bound net changes; group notes name only affected allies; Classic reports funding when a safe centre exists; group fixtures cast from real native spontaneous spellbooks. Offline 30/0 focused, 779/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-3).

2026-11-21 · Missing beneficial buffs, review round 2 (ten findings on `9296fbb`, all fixed): invalidated skips no longer show "skipped"; only guaranteed applications clear recorded removals and grant one-pass repeats; a structural repeat protects its effect; Classic sequence forecasts drop removed effects and Classic tries every centre; the ally-disposition exception requires every payload to be approved; group coverage follows recipient-fact conditions (Mass Blessing constructs/undead) and refuses conditioned point selectors; group fixtures reserve each spell's native level; coverage/resource records current. Offline 28/0 focused, 777/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-2).

2026-11-21 · Missing beneficial buffs, review round 1 (nine Codex findings on `76193a2`, all fixed): removal conflicts now judged in the budget pass from provider-bound expressions (skip invalidation, unfunded castings, branch semantics, one-pass forecast, Classic planner); the harmful-ally exception narrowed to evidence-backed, graph-preserving versioned entries (the round-1 structural rule admitted an unread payload or a friend-only penalty buff; a classifier GUID list is forbidden by the source validator); nested allied bursts refused; provider and anchor decisions extracted from the Unity-bound builders so offline tests drive production code; ordinary regressions read a committed faithful fixture subset, lab inputs only in explicit `evidence-*` checks. Offline 23/0 focused, 42/0 neighbors, 772/0 complete. Native NOT RUN. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md#review-round-1).

2026-11-21 · Missing beneficial buffs, final checkpoint after owner addendum (mission §9): in-game checks moved to owner acceptance ([checklist](docs/MANUAL-ACCEPTANCE.md#missing-beneficial-buffs--owner-in-game-acceptance-pending)); the native-check blocker is superseded. Added offline coverage that the unverified native unit-centre contract of the point-capable group spells fails closed at planning and at cast time, and that Enlarge/Reduce Person, Mass are not planned together. Tests and records only. Offline 14/0 focused, 31/0 neighbors, 765/0 complete. Native NOT RUN.

2026-11-21 · Missing beneficial buffs (draft PR #25, from `dd3e997`): root causes were the blanket harmful-ally veto, enemy flags read literally on Personal-range abilities, and the blanket point-target refusal. Repaired structurally in the shared classifier; removal conflicts block stacked mutually exclusive selections; real native blueprints drive the regressions; the candidate audit re-judged 1,722 native and 10,443 full-user loaded-blueprint rows under both rule sets. Offline 13/0 focused, 764/0 complete. Native NOT RUN (lock + fixture). [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md).

2026-11-19 · PR #24 recovery harness `416032f` restored the original 1,134-entry Mods tree and retained the candidate in quarantine. The failed completion receipt and deployment lock survive. The 0.6.19 product remains at `7a732c4`. [Recovery tests, receipts and display obligation](docs/LOCALIZATION.md#mods-recovery-for-zhcn19-zh-auto-01).

2026-11-19 · Chinese WORKING opened and displayed-name search passed on 0.6.18. The native comparison fixture selected by English name and failed its three-recipient prerequisite. Version 0.6.19 uses the observed blueprint/source identity. [Receipts](docs/LOCALIZATION.md#candidate-and-evidence).

2026-11-19 · Frozen 0.6.18 at `14c831269c28dd3a147ca989fc8ce69619746ab0` after four 0.6.17 startup tests exposed Chinese load admission, text clipping and untranslated source qualifiers. The [acceptance record](docs/LOCALIZATION.md#candidate-and-evidence) includes all five 0.6.17 transaction outcomes and restoration receipts.

2026-11-19 · Recovered the passing 0.6.17 pre-live gate for `d6e341fcc4951764f7b650cef481014507ef8e98` and verified both frozen hashes. The [localization record](docs/LOCALIZATION.md#candidate-and-evidence) identifies the 0.6.16 failed request and restoration separately.

2026-11-19 · PR #24 input correction froze 0.6.16 at `4bf737406060200661556452588308baeeef4851`. Eight input regressions and all 746 offline tests passed. The [candidate record](docs/LOCALIZATION.md#candidate-and-evidence) distinguishes these results from the earlier artifact.

2026-11-19 · Prepared the 0.6.15 Simplified Chinese candidate for draft PR #24. The frozen build, test counts and open live checks are in the [localization record](docs/LOCALIZATION.md#candidate-and-evidence).

> **PR #20 session closed at owner request, 2026-11-06:** frozen runtime 1e1a31200628ade5f19eed1d839624ce5ecb33ea, version 0.6.10 unreleased. Unobservable-owner preflight repair is implemented; focused53/0 and full offline688/0. All required launch components completed by documented resumption; original aggregate FAIL remains FAIL. Fresh native selection85/0 PASS, complete:true. Absent-feat instant gameplay confirmed Heroism plus Mirror Image and both recasts (four paid submissions, pool5→3→1), then FAILED before skip-phase submission because Heroism reserved the last slot. Actual Heroism duration versus planned duration is an unverified leading clue. Latest game exited, Mods/protected saves restored cleanly; no active run. Animated/present-feat and matching new UI/input acceptance remain open. PR stays draft; no merge/release. [Paste-ready handoff, exact evidence and next investigation](docs/PR20-NEXT-SESSION-PROMPT.md). Earlier receipts keep their original identities.

 **PR #20 native checkpoint, 2026-11-05 06:56 UTC:** branch `codex/kingmaker-buff-planner-playtest-repairs`, source `87d15b12ff1d57e876b970ae5201c5ffa301fc53`, version 0.6.10 (unreleased). Mixed-owner repair and guarded real Heroism-plus-successor recipe are complete. Frozen `cee1060` passed focused 66/0 and complete offline C# 684/0; launch prerequisites completed across retained/resumed components. Native selection FAILED safely: Automation has no usable Heroism provider and no Leinna; zero submissions. Native UI at 1920x1080 recorded visible captions and five successful modal action checks, but aggregate FAIL (84/1) from the old one-line log expectation is retained. Both native transactions exited and restored Mods and protected saves cleanly. ZFavoredClass used the exact sealed fixture. The new schema-9 observer correction and both-policy-state captures pass focused 14/0; they are not frozen or natively qualified. Await the pending owner fixture choice, then prepare only the authorized disposable working save, freeze the combined observer candidate and repeat affected native checks. 1920x1200, physical input and Blessed Signet rendered coverage remain open. [Exact inputs, receipts, limitations and next actions](docs/PLAYTEST-REPAIR-REVIEW-CHECKPOINT.md). Earlier records below retain their original identities.

> **Stable 0.6.10 published, 2026-11-04:** owner-authorized release after merged PR #19, from product `6c754257b25ebe456a760bc1d413352ac7844de4`. Cast available is the default; format 6.5 resets older availability choices once. Complete offline 671/0, source 47/0, publisher gate 8/0, deterministic builds 3/0 and downloaded package 6/0 pass; public assets, annotated tag and Latest status verified. Native acceptance remains NOT RUN, including Heroism and prepared-slot reuse. [Exact identities, first failed attempt, correction, commands and next action](docs/RELEASE-0.6.10-RECORD.md). Earlier campaign/feature records below remain historical.

> **PR #19 P2 correction, 2026-11-04:** branch `codex/kingmaker-buff-planner-cast-available-default`, product `590a96faccb0492ed494faea24c6b4606bc79b4e`, version 0.6.9 (unreleased). An accepted run now owns its reporting snapshot independently of later no-op/refused attempts. Both-mode reproduction: 2/2 before correction; committed Windows focused checks 48/0, source 47/0, build 1/0, guarded helper 6/0. Native acceptance NOT RUN. [Evidence and exact next action](docs/CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). Earlier receipts below retain their original source identity.

> **Active mission: Cast available default, 2026-11-04.** Branch `codex/kingmaker-buff-planner-cast-available-default`; product `3feceb5087bc7eeb5d85da095cec3841c622f883`, version 0.6.9 (unreleased changes). Format 6.5 migrates the old strict default once. Shared game-log feedback is noninterrupting. Focused 88/0, source 47/0, Release build 1/0; native acceptance NOT RUN. [Exact commands, evidence, limitations and next checks](docs/CAST-AVAILABLE-DEFAULT-CHECKPOINT.md). [Draft PR #19](https://github.com/howardreith/KingmakerBuffPlanner/pull/19) is open through the tested guarded helper (6/0). Next: PR review and separately selected native checks. No merge, release, live install or save change. Earlier campaigns below remain historical.

## Owner-authorized stable 0.6.9 release — 2026-11-04

Merged base `07c31f2da0092d965e1e1649f807849b0a1f7b25`; preparation branch
`codex/kingmaker-buff-planner-release-0.6.9`; version commit
`11dc48aa1f7276dacf95198ace99a06b3d36a087`; final product
`c206b78aa36255d569cd90cf574ec20c8c4eaaa6`, version 0.6.9.
First publisher stopped at 652/1 on the cleanup-detail source-contract assertion;
kept it intact and appended diagnostics separately. Focused correction 29/0;
final complete offline 653/0, source 47/0, gate 8/0, guarded push 6/0,
deterministic build 3/0 and packages 6/0. Stable Latest v0.6.9 published
18:10:06 UTC; downloaded ZIP/digest/checksum/DLL/version/tag verified.
Native Heroism and UI acceptance NOT RUN; player report remains open. Next:
guarded recipe/selection preparation if native work is selected.
[Commands, durations, hashes, evidence and limits](docs/RELEASE-0.6.9-RECORD.md).

## PR #18 reporting review correction — 2026-11-04

Branch `codex/kingmaker-buff-planner-heroism-repeat-cast`; reviewed HEAD
`f694878a5552fb31abdb6b060f0bb7e2f34fc09f`; corrected tested HEAD
`e1e35c9edbc6fe853a5e45dde66aa5cf05c1e523`, version 0.6.8 unchanged.
Reproduced three lost Animated route-evidence failures officially (0/3, 7.911 s).
Preserved actual spending records alongside confirmation detail and added the
combined-evidence assertion; official focused 42/0 (9.317 s), source 47/0,
build 1/0. Qualification checks unchanged. Normalized evidence whitespace while
preserving original identity/result, and corrected the native handoff order.
Native Heroism and native spent-slot-to-available-slot reuse remain NOT RUN.
Next: review; native work begins with executable recipe preparation.
[Review evidence, exact command, hashes and limits](docs/HEROISM-REPEAT-CAST-REPAIR.md#pr-18-review-correction-preserve-spending-route-evidence).

## Heroism investigation and diagnostic checkpoint — 2026-11-04

Dedicated branch `codex/kingmaker-buff-planner-heroism-repeat-cast`, base
`d444b1720fa10704f59bc07fdcd4367f9314856f`, tested product/test HEAD
`5b384efdf2ada02bfdce2ed43f2c67ad6d842620`, version unchanged at 0.6.8.
Production fixture reproduced unchanged-effect spending/halt and misleading
absence wording: baseline 16/2. Corrected diagnostic evidence/wording and
Animated report detail; final source 47/0, build 1/0, focused 39/0 in 7.917 s.
The reporter's gameplay defect remains open; native Heroism rows NOT RUN because
the exact-candidate casting allowance/reporter evidence is absent. No installation
or saves changed. Next: draft review, then guarded native classification.
[Commands, logs, hashes, investigation and verification limits](docs/HEROISM-REPEAT-CAST-REPAIR.md).
Guarded push checks 6/0 (1.665 s), remote HEAD verification passed;
[draft PR #18](https://github.com/howardreith/KingmakerBuffPlanner/pull/18) created.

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

# Kingmaker Buff Planner Journal

## 2026-10-20 — 0.6.6 stable publication

The owner requested 0.6.6 after PR #14 merged. Preparation branch
`codex/kingmaker-buff-planner-release-0.6.6` started from merged `main`
`25510dac2229def5c176f110bc0f847228d4a149`; product/tag commit is
`5b28efefee47448dbf187e8e37c7336314e054d0`. The guarded helper pushed
that commit (guard tests 6/0). Source validation passed 47/0. GitHub release
`v0.6.6` is stable and Latest; ZIP SHA-256
`3685de56e61124b7456afddc15fcc7e29a478df0517452a84465ea3faeca6c1d`,
DLL SHA-256
`e5a4d2fff453a314247b6ecf8cc9277f136549dae227b3a6365441b196a23b81`.
Independent download hash and checksum matched; post-publication offline C#
tests passed 597/0, publisher gate 8/0, downloaded package validation 6/0.
The [release record](docs/RELEASE-0.6.6-RECORD.md) details a failed first
publisher attempt due to a transient test runner file lock and the subsequent
no-replace refusal after the exact candidate was published. No native test of
this ZIP was run. Next: owner tests persistent Spells focus and Inspector
text-only scrolling, retaining the matching UMM/Unity log.

## Full 0.6.3 release published — native controller acceptance pending

2026-10-20: [PR #12](https://github.com/howardreith/KingmakerBuffPlanner/pull/12)
merged at `cc2f165`; release preparation branch
`codex/kingmaker-buff-planner-release-0.6.3` committed `59eda0f`; isolated
main integration product `f82555c2c52d2580b187be7006555c855a8862fe`.
Owner-authorized pre-runtime publisher passed source **47/0**, offline C#
**582/0**, publisher **8/0**, two identical builds, and strict package
validation **6/0** per package. Published full/non-draft/non-prerelease
GitHub Latest v0.6.3 at 17:35:34 UTC. Annotated tag peels to product;
downloaded ZIP and checksum match. ZIP SHA-256
`ee1ca6c22e684514a0ecd880d4c896160361b04a4484f905cdbe326f653d56c7`;
DLL `9d251916f2835119ef4a906b522593d846af5f70043485d94c84e816185165df`.
[Full record](docs/RELEASE-0.6.3-RECORD.md) gives commands, paths, limits,
rejected null/base theory, and next action. The exact release was not run in
the game; native F02 remains NOT_RUN. No installation, save, or other mod
was changed. Next: guarded no-cast controller card → editor → Back → repeat,
then active-run card → quick controls → Stop.

## PR #12 controller card review correction — 2026-10-20

Branch `codex/kingmaker-buff-planner-controller-card-activation`, product
`69f114caae5dd80d410e7dfdebd5d0b810628c6c`, version `0.6.2`.
Restored the running-routine card route to quick controls and Stop; classified
editor, running controls, Classic review, recovery, and unavailable terminal
outcomes. `powershell -NoProfile -ExecutionPolicy Bypass -File
scripts/Test-Development.ps1 -Only 'controller-'`: source `47/0`, build `1/0`,
controller `37/0`, 6.2 seconds; DLL SHA-256
`5E8CB0D5A428D6F481E87E22D1FFE0A8FCC3DEB14D6085433638CB78A1DDE4AD`.
Detached regression covers animated start, closed controls, card handoff,
reopened Stop, and no second cast. Native F02 remains NOT_RUN; no install,
gameplay, save, package, or release change. See
[repair record](docs/CONTROLLER-CARD-ACTIVATION-REPAIR-2026-10-20.md).
Next: guarded native no-cast card → editor → Back → repeat observation,
then active-run card → controls → Stop if the first route succeeds.

## Controller card activation repair — 2026-10-20

Branch `codex/kingmaker-buff-planner-controller-card-activation`, product
`86414032510d5302326dadbb9800b83522ded43a`, version `0.6.2`.
Focused command `scripts/Test-Development.ps1 -Only 'controller-'` passed
source `47/0`, build `1/0`, controller tests `36/0`; DLL SHA-256
`AB35DA10AAB3104E8C19D5896788AAF803F6C58650258DDDB03462587FE3B3C3`.
Native installed assembly and mod hashes, rejected null/base theory, source
admission gap, evidence limits, and exact next guarded no-cast action are in
[the repair record](docs/CONTROLLER-CARD-ACTIVATION-REPAIR-2026-10-20.md).
No live controller result, installation change, push, or release is claimed.

## Full 0.6.2 release published and verified

PR11 merged2026-10-20T12:10:28Z; non-fast-forward guarded main push product
`6090e6232c9dcec7d8e890585aef8976ef87c70a`. OwnerAuthorizedPreRuntime
source47/0, C#579/0, publisher8/0, deterministic2 and strict package6/0.
Published2026-10-20T12:11:41Z, full/non-draft/non-prerelease, Latest.
Annotated tag peels to product; independently downloaded ZIP and checksum
match GitHub digests. ZIP SHA256
`b9a465691a07d8927b9cf46b66da57167659284282c8da551c483ed3a3dddfb1`,
DLL `d3cd91b2c76f2f8a4ccefeea77b96aee9ee80dfc16532aee7250d6e43972dcfb`.
Full identities, commands, artifact paths, rejected controller theory,
uncertainty and next action in [release record](docs/RELEASE-0.6.2-RECORD.md).
Occupied main worktree/old releases preserved; no game/install/save/settings/
unrelated-mod mutation. Native Linux 2.1.5d acceptance NOT_RUN. Next action:
exact 0.6.2 ZIP on disposable native Linux campaign, first exception/logs.

## Owner-authorized public Linux trial prerelease

2026-10-20T03:27:08Z `v0.6.1-linux.1` published as prerelease/non-Latest;
annotated tag peels to product `be68ca0ef00137e5fef344b4ea43ad81d073fa96`.
ZIP `adf4c974e0579675665a35968f3f12ebbf6c5ac15b2aa59f373990b7e8b82942`;
DLL `b513a28fb3d65e89f34f145a806ca7867ace267a09e4e5fb2eee1856d8f3489e`.
OwnerAuthorizedPreRuntime source47/0, offline C#579/0, publisher8/0,
deterministic2 and strict package6/0. First publisher stopped on local
historical tag conflicts before validation/publication; fresh isolated clone
of pushed HEAD completed unmodified gate. Downloaded assets independently
verified. No native Linux/Windows game run, merge, or commenter reply; draft
PR11 stays open and stable0.6.0 remains Latest. Acceptance NOT_RUN, not
confirmed Linux compatibility. [Receipt/manual trial](docs/LINUX-2.1.5D-CANDIDATE.md)
has commands, hashes, paths, uncertainty and next action.

## Native Linux 2.1.5d trial candidate

Branch `codex/kingmaker-buff-planner-linux-2.1.5d`, base `2bc6cc1`, manifest
commit `bc00dbd`, versioned product commit `2d30ff970fa65f9a1f1422e4eef15d854511c73b`.
The initial 0.6.0 diagnostic changes only `GameVersion` 2.1.7 to 2.1.5;
strict package6/0 and five-entry byte comparison0 unexpected differences,
published DLL unchanged. Versioned 0.6.1 ZIP `2f0b1247aa3a12935c6c077d6117fc423ce5402c0025407110b811660d0f37b7`;
two deterministic builds, source47/0 each, build1/0 each, package6/0 each,
final package6/0, wrapper3/0. Log and release manifest under `artifacts`;
[candidate record](docs/LINUX-2.1.5D-CANDIDATE.md) has full identities.
Windows 2.1.7b/UMM0.33.0.0 references were available, no Linux2.1.5d
installation/assemblies. No runtime, Windows game regression, or C# behavior
suite selected. Controller API absence remains an unproven theory. Linux
acceptance NOT_RUN; next action is exact diagnostic on native Linux, first
exception if any, then exact 0.6.1 smoke test. Guarded WhatIf6/0 and remote
push verified4553e99; [draft PR11](https://github.com/howardreith/KingmakerBuffPlanner/pull/11)
targets main2bc6cc1. No public release/merge.

## Full release0.6.0 published and verified

PR10 merged02:51:49Z; guarded main integration product c98b43446c13534a2d165b6ca18a264602957758.
Unchanged established OwnerAuthorizedPreRuntime publisher: offline579/0, source47/0,
publisher8/0, deterministic2/build3/package6 PASS. Published02:52:33Z, full/non-draft/
non-prerelease, Latest verified. Annotated tag peeled to exact product; downloaded
ZIP/checksum match remote digests. ZIP54a7b985...921dfa; DLL240aeaa8...125da2,
MVIDa6339ffd-16b2-4126-a7e3-43eda0fd32d4. Full identities/commands/times in
docs/RELEASE-0.6.0-RECORD.md. Existing main worktree/old alphas left untouched;
no game/install/save/settings/profile/unrelated-mod mutation, native restoration
NOT_RUN. F01-F10 still NOT_RUN; publication permission is not human acceptance.
Separate Alpha4 safety scan remains running; its results do not qualify0.6.0.

## Owner-authorized full release0.6.0 preparation

Owner explicitly requests default-branch merge, push and full release/new version.
Base5276b21, clean feature branch, remote main dcf718f, PR10 draft/mergeable;
version0.6.0 unused at intake. Select unchanged established pre-runtime publisher:
complete offline C# suite, publisher gates, two deterministic builds/package checks,
not human/native acceptance. Existing Alpha4 scan26124/83416 remains running;
do not duplicate/kill it or inherit its results. Prepare version surfaces and
honest current docs, preserve old histories, integrate in isolated main clone.
Actual product/commands/counts/hashes follow in docs/RELEASE-0.6.0-RECORD.md.

## Alpha4 extended checks: preserved intermittent fixture failure, remaining stages running

ef63e54 v2: arguments28/0, source47/0, package6/0, corrected C#579/0; scratch
Info.json cleanup FAIL, original exception obscured. Synthetic transaction records
Restored/verified, no lock; leftover synthetic files retained. One isolated unchanged
filesystem suite38/0 including retry cases; combined FAIL not erased. Resumed
remaining original safety children02:31:31Z, WindowsPS5.1 PID26124, exec83416,
buffered remaining-safety-stages.log. No native launch/staging or new product.
Original source gate still FAIL, no runtime bypass/qualification receipt inferred.
Additional read-only exact-assembly inspection identifies console main-menu load
service as MainMenuUiCanvasPartContext, distinct from in-campaign CommonUiLoadService;
private controller-native-load-services evidence retains actual IL. No observer
implementation/native load evidence inferred from that inspection.

## Alpha4 corrected-reader wrapper retry scoping

a643b8a harness: launcher28/0, source47/0, package6/0, C#579/0; then FAIL in
synthetic foreign-once retry. Wrapper globally limited attempts to1, including
the fixture's deliberate retry scenario. Scoped the limit to actual deployment/
launcher full-history stages, restored defaults after each; fixture unchanged.
No product/game/installation/save changes. Preserve first log; corrected v2 run
must prove fixture retry behavior before any real purity comparison.

## 2026-10-17/18 Alpha4 publication and corrected-reader safety selection

Published02:18:48Z, product/tag69a48a4, notes/pushed brancha78b6ab. Draft ZIP and
checksum downloaded/matched; flags/tag/unchanged main/stableLatest0.5.3 verified.
Guarded push WhatIf6/0; PR stays draft. [Publication/evidence record](docs/CONTROLLER-ALPHA4-PUBLICATION.md).
Owner authorized extended checks after publication. Broad28/0arguments47/0source
577/1C# stopped before purity; matched Alpha3 reproduces failure once (0/1).
Classic behavior passes; first-statement source assertion rejected controller
cleanup preceding the reset. Reader now checks compiled reset-before-both-close,
with missing/late/wrong-value negatives; focused39/0,5.7s. Production untouched.
Narrow exact-product corrected-reader sequence retains all remaining source/safety
children/full-history inventories (attempts1/leasewait120). Not old-wrapper PASS,
native qualification, new product or retag authority. No game/live transaction.

## 2026-10-17/18 owner requests Alpha4 before extended checks

Owner explicitly requests alpha publication for manual testing first, then
continuation of the discussed extended guarded checks. Select unchanged frozen
product69a48a4/.4; focused64/0 and deterministic ZIP already verified. Prepare
manual no-cast/full-controller notes, guarded feature-branch push, draft
prerelease upload, download/hash validation then publish non-Latest. No new
native acceptance inferred, no main merge or normal-install replacement. Public
tag must point to product, not later docs. Prior alpha artifacts preserved.

## 2026-10-17 DATA availability and read-only native preflight

Owner confirms DATA free for guarded disposable-fixture work; no longer blocked
on availability. Clean intake99d6d9c; product69a48a4/.4 preserved, no new build.
Four existing read-only prerequisite groups PASS: foreign lease; unresolved
transaction/fixture/protected-review; Steam exact offline/cloud/app safety;
authorized Automation pair. No game process/lease/transaction created. Exact
console main-menu/load contracts inspected privately; old manual scenario is
mouse-specific, not cold-controller evidence. Controller route remains unfinished.
20s bounded count reaches317699 historical files before finishing backups;
128-file existing hash helper sample3.224s extrapolates16016s for just one
two-inventory subset. Full mandatory purity/aggregate longer, over ordinary
30-minute ceiling; not launched or bypassed. Read-only probe/process invocation
corrections are disclosed in [preflight](docs/CONTROLLER-NATIVE-PREFLIGHT-2026-10-17.md).
No live input/desktop/Mods/settings/profile/save change; restoration and F01-F10
NOT_RUN. No source or behavior retest claimed for these documentation changes.
Next requires safe controller-specific route implementation plus a separately
selected extended safety-validation budget, not another availability request.

## 2026-10-17/18 full-controller scope and local implementation

Frozen product69a48a4d4c6484abf84549ab8bb062195cedb380, local .4, after
integration baf221b and authoritative mission-mirror alignment. Clean frozen
focused64/0,7.3s; deterministic DLL/ZIP/build/package PASS. Exact hashes/MVID,
commands/logs/environment and remaining native work:
[.4 receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.4.md).
No source rebuild for subsequent documentation, no remote writes. Scope remains
IN_PROGRESS; F01-F10 NOT_RUN. Guarded controller observer route is still required.
Distinct .4 ZIP and local test note copied into the handoff folder; ZIP hash
matched. No prior artifact overwritten. Compiled BuildInfo/MVID re-inspected,
frozen tree clean. Current-scope23 local links and whitespace checks passed;
initial link-check command's root-path handling was corrected before the strict
successful pass. No new DLL build or native qualification for documentation.

Owner supersedes mouse-required authoring and deferred card/full-authoring scope.
Intake clean branch codex/kingmaker-buff-planner-controller-ui at e08031ba;
read-only PR #10 OPEN/DRAFT matches. Preserve all frozen .1/.2/.3 artifacts,
Alpha 3 cancellation/viewport-scroll fixes and working KMG/CotW startup. No other
mod touched. Foundation e4dcbfc: current mission, safe inactive-parent text
initialization, controller-owned materials/root host, semantic focus/grid/repeat.
Card checkpoint 117b7f1: actual native view/VM/cart/navigation adapter, passive art
only, code-drawn icon, MIT attribution; integration is subsequent source work.
Current working .4 integrates controller commands into existing control callbacks,
exact source/recipient/edit/options/recovery/services, source-aware card/book/run
handoffs, owned transition input, Classic consent and no physical typing requirement.
Owner reports spellbook origin rendered worse: compare canvas/material/lifetime
for both sources; no build-matched pixels prove cause or correction yet.

Selected Test-Development prefixes controller-,planner-escape-,native-text-material-,
native-source-tabs-,input-lease-,native-window-takes-,casting-workspace-campaign-bound-,
spellbook-entry-,graph-,native-theme-: **64/0**, 6.5 s; source47/build1/test compile
PASS; artifacts/controller-access/full-controller-final-development.log. Earlier
45/0, 37/0 and rendering4/0 logs retained separately. Two compile iterations
corrected nonexistent routine Order and Component/Canvas signature; not baseline
failures. Private installed IL evidence under artifacts/controller-access is not
distributed. Installed DATA DLL 0.1.1-rc3, SHA256
78407dd4c7240ce25c7654715854e83061da744a18d8eb4a2198fdffec5e3080,
MVID c0cc9cbc-8075-4d98-a32e-29972aafa7fa; not screenshot identity. No game or
foreign lease at intake, but current exclusive session confirmation remains
pending. No runtime/staging/settings/profile/save mutations; restoration NOT_RUN.
F01-F10 NOT_RUN; assignment IN_PROGRESS, not controller-support-complete.
Next: freeze distinct .4, focused frozen validation/deterministic local package;
then complete guarded no-cast controller observer route and, after authority and
prerequisites, record real card -> author/search/save/return, initial/settled
1920x1200 and compact frames from both origins. Finite-resource execution later.
No remote writes/release/tag/merge/permanent installation authorized or performed.

## 2026-10-17 owner-requested Alpha 3 publication / PR update

Published v0.5.4-controller.3 at 2026-10-18T00:39:48Z, product/tag
7a7faec9a0824ff192271d12d1a9cde4199452cf, documentation HEAD at publication
eb125de9d43ee56db43dd3c82cf88c62f38377cb. Existing draft PR #10 body updated
with both review corrections and exact 62/0 frozen evidence; no merge/ready flip.
Guarded-push WhatIf6/0, fast-forward remote verification PASS. Owner-selected
artifact-only alpha route reused the unchanged deterministic .3 ZIP; draft
upload/download ZIP and checksum matched before publication. Remote asset
digests, prerelease=true/draft=false/latest=false, product tag and unchanged
main/stableLatest v0.5.3 verified. ZIP 909204 bytes, SHA256SUMS SHA-256
c644071d35c7a1bca0e31852cd92db6e1c2bb63f244aaa7ff199a8604ee95079;
full DLL/ZIP/MVID, commands/paths: [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.3.md).
A shell-quoting invocation failed before any upload; remote state checked and
corrected plain-quote invocation succeeded. No partial public/duplicate release
or overwritten assets. 31 relevant links/whitespace checked; no source rebuild
for later documentation. No native desktop/game/staging/Mods/settings/profile/save
change, runtime/restoration NOT_RUN. Next owner action: no-cast authoring workflow
plus text Escape, full report scroll, initial/settled 1920x1200 and compact
screens before finite-resource runs. Full gamepad graph editing/card deferred.

## 2026-10-17 alpha .3 review corrections / product freeze

Frozen product 7a7faec9a0824ff192271d12d1a9cde4199452cf in
private/worktrees/KBP-CONTROLLER-ALPHA03. Final frozen selection 62/0 (6.9 s),
two deterministic builds/package6/release3 PASS; combined14.924 s. Exact hashes,
MVID, commands and native limits in [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.3.md).

Continued clean PR #10 branch at 2144f2c470fc34084c016c79f9558811c6abce69;
remote matches, PR OPEN/DRAFT. Owner explicitly requested two reviewed fixes,
PR update and a new alpha. Version .3 is new; .1 published and .2 local frozen
artifacts untouched. No other mod/game/save/settings edits or runtime selected.
Installed TMP KeyPressed sets m_WasCanceled for Escape, then OnUpdateSelected
calls DeactivateInputField, which clears m_AllowInput before end-edit. Private
assembly evidence: artifacts/controller-access/review-tmp-cancel.private.txt.
Added owned-root cancellation observation before deactivation, retained through
the shared production Back request path regardless of selected/focused state
at poll time. Only the current edge is retained, not a stale wasCanceled flag.
This corrects the .2 receipt's too-strong pre-request ordering claim. Results
now move 75% of viewport height and stop inertia, preserving readable overlap.

Explicit development command: powershell.exe -NoProfile -ExecutionPolicy Bypass
-File scripts/Test-Development.ps1 -Only
'controller-,planner-escape-,native-text-material-,native-source-tabs-,input-lease-,native-window-takes-,casting-workspace-campaign-bound-,spellbook-entry-'.
PASS=38 FAIL=0, 6.0 s reported / 6.196 s child wall; source47/build1/test compile
PASS. Log artifacts/controller-access/review-fixes-development.log. Includes new
before/after-cancel, no-nested-layer/second-press and complete report-line scroll
coverage to 100,000 units. No native usability/pixel/input PASS. Freeze source,
run focused neighbors/package in clean isolated output, guarded push and publish
a non-Latest alpha with exact hash/MVID receipt; keep PR draft. No stable merge,
installation, KMG/CotW work or broad compatibility/runtime campaign is selected.

## 2026-10-17 owner-requested PR access/layout update

Owner requested opening a PR after the local candidate handoff. Read-only GitHub
check found existing #10 OPEN/DRAFT, feature branch head
2a04579a460064d53f4f87d34defb22a96dbc227, base main. Reuse/update that PR rather
than create a duplicate. Local reviewed documentation HEAD before this receipt
was 4aa49bd3345c271381d14d0e1da8bcebfd1bb593; frozen product stays
32f6385206694b7cdb102d1b938f7b2b1acb2d1b, version 0.5.4-controller.2.
No source rebuild or test rerun selected: existing frozen 60/0 (7.0 s) and
deterministic candidate identity remain unchanged. Explicit additional check:
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GuardedPush.ps1,
PASS=6 FAIL=0, 2.504 s child wall. Its clean-tree, approved-origin/branch,
credential/generated-file and fast-forward checks are preserved. Publish only
through the owned lab Push-KingmakerBuffPlanner.ps1 helper; require returned
remote HEAD/PR head to match this receipt commit before reporting success.
Update PR title/body for actual editor access/layout repair, retain draft and
historical identities, expose all NOT_RUN native gates and deferred card/full
gamepad editing. No release assets, tags, default-branch merge, installation,
game interaction or save changes are authorized/performed by this PR request.

## 2026-10-17 frozen controller access candidate .2 / local handoff

Product 32f6385206694b7cdb102d1b938f7b2b1acb2d1b preserved in clean detached
private/worktrees/KBP-CONTROLLER-ACCESS02-VERIFIED. Focused frozen selector 60/0 (7.0 s),
source47/build1, package6 and deterministic two-build/release3 PASS; combined
15.873 s. Exact ZIP 0a79c3b10dd2f1adfe8ba85888c9099b1885002f5b7c77d10a429f7c743930ef;
DLL fd37060969c1cc4d0fb092b14f410bc6f585feb269a2dd45a38353e9e8bfb15f;
MVID 9eae87dc-ce34-4e79-af0d-da49a3747dcb. Local-only installable .2 ZIP and
receipt delivered to handoff; parent checkout records documentation separately.
Exact commands/logs, controls, source-only limits and native A01–A08 remaining
checks: [receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.2.md).
Read-only GitHub check: PR #10 open/draft, remote HEAD2a04579; no concurrent
remote correction to merge. No push/PR update, release/tag, merge or install.
Foreign live game/lease left untouched; no runtime transaction/restoration debt.
No rendered geometry, physical controller or mouse authoring native PASS claimed.

Pre-delivery c75b030 .2 snapshot (59/0) remains frozen, not selected/delivered.
Mixed Escape/native Back review found a double-handling risk: 63b9082 introduced
one neutral-edge latch preserving original text-only intent. Its 59/1 was an
obsolete source-wiring expectation, not the new behavior test. Corrected the
assertion at 32f6385; narrow 2/0 (6.7 s), then selected frozen 60/0 above.
All intermediate logs/artifacts retained. All three private owner ChatGPT photos
were inspected at original 1920x1200: severe narrow text clipping, native book
controls/no footer, and native menu/X hint/no card. Receipt records hashes and
limits. They establish old observed failures, not repaired rendered acceptance.
Documentation-only handoff checks: 10 relevant document slices, 18 local links,
zero broken links/conflict markers; git diff --check clean. All 23 explicit
selector prefixes have registered tests (separate from the frozen 60/0 run).
Selected ZIP/manifest/source and handoff copies hash-matched; original public
alpha ZIP hash rechecked unchanged. No source rebuild for these prose updates.

## 2026-10-17 controller access correction — implementation checkpoint

Implementation preserved at b64e86c. Subsequent review hardens optional geometry
logging (cannot break construction), actual results-settled sampling, deferred
mode cancellation/Stop ownership, and input-dispatch failure cleanup. Added an
identity-only queued-mode action regression; controller-opened editor Run now
instructs returning to the selector instead of submitting while fullscreen.
Pre-freeze selected neighbors: 59/0 in 6.5 s, source47/build1 PASS, log
artifacts/controller-access/development-final.log; distinct local version .2.
Candidate source and final frozen evidence are recorded separately after build.

Owner superseded run-only acceptance with actual same-session authoring access
and observed clipping repair. Continued clean legitimate PR #10 branch from
2a04579a460064d53f4f87d34defb22a96dbc227; preserved every frozen package and
unrelated mod. Installed TMP Awake calls LoadDefaultSettings, which can write
default UI sizeDelta. Controller labels now establish final rects after Awake,
disable owned auto-container resizing, use the font base material and emit
bounded creation/activation/settled geometry samples. No native pixels claimed.
Configure/default-empty focus, unavailable empty runs, contextual Confirm and
separate scrollable results replace basic explanation paging. The existing
workspace accepts a native Component host; mouse StaticCanvas behavior remains.
Controller editor reuses the active Rewired EventSystem with scoped physical
mouse fallback and native layer/Back/fullscreen ownership, including exact
pending mode-request cancellation. No input-mode property switch.

Console book CreateInputs/Hide/VM.Back contracts inspected. Y/Func02 is reserved
for book switching even when its hint is hidden. New owned footer binding uses
an available RightStickButton or FuncAdditional, checks book/base conflicts,
guards captured gameplay callbacks and closes the book through its own VM.
Source-aware handoff waits for actual Default/native-owner release; timeout
never opens. Basic workflow returns to quick access, not an unverified recreated
book context. Native card awaits verification of the repaired authoring flow.

Focused selector integration: 42 PASS / 0 FAIL in 6.1 s, source47/build1 PASS;
logs artifacts/controller-access/development-review.log and prior failing/passing
iterations retained. Real-session author/save/return/run, result isolation,
handoff neutral/cancel/timeout and exact native contract cases added. Intermediate
compile failures and four obsolete focus/wiring expectations corrected, not
reclassified baseline defects. Native construction/click/text/layout remains
NOT_RUN; no game launch, staging, saves/settings/install change or restoration
transaction. DATA foreign PID 22596 and KMG lease active at 23:50Z left alone.

## 2026-10-17 owner-selected controller alpha publication

Owner requested an alpha for another computer, explicitly without a full release
workflow/new tests. Published unchanged existing product
`9aec44e374b26b3561fa4402912c77a23a4e08ac`, version 0.5.4-controller.1,
as non-Latest prerelease at 20:06:32Z. Documentation HEAD at publication was
`b0d92ce0bffd5a01da7a37414c66bf517fc34b02`; tag targets the compiled product.
No rebuild/test campaign or permanent installation. ZIP/hash/source and package
integrity verified; uploaded ZIP/checksum downloaded and matched before publish;
post-publication flags/digests/tag verified. Strict package integrity 6/0,
0.54 s child wall. Prior 45/0 tests remain prior evidence, not rerun.
Exact assets/hashes/MVID/commands/authorization:
[alpha receipt](docs/evidence/controller-alpha-0.5.4-controller.1.md).
Stable 0.5.3 remains Latest, main unchanged, PR #10 draft/unmerged, native/physical
qualification pending. No DATA runtime/saves/settings/Mods mutation; restoration
NOT_RUN. Next: owner tests entry/exit first on the available other PC and reports
controller/startup/handoff/Back/input-isolation behavior before casting.

## 2026-10-17 corrected integrated candidate and native boundary

Frozen product `9aec44e374b26b3561fa4402912c77a23a4e08ac`, 0.5.4-controller.1,
CLR0.5.4.0; correction commit `8e4677ba2bb92969a30037875d3bf041f380ab9c`.
Clean-product focused selection 45/0, source47/build1/test compile PASS, 6.2 s
reported / 6.4519714 s child wall. Two deterministic builds identical; final
package6/0, release assertions3/0; 8.0408864 s stopwatch / 8.1444404 s child wall.
Exact commands/logs/hashes/MVID: [new receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.4-CONTROLLER.1.md).
Old ZIP hash rechecked unchanged. Stable 0.5.3/main release history not modified.

Read-only 19:51:18Z audit: 562 transactions, no unresolved state/protected-save
review, no running game/foreign lease. No runtime write/transaction/launch.
Restoration NOT_RUN. The launcher has no controller entry-only scenario; manual
hold occurs after mouse workspace capture, physical allowances are scenario-bound.
Actual live route audit is not complete. Prepared explicit
[no-cast entry/exit protocol plan](docs/CONTROLLER-ENTRY-EXIT-PLAN.md) instead of
relabeling a mouse run or bypassing guards. Required historical full-history
purity cost exceeds ordinary 30-minute policy; no broad wrapper launched.
Next: guard/observer extension with positive/negative tests, new observer identity,
separately selected safety/purity budget and exclusive DATA window, entry/exit
first, then only justified finite-resource cases. Keep PR draft and editor deferred.
Final handoff checks: local links/conflict markers 74/0, frozen old/new artifact
identities 4/0, whitespace clean. No source/script/test/version delta follows
the frozen merge product; this handoff is documentation only.

## 2026-10-17 release integration candidate

Merged main `dcf718fd7b70cf453dd25aa693fefc6aa503d826` into the controller
feature branch after correction checkpoint `8e4677b`. Kept both histories and
all main branding, license, release receipts, publisher/build-order changes and
two corrected wiring fixtures. Those scripts/LICENSE/CHANGELOG are byte-identical
to main; no guard was weakened. Resolved seven content conflicts by preserving
both documentation histories and advancing local prerelease metadata consistently
to 0.5.4-controller.1 / CLR 0.5.4.0. No release/default-branch integration.

Integration Test-Development selection adds the two main-corrected fixtures to
the review selection: 45/0 behavior, source47/0, build1/0, test build successful;
6.4 s reported / 6.680194 s child wall. Log
`artifacts/controller-ui/review-main-integration.log`. Diff whitespace clean;
no remaining conflict markers. Original 0.5.2-controller.1 ZIP remains untouched.
Next: freeze this clean merge commit, run its focused selection, create a separate
deterministic local candidate, inspect guarded entry/exit prerequisites/budget.

## 2026-10-17 PR review corrections

Intake `0539c081db0a6c75d57e5df95805900686e6e2fb`, clean
`codex/kingmaker-buff-planner-controller-ui`, version 0.5.2-controller.1.
Fixed all three reported P2s: owned entry detach/idempotence; authoritative
persistence header/explanations; latest refusal over historical success.
17 controller + 26 neighbors passed 43/0 via the exact Test-Development command
in [review receipt](docs/CONTROLLER-UI-REVIEW-FIXES.md), source43/build1/test
compile passed; 6.3 s reported / 6.5082444 s child wall. Failed reproductions
and intermediate correction logs remain, not relabeled. Detached actual-native
cleanup is exercised; live input subscription/handoff remains unproved.
Original frozen product `d04c1a7` and its package are untouched, historical and
not the next live candidate. Next: commit corrections, non-destructively merge
current main `dcf718f` preserving 0.5.3 branding/license/publisher changes,
validate affected integration and identify a distinct candidate. Then inspect
the guarded entry/exit-only route and its budget before any live action.
PR remains draft; full editor deferred; no game or installation interaction.

## 2026-10-17 owner-requested draft PR preparation

The owner explicitly requested a PR after local candidate delivery. This permits
the guarded feature-branch push and draft PR, not merge, tag, release, runtime
interaction or permanent installation. Intake HEAD
`acd56f9909e2ae9ee7a9e16121d25910ace213f4` on
`codex/kingmaker-buff-planner-controller-ui` was clean; candidate version remains
0.5.2-controller.1 and frozen product remains `d04c1a7` (full receipt below).

`scripts/Test-GuardedPush.ps1` passed 6/0 in 4.485 s child wall time.
Read-only `git ls-remote` and an exact-commit fetch established current main
`dcf718fd7b70cf453dd25aa693fefc6aa503d826`; merge-base is preserved mission
base `2194d0f0f597ebe8b8423f91f8e1fb6b1f65fdb7`. The PR three-dot diff contains
only this mission's three commits, not main's later branding/licensing work.
No existing PR for this branch was found. No main merge, source rewrite or
artifact rebuild is selected for this publication-only request. Draft review
must reconcile later main changes before any eventual merge and retain native/
physical qualification gaps. Historical no-PR statements describe the earlier
candidate checkpoint, not a continuing prohibition after this new request.

PR documentation/link/boundary checks passed 9/0; `git diff --check` passed.
Next: documentation-only commit, repeat guarded-push test on its clean HEAD,
guarded push, create and verify a draft PR against main.
No runtime transaction was started; restoration remains NOT_RUN.

## 2026-10-17 preserved execution candidate delivery

Branch `codex/kingmaker-buff-planner-controller-ui`; source milestone
`afa108f1fd2cc76f49f466c62bd1572f31663d15`, frozen product/harness HEAD
`d04c1a781770194966fa55df15000d627e14662d`, version 0.5.2-controller.1,
CLR 0.5.2.0. Later changes are documentation only; full controller editor remains
DEFERRED and no optional source follow-on obscures this execution candidate.

Frozen Test-Development exact selection in the candidate receipt: source 43/0,
production build 1/0, successful test compilation, behavior 38/0, 6.2 s reported
(6.4462946 s child wall). Build-Release: two identical source43/build1/package4/
creation1 passes, final package validation 4/0, release assertions 3/0,
8.294 s stopwatch (8.4338511 s child wall). Links before freeze 15/0,
inspector parser 1/0, diff whitespace clean. No broad runtime/purity campaign.
Final documentation checks: relevant links 19/0, receipt/artifact identity 6/0;
`artifacts/controller-ui/documentation-final.log`. Product bytes were not rebuilt
for this later documentation checkpoint.

ZIP `artifacts/release/0.5.2-controller.1/KingmakerBuffPlanner-0.5.2-controller.1.zip`;
SHA-256 `50c85871a64039702786fca12586cd49a643b0ad3908f565ef4f03278b882bd5`;
DLL `4b5d2b0c5fbbdfd2d898e359b4d6da780c859a62358cbf6306e967c9c217e19f`;
MVID `72d854ad-48ce-4d2d-8140-7769f2ba7ec5`. Exact paths/manifests/test
identity and retained logs: [candidate receipt](docs/CONTROLLER-UI-CANDIDATE-0.5.2-CONTROLLER.1.md).

DATA Windows PnP sees the owner's USB Xbox 360 controller; game recognition is
unobserved. Foreign game/lease active at 16:48:33Z, PID29980; 562 project
transactions Restored/no unresolved project transaction. No foreign interruption,
runtime staging/launch, live save/profile/settings mutation or allowance.
Restoration NOT_RUN. No push/PR/merge/tag/publication/permanent installation.
All E01–E13 live gaps remain explicit; no C-series PASS is reused.

Rejected theories and boundaries are retained in implementation/acceptance.
Exact next action: owner reviews the preserved candidate; prepare narrowly tested
guarded controller observer/allowance support, then select an exclusive DATA
qualification window and budget preserving all existing safety/purity/restoration.
Existing mouse manual/physical scenarios cannot be relabeled as controller proof.

## 2026-10-17 execution candidate freeze preparation

Entry/source milestone `afa108f1fd2cc76f49f466c62bd1572f31663d15` is preserved
on `codex/kingmaker-buff-planner-controller-ui`. Its final entry selection passed
13/0 in 7.2 s (source 43/0, production build 1/0). The existing prerelease
mechanism identifies the local candidate as `0.5.2-controller.1`, CLR 0.5.2.0;
only version metadata/player and architecture documentation follow that source
milestone. Stable releases/archives are untouched. No optional editor work.

The read-only 16:48:33Z audit found 562 project transactions Restored and no
unresolved project transaction; foreign Kingmaker PID 29980/lease were active.
No interaction or mutation was attempted. Relevant new documentation links 3/0
and `git diff --check` passed. Next commands on the clean candidate product HEAD:
the implementation's exact 38-test Test-Development selection, then
`scripts/Build-Release.ps1` (its two deterministic Build-Local passes and strict
package validation). These are pending at this preparation checkpoint; a separate
receipt will bind their results/hashes/MVID to the frozen product, not later docs.

## 2026-10-17 controller execution-first source checkpoint

Branch `codex/kingmaker-buff-planner-controller-ui`, preserved exact intake HEAD
`2194d0f0f597ebe8b8423f91f8e1fb6b1f65fdb7`, version 0.5.2. Clean intake;
existing worktrees retained. Read-only origin/main is the supplied
`dcf718fd7b70cf453dd25aa693fefc6aa503d826`. No history replacement/fetch merge.
Revision 2 explicitly replaces full-editor-first scope; mission saved in
`planning/KBP-CONTROLLER-UI-MISSION.md`.

Native menu entry/semantic focus, mapped edges/neutral latch, explicit Stop,
owned native input layer/base dispatch suppression, cold shared-session binding,
canonical Run and controller-readable refusal/result details implemented.
Classic remains unchanged with a mouse setup explanation. No mouse navigation
or hover rewrite, second planner/profile/executor or new packaged dependency.

Commands/evidence: explicit Test-Development selection in controller implementation;
initial focused behavior 21/0 in 6.2 s; reviewed behavior 38/0 in 6.5 s,
source 43/0, production build 1/0, test build successful. Intermediate new-code
compiler errors were corrected; no known baseline failure converted to PASS.
`artifacts/controller-ui/development-*.log`, `prefix-selection.json` and private
assembly IL evidence retain their original inputs. Assembly-CSharp SHA-256
`3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb`,
MVID `07fa1e4d-8618-41b3-9b8d-faa17d3b26f7`.

Owner plugged USB controller into DATA; Windows reports Xbox 360/HID controller
OK. Foreign Kingmaker/lease observed, untouched, subsequently released. No game
interaction, staging, runtime transaction, settings/profile/save modification,
push/PR/tag/release/permanent install. Restoration NOT_RUN. Offline script-backed
effect/spend outcomes do not establish native buffs or physical input.

Rejected: hidden editor initialization, global navigation, hotkey emulation,
fullscreen Stop, PushLayer-only isolation, device detection as gameplay proof,
old C-series evidence reuse. Physical/startup/layout/native outcomes remain
pending; full editor DEFERRED. Next: freeze execution source, stamp a distinct
local candidate, run the focused selection on frozen identity, package through
the existing deterministic route and record exact hashes/MVID separately from
documentation HEAD. Guarded controller protocol/observations follow owner review.

## 2026-10-14 human-feedback rc4 runtime-finding checkpoint

Continued `codex/kingmaker-buff-planner-human-feedback` from reviewed HEAD
`685dd5c0a9c5ebadb5c527ecb1cd121910968770`. Hash-helper commit
`d6a57d114096cb362212a586faa1a83018d8c67e` restores PowerShell literal-path
semantics before read-only stream hashing; the matched divergent-directory,
special-character, WhatIf, provider, missing and unreadable checks pass 8/0.

The selected rc3 supervisor first retained pre-runtime Git stderr-wrapper
failure `kbphf-rc3-20261014-01`. Corrected operation
`kbphf-rc3-20261014-02` (product `debd406`, harness `d6a57d1`) passed one
five-target purity window after 2 h 06 m, then actual RunId
`kbphf-rc3-20261014-02-ui-owner` returned FAIL. Kingmaker exited, Mods restored
and protected saves compared clean. No compact, selection, allowance, second
purity or cast run started.

The actual record was 1920x1080 rather than owner 1920x1200. Four Resources
states had ten visible native-layer cells, correct scopes, clipping and focus,
but original-resolution review found planner text bleeding through the
PaperSlip header. Cold open was 463.494 ms request-to-confirmed-frame-end;
later ordinary opens were mostly 106.783–121.409 ms with 368.654/398.747 ms
discovery/reconciliation outliers. Resources open/all/selected/reopen were
30.930/28.895/33.435/31.547 ms handler-to-confirmed-frame-end. The observer
had seeded two of three recipients (`free=1`), so assignment steps were skipped
and no buff-switch/recipient-toggle timing is claimed.

Successor commit `19e2e777261ff7887f0b8f62c8adcc75161220c5` adds a full-
dialog opaque backing beneath the approved native parchment and reserves two
recipients in native observer schema 7. Focused checks: source 43/0, build 1/0,
native UI 11/0, hashing 8/0, direct launcher arguments 26/0. Build-Local passed
package 4/0 and produced frozen version 0.5.1-rc4: ZIP
`1a38d33439392a9c1da5202c1537357213177432e8bca174b550c88ab0c68036`,
DLL `093b08fc1f50ba334a05e75dd24eb785808885c5826d1ee6fffa63149591a287`,
MVID `be795e3c-7c39-41a7-98e2-fdc5c177c326`. rc4 is NOT_RUN. The full evidence,
acceptance and fresh 7 h 30 m batch are in the
[rc4 decision receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC4.md).

## 2026-10-14 human-feedback rc3 preparation checkpoint

Continued `codex/kingmaker-buff-planner-human-feedback` from reviewed HEAD
`90d658d2506184bc09d65989d6145ae066a6b337`, preserving correction source
`e06d803400893f4cd68d0066ae2421d0085db243` and the rc1/rc2 packages. Product
commit `debd40674ed2a6ed9f6e3423671f6ec2180bead0` captures open requests before
discovery/session binding/view construction/reconciliation, records those and
display/calculation/rebuild/theme/layout stages separately, and calls the
correlated asynchronous measure `handlerToFrameEndMs`. Expected state and
supersession/cancellation are explicit. Resources open/reopen/scope switches
use the incremental path and require visible native-layer cells for correlation.

The same product commit adds `policy-shared-powerful` to the established
guarded casting qualification. It proves strict zero-dispatch/no-spend refusal,
persists and reloads only Cast available, verifies authored intent, then uses
the shared planner/HUD policy resolver and existing fresh session compiler,
gate, boundary and executor for the ordered affordable subset. Omission reasons,
per-casting native/enhancement costs, shared-pool deltas, no-op and combat
refusal are judged. No parallel executor or blanket continuation was added.

Final focused command selected
`execution-policy,shared-recipes,policy-route,human-feedback` plus the policy
reader: source 43/0, build 1/0, C# 20/0, reader 7/0. Direct launcher arguments
passed 26/0 and real `-File` argument checks 8/0. The retained rc2 hash failure
was reproduced once: inherited WhatIf simulated Get-FileHash's ProviderPath
access, returning no hash object. This valid invocation exposed a pre-existing
helper contract defect. Hashing an explicitly read-only stream through the
built-in SHA256 command preserved real hashing and WhatIf mutation guards; the
corrected harness passed 38/0.

`Build-Local.ps1` on clean `debd406` passed source 43/0, build 1/0, package
validation 4/0 and creation 1/0. Version 0.5.1-rc3 ZIP SHA-256 is
`0d30c7fa430e618be1b7d871c68bdc894b79206018771b17b90ca9b8d3037e62`;
DLL SHA-256 `6875da1340cae51b6fb12b5c2bccbc94f102a1ab096251ec35346fcedeac7f7a`;
MVID `407d6a8b-139f-4800-8ee8-b259578ccdfa`. It is **NOT_RUN**, not installed
and not released. The latest calculations-only 67-casting/77-entry sample was
6.508 ms cold, 0.806/1.454 ms warm median/slowest, 0.673/0.921 ms buff switch,
and 34.217/37.520 ms autosave-bound recipient toggle; no rendered-latency claim.

The one remaining live batch needs two five-target purity windows (the cast
allowance exists only after selection), owner 1920x1200 and compact 1280x720 UI
runs, an Advanced policy selection and allowance-bound cast, four restoration/
save receipts and visual/log review: about 7 h 30 m. The current guard accepts
existing Advanced inspection `advanced-inspect-20260924-01` for the unchanged
pair/profile; it must be rechecked immediately before use. Exact commands,
fallback and limitations are in
[the rc3 receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC3.md).

Guarded-push dry run passed 6/0. The owned helper fast-forward pushed and
remotely verified the product plus first receipt checkpoint at
`d89dd46189d6fdebf000aa0c224ba7486e2e6dec`; no main merge, tag or release.

## 2026-10-13 human-feedback review-correction checkpoint

Continued `codex/kingmaker-buff-planner-human-feedback` from reviewed HEAD
`754cf637457bee58744ba47765d52f97639a8da4`, preserving packaged rc1 source
`a4c4342e1296966cbae1d64eeb53b47f23265627` and its ZIP SHA-256
`2e4e1a9fe3fd56eaf11eac39f09132be18c3358ebc9aee45f3b6fad8e8d2ffbc`.
Correction commit `e06d803400893f4cd68d0066ae2421d0085db243` assigns dynamic
Resources rows/cells to the native layer; defines add focus as inspection with
no implicit edit intent; clears backing draft choices across the same-caster
exact-source-to-unresolved transition; and gives recipient presentation/clicks
one exact-variant session decision. Native record schema 6 requires useful
visible accounting cells on first open, both scope transitions and reopen.

The exact focused command selected `human-feedback,direct-manipulation,native-ui,graph-`
and passed source 43/0, production build 1/0 and behavior 47/0 in 8.8 seconds.
Both changed PowerShell files parsed and the diff check had no patch errors.
`Build-Local.ps1` passed source 43/0, build 1/0, strict package validation 4/0
and creation 1/0. Version 0.5.1-rc2 ZIP SHA-256 is
`6e6a5822c771514981b4bd788398864c56f98df7fabf96e4479ad84cccbcaa27`;
DLL SHA-256 `695f65d02e8253da81a96238312e32d64489793788ad35dbb5e0c41417354548`;
MVID `bfd140ba-1d58-40fb-a71c-4255371b42f2`. It is local, **NOT_RUN**,
never installed and not published.

Five fresh-process representative runs (67 castings/77 entries) produced
corrected medians 70.274/0.805/0.729/37.495 ms for cold/warm/buff-switch/
recipient-toggle, with slowest 71.448/2.260/2.197/52.347 ms. The original
baseline was 66.131/1.458/1.528/35.034 ms. Warm and buff calculation improve;
cold and autosave-bound toggle do not. A warmed aggregate-process cold value
was rejected as non-comparable. The runtime view now records a separate
input-to-first-correct-rendered-frame value; no such live value exists yet.

The broad file-launcher wrapper passed cheap argument cases 24/0 and real
`-File` cases 8/0 before it entered the unchanged multi-hour purity inventory
and was stopped. The focused harness meta-test failed closed in fixture
bootstrap `-WhatIf` because a mock hash result had no `Hash` property. Neither
is recorded as a product/runtime PASS; no safeguard was relaxed.

The next selected five-target purity call must use `-Attempts 1` and
`-LeaseWaitSeconds 120`. Its two inventories estimate about 101 minutes; prior
comparable complete windows took 145.6–153.9 minutes, so reserve about 2 hours
35 minutes before the two serial UI runs. The existing casting qualification's
shared shortage step is strict-only and cannot prove permissive execution; a
bounded policy-aware step is required before the targeted cast route can supply
that evidence. Exact scope, commands, limitations and artifact identities:
[0.5.1-rc2 correction receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC2.md).
The guarded-push WhatIf passed 6/0; the owned helper fast-forward pushed and
remotely verified the first complete correction/receipt checkpoint
`d69e9a3d6b05e26fb82f5fa8d61ffdaf5ff48494`. The following delivery note is
records-only and leaves the product/package identities above unchanged.

## 2026-10-13 human-feedback refinement checkpoint

On DATA, successor branch `codex/kingmaker-buff-planner-human-feedback` began
from `origin/main` `5e1e6d22c9cc03826f867ee9e068089fb06521b4` with no project changes.
The exact handoff ZIP SHA-256 is
`60fd5af6b1ac9b25551a9c4d8daff4724158614cd74e8086e8f3363291562c56`;
its nine entries had one root and zero unsafe, symlink-like or duplicate paths.
Built-in manifest verification passed 8/0 after isolated extraction. All four
owner 1920x1200 references were inspected.

Implementation commit `5688cc5762ba6aead3f23a60d14180de329c841f`
delivers UX-01 through UX-06. Review found the old guarded observer still
assumed add-to-focus and implicit retarget; runtime-evidence commit
`a4c4342e1296966cbae1d64eeb53b47f23265627` corrects it and adds two Resources
captures plus schema-5 bounds/focus/clipping/unchanged-plan judgements. The
final affected command recorded in the receipt passed source 43/0, build 1/0
and selected protocol 101/0 in 8.5 seconds. `scripts/Build-Local.ps1` then
passed source 43/0, build 1/0, package validation 4/0 and creation 1/0.
The first observer-focused attempt was 49/1 because one planner-copy assertion
still expected the intentionally retired “click to select it” gesture; after
updating that meaningful expectation, the rerun passed 50/0. A direct runner
call that omitted the repository selector's game-path/dependency environment
was rejected as an invalid invocation rather than a product failure.

The resulting 0.5.1-rc1 ZIP SHA-256 is
`2e4e1a9fe3fd56eaf11eac39f09132be18c3358ebc9aee45f3b6fad8e8d2ffbc`;
DLL SHA-256 `bdc1aa3c512ba884a6c8b4476f4c92ea9362dec794b7fb1addf95f07288af10e`;
MVID `e21f2f39-0305-4bb3-aa02-067f4ac78252`. It is local, validated,
**NOT_RUN**, never installed and not published.

Representative 67-casting/77-entry calculation medians changed from
66.131/1.458/1.528/35.034 ms (cold/warm/buff/toggle) to
65.211/0.771/0.689/36.559 ms; after slowest observations were
67.248/1.752/1.270/51.593 ms. Toggle remains synchronous autosave-bound.
Weakening autosave, trusting stale snapshots, adding a parallel executor,
duplicating group casts and reusing older runtime pictures were rejected.

No game or live-purity route was launched. Current full-history inputs contain
374,395 files and the measured sample estimates about 101 minutes for mandatory
before/after inventories alone, exceeding the 30-minute ceiling. Remaining
uncertainty is actual Resources/render/input behavior and first-frame latency
at owner 1920x1200 and compact 1280x720, plus live planner/HUD dispatch. Next:
run the one frozen-`a4c4342` guarded batch and inspect its actual images. Full
commands, exact performance table, limitations and evidence paths:
[0.5.1-rc1 human-feedback receipt](docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC1.md).

## 2026-10-13 RC1 human-review prerelease publication

The bounded reader/evidence correction is commit
`aca3ce4f90f5dd615d3e0a8ceaa71f90c7ce319f`; it was guarded-pushed on the
native UI feature branch, fast-forwarded into `main`, and guarded-pushed there.
The delta after tested product source `dfbaa5f` changes records and PowerShell
evidence reading only. It changes no compiled source, resource, package input,
runtime dependency, DLL, or ZIP.

Annotated tag `v0.5.0-rc.1` has tag object
`08815ea5534f5ccbe986e2ab0063ff762371dc0a` and peels exactly to tested product
source `dfbaa5fbd0aba901b2e03c950dd7735f28ed226c`. The artifact-only GitHub
human-review prerelease is published at
https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.5.0-rc.1.
It is `prerelease=true`, `draft=false`, and explicitly not Latest; stable
`v0.4.3` remains Latest. The interrupted stable publisher remains INTERRUPTED
and its aggregate qualification is not claimed.

The installable attachment is the unchanged
`KingmakerBuffPlanner-0.5.0-local-runtime.zip`, SHA-256
`2e2dbe33cb4ccb65762829042e5f96076882c3030dc3bc24e1df5fff51e31501`.
Its packaged DLL remains SHA-256
`63f5749780fa2e30491318b91b8222e8184f882a2e6de1f4c611d51e3d512bf9`, MVID
`f26b6def-ca6d-4356-a103-6cfb8e691bf2`, embedded source `dfbaa5f`, and internal
version 0.5.0. The draft download-back compared all eight assets byte-for-byte
(8/0), its checksum manifest verified seven payloads (7/0), and the downloaded
package passed strict validation 4/0. A fresh post-publication ZIP download
matched the same hash. The screenshot bundle and four original PNG assets stay
separate from the installable ZIP. The acceptance receipt remains PARTIAL: seven
items pass and four await the three named owner observations.

## 2026-10-13 conservative reader correction and RC1 authorization

The owner authorized an artifact-only `v0.5.0-rc.1` human-review prerelease,
integration of the native UI branch into main, one annotated tag at exact tested
product source `dfbaa5f`, and publication of the unchanged tested ZIP. This does
not authorize stable v0.5.0, Latest status, fabricated human acceptance, a
publisher restart, permanent installation, or protected-save changes.

Review found the first post-run reader too broad: schema 1 records no inspector
content/viewport fit fact, so an arbitrary normalized scroll value cannot replace
the intended top-position requirement. The generic reader now keeps schema 1
conservative. Schema 2 permits another in-range value only with an explicit
Boolean `inspectorContentFitsViewport=true` on that observation. Temporary-file
regressions cover schema-1 unknown fit, schema-2 missing/non-Boolean fit,
overflow at non-top, and host-violation scope; 35/0 pass. The immutable schema-1
record is again rejected, as expected. Its original runtime result remains FAIL
82/1. Separately reviewed JSON and PNGs establish physical 1→2→1 navigation,
visible problem text/controls, unchanged state, screenshots, Escape cleanup and
lease release; inspector scroll layout remains UNVERIFIED because neither schema
1 nor the pictures establish content/viewport geometry. No product source,
resource, package input, DLL, ZIP, runtime dependency, game state, or save changed.

## 2026-10-13 native UI exact-candidate completion

DATA/NUI feature branch; exact product and compiled observer source
`dfbaa5fbd0aba901b2e03c950dd7735f28ed226c`, version 0.5.0, ZIP
`2e2dbe33cb4ccb65762829042e5f96076882c3030dc3bc24e1df5fff51e31501`,
DLL `63f5749780fa2e30491318b91b8222e8184f882a2e6de1f4c611d51e3d512bf9`,
MVID `f26b6def-ca6d-4356-a103-6cfb8e691bf2`. Selection/physical purity passed
exit 0 in 9235.6373952 seconds with 11 WhatIf calls; casting purity passed exit
0 in 8735.8987377 seconds with six. Both used one attempt, a 120-second lease
wait, and all five targets. Seventeen selected game observations completed;
all transactions restored and every protected-save comparison is clean.

The exact 1920x1080/1280x720 pictures and Advanced states were reviewed at
original resolution. Seven UI items PASS. UI-01/UI-02/UI-03/UI-06 remain
PARTIAL only for organic long/localized content, a custom remapped binding, and
above-default UI scale with a long real catalogue. The problem-navigation
runtime FAIL is preserved. The later conservative correction above narrows the
reader and records only a partial manual adjudication without changing bytes. The
tested ZIP is the finished local delivery. Full identities, RunIds, counts,
visual findings, and owner checks are in
[the final evidence record](docs/NATIVE-UI-FINISH-0.5.0-FINAL-EVIDENCE.md).

Publisher v4 began 2026-10-13T10:33:40Z on clean default-branch source
`dfbaa5f`. Its mandated source-only gate nests four full-history purity windows
before the two deterministic builds. The first current-history window completed
PASS=5/0 in approximately 131 minutes; the larger history includes the completed
candidate evidence. Four such windows revise the estimate to roughly nine hours
from publisher start. This mandatory release dependency explains the extension
beyond the original four-hour milestone estimate; work continues under
supervision without receipt reuse, target pruning, or guard changes. Following
the first window, launcher arguments passed 24/0 and the real child-process
assertion cases passed 8/0, including the corrected native-fixture consumer.

Publisher v4 later exited 1 after 12769.6271215 seconds before tag/release:
the launcher WhatIf child correctly rejected the copied local-build sidecar,
whose absolute `packagePath` still named NUICP. The package itself passed 4/0
and retained exact tested hash `2e2dbe33...1501`. A single repository-owned
`Build-Local.ps1` run in clean REL041 at the same source passed source 43/0,
build 1/0, package 4/0, local package 1/0 and reproduced both exact DLL/ZIP
hashes. The actual separate `powershell.exe -File` launcher WhatIf then passed
exit 0 with no mutation. V4 remains preserved; v5 began 2026-10-13T14:09:24Z
with fresh supervision files and the correct path-bound receipt.

The owner then corrected scope: a local candidate and honest acceptance do not
require release publication. V5 was `Publish-Release.ps1 -Publish
-ConfirmHumanAcceptance`, capable of creating/pushing `v0.5.0` and uploading a
public GitHub release. Its clean REL041 worktree was frozen at `dfbaa5f`; these
records were edited separately in NUI. At 2026-10-13T17:02:36.4790560Z, owned
PID 5960 had no children and was stopped at a verified read-only boundary while
`Test-RuntimeLauncherFileWhatIf.ps1` built its second before-manifest. The first
deployment purity window had passed 5/0, followed by launcher arguments 24/0
and shared child cases 8/0; no completion percentage existed. No deployment or
fixture lock, Kingmaker process, new transaction, or cleanup obligation existed.
V5 is **INTERRUPTED** with no numeric exit. Its 31,874-byte log has SHA-256
`4903a225bdd9d49490054553688111206559fb36edf0675dbe288c2f18c89e28`.
No local/remote `v0.5.0` tag or GitHub release exists.

At that boundary, the remaining publisher work was estimated at six to seven
hours from three unfinished purity windows at the first window's roughly
131-minute duration plus deterministic builds. This is timing extrapolation;
the script exposed no measured completion percentage or per-file counter.

`main` and `origin/main` already reached `dfbaa5f` by fast-forward and guarded
push under the owner's intervening request, “Can you finish up the work, push it,
and do a release?” The scope correction made no branch change or revert. No
publisher or equivalent broad campaign will be restarted. Final reader/evidence
changes remain a distinct feature-branch commit and do not relabel candidate
bytes.

## 2026-10-12 native UI physical admission and changed-byte continuation

DATA/NUI feature branch; product source `b6016c710c24a6118d4e92eb391bdb0b1c036488`, version 0.5.0. UMM proved the previous 624b5e9 physical Spellbook request was rejected at boot (`invalid-request:live-save-parameters`): its compiled protocol omitted the launcher's schema-2 tag. The timed-out owned process exited after a verified non-forced window close; repository recovery compared protected saves clean and restored registry/Mods, exit 0. The original run stays FAIL. The exact-shape protocol repair and negative regression checks passed focused C# 2/0; launcher arguments 24/0. A fresh clean b6016c7 package was validated (ZIP `2a9bbda222d8aa35ce0a9c90b208bc7b5eb95a48e34a933abf4221620331297c`, DLL `a5f54b48c8697b00b3c1f719443b92de48d0200eaefe2efdb1c93ab66a99bf11`) and remains NOT_RUN. Its one-attempt eleven-action full-history purity began 2026-10-12T10:54:47Z, PID 26120; no conflicting runtime route will start while it inventories. See [exact checkpoint](docs/NATIVE-UI-FINISH-0.5.0-PROTOCOL-REPAIR-CHECKPOINT.md). Acceptance remains PARTIAL; continue the selected game and visual work after actual prerequisite PASS.
## 2026-10-11 Codex native UI development checkpoint

DATA/NUI; branch `codex/kingmaker-buff-planner-native-ui-finish-2026-10-10`;
version 0.5.0. Source HEAD `a652441b07bb1f427c42e3036b10e67d8e9163d1`; workflow
merge `0463f553a859ecc195f862fba9632ee91586e08c` incorporates origin/main
`358418f6f86ef0c34687a2f4b96374042c7393d2`. Actual shared home inspected;
no profile installed or overrides found. Four conflicts reconciled without dropping
native UI, stage, fixture or casing coverage. Cheap checks precede imports.

One-time 16:08Z old-gate audit: ACTIVE, owned PID 16712, no GATE-EXIT; all
495 transaction status records Restored, no runtime lock. Left NUIR, runtime
paths and unrelated processes untouched. Reverified fallback ZIP cf658914/DLL
b32f320e and all four original final PASS/restoration receipts against 4dbfa33.
No aggregate gate completion claim and no conflicting live run.

Prepared actual caption-size/width measurements, casting-card popup context and
dismissal, all filter controls/row identities, and the existing changed-caster
step's missing capture. Kept schema-1 judgement attribution separate from schema 2.
Rejected forced-disabled HUD appearance as proof of real availability; physical
input, long-content and fixture limits remain. Receipt PARTIAL unchanged.

Focused validation: launcher 24/0 in 0.583 s; selector 6/0 in 1.026 s; parser
6/0; source 43/0 and C# 12/0 through Test-Development in 5.028 s; push helper
6/0 in 2.210 s; reference hashes 15/0. Initial fixture edit did not apply:
11/1 in 11.117 s, corrected and preserved as a failed log. Builds passed.
Unpackaged DLL b653c679...0f2bd stamped 0463f55 plus the reviewed observer diff,
MVID 9d36fb59-9656-4d32-ad29-f94a65515e43; no new native/package qualification.

Full commands, identities, local evidence paths, manual limits and next action:
[development checkpoint](docs/NATIVE-UI-FINISH-0.5.0-DEVELOPMENT-CHECKPOINT.md).
Ordinary focused validation applies; broad final campaigns remain deliberately
deferred. Next: exact key-dispatch/Metamagic contract inspection and bounded
paused-window/Metamagic observations, then deliberate guarded native checks
after the old gate exits. Guarded feature push is the continuing authorized
publication step; no main merge, tag, public release or permanent installation.

## 2026-10-11 native UI finish: triage and handoff to Codex

- Owner continuation: triage UI-01..06, UI-09, UI-10 with current captures (owner's triage
  page), keep the `4dbfa33` gate running, keep provenance exact, then implement.
- Provenance verified: `3757758` changes only records; the package (DLL, Info.json,
  overrides, notices) is built from `4dbfa33` and is unaffected.
- Real defect found: the catalogue's source-tab captions overran their tabs (planner canvas
  has no scaler; text keeps pixel size while the lane narrows). Fixed in `57f136a`
  (`SourceTabLayout`); not yet run in game.
- Rejected theory: "catalogue rows clip their third line at 1280x720" - the cut line was the
  crop's edge; the full frame shows all three lines.
- HUD compared with R12 at x2/x4: the stepped enclosure matches; only the disabled-state
  capture is missing (design for a same-frame capture in the handoff).
- The owner handed the remaining work to Codex: `docs/NATIVE-UI-FINISH-0.5.0-CODEX-HANDOFF.md`.

## 2026-10-11 0.5.0 native UI finish (KBP_NATIVE_UI_FINISH_2026-10-10)

- Branch `codex/kingmaker-buff-planner-native-ui-finish-2026-10-10`
  (worktree `repo/KingmakerBuffPlanner-NUI`) from main `a9c6d0f` (v0.4.3).
  Product `4dbfa33e1b36bf59bc9bb1a4ac3ebde860c52302`, 0.5.0; later commits are records only. Package
  `cf658914130a010d7525ee47bc41a1f5c05f9bcde929852a1e31430ab3be8fcb`, DLL `b32f320ecebd1288eb409cec4893953f2e685a1acad0898de1b8f03164e58e69`, MVID `526e6663-b368-4e64-9afa-08f979dbcfe0`; the standard ZIP is byte-identical.
- UI-01..UI-11: `c57f490` (window takeover, game log, copy), `fa0bfc4` (HUD
  row in a stepped native enclosure), `bbe8426` (spellbook footer pair),
  `d5a1d99` (the game's DescriptionWindow), `aad17d1` (TextMeshPro text and
  the native paper kit), `16f749c` and `545a5cf` (row text, scrollbars,
  description closing), `8ae985d` (0.5.0 version and player docs).
- Qualified without OS input: `kbpnui-final-qual-07` (1920x1080) and
  `kbpnui-final-qual-720-05` (1280x720) PASS; casting
  `kbpnui-final-cast-03` PASS (five runs, one game-log line each).
- Defects found by the in-game runs, each fixed and regressed in
  `NativeUiFinishTests`: the description counted as open during its closing
  animation (`kbpnui-qual-01`, fixed `545a5cf`); the probe compared popups of
  two different spells (`93b29b1`); `GetBindingByName` returns a name's first
  binding, which its callback ignores in another game mode (`60d6611`); the
  HUD press capture never entered the cell, so it showed idle (`cd1b554`).
- Rejected theory: "forcing the HUD cells non-interactable shows their
  disabled state" - the HUD's Tick refreshes availability every frame
  (`kbpnui-final-qual-04` FAIL `hud-disabled-cells:0`; probe removed in
  `1938aaf`).
- Rejected theory: "the casting run's repeat refusal should add a game-log
  line" - the qualification driver applies that step through its own
  session; only its stop step uses the HUD press path. The press path's
  refusal line is proven by the qualify stage.
- The first complete gate (on `cd1b554`) failed after 6 h in
  `Test-RuntimeLauncherFileWhatIf`: `display-mode-other-scenario` still
  expected the refusal text from before `c8a5a21`, which added
  `live-workspace-native-ui` to it. The launcher refused as intended; the
  expectation was stale. Fixed in `4dbfa33` (with cases for the native-UI
  stage rules), checked fast (launcher meta-test 13/13 with purity windows
  stubbed, and the three steps the gate never reached), the final runs
  repeated on its bytes (the DLL embeds the commit), then the gate rerun.
- C# 517/0 (baseline 511); Validate-Source 43/43; complete gate on `4dbfa33`
  running since 2026-10-11T12:49:38Z.
- Uncertainty: no physical input; the owner's 1920x1200 display was
  available only for the before captures; fixture-limited states (active
  cards, groups, enhancements, long descriptions and lists).
- Next: the owner's review. No push, merge, tag or release.

## 2026-10-10 0.4.2 PR #7 review corrections

- R1 (`5d033b8`): failed mandatory archive + recovery handoff -> the
  replacement session saved without the archive (pending flags not
  captured; recovered documents are already pruned/normalized). Fixed by
  carrying `ArchiveObligations` in `PendingSessionRecovery` and restoring
  them before the first write. Red on f60904e, green after.
- R2 (`7a0842f`): Classic rebinding matched the old shared aggregate before
  the persisted ability, turning a legacy Shadow Clone assignment into
  Mirror Image. Exact class-ability identity first; unresolved stays under
  `ability|<guid>`. Red 3/4 on the reviewed file, green after.
- C# 511/0; `kbp042-removal-06` PASS on `7a0842f`; Complete gate PASS on 7a0842f (exit 0, Source-only suite PASS=1 FAIL=0, 5 h 58 min).
- Rejected theory: "the unresolved Shadow Clone assignment can keep the old
  aggregate id" - RoutinePlanService would still match it to Mirror Image's
  providers; it is rewritten to its exact `ability|` identity.

## 2026-10-10 0.4.2 owner-test candidate (final)

- Tested product commit `e9a4c5e`; Complete gate PASS (exit 0, Source-only suite PASS=1 FAIL=0, 5 h 42 min).
- Owner continuation (2026-10-10): -01 reconciled and preserved; request
  admission proven on the exact launcher request through the production
  reader (`d85818a`); prepared-spell coverage mapped, one real gap fixed (a
  missing mod made castings look removed) and four focused cases added.
- kbp042-removal-02: the fixture knows no level 1+ spontaneous buff; the
  scenario was reshaped to the fixture (`0f2a24d`), not the fixture changed.
- kbp042-removal-03/-04: native edits done, the press refused - a console
  window owned the foreground and console input threads cannot be attached;
  the harness's no-synthetic-input rule was kept. `live-workspace-removal`
  (`e9a4c5e`) presses through the HUD's own routine entry: -05 PASS.
- Rejected theory: "the desktop was in use" for -04 - idle 345 s; the
  foreground window was this session's terminal console.
- kbp042-paper-02 re-bound the paper/sound evidence to the tested bytes.
- Candidate: Build-Release at e9a4c5e, package 3f3d55af..., DLL b3f5023d...,
  MVID bcb3d03e-... (byte-identical to the -05/paper-02 package). Guarded push
  `aa053bb` (PASS, remote verified); draft PR #7 against main.

## 2026-10-10 0.4.2 owner-feedback follow-up (interim)

- Branch `codex/kingmaker-buff-planner-041-owner-polish` from v0.4.1
  `ab62462`. A `4aef348`, B `03a6098` (+ evidence `0b4b5a0`, fix `eb80b14`),
  C `15f2182` (+ diagnostics `11cec99`, `73e75de`, evidence `783cfc4`).
- A root cause: effect-fingerprint identity plus representative-instance
  membership hid Shadow Clone (CotW) behind Mirror Image; class abilities now
  use `ability|<guid>`. Native cast NOT RUN (no Ninja in any fixture).
- B: pure decision table over native membership facts; IL-verified 2.1.7b
  contract (spend clears Available only; forget/RemoveSpell clear Spell).
- C: `Card_Big` page + service-window table, untinted, density by screen
  height; `CharacterScreenOpen` (Wwise `JournalOpen`) once per open.
  `kbp042-paper-01`: luma 195..171-176 vs native 205..159-165 (0.4.1: 224).
- Defect `kbp042-removal-01`: the host validated physical expectations with
  its own list and rejected `removal` at boot; the launcher timed out at the
  menu. Now one `RuntimeTestProtocol.PhysicalExpectations` list with a
  launcher/host parity regression (fails on the old list with the exact
  runtime rejection).
- Rejected theory: "the run died with its reaped shell" - the launcher and
  the game kept running and restored `Mods` themselves.
- Rejected theory: "the game crashed under memory pressure" - output_log ends
  in a normal exit after the launcher timeout; the host had rejected the
  request at boot.

## 2026-10-09 0.4.0 release train: rc1 -> rc4 (lead review)

- Branch `claude/kbp-complete-remaining-work-2026-10-09` from `origin/main`
  `16f87ed`; published as `codex/kingmaker-buff-planner-0.4.0`. WP2B, WP4, WP3,
  WP5, WP6, WP7 implemented, integrated and runtime-qualified on rc3
  `c452e01` (complete gate PASS, 5 h 16 min).
- Lead review of rc3: (1) WP5 removed genuine buffs under marker rules that
  read "no mechanics of its own" as "not a buff"; (2) the Classic route
  checked combat after refresh/preview/review; (3) the full-user audit called
  every entry native. Fixed in rc4 `009b6dd` (`11b8d14`, `e7bd532`, `77e6946`,
  `7ccf0c9`, `009b6dd`): Classic admission refuses combat first; ownership
  proved per staged mod's own inventory (unattributed otherwise); markers only
  when proved (lockout, restoration, understood hidden bookkeeping), a buff's
  own fact actions read, exact Call of the Wild adapters for
  `RunActionsDependingOnContextValue` and `ContextActionTreatDeadlyWounds`,
  `revival-target-only`, and `blueprint-references.json` as evidence.
- Rejected theory: "a hidden buff beside a heal only tracks it" - Inspiring
  Recovery's hidden check buff casts the morale buff when it ends (its
  `factActions`); the real reason it is not a pre-combat buff is
  `AbilityTargetBreathOfLife` (dead or dying targets only, from its IL).
- Rejected theory: instance-ID sign as proof of native ownership - several
  full-user mods ship Unity asset bundles; ownership comes from inventories.
- Environment: OS-input physical runs failed with "Kingmaker foreground
  activation failed" while the desktop was in use around midday; the same
  runs passed at 05:00-06:00 (rc3) and between failures (rc4). Product-neutral.
- Records: `docs/REMAINING-WORK-0.4.0-HANDOFF.md` (rc4 report first),
  `planning/CATALOG-AUDIT-0.4.0.md` (per-entry adjudication of all 125 rc3
  removals: 50 restored, 75 excluded, 0 unsupported; 20 newly offered).

## 2026-09-27 autonomous session: windowed-input repair, live budget proof, unattended desktop, preview package

- The owner's standing authorization: own the work through a usable private
  preview. Sequence: reconciled at `1c78237`; bounded review of PR #3 had
  found no defect; doc corrections pushed; the four-run sequence started.
- Live `casting-graph-qual-1200-03`: interaction/reopen/frames PASS; the
  shipped hover clean (single-owner, aligned); the rc6 reproduction took the
  selection but drew NO second highlight — the sticky-selection mechanism is
  real, the visible ghost is not explained by it; root cause stays unproved.
- Live `casting-graph-qual-1080-01`: product hover clean, but three sweep
  aims landed off-control — the delivered cursor drifted ±~53 px from the
  requested Unity point in windowed mode only (fullscreen within 2 px).
  Diagnosis: the launcher's injected input lived in a DPI-virtualized pixel
  space while the game window is DPI-aware. Repair `f115632`:
  `SetProcessDPIAware()` in the input helper's static constructor +
  text-contract regression; live re-verification pending.
- Live `casting-graph-qual-adv-1200-01` (Advanced): interaction PASS; every
  physical move refused after the owner disconnected mid-run (foreground
  activation fails closed without a display) — the trigger for the unattended
  desktop work.
- `8b387dc`: the live-workspace-qual scenario now proves the global budget
  across TWO buffs (one shared spontaneous pool, exact unit deltas, restore
  on removal) and TWO castings (one shared enhancement pool, atomic refusal
  when unfundable — a blocked casting reserves nothing), all through
  production session commands and BuildGraph read models with honest
  unsupported/scan-cap notes; new `workspace-budget-evidence` assertion;
  judging regression in the graph suite (protocol 364/364). Full gate PASS
  at `8b387dc`; preview package built deterministically ×2
  (`8412ac10…304fea2`, DLL `bfdefd57…`, MVID `b8e3e120-…`, local-only;
  guide `docs/PREVIEW-0.2.0-rc6-casting-graph.md`).
- Unattended desktop: "RDP must be Active" exists only in operator
  documents (no executable session gate). Session-to-console transfer proven
  (twice, `tscon exit=0`, `console howard 3 Active`, no viewer) through a
  one-shot self-removing SYSTEM task firing on viewer disconnect; each
  arming costs one UAC click while the owner is connected. Two operator
  lessons paid for: the task's session-row parse must not assume the
  interactive `>` marker (first fire failed and self-deleted), and operator
  helper logs must not live under `runtime-state` (the deployment WhatIf
  purity check correctly failed the gate until they moved).
- The unattended proof run and the windowed/Advanced/reload re-runs at
  `8b387dc` remain pending on the owner's next connection (one UAC click
  re-arms the transfer; the desktop then stays usable unattended).

## 2026-09-25 casting-graph UI correction: review repairs and the first live run

- An independent review found the disabled button state unobservable: the
  installed Unity UI applies Disabled at transition time and never stores
  it. Rejected fix: reading `Disabled` from another private member (there is
  none). Chosen: interactability plus the drawn tint.
- The review also showed the rc6 reproduction proved the mechanism by
  construction. It now replays the owner's words: hover a portrait with the
  real cursor, click a buff card, hover again, and record where any second
  highlight sits relative to the cursor.
- First live run (`casting-graph-qual-1200-01`, 1920x1200): the graph
  interaction, reopen and frames passed; all 30 judged hover readings were
  single-owner and aligned to the real cursor within 2 px. It failed only
  because the harness looked for Classic cards by their pool name; a bound
  card is named `Source.<sourceId>`.
- The same run showed that the camera capture lane washes out planner text
  and cannot see the Classic screen at all (a screen-space overlay). The
  presented frame is legible. Hover and button frames now use the
  presented frame. Rejected theory: "the graph's text is too pale" — true
  only of the camera lane.
- Real product defect seen in the presented frame: the footer budget lines
  sat on the book's dark lower edge; they now have a parchment ground.

## 2026-09-25 casting-graph UI correction: graph workspace and hover diagnostic in source

- Built the addendum's graph workspace on the preserved services: a
  per-source capacity query simulated on a clone of the plan's own budget
  ledger (never a view counter, never summed across shared pools), a graph
  read model and graph commands on `CastingWorkspaceSession`, and a view
  with catalogue → caster/source lane → castings → targets, wide line
  corridors and a per-casting inspector.
- A new test found a real ledger defect: a material component at zero did
  not block a casting (the first observed count was kept). Fixed with a
  regression test. Rejected shortcut: asserting the forecast text instead
  of the refusal.
- The guarded `live-workspace-qual`/`-reload` interaction now drives the
  graph's own controls (caster, exact source row, target click). The old
  target-then-Add sequence no longer exists in the view.
- Hover: the installed UnityEngine.UI (read from its metadata) keeps a
  clicked control Highlighted through `hasSelection` when its navigation is
  not None. The fix (navigation None on planner controls) is in source; the
  live scenario first reproduces the ghost with only the rc6 switch on the
  Classic screen, then measures the fix, a real-cursor sweep, five button
  states and one owner after close/reopen. Not run yet: the Gunslinger lab
  holds the game.
- Counts: source validation 42/42, protocol tests 360/360 at `757fc6b`.

## 2026-09-25 casting-graph UI correction: Phase 0 identity

- The owner rejected the planner screen they saw at 1920x1200. Before
  touching code, proved which screen it was: every reported label is
  rendered only by Classic view classes in both candidate binaries
  (`git grep` on the frozen rc6 and 0.1.1-rc3 trees), and the casting-first
  workspace renders none of them.
- DATA's installation is 0.1.1-rc3 (hash and MVID read from the file) and
  saw no argument-free game launch on the day (Steam's process log), so the
  owner's session ran on another machine, most likely the published rc6
  alpha in its default Classic mode.
- Rejected theory: "the casting-first workspace regressed into the grid".
  The label-to-class mapping rules it out.
- Rejected theory for the ghost hover: a second camera rendering the
  planner canvas. An rc6 camera frame shows thickened text, but panels and
  portraits are not doubled, so that artifact is text-material, not a
  second render. The hover cause stays open until reproduced live.
- The rc6 casting-first composition (in-game frames from the rc6 reload
  run) also misses the addendum, so the graph workspace is built regardless.

## 2026-09-22 J-review repair (Claude takeover)

- Took over from Z at `19ecbe8`; reconciled git, processes, locks and
  the latest restoration receipt before editing (all clean). Rehearsal-6
  raw records re-verified and its package archived outside the repo.
- J1 root cause: the producer emitted `castN=controls:…;stateN=…;castNExact=…`
  while the consumer required `controls:…;castNExact` adjacency, so a
  correct automatic run could never pass. Rejected fix: re-ordering the
  string (still a substring coincidence). Chosen: a structured record
  with a field-based predicate shared by producer and consumer.
- J2 root cause: phase 32 advanced on `FileName == manual-final.png`,
  which the camera routine sets even on failure; the restoration
  verdict was only stored when unclean and never read. Chosen: a
  bounded terminal coordinator that consumes the callback outcome and
  always records the cleanup postcondition.
- Mutation checks surfaced one masked test (a failure with a written png
  was only caught via the missing hash); added the written-then-failed
  case.

## 2026-09-20 campaign-load repair (Gunslinger-reference adaptation)

- Followed the review-directed reframe: prove launch/render/menu-input
  before touching the loader, then repair by comparison against the
  qualified KingmakerGunslinger working-save-smoke autonomous route
  (11/11 on 2026-08-28, run 20260828T1304368014092Z-working-save-smoke).
- New guarded diagnostic scenarios (launch-render-diagnostic,
  menu-input-diagnostic) capture the presented frame after the frame
  finishes (WaitForEndOfFrame ReadPixels) plus an engine ScreenCapture
  cross-check with luma statistics, record the actual game command line,
  session id, and sampled window state, and request physical input
  through the existing channel.
- launchdiag-1: the automated session RENDERS the main menu (identical
  read-pixels and engine hashes, 1.67 MB, blackFraction 0.05) with the
  UMM ShowOnStart overlay over it; game command line is exactly
  Kingmaker.exe -kbpRuntimeTestRequest <file>; session 2; 1920x1200
  fullscreen; runInBackground=True. The owner's remote black screen is
  therefore not "the game does not render" — and menuinput-4/5 later
  captured genuinely black frames from both in-game paths with focus
  present, so the black presentation is intermittent and unclassified.
- Three harness defects found by the new diagnostics and fixed with
  reproduced evidence: the PowerShell 5.1 List array-subexpression crash
  that killed every wait loop (0c4d81b), update-count budgets expiring
  in seconds at the unfocused player's ~800+ dispatches/s (524107e,
  1449b1f), and physical-input delivery aborting runs on foreground-lock
  failures (now retried and recorded). Optional-assembly "mismatches"
  were proven to be Mono image sidecars; hashing resolves the canonical
  file and the profile pins were verified byte-exact.
- LiveCampaignSaveLoader rewritten as the observed native chain adapted
  from the reference (c114940): exact button identity, onClick.Invoke
  with handler-count proof, catalog capture, descriptor identity,
  receiver-bound slot/window/list resolution by object references,
  slot-action invocation, downstream handler/load-entry/callback
  observation with strict sequencing, read-only native saver, save-write
  sentinels, per-stage wall-clock budgets, and a stable fingerprint.
- RESULT: liveui-chain-1 and liveui-chain-2 (consecutive fresh guarded
  full-user runs) each loaded the exact WORKING campaign through the
  complete observed chain to a stable fingerprint (gameId
  df33d1ff-4ec8-4707-bfa0-5e059bf9a049, party 3) with zero save writes.
  Evidence: runtime-evidence/liveui-chain-*/saveload-chain-events.json
  and the [KBP-SAVE-LOAD] log lines. liveui-chain-3 was refused by the
  running-game guard (owner session); liveui-chain-2 was restored and
  verified after that session closed.
- Gates at each step: source 42/42, protocol 217/217, harness 27/27,
  package 4/4, WhatIf 5/5, fixture 3/3, rollback 4/4, publisher 3/3.

## 2026-09-20 casting-first migration: checkpoint 9 (qualification continuation)

Reconciled at `9a2e5738...` (clean). Bundle applicability proven
mechanically (git-am onto c182061 reproduces tree 119c24f1; SHA256SUMS;
still local). Narrow integration checks carried as tests, both clean:
sibling authored intent preserved while derived budget changes are
legitimate and disclosed order renumbering is necessary-only, with
byte-exact Undo; the disabled dispatch boundary records attempt identity
only, releases in-flight state across failures, and a new guard refuses
legacy quick-execution entry points while the workspace is selected.
Prospective per-file seal functions + gate tests (3/3) added without
changing any existing check; the aggregate-only August mismatch stays
blocked and the records no longer characterize the unidentified 182-byte
difference. Owner-approval packet prepared (planning/
BAGOFTRICKS-FIXTURE-APPROVAL-PACKET.md) — NOT granted; bootstrap not
repeated. A06 inspected read-only: ItemEntity exposes no per-instance
identity member (planning/EXACT-ROD-IDENTITY-INSPECTION.md). Campaign UI
qualification remains blocked on the owner fixture decision. Gates:
source 42/42; protocol 210/210; harness 27/27; package 4/4; WhatIf 5/5;
fixture-inventory 3/3; rollback 4/4; publisher 3/3.

## 2026-09-19 casting-first migration: Phase 4 checkpoint 8 (workspace)

Reconciled at `81c46486...` (checkpoints 1-7 preserved). Fixture drift
diagnosed read-only under the manifest's own rules: the live BagOfTricks
directory is byte-identical to both September guarded-install transaction
manifests; the stale Aug-23 aggregate is short exactly one unrecoverable
182-byte mutable file; bootstrap stays blocked with the owner-rebind or
per-file-evidence prerequisite named. The connected workspace was then
delivered: CastingWorkspaceSession binding the real authoring/compiler/
gate/forecast/persistence/review services with an explicitly disabled
native-dispatch boundary; the Unity CastingWorkspaceScreenView behind a
session-scoped dev selection consuming the same discovery data as the
legacy screen. Integration tests cover the mixed-caster three-card flow,
group coverage honesty, review/apply policy, and save/reopen protection
(protocol 208/208; full gate green). The view is compiled but not
visually qualified; native lanes remain blocked as diagnosed.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 7 (A13 + live lanes)

On top of `29f1ac8`. Implemented the A13 isolated migration boundary
(CastingPlanMigrationService: per-boundary exact-original archive,
candidate-only writes with reopen-validation, refuse-to-bury preserved,
newer-candidate refusal) and exercised the guarded live lanes with the
current source: the native-contract probe transaction deployed,
launched, and restored verified, failing honestly because the scenario
needs campaign UI that a main-menu run never has; live-ui-bootstrap was
refused pre-deployment by the BagOfTricks fixture manifest mismatch
(read-only diagnosis recorded: only the directory manifest drifted).
Gates: source 42/42; protocol 205/205; harness 27/27; package 4/4;
WhatIf 5/5; rollback 4/4; publisher 3/3.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 6 (C1-C5)

Reconciled at `061968d4b7ec3b7c1247feab72c065b4a7fd4d41` (clean, single
worktree, checkpoints 1-5 preserved). The continuation's C1-C5 were
verification questions; inspection against the production services found
one reproduced defect (C1: an absent modifier registry left the casting
executable as a silent unmodified downgrade), one repaired gap (C2: saved
drafts never blocked Ordinary Apply and no explicit-disabled state
existed; gate also gained routine scoping), and three missing layers now
implemented (C3 CastingReviewCoordinator presented-plan signatures; C4
modifier UsageDemands inside the atomic cost vector; C5 structural
effect projection with AlreadySatisfied and conservative equivalence).
Tests casting-c1..c5 added through the compiler/gate/forecast path;
A11/A05 updated to the repaired contracts.

Verification: `scripts/Test-SourceOnly.ps1` — source 42/42; protocol
204/204; harness 27/27; package 4/4; WhatIf 5/5; rollback 4/4;
publisher 3/3 (`artifacts/casting-first-checkpoint6-gate.log`).
Reviewable patch bundle with manifest at
`artifacts/review-bundles/casting-first-checkpoints-1-6/`. Deterministic
layer only; view/executor wiring of the review coordinator and the
native donor/workspace milestone remain open.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 5 (modifiers)

On top of checkpoint 4 (`f9cc4fe`). Implemented the A05 domain half:
`ICastingTargetingModifier` for the new casting model plus compiler
wiring — enabled modifiers transform the proven option's targeting
only; unavailable modifiers block as repairable intent (fixing the
selection restores the casting); unknown ids block against a provided
registry; a missing registry keeps selections as unvalidated
diagnostics; disabled selections change nothing; application is pure
across compilations.

Verification: `scripts/Test-SourceOnly.ps1` — source 42/42; protocol
199/199; harness 27/27; package 4/4; WhatIf 5/5; rollback 4/4;
publisher 3/3 (`artifacts/casting-first-checkpoint5-gate.log`).
Domain layer only; one-shot native state restoration belongs to the
execution phase. Live lane checked read-only this session: no
Kingmaker process, automation save trio present, clean tree — the
Phase 3 donor inventory (Build-Local + guarded ui-native-contract-probe
/ live-ui-bootstrap with restore-after-each) is the recorded critical
path. A06 and A14 remain open Phase 2 items.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 4 (forecast + gate)

On top of checkpoint 3 (`3d1bc0b`). Implemented A09 forecast views
(`Planning/CastingForecast.cs`: per-routine previews with fresh
ledgers, one-pass sequence with a single carried-forward shared ledger,
visible assumptions; `Compile` gained `budgetRoutineScope`) and the
section 5.2 apply gate (`Planning/CastingExecutionGate.cs`: ordinary
Apply refuses blocked requests, drafts disclosed as omissions,
explicit Ready-Casts-Only with full omission disclosure, pure
deterministic evaluation).

Verification: `scripts/Test-SourceOnly.ps1` — source 42/42; protocol
198/198 (A09/A10/A11 new); harness 27/27; package 4/4; WhatIf 5/5;
rollback 4/4; publisher 3/3
(`artifacts/casting-first-checkpoint4-gate.log`). Domain layer only.

Next: Phase 3 native donor inventory (fixture available) or A05
modifier-resolution modeling offline.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 3 (budgets)

On top of checkpoint 2 (`df6d04b`). Implemented the charter 5.1 shared
atomic budget reservation: `Planning/CastingBudget.cs` normalizes native
slots (linked prepared pairs), enhancement usage reservoirs
(minimum-of-reported-balances; unknown stays null), and materials into
one compile-local ledger. `ExplicitCastingCompiler` reserves each Ready
casting's complete cost vector atomically in persisted order; failures
block with have<need reasons and reserve nothing. `ResolvedCasting.Cost`
plus per-pool `CastingBudgetLine`s with casting traces form the
authoritative budget read model.

Verification: `scripts/Test-SourceOnly.ps1` — source 42/42; protocol
195/195 (A07 shared-reservoir atomicity and A08 linked-tokens/material/
rod no-leakage are new); harness 27/27; package 4/4; WhatIf 5/5;
rollback 4/4; publisher 3/3
(`artifacts/casting-first-checkpoint3-gate.log`). Domain layer only;
live native charge spending remains a separate untested lane.

Next: exact-source identity plumbing, routine forecast views (A09), and
the Phase 3 native donor inventory.

## 2026-09-19 casting-first migration: Phase 2 checkpoint 2 (import)

On top of Phase 1 (`4398588`). Implemented the charter 7.2 schema-5 to
schema-6 converter: `Persistence/CastingPlanImporter.cs` with
provenance-derived deterministic IDs (`m5:<assignment>:<recipient|group>`),
pinned per-recipient splits preserving order/enhancements/policy,
automatic-to-review-draft conversion, group coverage preserved with
origin/count pending review, idempotent re-import (reuse, never
duplicate), routine-major persisted-order maintenance on merge, and
unresolved-no-recipient mappings for target-less children. Import
report counts originals/results/reviews/notices with per-child
dispositions.

Verification: `scripts/Test-SourceOnly.ps1` — source 42/42; protocol
193/193 (5 new import tests); harness 27/27; package 4/4; WhatIf 5/5;
rollback 4/4; publisher 3/3
(`artifacts/casting-first-checkpoint2-gate.log`). Domain-layer evidence
only; no live profile was read or converted. Defects fixed pre-commit:
import orders initially all zero (document invariant caught it) and a
phantom DirectTarget casting for target-less children (domain invariant
caught it); invariants were kept and the converter redesigned.

Next: shared atomic budget reservation (A07/A08), then exact-source
identity plumbing.

## 2026-09-19 casting-first migration: Phase 1 checkpoint 1

Branch `codex/kingmaker-buff-planner-casting-first`, created clean from
`c182061354e9e761c09648ca779ab334588ba379` (the exact charter-reviewed
commit). Version 0.1.1-rc3; shipped schema 5 untouched. The adopted
casting-first charter supersedes conflicting UI assumptions of earlier
missions; compatible safety/regression rules remain in force.

Baseline before edits: source 42/42; protocol 181/181; harness 27/27;
package 4/4; WhatIf 5/5; rollback 4/4; publisher 3/3
(`artifacts/baseline-source-gate.log`); zero pre-existing failures. The
authorized automation save trio now exists (SEED 303 / BASELINE 304 /
WORKING 305, read-only verification only).

Implementation: `Domain/Authoring/CastingIntentModels.cs`,
`Planning/CastingAuthoringService.cs`,
`Planning/ExplicitCastingCompiler.cs`,
`Persistence/CastingPlanProfileModels.cs`,
`Persistence/CastingPlanRepository.cs` — the canonical per-casting
record with explicit caster/origin/coverage/enhancement/provenance, a
single mutation authority with disclosed edit scopes and bounded Undo,
a compiler proving one-record-one-invocation with honest coverage gaps
and distinct readiness reasons, and schema-6 candidate storage with the
charter's distinct load states.

Verification: `scripts/Test-SourceOnly.ps1` at this checkpoint — source
42/42; protocol 188/188 (7 new, incl. charter A01–A04); harness 27/27;
package 4/4; WhatIf 5/5; rollback 4/4; publisher 3/3
(`artifacts/casting-first-checkpoint1-gate.log`). A01–A04 pass at the
deterministic domain layer only; no runtime, visual, or migration claim.
Rejected theories: first test round assumed a single provider option per
caster was implicit (the exact-source ambiguity guard correctly refused
duplicated candidates — fixtures now build exactly one option per
ability/caster, and the guard itself is the intended product behavior).
Defects fixed pre-commit: MoveCasting changed list position without
rewriting routine membership. Uncertainty: none open in this layer;
Phase 2 shared budgets, exact rod identity, and import conversion are
unimplemented by design at this checkpoint.

Next: Phase 2 shared atomic budget reservation, then the schema-5→6
import converter with import-report tests.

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
[the investigation report](docs/INSTANT-SHARE-FAILED-VALIDATION.md). This supersedes any interpretation of the historical public
release records below as proof that Instant Share worked in Howie's game.
Exact next action: capture one affected cast from the reproducing machine and
identify its capability/selected-executor/Fire discriminator. A diagnostic
candidate is not a gameplay fix or authorization trigger for a new public release.

## 2026-09-06 paired public release complete

Owner-authorized releases are public and independently download-verified:
Planner 0.0.19 at `583b1e984f8e02720b09362f41082bfbd077a186` on
`main`; provider 0.0.115 at `473f83bd901602ebe610cfdf291f11ce4a3faa57`
on `master`. Release gates PASS; gameplay NOT RUN. The final guarded resolver
reports `The exact Kingmaker save root is unavailable.` No game, Mods,
installed dependency, or save was changed. Earlier in-progress/authorization
blockers below are historical and superseded. Full commands, counts, hashes,
MVIDs, package paths, and release links are in `docs/QUALIFICATION.md`.
Exact next action: commit/guarded-push this documentation-only completion
record and fast-forward the defaults; then only the protected-save procedure
in `docs/MANUAL-ACCEPTANCE.md` remains for a future gameplay claim.

## 2026-09-06 paired release authorization

The owner explicitly authorized committing all task changes, merging to both
default branches, pushing, and publishing new releases. This supersedes the
earlier authorization blocker, not the save-backed gameplay evidence boundary.
Planner branch is now `codex/kingmaker-buff-planner/share-transmutation-instant`
at `e0fc450b8414581ce6adcc38d46d5c56b328aaec`, version 0.0.19. Provider branch
`codex/share-transmutation-instant` is at
`e985aad7671992885210df448deca18d05081096`, version 0.0.115.
The provider worktree and all generated evidence were preserved in
`C:/Dev/KingmakerGunslingerLab/worktrees/share-transmutation-instant`.

Final cancellation review extended the existing regression: Hybrid disposal
now forwards inner cleanup-failure records even when its iterator is cancelled.
`scripts/Test-SourceOnly.ps1` passes source 42/42, behavior 148/148, harness
8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1. Provider
`scripts/Build-Local.ps1 -ReferenceBundleDir <qualified-private-references>`
passes focused source validation, 1393/1393 domain tests, exact-reference
Release compile, supply-icon, output, SoundBank, and strict 135-file package
gates. Logs: `artifacts/share-release-precommit-source.log` and provider
`artifacts/share-release-precommit-build.log`. Current exact contract gate is
87/87; final release commits and hashes must be captured after deterministic
rebuilds.

Both missing lab push guards were restored with exact-origin, approved-branch,
clean-tree, unfinished-operation, protected-file, credential, fast-forward,
and remote-hash checks; Planner `Test-GuardedPush.ps1` passes 6/6 WhatIf
checks. No installed dependencies were downgraded or replaced. Provider
publication can explicitly use its existing provenance-checked builder;
the missing external bundle input resolves only to identical hash-validated
tracked bytes. No asset was edited.

Exact next action: commit/guarded-push the feature checkpoints, merge into
`main`/`master`, run exact-merge deterministic and contract gates,
guarded-push defaults, publish both versions, independently download and
validate their assets, then record final identities. Runtime: NOT RUN,
protected save pair baseline=0/working=0; no ordinary save substitutes.

## 2026-09-06 - 0.0.19 Instant Share Transmutation implementation

Status: IMPLEMENTED AND DETERMINISTICALLY REGRESSED; CLEAN RELEASE/PACKAGE
IDENTITIES PENDING.

- Primary branch/base/HEAD:
  `codex/share-transmutation-instant` /
  `622760c9aeb1d2f583652bb71d391956b4a6576b` /
  `95b723da35046f5b1fa1c229ee3e318a0aaedf38`; version 0.0.19.
- Provider branch/base/HEAD:
  `codex/share-transmutation-instant` /
  `6874dc15a27ded132456dbdd480f47c794543a05` /
  `a788d2269fcc4aaa24f8c49f820257ceb9cf7403`; 0.0.115 release metadata remains
  uncommitted pending explicit authorization.
- Root cause: two independent Share native-command requirements forced the
  hybrid Instant profile through the animated executor. An effect appearing on
  the target was rejected as proof because direct `RuleCastSpell` previously
  lacked the provider's constructor-created transaction enrollment.
- Implementation: exact versioned optional direct API; provider-owned
  reservation/commit/targeting/modifier/process cleanup; capability-aware
  combined-enhancement routing; exact source spend after provider commit;
  structured strategy, provider, failure, and residual-state diagnostics.
- Commands: planner runner 148/148; planner source validator 42/42; harness
  purity 8/8; package 4/4; deployment WhatIf purity 5/5;
  provider full domain 1393/1393; provider focused source validation PASS;
  provider exact-reference compile PASS. Evidence is under
  `.provider-direct-cast-worktree/artifacts/local-runtime/0.0.115/exact-build/`.
- Rejected approaches: spell/caster special case, flag-only repair, fake
  command construction, global animation acceleration, duplicate Brown-Fur
  policy, planner reservoir debit, and early transaction disposal.
- Runtime remains NOT RUN because protected baseline/working saves are absent.
  Exact next action is final clean validation and packaging, followed by manual
  multi-recipient acceptance when an authorized save pair exists.

## 2026-09-01 - 0.0.18 public release completion

Status: MERGED, GUARDED-PUSHED, ANNOTATED-TAGGED, PUBLICLY RELEASED, AND
INDEPENDENTLY VERIFIED; SAVE-BACKED GAMEPLAY REMAINS UNAVAILABLE AND UNCLAIMED.

- Non-fast-forward merge:
  `1477979fa8b44e220adc3ece0afc85581a8b5811`, parents
  `81df77847487683d1857f0a8f400a1a2781a6244` and
  `10b15253bc7146b7eb5a22dbd8577ab91d6d1a0f`.
- Exact-merge gates: source 42/42; protocol/domain 145/145; runtime filesystem
  8/8; package 4/4; deployment WhatIf 5/5; aggregate 1/1; Debug 1/1; Release
  1/1; deterministic builds 2/2; release builder 3/3; install WhatIf 5/5;
  guarded push WhatIf 6/6; runtime WhatIf PASS. Save-backed preflight stopped
  before staging at baseline=0/working=0.
- Project-owned guarded helper pushed exact main without force and verified
  origin at the merge. The publisher repeated the aggregate, deterministic
  builds, and package validation, pushed annotated `v0.0.18`, and published.
- Annotated tag object:
  `31578aa531a4d49620d6cf3939c1689d366f986b`; peeled commit:
  `1477979fa8b44e220adc3ece0afc85581a8b5811`. Public non-draft,
  non-prerelease release published `2026-09-02T02:23:47Z`:
  `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.18`.
- Independent GitHub download/API/checksum ZIP SHA-256:
  `b81797f67b7a47b6caa8ee6bca327fdbfbe91571e38dc1ee7ce3486beac4c54f`;
  287,409 bytes. `SHA256SUMS.txt` contains that identity and has SHA-256
  `b11d71c5e64802de6bd61bba16b6cac606ff9c07173382fa3f1f1aa80e0a8ec6`.
  Packaged DLL SHA-256/MVID are
  `4dec770681762893a77584cf83bc56e7a00d8bbe4e2fcbc6f6d843b2d0ad5f04` /
  `2bd9bceb-1aab-4310-be32-34f661c3e3ff`; downloaded validation is 4/4.
- No install, game launch, Mods mutation, save access, force push, tag
  replacement, or prior-release asset replacement occurred. Exact next action:
  commit and guarded-push this documentation-only completion record; afterward
  only protected-save manual acceptance remains.

## 2026-09-01 - 0.0.18 publication authorization

Status: OWNER AUTHORIZED MAIN MERGE, GUARDED PUSH, ANNOTATED TAG, AND NEW
PUBLIC RELEASE; SAVE-BACKED GAMEPLAY REMAINS UNAVAILABLE AND UNCLAIMED.

- Owner instruction: merge the accepted candidate to `main`, push it to the
  remote, and cut a new release, with explicit authorization for all actions.
- Accepted feature HEAD:
  `ebc146ec3abb8b08475b1b1c055ea121007fefb2`; candidate version 0.0.18.
- Read-only preflight at `2026-09-02T02:18:02Z`: authenticated GitHub owner
  `howardreith`; public `howardreith/KingmakerBuffPlanner`; default branch
  `main`; local/remote main synchronized at
  `81df77847487683d1857f0a8f400a1a2781a6244`; remote/local `v0.0.18` tag and
  GitHub release absent.
- Release notes now authorize publication while preserving the exact
  baseline=0/working=0 runtime boundary. No save-backed result is promoted to
  PASS and no ordinary save is substituted.
- Exact next action: commit this authorization, create the established
  non-fast-forward merge on `main`, qualify it, pass the guarded push WhatIf,
  guarded-push main, then run the project publisher with explicit publish and
  human-acceptance switches. Independently verify tag, release, and assets.

## 2026-09-01 - 0.0.18 sticky-touch final local qualification

Status: IMPLEMENTED, MECHANICALLY QUALIFIED, AND LOCALLY PACKAGED;
SAVE-BACKED FREEDOM OF MOVEMENT RUN BLOCKED AND NOT CLAIMED.

- Start: clean synchronized `main`
  `81df77847487683d1857f0a8f400a1a2781a6244`, version 0.0.17. Dedicated
  branch: `codex/kingmaker-buff-planner-sticky-touch-instant`.
- Production checkpoint `0504474` separates sticky delivery from mandatory
  animation, derives a context-preserving delivery `AbilityData`, spends the
  exact source once, rejects stale prepared slots, sequences on effect plus
  residual state, and observes/cleans the complete animated delivery lifecycle.
- Regression checkpoint `1c0a409` adds exact installed assembly and Freedom
  catalog canaries plus four-target prepared/spontaneous, delayed, routing,
  UMD, no-double-spend, animated two-stage, timeout, residual, exception, and
  later-run recovery coverage. Exact checkpoint HEAD:
  `1c0a40948e2dea2c0aa905086db0a9b81a5d513e`.
- Installed contract: Assembly-CSharp SHA-256
  `3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb`,
  MVID `07fa1e4d-8618-41b3-9b8d-faa17d3b26f7`.
- Exact product-bearing package commit:
  `5111f52d0407e12a5c05614a1f7c6e0fa8378be3`. Final gates: source 42/42;
  protocol/domain 145/145; runtime filesystem 8/8; package 4/4; deployment
  WhatIf 5/5; aggregate 1/1; Debug 1/1; Release 1/1; deterministic builds
  2/2; release builder 3/3; install WhatIf 5/5; diff check PASS.
- Local-only ZIP SHA-256, DLL SHA-256, and DLL MVID:
  `b47698e66bc8b82ff916abc115b8d712799ab0b941b6525bbca1d60dca525029` /
  `4c81954380b50612d1df65f9590fb4058f733dfa18cffb8905f11eaf0a67c4b0` /
  `4659c6e8-41a5-4a11-a996-e64826c37c9d`. Exact package:
  `artifacts/release/0.0.18/KingmakerBuffPlanner-0.0.18.zip`.
- Confirmed cause: the old Instant profile routed every sticky carrier into a
  carrier-only animated operation. Kingmaker creates held state plus a second
  delivery command, and the next `UnitPartTouch.Init` replaces any unresolved
  prior touch. Rejected causes: planner token reuse, material requirements,
  variant selection, old Instant double-spend, and a confirmation-timeout-only
  defect.
- Runtime boundary: guarded no-save WhatIf passed without mutation; save-backed
  Instant preflight stopped before staging at baseline=0/working=0. Actual
  gameplay runs, installs, save mutations, pushes, tags, and publications: 0.
- Candidate version is 0.0.18. Exact next action: perform the documented manual
  Instant and deliberate Animated checks only after an authorized protected
  save pair exists. Do not publish without separate authorization.

## 2026-09-01 - 0.0.17 public release completion

Status: MERGED, GUARDED-PUSHED, ANNOTATED-TAGGED, PUBLICLY RELEASED, AND
INDEPENDENTLY VERIFIED. SAVE-BACKED GAMEPLAY REMAINS UNAVAILABLE AND UNCLAIMED.

- Non-fast-forward release merge:
  `1e21511c7793d797d2af87d1c8c0455e7e5fd2cf`, parents
  `f9cf2ac35535c8201dea7ef7f5172ebaa051e7ad` and
  `dcbcda041b9142bedc6db015a0a5334561499091`. A publication-note correction
  made exact release source/tag commit
  `edf9e642c4a743309ef0686e377ed798a2a88340` without changing product logic.
- Exact-source pre-push gates: source 41/41; protocol/domain 135/135; runtime
  filesystem 8/8; package 4/4; deployment WhatIf 5/5; aggregate 1/1; Debug
  1/1; Release 1/1; Brown Fur exact contract 57/57; deterministic builds 2/2;
  release builder 3/3; guarded push WhatIf 6/6; strict package validation 4/4.
- Project-owned guarded helper pushed exact clean `main` without force and
  verified `origin/main` at `edf9e642c4a743309ef0686e377ed798a2a88340`.
  The guarded publisher repeated the aggregate suite, two deterministic
  builds, and package validation before pushing annotated tag `v0.0.17` and
  publishing the release.
- Annotated tag object:
  `9476b556a64157b4965257b8bc66e62303b36ee8`; peeled commit:
  `edf9e642c4a743309ef0686e377ed798a2a88340`. Release is public,
  draft=false, prerelease=false, published `2026-09-02T00:17:46Z`:
  `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.17`.
- Independently downloaded asset/API/checksum ZIP SHA-256:
  `eda62dbf9c70d0e416fec923428f88a6f9cbe22ccd98b8fe95d2a61e1467bdb8`;
  size 279,019 bytes. `SHA256SUMS.txt` contains that exact identity and itself
  has GitHub digest
  `b55db65c3b33d3b4fccb203a6cad6271c21e9cb4a47a0e235385699866bda3d2`.
  Downloaded packaged DLL SHA-256/MVID are
  `0f2d3309b5ed309b5f537e3707cd5dd1977c32ed8fd6d96eb1e5d3e48d38eb61` /
  `7be5178e-f5e6-4fb6-b4b5-dad581aca39b`; downloaded package validation is 4/4.
- No install, game launch, Mods mutation, save access, force push, existing-tag
  replacement, or prior-release asset replacement occurred. Exact next action:
  commit and guarded-push this documentation-only completion record; then no
  release-engineering action remains.

## 2026-09-01 - 0.0.17 publication authorization

Status: OWNER AUTHORIZED FINALIZATION, MAIN MERGE, GUARDED PUSH, ANNOTATED TAG,
AND NEW PUBLIC RELEASE. SAVE-BACKED GAMEPLAY REMAINS UNAVAILABLE AND UNCLAIMED.

- Owner instruction: finalize the accepted candidate, merge it to `main`, push
  it to the remote, and create a new release, with full authorization for all
  of those release-engineering actions.
- Read-only GitHub preflight: authenticated account `howardreith`; public
  repository `howardreith/KingmakerBuffPlanner`; default branch `main`; origin
  `https://github.com/howardreith/KingmakerBuffPlanner.git`.
- Before this record, feature HEAD is
  `9d460e025a934d91c2d310bbaeced225f398ff2b`; local `main` and `origin/main`
  are synchronized at `f9cf2ac35535c8201dea7ef7f5172ebaa051e7ad` and the feature branch is five
  commits ahead with no divergence. Local/remote `v0.0.17` and the GitHub
  release are absent.
- Release notes and changelog now authorize publication while preserving the
  exact baseline=0/working=0 runtime-evidence limitation. No save-backed row is
  promoted to PASS and no player save is substituted.
- Exact next action: commit the authorization record, create the established
  non-fast-forward release merge on `main`, repeat exact-merge qualification,
  guarded-push `main`, invoke `Publish-Release.ps1 -Publish
  -ConfirmHumanAcceptance`, independently verify tag/release/assets, and commit
  the final publication evidence.

## 2026-09-01 - 0.0.17 final local qualification

Status: LOCAL IMPLEMENTATION/PACKAGE COMPLETE; RUNTIME BLOCKED; NO PUBLICATION.

- Qualified source/package HEAD:
  `5976a4b5222c408f0b6c3c8fb3f5314c8db5c54f`; branch
  `codex/kbp-communal-share-transmutation-infusion`; version 0.0.17; clean at
  qualification. This record commit contains documentation only.
- Final exact results: source 41/41; protocol/domain 135/135; runtime harness
  filesystem 8/8; package 4/4; deployment WhatIf 5/5; source-only aggregate
  1/1; Debug 1/1; Release 1/1; Brown Fur assembly contract 57/57;
  deterministic release builds 2/2; release builder 3/3; install WhatIf 5/5;
  runtime WhatIf preflight PASS.
- Final Debug DLL SHA-256:
  `613eab9320cc3b88459904262c1c08555fef4f6351a7ece8dacb0239f544d68a`.
  Final local-only ZIP/DLL/MVID:
  `e8991848e9d11168f2f7a4f6ea67a7ff233661e497e0d8867505f384286f963d` /
  `0451807d8c0f7431467c2cb3be22ba4e20edc9b552bfb6f66445fd69128e8d01` /
  `983a62c2-5e63-4261-b7d0-996cbd836aaa`.
- Final command set:
  `scripts\Build.ps1 -Configuration Debug`;
  `scripts\Build-Local.ps1`;
  `scripts\Test-SourceOnly.ps1`;
  `scripts\Build.ps1 -Configuration Release`;
  `scripts\Inspect-BrownFurShareContracts.ps1`;
  `scripts\Inspect-KingmakerVariantContracts.ps1 -TypePattern
  '^Kingmaker\.UnitLogic\.Abilities\.AbilityData$' -MethodPattern
  '^(get_IsAlchemistSpell|get_AlchemistInfusion|get_TargetAnchor|CanTarget)$'`;
  `scripts\Inspect-KingmakerSpellbookContracts.ps1`;
  `scripts\Build-Release.ps1`;
  `scripts\validate-package.ps1 -PackagePath
  .\artifacts\release\0.0.17\KingmakerBuffPlanner-0.0.17.zip`;
  `scripts\Test-InstallWhatIf.ps1`;
  `scripts\Invoke-KingmakerRuntimeTest.ps1 -Scenario final-no-save-core
  -CompatibilityProfileId native-only -RunId
  kbp-0.0.17-final-head-whatif -WhatIf -Confirm:$false`;
  save-backed `live-ui-bootstrap -WhatIf`; `scripts\Test-GuardedPush.ps1`;
  `git diff --check`; final status/artifact/tracked-payload inspection.
- The first post-version `Test-SourceOnly.ps1` passed 41/41 and 135/135,
  then stopped because no 0.0.17 package existed. `Build-Local.ps1` satisfied
  the documented prerequisite; later complete invocations passed. No test or
  validator was weakened.
- Save-backed preflight returned exit 1 before staging:
  `Disposable save ambiguity: baseline=0; working=0`. Runtime scenarios
  actually performed: 0. Push-helper WhatIf also returned exit 1 before network
  access because the dedicated branch is absent from its external allowlist.
  No bypass, network push, or policy edit occurred.
- Exact next action: none without an authorized save pair. Use the manual
  checklist when one exists. No ordinary or other product's save may substitute.

## 2026-09-01 - 0.0.17 implementation checkpoint

Status: IMPLEMENTATION COMMITTED; SOURCE-ONLY PASS; VERSION/RECORD CANDIDATE IN
PROGRESS; LIVE SAVE-BACKED WORK BLOCKED.

- Implementation commit:
  `98d41723cec611a4d2a7528ac801bf7c3654bdb9` on
  `codex/kbp-communal-share-transmutation-infusion`. Version is now prepared
  as 0.0.17; schema 4 and standalone product identity are unchanged.
- History established the intact indirect-recipient presentation at
  `6a9fab9e00176d62dafc7cd323b7ac211f6bfa34` and retained the correct
  personal-target safety change at
  `e3287d17d3a80bace0bd7dd6be18c32ec3e042ba`. The current regression's first
  failing stage was provider-option construction. The null-geometry/direct-
  target fallthrough first appeared in
  `932da35cb6633031d4077e43df65ab659bc9bd84` with area grouping and was
  retained by the per-anchor work in
  `90e5f43ed0c3447a3f73ca799706d653aa4a67f7`: a null area-geometry result
  fell through to direct `CanTarget` and erased the coverage map.
- Implemented exact selected/base geometry recovery with relationship proof
  and hostile/ambiguous/missing-contract fail-close; one assignment-aware
  effective-targeting resolver; exact optional native Share probe/activation;
  explicit enhancement exclusivity/native groups; aggregate shared-pool
  forecast/preflight; and passive native Alchemist Infusion targeting.
- Verified read-only reference repository
  `C:\Dev\KingmakerGunslingerLab\repo\KingmakerGunslinger`, remote
  `git@github.com:howardreith/KingmakerGunslingerAndOtherTabletopRules.git`,
  HEAD `06c4d998f160df75ad3be7bfcf3de7e415c631d4`. No reference source changed.
- Commands/results to this checkpoint:
  `scripts\Test-SourceOnly.ps1` => source 41/41, protocol 135/135, runtime
  filesystem 8/8, package 4/4, WhatIf 5/5, aggregate 1/1;
  `scripts\Inspect-BrownFurShareContracts.ps1` => 57/57 against provider
  0.0.113.0, SHA-256
  `97a1ad535a7b384759272cf37c0fe8705843b9d149a61e9e8b6c41df39437913`,
  MVID `685d2575-41e1-4897-881c-a314229ad7cf`;
  Debug/Release builds passed before the version bump; `git diff --check`
  passed.
- Rejected theories/approaches: missing portrait renderer, name/GUID communal
  policy, reverting personal self-only enforcement, broad Personal targeting,
  planner-owned reservoir debit, Infusion toggle/surcharge, gameplay-mod
  reference, and flattened conditional semantics.
- Runtime blocker: exact save inventory remains baseline=0/working=0. No game
  launch, live Mods staging, installation, or save access occurred.
- Exact next action: commit version/durable records; qualify that clean commit
  with source-only, exact contracts, Debug, Release, deterministic release
  package, package validator, hashes, and diff/status inspection; then append a
  final provenance record and commit locally without push.

## 2026-09-01 - communal/Share Transmutation/Infusion intake

Status: IN PROGRESS; CLEAN BASELINE PASS; IMPLEMENTATION NOT YET STARTED.

- Starting branch/HEAD/version/status: `main` /
  `f9cf2ac35535c8201dea7ef7f5172ebaa051e7ad` / 0.0.16 / clean,
  tracking `origin/main`. Read-only `git ls-remote --symref origin HEAD
  refs/heads/main` confirmed both remote `HEAD` and `refs/heads/main` at the
  same SHA and confirmed `main` as the default branch.
- Created local branch
  `codex/kbp-communal-share-transmutation-infusion` before production edits.
  No stash, reset, cleanup, checkout overwrite, merge, push, tag, publication,
  install, game launch, live Mods mutation, or save access occurred.
- Untouched source-only baseline: source validation 39/39, protocol/domain
  127/127, and runtime-harness filesystem 8/8. The first sandboxed invocation
  reached and passed 39/39 plus 127/127, then was denied while creating the
  repository harness's external disposable fixture; the identical guarded
  rerun with only that required filesystem authority completed 8/8. No
  assertion, validator, or warning was weakened.
- Requested mission: restore structural multi-recipient presentation, add one
  assignment-aware effective-targeting seam, compose optional native Share
  Transmutation with Powerful Change and aggregate Arcane Reservoir forecasts,
  and verify passive native Alchemist Infusion targeting.
- Exact next action: establish the first failing communal pipeline stage from
  current source/history and inspect the authoritative read-only Brown Fur and
  Share implementation before changing production code.

## 2026-09-01 - 0.0.16 public release completion

Status: MERGED; GUARDED-PUSHED; TAGGED; PUBLISHED; DOWNLOADED ASSET AND LOCAL
UMM INSTALL VERIFIED. SAVE-BACKED IN-GAME ACCEPTANCE REMAINS BLOCKED, NOT
CLAIMED.

- `main` merge/tag commit is `2628738dbae09051ebce467fd35c2da6dd27f58d`;
  annotated `v0.0.16` and public release are
  `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.16`.
  GitHub reports draft=false, prerelease=false, published
  `2026-09-01T01:59:20Z`.
- Guarded publisher repetition: source 39/39, protocol/domain 127/127,
  runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1,
  deterministic builds 2/2, release builder 3/3. The guarded push helper
  passed WhatIf 6/6 and pushed exact `main` without force.
- Published ZIP/DLL/MVID:
  `0f46a16cd7210a9be4d92138bad5135b32f5017b5c270b353309f7036f8a44f6` /
  `4c7249ad7a953522ea755e8bb46c5b89b136b9479a7360440526f417fb171597` /
  `49488746-8fa8-46b0-827e-7a73cc00f1af`. Downloaded ZIP, GitHub digest,
  `SHA256SUMS.txt`, downloaded DLL, and MVID agree.
- Guarded local install `published-0.0.16-final-install-20260831` is
  `Installed`, settingsPreserved=true, otherModsVerified=true, with exact
  published bytes. Evidence:
  `C:\Dev\KingmakerBuffPlannerLab\runtime-evidence\install-published-0.0.16-final-install-20260831`.
- Exact next action: use only an authorized baseline/working pair for the
  manual in-game acceptance rows. No ordinary save may substitute.

## 2026-08-31 - 0.0.16 publication authorization

Status: DETERMINISTIC PACKAGE AND GUARDED LOCAL INSTALL PASS; OWNER AUTHORIZED
MERGE, GUARDED PUSH, TAG, AND RELEASE. SAVE-BACKED IN-GAME ACCEPTANCE BLOCKED,
NOT CLAIMED.

- Release source is `90e5f43ed0c3447a3f73ca799706d653aa4a67f7` on
  `codex/kingmaker-buff-planner-0.0.16-catalog-native-hud`; version 0.0.16,
  persistence schema 4.
- Final aggregate source-only gate: source 39/39, protocol/domain 127/127,
  runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1.
  Clean-head `Build-Release.ps1` passes deterministic builds 2/2 and release
  builder 3/3; `git diff --check` passes.
- Local-only ZIP/DLL/MVID:
  `0cced8d7dffc6543686ee413885bcd12d645af9c4ece8ad7d2a3ca2b2600c4a8` /
  `d1164180519dc6c91d3fe851aa87192f0985cfbc0a8005f97186e165654acdde` /
  `a91c37ec-1d91-4ab2-99d0-24da8fe5b686`.
- `Test-InstallWhatIf.ps1` passed before installation (package 4/4, preflight
  PASS, purity 5/5). Guarded install
  `kbp-0.0.16-catalog-native-hud-20260831` completed `Installed` from the
  manifest; it replaced only verified 0.0.13, preserved settings, and verified
  all other mods unchanged. The installed DLL/MVID match exactly. No game was
  launched; transaction evidence is
  `C:\Dev\KingmakerBuffPlannerLab\runtime-evidence\install-kbp-0.0.16-catalog-native-hud-20260831`.
- The owner explicitly accepted the candidate for publication and authorized its
  final documentation commit, non-rewriting merge to `main`, guarded push,
  annotated tag, and GitHub release. Exact next action: execute the guarded
  publication sequence, independently verify tag/assets, and record the result.
  The absent baseline/working pair remains an honest in-game evidence boundary.

## 2026-08-31 - 0.0.16 catalog/native-HUD implementation checkpoint

Status: IMPLEMENTED; SOURCE/BEHAVIOR/EXACT-ASSEMBLY/WHATIF PASS; CLEAN-HEAD
PACKAGE AND GUARDED LOCAL INSTALL NEXT.

- Started from clean `main` at
  `91f198f53733b0fa63bfbc6c93ee133360b9b194` and created
  `codex/kingmaker-buff-planner-0.0.16-catalog-native-hud`. No reset, stash,
  cleanup, push, merge, tag, publication, game launch, or live Mods mutation
  occurred during implementation.
- Added bounded optional spellbook-role reflection, restorative semantic action
  nodes, conservative per-anchor allied coverage, profile-derived L/I/S card
  membership chips, and native-style owned `ButtonPF` HUD controls/tooltips/
  opening sound. Production logic has no Arcanist, Lay on Hands, Protection
  from Arrows, Communal, or Good Hope name/GUID condition.
- Exact probes: Assembly-CSharp SHA/MVID
  `3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb` /
  `07fa1e4d-8618-41b3-9b8d-faa17d3b26f7`; Call of the Wild SHA/MVID
  `4ebf8e1ed3e66ffed72ea33ea325595629423dacd5bffa23e3c9109144b26915` /
  `8caab254-aacf-4811-8093-44b9184e6e53`.
- Gates so far: source 39/39; protocol/domain 127/127; the prior full aggregate
  is 125/125 before those two new tests; runtime filesystem 8/8; package
  fixture 4/4; deployment WhatIf 5/5; aggregate 1/1; Release build 1/1; diff
  check pass. The aggregate will be rerun against the fresh 0.0.16 package. The
  previous install-WhatIf expected obsolete 0.0.11;
  the guarded local UMM install is proven 0.0.13, so the fixture is tightened
  to exactly that valid predecessor.
- Exact next action: commit clean release source; run `Build-Release.ps1`, then
  `Test-InstallWhatIf.ps1` and guarded `Install-Local.ps1` using the produced
  local-only manifest. Save-backed visual/audio/cast proof remains blocked at
  baseline=0/working=0.

## 2026-08-29 - 0.0.15 release authorization and preparation

Status: OWNER AUTHORIZED FINAL COMMIT, MAIN MERGE, GUARDED PUSH, AND NEW
PUBLIC RELEASE.

- The owner explicitly requested commit, merge, push, and creation of a new
  release for the completed buff-catalog/caster-controls mission. Version is
  advanced from the already-published 0.0.14 to 0.0.15 without a schema change.
- Read-only preflight confirms public `howardreith/KingmakerBuffPlanner`,
  default branch `main`, active authenticated owner `howardreith`, and feature
  HEAD `ed6108f1549aadf8b570d686e9f97f2aa80940b3`. Refreshed local and remote
  `main` both equal `011a57ff0565b5954745a8b0e742726a74b4315f`, which is an
  ancestor of the feature branch. No local tag or GitHub release `v0.0.15`
  exists.
- Publication will use the project-owned guarded push and release helpers. It
  does not convert the exact baseline=0/working=0 save-fixture limitation into
  an in-game PASS; release notes retain that boundary.
- Exact next action: commit this 0.0.15 release source, run all clean-head
  gates, merge without rewriting history into `main`, qualify the merge, then
  guarded-push, publish, and independently verify remote refs and assets.

## 2026-08-29 - final clean-head caster-controls handoff

- Qualified implementation/record HEAD:
  `ce7099b089440e40716cbbd39c4e377c4fbe21c2`; branch/version:
  `codex/buff-catalog-caster-controls` / 0.0.14. The following checkpoint
  commit is record-only.
- Final commands/counts: inspection 1/1; source 38/38; protocol 119/119;
  filesystem 8/8; package 4/4; deployment WhatIf 5/5; aggregate 1/1; exact
  Release build 1/1; deterministic equality 2/2; release builder 3/3; diff
  check pass.
- Final qualified local ZIP/DLL/MVID:
  `239eb9de3657de030c88dabfffeaa3fab344ec01e8d561e6649281d7a9cf0571` /
  `6fe6d6837f5155b5ad1b1cdd1e64d47974cadbab44a824efa42dc0edea48b4d6` /
  `80732098-e9da-45b2-b402-7b4ca6f52752`.
- Worktree was clean and mission mirrors were byte-identical. Runtime remains
  blocked at baseline=0/working=0; no live/remote operation occurred. Exact
  next action is guarded/manual in-game acceptance when authorized fixtures
  exist.

## 2026-08-29 - buff catalog/caster-controls implementation checkpoint

Status: SOURCE/BEHAVIOR/ASSEMBLY/DETERMINISTIC LOCAL PACKAGE PASS; GUARDED
SAVE-BACKED RUNTIME BLOCKED.

- Branch/intake/implementation HEAD/version:
  `codex/buff-catalog-caster-controls` /
  `011a57ff0565b5954745a8b0e742726a74b4315f` /
  `ec718fa96ae1cbbb1feeb5b3acd1900e867b699a` / 0.0.14. Intake status was
  clean; no pre-existing changes were present.
- Removed the HUD-owned Feedback text/root/timer and its composition-root
  presentation call. Quick callbacks, exact result messages/counts, planner
  footer, UMM diagnostics, four buttons, tooltips, and execution disabling
  remain.
- Replaced unconditional declared-child expansion with the exact native
  action-bar `AbilityData(parent, child).IsVisible()` eligibility contract.
  Direct concrete ownership and exhausted-but-owned catalog membership remain;
  stale execution resolution now fails closed.
- Replaced generic area recipients with allied/enemy/ambiguous disposition and
  added branch-path offensive-action/delivery and hidden-marker classification.
  Probe names/GUIDs are evidence only; no blacklist or override was added.
- Added explicit exact-provider Use, maximum per run, normalized order, and
  selected-buff Automatic reset operations plus the blocked Caster Policy
  modal and allocation summary. Existing schema 4
  `Banned/Priority/MaximumCasts` fields remain authoritative.
- Changed production/test files are grouped in
  `planning/BUFF-CATALOG-CASTER-CONTROLS-EVIDENCE.md`. Implementation commit:
  `ec718fa`.
- Exact assembly SHA-256/MVID:
  `3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb` /
  `07fa1e4d-8618-41b3-9b8d-faa17d3b26f7`.
- Commands: inspection exit 0; source 38/38; protocol/domain 119/119;
  runtime-filesystem 8/8; package fixture 4/4; deployment WhatIf 5/5;
  aggregate 1/1; Release build 1/1; deterministic builds 2/2; release builder
  3/3; `git diff --check` pass.
- Local-only ZIP/DLL/MVID:
  `665077eb9fbb24077c73bdd726ad114dfa8930ea2cc754bfd860ee101f3a1eab` /
  `ac826993249878188133e90eb12c3171b3aedd01129503d01555576f8d909613` /
  `799ce2f9-6928-4180-88de-860c06bcbc12`.
- Rejected theories/fixes: native game-log redirection, display-name/GUID
  suppression, resource count as ownership, all-area-as-friendly, branch
  flattening, hidden-marker rescue, first-sibling fallback, a fixed-caster
  dropdown, UI allocator replacement, policy bypass, and stale-key remapping.
- The read-only guarded resolver still reports
  `Disposable save ambiguity: baseline=0; working=0.` No game, live Mods
  transaction, or ordinary save was used. Exact next action: execute the eight
  guarded/manual rows at the top of `docs/MANUAL-ACCEPTANCE.md` when an
  authorized pair exists.

## 2026-08-28 - 0.0.14 published completion

Status: PUBLISHED; REMOTE REFS AND DOWNLOADED ASSETS VERIFIED

- Qualified merge/release commit is
  `1ad148780d801d63d7ab40e52bba94b7c4627b47`. Guarded-push WhatIf passed 6/6,
  then the project-owned helper pushed exact `main` without force and verified
  the remote SHA. Annotated tag `v0.0.14` has object
  `d9cd66949623f66f1da3a1c902df16f8f45a9955` and peels to the same release
  commit.
- The project-owned publisher repeated source 34/34, protocol/domain 112/112,
  runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1,
  build 1/1 twice, deterministic equality 2/2, and release builder 3/3 before
  creating the tag and public release.
- Public release is draft=false, prerelease=false, published
  `2026-08-28T21:52:28Z`:
  `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.14`.
- Published ZIP is 249,439 bytes. ZIP/DLL/MVID are
  `a319a7f18aa7a20e47282fdf5b10dfee0adafd355677cf870a7fbb065028484b` /
  `4602cfe124470f5b5e5d336018ddc51a474cd931b2327e58d58eac299e4bc5bf` /
  `9f2db5b0-f61b-41c5-a3f7-54bc0296e3fe`. GitHub reports the same ZIP digest.
  `SHA256SUMS.txt` hashes to
  `4bdc2449090f506382772e5efeef4805c4ea103c0b6ad7c908cf4d18f1e19a8d`
  and contains the exact ZIP digest.
- Independent downloads under
  `artifacts/verification/0.0.14-published` match both GitHub digests; the
  downloaded ZIP passes strict package validation 4/4. No install or game
  launch occurred. Save-backed visual/effect/resource rows remain honestly
  unclaimed. The documentation-only completion record has been committed and
  guarded-pushed; no further release-engineering work remains.

## 2026-08-28 - 0.0.14 release authorization

Status: OWNER AUTHORIZED MERGE, GUARDED PUSH, AND PUBLIC RELEASE

- The owner explicitly requested: finalize, commit, merge to main/master, push
  to the remote, and create a new release. Repository/default-branch preflight
  confirms public `howardreith/KingmakerBuffPlanner`, default branch `main`, and
  authenticated owner `howardreith`.
- Clean feature HEAD before this record is
  `d7b88b83953ac31e7af5eb4a803c6551ce601cab`; refreshed local and remote `main`
  both equal trusted baseline `8460ae08157af40cd69b8f0a11259364ceceb885`,
  which is an ancestor of the feature branch. Neither local tag nor GitHub
  release `v0.0.14` exists.
- Final feature gate remains source 34/34, protocol/domain 112/112, runtime
  filesystem 8/8, package 4/4, deployment WhatIf 5/5, and aggregate 1/1.
  Publication authorization does not convert the absent-save runtime rows into
  a PASS; the release notes retain that explicit limitation.
- Exact next action: commit this authorization record, merge without rewriting
  history into `main`, rebuild/qualify the merge commit, run guarded-push WhatIf
  and live guarded push, then use the project-owned publisher with explicit
  human-acceptance confirmation and verify the remote assets.

## 2026-08-28 - 0.0.14 deterministic local artifact

Status: LOCAL RELEASE PASS; PUBLICATION/INSTALL/IN-GAME CLAIM NOT PERFORMED

- Local commits are `932da35cb6633031d4077e43df65ab659bc9bd84`
  (`feat: add concrete selectable spell variants`) and
  `a78869c329e39734cd77f4b587d3d97b05fede70`
  (`chore: prepare 0.0.14 local release source`). Release source was clean.
- `./scripts/Build-Release.ps1` passes source 34/34 and build 1/1 twice,
  package validation 4/4 three times, deterministic equality 2/2, and aggregate
  release builder 3/3.
- Local-only ZIP is
  `artifacts/release/0.0.14/KingmakerBuffPlanner-0.0.14.zip`, 249,448 bytes.
  ZIP/DLL/MVID are
  `182a597b899875851bd4f6e125a7222018a86bdf7688d455bcf750a512f4e5cd` /
  `7c6ce2b7bf79fd24625d0d6263d36803a4ec1cd7a873be211fa569d877811fae` /
  `9896cd99-f01e-44c5-afe3-980ca1d043b9`. Manifest records exact source commit
  `a78869c329e39734cd77f4b587d3d97b05fede70`, validation true, publication
  status local-only.
- No game, live Mods transaction, install, remote operation, tag, push, or
  publication occurred. Save-backed rows remain unclaimed because the guard is
  exactly baseline=0/working=0. Exact next action is this documentation commit,
  one final full gate, clean-status verification, and local handoff.

## 2026-08-28 - complete names and selectable variants engineering checkpoint

Status: IMPLEMENTED; DETERMINISTIC GATES PASS; LOCAL COMMIT/PACKAGE PENDING;
SAVE-BACKED RUNTIME BLOCKED SAFELY

- Read-only intake found a clean `main` worktree at exact trusted HEAD
  `8460ae08157af40cd69b8f0a11259364ceceb885`, version 0.0.13. Local branch
  `codex/buff-spell-variants-ui` was created from that HEAD. Required remote
  inventory was read once; no remote operation or remote service communication
  followed.
- Exact assembly inspection disproved the existing `AbilityData.Variants`
  assumption: its getter returns null and initializer is empty. The game
  constructor taking parent `AbilityData` plus child `BlueprintAbility` retains
  caster/spellbook/fact/metamagic and sets `ConvertedFrom`; availability,
  spell level, and spellbook spend delegate through the parent once.
- The exact native catalog proves both Resist Energy parents expose five useful
  concrete children, including Sonic, in declared blueprint order. Every child
  is independently structurally eligible. `Protection from Arrows, Communal`
  retains its complete localized catalog name.
- Implementation separates variant discovery/formatting, stable catalog
  identity, provider snapshot construction, planning/persistence, exact runtime
  resolution, and variable-height Unity presentation. No English spell/energy
  name or gameplay blueprint allowlist was added.
- Commands/results: `./scripts/Test-SourceOnly.ps1` = source 34/34,
  protocol/domain 112/112, runtime filesystem 8/8, package fixture 4/4,
  deployment WhatIf 5/5, aggregate 1/1; `./scripts/Build.ps1 -Configuration
  Release` = source 34/34 and build 1/1; `git diff --check` = pass. Release DLL
  SHA-256/MVID are
  `7f32c802ca335c2ace41e10869253792aa2218872b85453d21d8c302ac08878f` /
  `657c8f37-f755-4b3d-8974-445ec1a224f6`.
- The guarded save resolver reports exactly `Disposable save ambiguity:
  baseline=0; working=0`. No unrelated save, live Mods transaction, game launch,
  or in-game claim occurred. Exact next action is local checkpoint commit,
  version/release record update, and clean-head deterministic package build.

## 2026-08-27 - 0.0.13 published completion

Status: PUBLISHED; DOWNLOADED ASSETS VERIFIED; EXACT PUBLISHED BYTES INSTALLED

- Local release merge, `origin/main`, and annotated tag `v0.0.13` all peel to
  `3c329cfff3530fe8397012565c238a81d55cec1d`; annotated tag object is
  `1ac6387f9d969053a4ca2a608021e106bae3b9ee`.
- Before remote mutation, guarded-push WhatIf passed 6/6, source passed 34/34,
  domain/protocol 95/95, runtime filesystem 8/8, package 4/4, deployment WhatIf
  5/5, aggregate 1/1, and the release builder passed 3/3 with two deterministic
  builds. The guarded helper pushed exact `main` without force; the publisher
  independently repeated the complete suite and deterministic release build.
- Public release is draft=false, prerelease=false, published
  `2026-08-27T17:33:41Z`:
  `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.13`.
- Published ZIP is 239,630 bytes with GitHub/local/download SHA-256
  `67768176032d6d980f09b708a636dfa8f07e5b052530deb327d833e8e4882d96`.
  Published DLL SHA-256 is
  `b41f31da57f9b7ee69a4e693792bf4bb1a6f7e5ea7dbff0e723c72f24d02bf86`;
  MVID is `995ed895-bb45-412c-b626-692816b1f833`.
  `SHA256SUMS.txt` content matches and its own SHA-256 is
  `a5ebdab942d616c30f9e053641a76679371351e69342d5f796dfb4bd56cb15e3`;
  independently downloaded ZIP passes strict package validation 4/4.
- The prior installed diagnostic binary was intentionally replaced because the
  build embeds the exact release commit. Guarded transaction
  `brown-fur-powerful-change-0.0.13-published-install-20260827` installs the
  published DLL/MVID exactly, preserves settings, verifies every unrelated mod
  unchanged, removes staging, retains a recovery backup, and records no failure.
  Install-result SHA-256 is
  `49e81844fd1d111b09e4c69389a5764a9692c95b7210a2b81df34268c41afa2c`.
- Direct cross-mod numerical behavior remains unclaimed. Exact next action:
  commit and guarded-push this documentation-only publication record; no further
  release-engineering work remains.

## 2026-08-27 - 0.0.13 install acceptance and release authorization

Status: GUARDED-INSTALLED; OWNER ACCEPTED; MERGE/PUSH/NEW RELEASE AUTHORIZED

- Pre-record branch/HEAD/version:
  `codex/brown-fur-powerful-change-fix` /
  `07370364b3ff4e5fc3cc2b2842b24cd079fdec63` / `0.0.13`; clean worktree.
- Installed audit first found UMM 0.0.12 DLL
  `1964b0220fd0ddd4a15009900a30ee3ec3af83c4d90b022eebb87d27cde03cac`,
  not the current 0.0.13 candidate. No Kingmaker or UMM process was running.
- `Install-Local.ps1 -WhatIf` passed package validation 4/4 and proved no
  mutation. The matching live transaction
  `brown-fur-powerful-change-0.0.13-install-20260827` then passed and installed
  exact package/DLL/MVID
  `9182e45cc5e31c137062ac9d2252a80836effc7bf8506676f303ed5276a7aa63` /
  `6e88ea23d54fb1e3ab7e7dc264129592ea36739c96fe6bb49f9d75890b216551` /
  `3a61d90c-74b2-4944-b68d-6e2229fd3eb4`.
- Independent post-check: UMM ID/version `KingmakerBuffPlanner`/`0.0.13`,
  `status=Installed`, `settingsPreserved=true`, `otherModsVerified=true`, stage
  removed, recovery backup retained, clean worktree. Install-result SHA-256:
  `e546995c3c6fe0f63ef16e7ba729894794f6d545c9fb96c83cb34bb6f0dc957a`.
- Owner verdict: `This is acceptable.` Explicit authorization covers final
  commit, merge to default `main`, remote `main` push, and a new release.
- GitHub preflight passes authentication and repository/default-branch identity;
  `origin/main=1a568c8af22b4c4f547be5ebb3a9ae8af86a931c`, and `v0.0.13` has no tag or
  release. After release-facing edits, `Test-SourceOnly.ps1` passes source
  34/34, protocol/domain 95/95, runtime filesystem 8/8, package 4/4, deployment
  WhatIf 5/5, and aggregate 1/1. Direct cross-mod numerical runtime behavior
  remains unclaimed. Exact next action: commit these records, run the
  deterministic release gate, merge, guarded-push, publish, download/validate,
  and record the exact remote result.

## 2026-08-27 - 0.0.13 deterministic local artifact

- Clean release-source branch/HEAD/version:
  `codex/brown-fur-powerful-change-fix` /
  `f086c0257c8c8636cd5af0df9ca37c4f5ac7f794` / `0.0.13`.
- `Build-Release.ps1` passes source 34/34 and build 1/1 twice, package
  validation 4/4, deterministic equality 2/2, and release builder 3/3.
  `Test-SourceOnly.ps1` passes source 34/34, protocol/domain 95/95,
  runtime-filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1.
- Local-only ZIP:
  `artifacts/release/0.0.13/KingmakerBuffPlanner-0.0.13.zip`; SHA-256
  `9182e45cc5e31c137062ac9d2252a80836effc7bf8506676f303ed5276a7aa63`.
  DLL SHA-256 is
  `6e88ea23d54fb1e3ab7e7dc264129592ea36739c96fe6bb49f9d75890b216551`;
  MVID is `3a61d90c-74b2-4944-b68d-6e2229fd3eb4`.
- Package allowlist and identity/version validate 4/4. Reflection-only assembly
  audit finds zero compile-time optional gameplay-mod references.
- No install, launch, push, tag, remote mutation, or publication occurred. Exact
  next action is the real-campaign Powerful Change checklist in
  `docs/MANUAL-ACCEPTANCE.md`; numerical/resource qualification remains pending.

## 2026-08-27 - 0.0.13 Powerful Change diagnostic engineering checkpoint

- Started from a clean `main` worktree at
  `1a568c8dd402c3783b120117f29d3a34e921a334`, version 0.0.12, then created
  local branch `codex/brown-fur-powerful-change-fix`. No remote mutation,
  push, publication, or unrelated-mod edit occurred.
- Root cause: the enhancement adapter discovered only native metamagic rods,
  and domain applicability rejected the reserved class-feature category. No
  Powerful Change option reached UI, persistence, planning, or execution; the
  view's `None available` text was accurate for that empty model.
- Read-only installed-contract inspection proved one exact Powerful Change
  feature, six native score activatables/marker buffs, exact CotW Arcanist
  spellbook and Arcane Reservoir contracts, structural positive ability-score
  carrier qualification, and a transaction armed only by native
  `UnitUseAbility`. The optional provider DLL SHA-256 is
  `4003C284C116D8BF1E2019692D035BE563E87F1021B6C26C6470246905B916CC`;
  MVID is `7a9cd325-48f9-4cbc-be10-a9fc898a6edd`; read-only source HEAD is
  `0fe38002fc022ad5a04d65430eb461046cd9cc3c`.
- Implementation/test commit
  `650605aaf2c1c1f7272893074b5e7ad7ed9a9224` adds fail-soft optional
  discovery, structural classification, exact applicability/rejection reasons,
  shared reservoir planning, native toggle preparation, mandatory command
  routing, one-shot cleanup, and focused diagnostics without a Bull's Strength
  name/GUID exception.
- `Test-SourceOnly.ps1` passes source 34/34, protocol/domain 95/95,
  runtime-filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1.
  Diagnostic version sources are now 0.0.13. Deterministic release packaging
  and exact artifact hashes remain the next action.
- Remaining uncertainty: a real campaign must prove the external Harmony cast
  transaction, exact one-point reservoir debit, +6/+8 resulting modifier,
  ordinary +4 control, and repeated-cast non-stacking. No runtime qualification
  is inferred from compilation or read-only provider evidence.

## 2026-08-24 - 0.0.12 published completion

Status: PUBLISHED; DOWNLOADED ASSET VERIFIED; EXACT PUBLISHED BYTES INSTALLED

- `main` integration and release commit: `a48bfae2185a50f1c50d9151666e0b5ce0a0bc3e`. Annotated tag: `v0.0.12` (object `909253851300962204a7efdef36a251f60651dc1`, peeled to the integration commit). Release: `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.12`; published `2026-08-24T18:54:29Z`, draft=false, prerelease=false.
- Guarded publisher: source 34/34, protocol 91/91, runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1, release builder 3/3, deterministic builds 2/2.
- Published ZIP/DLL/MVID: `1cbb2b215a78ab4dea2af5c99ebae211fe21e1f3532eb1865af3420a90ea8494` / `1964b0220fd0ddd4a15009900a30ee3ec3af83c4d90b022eebb87d27cde03cac` / `3947e19e-fd3b-4b11-95d8-8a1b360cf9a4`. Downloaded ZIP and GitHub digest agree; strict downloaded-package validation passes 4/4. `SHA256SUMS.txt` SHA-256 is `ae072c3398cd518d4735a8b764640563d07eee9b123808d49d6d4e21055324ed`.
- Guarded install `hud-lifecycle-0.0.12-published-install-20260824` is `Installed` at exact release identity; `otherModsVerified=true`, `settingsPreserved=true`, failure null, no process/lock. Install-result SHA-256 is `bc7435f972acd52b4466781f2fcb2ead515364fe5d82528d7a03be1a4adefb76`.
- Published 0.0.11 remains intact as a distinct release. Exact release record: `planning/HUD-LIFECYCLE-0.0.12-RELEASE.md`. Exact next action: commit and guarded-push this post-publication record; no further release-engineering action.

## 2026-08-24 - 0.0.12 human acceptance and release authorization

Status: HUMAN CAMPAIGN PASS; MERGE/TAG/NEW RELEASE AUTHORIZED

- Owner verdict: `This fix is acceptable.` The owner explicitly authorized commit finalization, merge to the repository default branch, remote main push, and a new incremented release.
- GitHub reports default branch `main`, private repository `howardreith/KingmakerBuffPlanner`, authenticated account `howardreith`, and no existing `v0.0.12` release or tag. Published version is 0.0.11, so the prepared 0.0.12 is the required increment and must not overwrite 0.0.11.
- Accepted log `%USERPROFILE%\AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\output_log.txt`: 595,152 bytes, last write `2026-08-24T14:43:01.9133622-04:00`, SHA-256 `6fec850ea76a8cf43983b20cf58a50cf84b98ef1b064181d052fadf54b055548`.
- Lifecycle evidence: unload suspended discovery; area scenes loaded dispatched once; candidate `-485022` was created once; loading screen temporarily owned the raycast; `OnAreaLoadingComplete` returned `CandidatePending` for that same candidate; it then reached `Installed` after 57 validation frames with four buttons/four listeners. Setup passed both presentation phases and opened. No KBP exception exists; the nearby null reference belongs to Owlcat `BugReportCanvas.OnEnable` before KBP's first update.
- Exact evidence and bounded log excerpt: `planning/HUD-LIFECYCLE-0.0.12-HUMAN-ACCEPTANCE.md`.
- Exact next action: finalize release-ready docs, rerun source/deterministic/publisher gates, merge the hotfix into `main`, guarded-push `main`, and publish new tag/release/assets `v0.0.12` without modifying `v0.0.11`.

## 2026-08-24 - 0.0.12 guarded local installation for human testing

Status: INSTALLED; IDENTITY/OTHER-MOD/SETTINGS GUARDS PASS; HUMAN CAMPAIGN TEST NEXT

- Installation was explicitly authorized from clean branch `codex/kbp-hud-lifecycle-hotfix-0.0.12` at HEAD `2cb7edd8760cadbd80635d5a3280449ae4ea6528`. Kingmaker process count and deployment-lock state were both zero/false.
- `Test-InstallWhatIf.ps1` passed package 4/4 and install purity 5/5. `Install-Local.ps1 -ReleaseManifestPath .\artifacts\release\0.0.12\release-manifest.json -InstallId hud-lifecycle-0.0.12-human-test-install-20260824 -ExpectedPriorVersion 0.0.11 -Confirm:$false` then replaced only the exact validated 0.0.11 planner.
- Installed identity is version 0.0.12, DLL SHA-256 `6db3693e0ba38b3672bd0eac36b06df6e5965de29a3e78f9b97513c6accfe9e1`, MVID `920b3246-e7f7-4818-92f4-e54294ef2db0`, from package `eabb4785be75129cbc6cffcab030afc9e4afac32957fb7b82af2c16b0e0ac72a` and artifact source `083dfbfcf651d44bb01b302ccbbabac823e236e9`.
- Evidence: `C:\Dev\KingmakerBuffPlannerLab\runtime-evidence\install-hud-lifecycle-0.0.12-human-test-install-20260824\install-result.json`, SHA-256 `e1b42a8287718a2ee8aba625e6155cf9ba404e56efcf109bb16abf4798595f84`. Result is `Installed`; `otherModsVerified=true`; `settingsPreserved=true`; failure is null. The exact prior planner is preserved under the transaction-owned backup path.
- Post-install audit: installed Info/DLL/MVID are exact; repository worktree is clean; Kingmaker process count is zero; deployment lock is absent. No merge, tag, or release publication occurred.
- Remaining uncertainty is the intended human campaign verdict: load an existing campaign, wait beyond the former expiry window, exercise all four controls/hotkey/transition, and report the `[KBP-BOOT]` lifecycle evidence. Exact next action is the 0.0.12 checklist at the top of `docs/MANUAL-ACCEPTANCE.md`.

## 2026-08-24 - 0.0.12 HUD lifecycle hotfix engineering handoff

Status: SOURCE/DETERMINISTIC/PERFORMANCE/NATIVE/OPTIONAL PASS; CAMPAIGN HUD ROWS BLOCKED BY ABSENT AUTHORIZED SAVE PAIR; LOCAL-ONLY

- Branch `codex/kbp-hud-lifecycle-hotfix-0.0.12` started clean from fetched `origin/main` commit `4a83aec19e0f6098e23b2965b3992c328136c576`, version 0.0.11. Implementation/test commit is `376e4a153753ae45fd2daad447790b4bd2c31590`; exact qualified artifact source is `083dfbfcf651d44bb01b302ccbbabac823e236e9`, version 0.0.12.
- Root cause confirmed: the 0.0.11 gate consumed its one install request before an ambiguous Boolean result could report retryable inner readiness or provisional-candidate state. A later 120-frame candidate expiry was private to the controller, so an unchanged outer HUD never re-armed. Installed liveness checked only the owned root reference. The available 0.0.11 log additionally proves candidate construction could occur after unload cancellation against a transient HUD.
- Repair: typed attempt/candidate/lifecycle outcomes; one retry per 30 active-HUD frames; no retry while HUD absent, candidate live, or installation stable; unload/disable suspension; expiry/staleness feedback; complete held-reference hosting-chain validation; owned-only disposal; scoped `hudHost.GetComponentInChildren<IngameMenuController>(true)` discovery. Placement, alignment, glyph, and raycast validation remain.
- Exact `Test-SourceOnly.ps1`: source 34/34, protocol 91/91, filesystem 8/8, package 4/4, deployment WhatIf 5/5, aggregate 1/1. Exact `Build-Release.ps1`: 3/3, deterministic 2/2. Installer WhatIf passes 5/5 against installed 0.0.11; guarded-push WhatIf passes 6/6.
- Artifact ZIP/DLL/MVID: `eabb4785be75129cbc6cffcab030afc9e4afac32957fb7b82af2c16b0e0ac72a` / `6db3693e0ba38b3672bd0eac36b06df6e5965de29a3e78f9b97513c6accfe9e1` / `920b3246-e7f7-4818-92f4-e54294ef2db0`.
- `hud-lifecycle-0.0.12-performance-1` passes 9/9 at 50.493/88.780/90.896 FPS; all 18 moving samples are 90.710-90.896 FPS; global HUD searches and absent-HUD install dispatches are zero; steady `UiRoot.Tick` cost is 2.715 microseconds/frame; restoration is exact. Repeat `performance-2` is retained as 8/9 because only the first non-moving startup bucket was 49.810 FPS; all moving samples were at least 88.940 FPS, searches stayed zero, restoration passed, and no threshold changed.
- `hud-lifecycle-0.0.12-native-1` passes 12/12; `hud-lifecycle-0.0.12-cotw-1` passes 26/26 with 2,096 optional inclusions and zero unsupported/overlap; both restore exactly. `ui-contract-1` honestly fails its main-menu campaign-UI precondition after 600 frames and restores.
- Save audit is exactly `Disposable save ambiguity: baseline=0; working=0.` No unrelated automation/personal save was used. Existing/new campaign load, row survival, clicks, setup/hotkey, transition, cutscene, world-map, native-control isolation, and final `Installed` log evidence remain blocked. Human steps are in `docs/MANUAL-ACCEPTANCE.md`.
- Exact next action: commit this evidence record, rerun the source-only gate, guarded-push the dedicated branch, and hand off the blocked campaign checklist. Do not merge, install, tag, or publish.

## 2026-08-23 - 0.0.11 crash investigation, merge, install, and publication

Status: COMPLETE; HUMAN PERFORMANCE PASS; TEST CRASH FIXED; PUBLISHED

- Crash investigation started on `codex/kbp-performance-regression-0.0.11` at clean HEAD `df003955ce7ed659bd77950be37ed4814ae42ea2`. The installed candidate was version 0.0.11, DLL `1bde124702d013c7f66b159963c01a23eef691104ffa5523f9e944498238c4e7`, MVID `cab52ff1-e758-4f8f-ba92-5ad3cd4eb867`.
- The exact pre-fix test executable (`958bd34c276609d9735377471700d3ee3da68c389e4b7fef312049514b2830f6`) reproduced exit `-532462766` / `0xe0434352`. `Program.Main` created disposable fixtures under the guarded production `RuntimeTestProtocol.EvidenceRoot` before entering any exception boundary; restricted execution raised an unhandled `UnauthorizedAccessException` in `Directory.CreateDirectory` at line 32. System `Application Popup` Event 26 records 388107, 388115, 388134, 388139, and 388141 carry the observed popup. No paired `.NET Runtime`, `Application Error`, or Windows Error Reporting Application-log record exists, so no additional faulting module or managed stack was available there.
- The same binary passed 78/78 when granted intended external-evidence access, proving a permission-dependent setup defect rather than stale bytes. The only two lab copies were the current `artifacts/tests` and identical `obj/Release` output; no orphan test process, asynchronous worker, child process, finalizer, or PASS-before-teardown path was found.
- Commit `f6bbe648e0311e8b0022ec9810b533fc66cc6502` gives tests a unique temp boundary, retains a separate regression proving the production evidence root is rejected, disposes the assembly resolver and fixture tree before PASS, and converts top-level infrastructure faults to stderr plus exit 2. It does not suppress dialogs or force success.
- Current remote `main` was integrated by merge commit `3661f5c31a1060bca67758c2369b2ef361a339c9`. Final publisher gates passed source 32/32, protocol 86/86, runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5, source aggregate 1/1, and two deterministic release builds. The final direct repository invocation passed 86/86 with empty stderr, exit 0, no new crash event, and no remaining process.
- Human testing confirmed the approximately 16 FPS regression is gone. Exact published-asset probe `perf-0.0.11-published-final-1` recorded 18 moving-camera samples at 90.693-90.914 FPS with zero global HUD searches. Its only rejected assertion was the unrelated first launch bucket at 49.600 FPS after one 194.286 ms initialization update; average was 88.730 FPS and restoration was exact.
- Published tag/release commit is `3661f5c31a1060bca67758c2369b2ef361a339c9`; release URL is `https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.0.11`. Published ZIP `89cbebd2a1eb594d2307c4388c19588e1d4ea9c845284d36081c3e72d492795c`, DLL `95f484907f9a1008798e3557e46212faa1e41406bccf9d109d78e1921e9d46c6`, MVID `bf949174-0601-4822-a121-9c9d9c14597f`. The downloaded asset and `SHA256SUMS.txt` agree, and guarded install `published-0.0.11-final-install-20260823` preserved settings and every other mod. Existing release 0.0.10 remains present and unchanged.

## 2026-08-23 - 0.0.11 performance-repair engineering handoff

Status: ROOT CAUSE PROVEN; FIXED OPENING-CAMERA/SOURCE/NATIVE/OPTIONAL PASS; CAMPAIGN SAVE-BACKED ROWS BLOCKED

- Branch `codex/kbp-performance-regression-0.0.11` started clean from `main` commit `c06793d2238577093b96a2dc3172839070e7d69a`. Diagnostic commits are `e077082643af63aa4ed29503eda7ae44604ae4c8` and `f45d04f341007d988f64de8d8a809fd53144ebbc`; production fix commit is `f23a07b7560b2aa4cd7b3d1635436c3abffd575a`.
- Exact-build bisection proved the absent-HUD global `Object.FindObjectOfType<IngameMenuController>()` call consumed 18,874.614 ms in 228 frame callbacks over 20.080 seconds. Suppressing only HUD discovery on the same DLL changed 11.358 average FPS to 89.234 average FPS.
- Fixed normal-path runs `perf-0.0.11-fixed-hud-on-1` and `perf-0.0.11-fixed-hud-on-2` averaged 89.236 and 88.671 FPS with zero global HUD searches and verified exact restoration. The source-only suite passes 32/32 source, 78/78 protocol, 8/8 filesystem, 4/4 package, and 5/5 deployment WhatIf checks.
- Save-backed preflight found current third-party fixture drift. BagOfTricks, CallOfTheWild, and CheatMenu retain their exact recorded DLL and Info hashes and file counts; only their full-directory configuration/cache identities changed. CraftMagicItems is no longer installed or present in the lab, so it was removed from the current `human-reproduction` staging profile rather than recreated or written to the live Mods tree.
- The save resolver contained the obsolete absolute user path `C:\Users\Howie`; it now derives the standard Kingmaker save root from the current `USERPROFILE`. The current account contains no save whose header is `KBP_AUTOMATION_BASELINE` or `KBP_AUTOMATION_WORKING`; unrelated automation and ordinary saves remain protected and ineligible.
- The separate Call of the Wild profile referenced a removed lab fixture. It is rebound to the exact current live directory identity already verified above; the primary DLL/Info hashes are unchanged, and the profile remains full-manifest fail-closed.
- Later exact opening run `perf-0.0.11-exact-hud-on-1` passed 1,786 frames over 20.014 seconds, 18 moving samples, 59.559/89.237/90.991 minimum/average/maximum FPS, zero searches, and exact restoration. Native `perf-fix-0.0.11-exact-native-1` passed 12/12; Call of the Wild `perf-fix-0.0.11-exact-cotw-2` passed 26/26; both restored exactly.
- Clean artifact source `d3af9be4e62ab8aa796e29343ab30b75e918fb8c`: package `eac7dd50afdb8b68f9d3a6577eb7fff9863883b966df8404fed67d623d407d34`; DLL `1bde124702d013c7f66b159963c01a23eef691104ffa5523f9e944498238c4e7`; MVID `cab52ff1-e758-4f8f-ba92-5ad3cd4eb867`; deterministic builds 2/2. Exact artifact run `perf-0.0.11-final-release-2` passed 9/9 at 56.687/89.061/90.873 FPS with zero searches and exact restoration. Its predecessor is retained as a first-bucket loading threshold failure; every moving bucket remained approximately 90 FPS.
- Exact next action: supply/import a distinct authorized KBP baseline/working save pair, then run guarded Animated and Instant campaign workflows plus ordinary-area, cutscene, and world-map performance. Until then these rows are blocked and must not be inferred from the opening-camera result. Do not install or publish without separate authorization.

## 2026-08-12 — 0.0.9 source consolidation and UI polish installed

Status: AUTOMATION PASS; GUARDED-INSTALLED; HUMAN VISUAL VERDICT REQUIRED; LOCAL-ONLY

- Final release source `f026a4a9974af8e4191ff7fb104e472f11c2016f`; deterministic package `471e86e0043b47bc899322b640fb448105bfc1689f796b56611ed5d980d4bbe8`; DLL `d66edcacedcfe9d862e5cd433e2e58166abbc5a5a5404b9b7c5d6fd39ae898a1`; MVID `174e2e17-9006-4667-b06d-85d372a2bb77`.
- Exact-source physical runs passed Animated 74/74, Instant 74/74, native 12/12, and Call of the Wild 26/26. All guarded transactions restored exactly.
- Live campaign evidence consolidated 11 provider-backed abilities into 10 cards, including one Bless card backed by two abilities/providers and implicit automatic selection. Deterministic tests cover alternate-provider execution, shared-resource accounting, assignment migration/round trip, and non-merging of mechanically distinct same-name actions.
- Direct targets render with the strong full green `SELECTED` state. Party/area recipients produce a distinct lighter `COVERED` token in deterministic coverage. The single-target fixture cannot physically show multiple portraits, so indirect appearance remains on the human checklist.
- Deterministic gates pass source 30/30, behavior 72/72, filesystem 8/8, package 4/4, deployment WhatIf 5/5, and release reproducibility 2/2. Guarded install `ui-polish-0.0.9-final-install` preserved settings and verified every other mod unchanged.
- Human acceptance remains authoritative for HUD native feel, grid balance, highlight appearance, and multi-member indirect coverage. No merge, push, or publication occurred.

## 2026-08-12 — 0.0.8 qualified, packaged, and guarded-installed

Status: AUTOMATION PASS; HUMAN VISUAL VERDICT REQUIRED; LOCAL-ONLY

- Final release source `6e5d02b21e587db84f2c7e7d2a34a63bace3e942`; deterministic package `22ce0c0e44c6f6b1f895199e58fe1afe5f639e6b38443e062fd6f4204ec8dbb2`; DLL `593db3bb0ce76316840f94e52d4698c7cd2353bc2aa31610608368478bcdda4b`; MVID `a8265c4e-e37d-4f54-a3e4-ee6578fdefa6`.
- Exact final physical runs `ui-grid-0.0.8-final-animated` and `ui-grid-0.0.8-final-instant` passed 72/72 each, confirmed Bless, exercised every catalog category and routine-local Selected only, sampled dark/gold HUD pixels, captured five screenshots, and restored exactly.
- `ui-grid-0.0.8-final-native` passed 12/12. `ui-grid-0.0.8-final-cotw` passed 26/26 with 9,064 abilities, 5,907 candidates, 2,096 optional inclusions, zero unsupported, and zero planner Harmony overlap. Both restored.
- Deterministic release build passed 2/2 and package validation 4/4. Guarded install `ui-grid-0.0.8-final-install` preserved settings and verified every non-planner mod unchanged.
- Final screenshot review invalidated one earlier candidate because Selected only's checkmark stayed visually stale after runtime control dispatch. Commit `6e5d02b` refreshes the complete selected-control state; its screenshots were re-inspected before final packaging.
- Human acceptance remains authoritative for native feel, contrast, clipping, density, and workflow clarity. No merge, push, or publication occurred.

## 2026-08-12 — four-column UI rebuild implementation and candidate qualification

Status: RELEASE-SOURCE PREPARATION; HUMAN VISUAL VERDICT REMAINS REQUIRED

- Replaced the old full-screen presentation with the routine tabs, allowed catalog controls, pooled four-column cards, direct portrait targeting, compact selected details, one Settings surface, and one Apply action. Obsolete controls/listeners and the alternate layout are absent.
- Added schema 3 hidden/F10 migration, exact `KeyboardAccess.Binding.InputMatched()` B-key isolation, configurable Ctrl+Shift+B/P, and restored dark tile/antique-gold HUD treatment without changing row geometry/listeners/lifecycle.
- Frozen discovery/provider/planning/resource/execution/profile-identity systems remain green. Current deterministic counts are source 30/30, behavior 67/67, runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5.
- Candidate physical runs confirmed Animated and Instant Bless, actual icons, 32-card pool, 21 lifecycle cycles, hotkey, modal/HUD/world isolation, and exact restoration. Native is 12/12. Call of the Wild is 26/26 with 9,064 abilities, 5,907 candidates, 2,096 optional inclusions, zero unsupported, and zero planner Harmony overlap.
- Strengthened physical evidence dispatches all category buttons (11/2/9/0) and routine-local Selected only (Long/Important/Long 1/0/1), and samples all four sprite textures as 8-bit antique gold `0.961,0.820,0.420,1.000` on dark tiles `0.055,0.043,0.030,0.970`.
- BubbleBuffs `f4871f763a23251284422ef0945a85e9f3fb788e` supplied information-design reference only; no source or asset entered the product.

## 2026-08-12 — four-column UI rebuild intake

Status: IN PROGRESS; FULL PRESENTATION REPLACEMENT EXPLICITLY AUTHORIZED

- Created `codex/ui-grid-rebuild` from exact HEAD `c2bc534827997fb75c1839a5cee5d1342a860369`. Starting source version is 0.0.7; qualified release source is `2f125f9f1024692d83a1b2570209d1858d62eff1`.
- Preserved package `9feed6dffa668812ed826c75b743d72892e6e8371b0f81585fb557aea8fcf453`, DLL `bf8c72874377d56f91bcdb6daedaa8b28b340a948aee06583a32954d61b38927`, and MVID `966b7d8f-bd5f-46b9-beda-62774f82ccac` under `artifacts/release-candidate-backups/ui-grid-rebuild-start-0.0.7-c2bc534`. Installed identity matches exactly.
- Verified zero Kingmaker/UMM processes, no deployment lock, and no unresolved runtime transaction. The unchanged baseline passes source 30/30, protocol 63/63, runtime harness 8/8, package 4/4, deployment WhatIf 5/5, and aggregate 1/1.
- Inspected all four human-reference screenshots. Accepted direction: parchment/burgundy/gold planner; rejected narrow catalog/technical-detail layout and bright parchment HUD tiles; preferred HUD is dark/brown with antique-gold glyphs.
- Studied BubbleBuffs at `f4871f763a23251284422ef0945a85e9f3fb788e`, including grid construction/cache, icon binding, portrait receiver state, group summaries, search, persistence, and HUD actions. Only information design is adapted; no source or asset is copied.
- Wrote the explicit delete/retain map and component architecture in `planning/FOUR-COLUMN-UI-REBUILD-ARCHITECTURE.md`. Frozen discovery, planning, profile identity, automatic providers, execution, confirmation, HUD input/lifecycle, modal lease, compatibility, and guarded runtime systems remain outside the replacement boundary.

## 2026-08-12 — 0.0.7 presentation qualification

Status: AUTOMATION PASS; GUARDED-INSTALLED; HUMAN VISUAL VERDICT REQUIRED

- Final release source `2f125f9f1024692d83a1b2570209d1858d62eff1`; deterministic package `9feed6dffa668812ed826c75b743d72892e6e8371b0f81585fb557aea8fcf453`; DLL `bf8c72874377d56f91bcdb6daedaa8b28b340a948aee06583a32954d61b38927`; MVID `966b7d8f-bd5f-46b9-beda-62774f82ccac`.
- Exact-release physical runs `ui-polish-0.0.7-release-animated` and `ui-polish-0.0.7-release-instant` passed 71/71 each. Animated recorded queued/started/confirmed/spent 1/1/1/1; Instant recorded submitted/confirmed/spent 1/1/1. Exact-release native and Call of the Wild passed 12/12 and 26/26.
- Guarded install `ui-polish-0.0.7-install` is `Installed`; settings preserved, all other mods verified unchanged, installed DLL exact, no process or deployment lock remains.

- Created `codex/ui-parchment-bubblebuffs` from successful MVP branch HEAD `21c4dd702868e5cfc89963ba50bb64420f18915d`; preserved qualified 0.0.6 source/package/DLL/MVID and package contents before editing.
- Studied BubbleBuffs at `f4871f763a23251284422ef0945a85e9f3fb788e` and adapted information hierarchy only. No Wrath path, shader, icon, texture, binary, or source excerpt entered production/package.
- Completed and separately regressed theme, icon-card, portrait-target, and simplified-disclosure phases. Final protocol counts are source 30/30, behavior 63/63, runtime filesystem 8/8, deployment WhatIf 5/5, package 4/4.
- The initial screenshot correctly invalidated stretched native decorative sprites. The fallback-policy correction uses centralized parchment surfaces/borders while retaining safe exact native background, button, portrait, toggle, and Arial candidates.
- Versioned fresh-process physical runs `ui-polish-0.0.7-animated-1` and `ui-polish-0.0.7-instant-1` passed 71/71 each, confirmed Bless 1/1/1, captured five hashed views each, preserved HUD/input/modal/profile contracts, and restored Mods exactly.
- Native `ui-polish-0.0.7-native-final` passed 12/12; Call of the Wild `ui-polish-0.0.7-cotw-final` passed 26/26. Immutable baseline remains `afca8ac5e42219bc50f428eb334a657cbcc2e31e8f2eb39c6ab53691cbb076d3`.
- A launcher timeout interrupted one transaction during `Preparing`. Exact manifest equality proved no activation occurred; guarded recovery now recognizes only that exact pre-activation no-op state and is covered by runtime filesystem test 8/8.

## 2026-08-12 — 0.0.6 live row recovery qualified, packaged, and installed

Status: COMPLETE; HUMAN HANDOFF READY; LOCAL-ONLY

- Qualified release source is `e656812572adea8bc312419372b61ee8c4834e5a`; deterministic package `ce7492b262f01a9afb5a7666fe7e4bda9be1821395eb00244f5898b6882208e9`; DLL `6144256c6a0623e908c3d9e821a1b87ee5800195759fbfabb1e587eaf9be1d9b`; MVID `bff11809-aa53-42c2-8ab7-ef3564450e61`; CLR 0.0.6.0.
- Final fresh-process campaigns `row-render-0.0.6-production-3` and `row-render-0.0.6-production-4` passed 71/71 each against that exact package. Both captured canary-free screenshot SHA-256 `cb2343683ebc4d3dfbb066de4b030c1745c518063354a6357a331a6d53d75c19`, with ten readable rows, selected Bless details, first-five rectangles, and independent pixel contrast.
- Exact Bless material data is `require=False,item=none,count=1,hasEnough=False,consumableRequired=False`. Both runs confirmed planned/submitted/started/effect/spent `1/1/1/1/1`; the expected Bless fact appeared and the spent prepared pool then became unavailable normally.
- Accepted mechanics remained intact: four HUD controls, physical F10, five-second stable tooltip, zero player/movement/ability/selection/target/native click leakage, unchanged selection/camera, 21 reopen cycles, balanced input/mode/pause restoration, persistence, and 11-source/11-provider discovery.
- Exact-release native `row-render-0.0.6-native-final` passed 12/12. Call of the Wild `row-render-0.0.6-cotw-final` passed 26/26 with 2,096 optional inclusions, zero unsupported, and zero planner Harmony overlap. All four final transactions restored exactly; baseline remained `afca8ac5...`.
- Local gates are source 30/30, behavior 62/62, harness 7/7, deployment WhatIf 5/5, package 4/4, deterministic build 2/2. Guarded install `row-render-0.0.6-install` is `Installed`, settings preserved, every non-planner mod verified unchanged, lock absent, processes zero.
- No merge, push, or public release occurred. Exact next action is the short 0.0.6 human checklist in `docs/MANUAL-ACCEPTANCE.md`.

## 2026-08-12 — production run 2 exposes duplicated aggregate gate

Status: ALL 71 ASSERTIONS PASS; OVERALL FAIL FROM STALE DUPLICATED CONDITION; RESTORED

- Run `row-render-0.0.6-production-2` used source `877c618`, package `674733b8...`, and DLL `642d4df9...`. All 71 structured assertions are PASS and screenshot SHA-256 is `cb2343683ebc4d3dfbb066de4b030c1745c518063354a6357a331a6d53d75c19`; the transaction restored exactly.
- A second legacy aggregate condition, separate from the named assertion corrected after run 1, still changed overall status to FAIL when post-cast Bless became resource-exhausted. It is now tied to the pre-cast initial catalog, exact material contract, five-row diagnostics, selected details, absent canary, and screenshot hash.
- This run is strong supporting evidence but is not counted as either required final PASS run because its overall status is FAIL.
- Exact next action: commit the duplicate-gate repair, rebuild, and obtain two overall PASS fresh-process runs.

## 2026-08-12 — first canary-free screenshot and Bless contract result

Status: PRODUCTION PIXELS PASS; RUN FAIL ONLY ON STALE POST-CAST BLESS-VISIBILITY ASSERTION

- Clean source `3a4b503` built package `9591b25c...` and DLL `78263b64...`. Guarded fresh-process run `row-render-0.0.6-production-1` restored exactly and committed a 1280x720 canary-free screenshot SHA-256 `d3f271a09152663e1db0bd650706e903c9fd69b2a297433d4b7d819dc78712e2`.
- The screenshot visibly shows ten named production rows and selected Bless details. Independent screenshot analysis passed all five rows (distinct ARGB 190–360; luminance range 157–184) and the Bless details title (53 colors; luminance range 125). `live-row-pixel-evidence.json` records the exact rectangles and hash.
- Exact live native Bless contract: `require=False,item=none,count=1,hasEnough=False,consumableRequired=False`. This proves standalone `HasEnoughMaterialComponent=False` was not a valid refusal. The corrected adapter submitted and started Bless, spent exactly one slot, and confirmed the expected effect: planned 1, submitted 1, started 1, confirmed 1, spent 1, failed 0.
- The run's only failed assertion inspected the post-cast filtered catalog and still required the now-exhausted prepared Bless row to remain visible. Final state correctly reported `resource pool exhausted`; nine other rows remained visible. The assertion now separates pre-cast screenshot/Bless proof from valid post-cast availability.
- Exact next action: commit the assertion correction, rebuild the exact package, then obtain two fresh-process PASS runs.

## 2026-08-12 — repaired canary proves viewport stencil root cause

Status: CANARY PASS; PRODUCTION QUALIFICATION IN PROGRESS

- Guarded run `row-render-0.0.6-canary-fixed-1` used exact source `ac5c384af29e4540c2e5eb07a13b54d37add37b2`, package `01bb64eb...`, and DLL `d019235f...`; it passed 69/69 and restored exactly.
- Screenshot `planner-render-canary.png` SHA-256 `71a6bbf6ddafd3c5eb25903c223d4052e9a8b63bb5e0e07651c5d18bf12496dd` visibly shows the magenta same-Content canary, production Bless/Channel/Guidance rows, and selected Bless details. This is the positive half of the A/B test against the pixel-empty `4b3f7e05...` screenshot.
- Root cause is confirmed: opaque hidden Mask source writes stencil; alpha `0.001` source did not. The production row renderer is already the mission fallback shape (fresh Unity Button/Image/Text/LayoutElement, Arial, explicit colors, default shader), so it is retained.
- Canary construction is removed. Production scroll layout now enforces explicit child heights. The summary reports matched and bound rows instead of calling internal view models “shown.” Final runtime evidence carries five names/rectangles, selection/title, renderer/font/material/alpha state, screenshot hash, and independently measured row/details pixel contrast.
- The Bless refusal was independently audited: execution incorrectly evaluated `HasEnoughMaterialComponent` even when Kingmaker reported no material requirement. The generic adapter now short-circuits on `RequireMaterialComponent`, matching exact native/Call of the Wild call sites; a deterministic callback test proves a non-required check is not evaluated. The next live run records exact native Bless fields and requires a confirmed effect or an exact different failure.
- Local gates at this checkpoint: source 30/30, behavior 62/62, runtime filesystem 7/7, package 4/4, deployment WhatIf 5/5, source suite 1/1; production assembly compiles cleanly.
- Exact next action: commit, clean-build the package, and run the first canary-free physical campaign screenshot qualification.

## 2026-08-12 — live row-rendering human rejection and independent intake

Status: 0.0.5 PARTIAL HUMAN PASS; ACTUAL ROW/DETAIL PIXELS FAIL; RECOVERY IN PROGRESS

- Starting branch/HEAD/version: `codex/kingmaker-buff-planner` / `94cbca8810d908d320eec0a2ca89533c7d4e0e05` / 0.0.5. The only initial worktree entry was the user-supplied live-row recovery mission.
- Preserved human PASS: four HUD icons, stable tooltips, HUD pointer isolation, F10, opaque modal, and close/input/HUD restoration. Native/Call of the Wild discovery and persistence remain frozen.
- Human screenshots `c47c383...` and `e01d40ee...` visibly show the catalog summary `10 of 11 shown` while both scrollable content panes contain no row or details pixels.
- The prior 10 instantiated/active, five viewport-overlapping, details-bound, and `rowVisible=True` evidence is reclassified as internal object/geometry state, not rendering proof. The old runs remain valid only for mechanics they directly observed.
- Exact shared hierarchy is `ScrollRect -> Viewport(Image alpha 0.001 + Mask) -> Content(VerticalLayoutGroup)` for both blank panes. The earliest unproven stage is CanvasRenderer/material/stencil/clip/pixel output beneath those masks. Theme text outside the masks renders.
- Installed identity remains exact: package `3eba3158...`; DLL `69992840...`; MVID `d2fed415-bfa2-47a7-90ba-f50fa8d1c7de`. No process, lock, or unrestored transaction exists.
- Rejected theories: missing discovery, default filters, or a hardcoded Bless gap. The live header proves the catalog exists and both blank panes share a later rendering boundary.
- Exact next action: add the temporary mission-defined canary under the live source Content, emit full CanvasRenderer/font/material/mask/canvas diagnostics, and capture a real disposable-campaign screenshot before changing production rows.

## 2026-08-12 — live visual canary proves shared mask failure

Status: ROOT CAUSE PROVEN; MINIMAL MASK REPAIR IN PROGRESS

- Exact diagnostic source is `a5e551f4899f3680fc9aa5fbd59283704a8ef121`; package `ad8b26bcc6b7622a1e5002f102e2d33b8d1bc98db5ebecb1a44911a841e64007`; DLL `a3bc89b6be2cdfb7256dd0c9aadddddf6df154865a340606f62fa8561a1e2b5f`.
- First launch `row-render-0.0.6-canary-1` hit the managed staging boundary after parking Mods. The exact owned backup/token was audited; guarded restore returned `verified=True`. Run 2 exposed only the obsolete Unity screenshot shim and restored exactly. Neither is visual evidence.
- Guarded run `row-render-0.0.6-canary-3` passed and restored exactly. Its 1280x720 screenshot SHA-256 `4b3f7e05...` visibly shows neither the opaque magenta same-Content canary nor production rows/details.
- Renderer evidence is exact: canary and rows are on the active overlay canvas, alpha 1, non-culled, default UI shader, valid Arial font/text, correct sibling depth and viewport geometry. Their materials require stencil equality. The Mask source material has `AlphaClip=True`, while the viewport Image is only alpha `0.001`, so it fails to write a reliable stencil and all children are rejected.
- Rejected theory: the production row prefab/binding is the earliest defect. The plain canary failed identically before any production-row specialization mattered.
- Exact next action: keep the mask graphic visually hidden but opaque for stencil generation, rerun the same live screenshot, then remove the diagnostic canary before final package work.

## 2026-08-12 — 0.0.5 catalog/HUD/input/tooltip repair complete

- Authoritative intake was a human PARTIAL PASS: the four-button row and opaque F10 planner worked; the catalog/details were blank despite 11 sources/providers, HUD clicks reached the world, quick actions were silent, and the tooltip flickered/offscreen.
- Earliest catalog defect was after the populated 11-source model: rows were bound without reliable scroll-content geometry. Production now records every filter count, forces bounded content layout, reports row/details binding exceptions, selects a visible row, and provides explicit filtered/genuine-empty recovery. The production filter policy is covered by default, all-hiding, and reset tests.
- Tooltip flicker was caused by tooltip/feedback objects participating in the HUD horizontal layout and moving the hovered source. One cached `ignoreLayout` tooltip is non-raycastable, wrapped, inward-placed, and canvas-clamped. World/camera suppression is a narrow Harmony boundary on `PointerController.Tick` and `CameraRig.GetCameraScrollShiftByMouse`, active only over registered planner rectangles.
- Quick actions now trace receipt through confirmed result presentation, never equate queue/submission with success, and surface unexpected coroutine failures. The controlled live Bless plan was deliberately refused with exact `material-component-unavailable`; it was not called applied.
- Exact release source is `390bb8b5f514a38edf1c553962813e29a1b526fd`; 0.0.5 package `3eba3158aa92a6b66e249ec35aa297500eb4c5decdf73974c26992219922349c`; DLL `6999284085bd6898f6bd871900783f6f81343a6f801b2d2c95acd208c6513b56`; MVID `d2fed415-bfa2-47a7-90ba-f50fa8d1c7de`.
- Fresh-process physical runs `catalog-input-0.0.5-five-second-physical-1` and `catalog-input-0.0.5-five-second-physical-2` passed 69/69 each and held the physical tooltip continuously for at least five elapsed seconds. Native `catalog-input-0.0.5-five-second-native` passed 12/12; Call of the Wild `catalog-input-0.0.5-five-second-cotw` passed 26/26. Every transaction restored exactly; baseline stayed `afca8ac5...`.
- The first final transaction was denied by managed staging permissions; its owned backup was restored and verified. One later run correctly refused HUD ownership while UMM's blocker remained after synthetic Escape; it restored exactly. The first install attempt then caught stale CLR 0.0.4.0 metadata before activation and verified rollback. Assembly metadata and its validation gate were corrected, and every exact-package gate was rerun.
- Guarded install `catalog-input-0.0.5-five-second-install` is `Installed`: CLR 0.0.5.0, exact DLL/MVID, `settingsPreserved=true`, and `otherModsVerified=true`. No merge or public release occurred.

## 2026-08-12 — first 0.0.5 campaign diagnostic and exact contract correction

- `catalog-input-0.0.5-live-diag-1` failed before callback registration: exact 2.1.7b IL has `PointerController.get_InGui`, but reflection exposes no `PropertyInfo` for `InGui`. The first repair incorrectly required that metadata row.
- The timed-out harness left only its owned PID 4148 running and restoration blocked by design. After reading the exact exception, that PID alone was terminated and guarded restoration returned `verified=True`; installed 0.0.4 and every other mod were restored.
- Commit `157b1d8` resolves the exact method directly and assigns UMM callbacks before the fail-soft Harmony attempt, preserving independently armed F10 even if the scoped patch fails.
- Corrected local gates remain source `27/27`, protocol `60/60`, harness filesystem `7/7`, package `4/4`, deployment WhatIf `5/5`.

## 2026-08-12 — catalog/HUD input/tooltip R3 human rejection and read-only intake

Status: 0.0.4 PARTIAL HUMAN PASS; FOUR RELEASE BLOCKERS CONFIRMED; SOURCE REPAIR PENDING

- Starting branch/HEAD/version: `codex/kingmaker-buff-planner` / `d2aecb00e02a63b5ea33976e34ff1eefc9765a1a` / `0.0.4`; the only initial worktree entry was the user-supplied R3 mission.
- Installed DLL, UMM cache, release DLL, and manifest reconcile exactly: DLL `6f72c38ef7e445121291ff2f17f207d49210ea30a2e07fe1105595133b706f1c`; MVID `305a8a6c-2b49-4e3b-a365-286638cbfafa`; package `cb3799e799f641b1a9f7d79eb71942025b5df71a8de956e17369b24fe2f14d16`; release source `5b96f3b4e713489ce677db3ac5acb83a10f80f01`.
- Preserved human PASS: visible/acceptable four-button row, visible opaque F10 planner, and actual campaign bootstrap.
- Earliest catalog failure is after the 11-source model and bind loops, at unmeasured scroll-content/row/detail layout visibility. Neutral defaults and zero hidden IDs cannot filter the list to zero; a bind exception would have rolled the full screen back.
- Tooltip root cause: activating a 620-pixel tooltip child inside the four-button `HorizontalLayoutGroup` moves the source button, causing enter/exit oscillation; feedback has the same defect.
- Input proof defect: the gate invoked synthetic `ExecuteEvents`, while exact Kingmaker `PointerController.Tick` samples raw mouse state through `InGui`; human physical click-through supersedes the synthetic PASS.
- Quick-action defects: quick buttons are disabled until setup refresh creates a model, layout-moving feedback is unstable, and current counters do not prove ordered plan/execution stages.
- Exact Bless/profile slice retained: Long -> Bless `90e59f4a4ada87243b7b3535a06d0638`, target `8d7086b2-a4d5-43d5-aed6-51c789971b53`, expected fact `87b8c6270ea85c743afc734dfe99afee`, zero hidden sources.
- External state: no Kingmaker/UMM process, active lock, non-restored transaction, or mutation.
- Exact next action: implement reconciled catalog/layout diagnostics first, then repair explicit content sizing, cached non-layout tooltip, conditional planner pointer capture, and quick-action session/feedback stages.

## 2026-08-12 — live UI bootstrap recovery complete

Status: PASS TWICE; 0.0.4 GUARDED-INSTALLED; NO PUBLIC RELEASE

- Exact release source `5b96f3b4e713489ce677db3ac5acb83a10f80f01`; package `cb3799e799f641b1a9f7d79eb71942025b5df71a8de956e17369b24fe2f14d16`; DLL `6f72c38ef7e445121291ff2f17f207d49210ea30a2e07fe1105595133b706f1c`; MVID `305a8a6c-2b49-4e3b-a365-286638cbfafa`; deterministic 2/2, local-only.
- `bootstrap-0.0.4-human-live-6` and `bootstrap-0.0.4-human-live-7` passed 65/65 each in distinct fresh processes. Both used the exact human-reproduction mod set and normal Working save-slot load, physically dismissed UMM ShowOnStart, then physically delivered F10.
- Each proved one retained controller and HUD row, four ordered active controls/listeners, owned hitboxes above the native cluster, one F10 keydown, opaque/raycast-owning planner, 21 opens and 21 post-close destroys, balanced input leases, Default/selection restoration, zero duplicate objects, zero native activation, and zero world input.
- Immutable baseline remained `afca8ac5e42219bc50f428eb334a657cbcc2e31e8f2eb39c6ab53691cbb076d3`; every transaction restored exactly. Run result hashes are `cd1d2281...` and `4ad411a5...`.
- Exact-release native regression `bootstrap-0.0.4-release-native-regression` passed 12/12; Call of the Wild `bootstrap-0.0.4-release-cotw-regression` passed 26/26; both restored exactly.
- Install WhatIf passed without mutation. Guarded install `bootstrap-0.0.4-local-install` replaced only 0.0.3; installed identity matches release, `settingsPreserved=true`, `otherModsVerified=true`, and no process/lock remains.
- No main merge, direct push, or public release was performed.

## 2026-08-12 — exact campaign load and HUD layout diagnosis

Status: DIAGNOSTIC FAIL REPAIRED IN SOURCE; REQUALIFICATION PENDING

- End-to-end campaign diagnostic `bootstrap-0.0.4-human-live-5` reached physical UMM dismissal and physical F10. UI evidence: singleton root; four ordered HUD controls and listeners; above-native, owned hitboxes; one F10 keydown; 21 opens and 21 closes; 100% opaque/raycast coverage; balanced input lease; no duplicate object, native activation, selection/ability target, movement, ability, player, or camera input; exact Working save action once. It is not a PASS because the test captured baseline after the first planner opened and because UMM loaded exact Cheat Menu cache hash `8a7525e0...` rather than primary fixture hash `7d659eb0...`. Both evidence contracts are fixed without weakening UI assertions or fixture identity.
- Campaign diagnostic `bootstrap-0.0.4-human-live-4` converted the same button center correctly, and EventSystem then identified the real top hit as `UMM blocking UI/Image`. Installed UMM parameters prove `ShowOnStart=1` and no manager hotkey, so unattended launch kept the manager overlay open. The run restored exactly. The live protocol now emits `umm-overlay-ready.json`, physically sends Escape to the foreground process, waits for KBP ownership, and then separately sends physical F10; it never edits UMM configuration.
- Campaign diagnostic `bootstrap-0.0.4-human-live-3` proved the row now clears the above-cluster predicate, then failed at `button-raycast-empty` because world center `(-845.1,-505.2)` was passed directly as a screen pointer position. The runtime host committed exactly one failure result and the transaction restored. HUD validation and runtime dispatch now convert through `GraphicRaycaster.eventCamera`; output log is `runtime-evidence/bootstrap-0.0.4-human-live-3/output_log.txt`, SHA-256 `0a1c31985ba1d27012778537895021b09df4c34aa4c720bcbdee54dfaf1d713a`.
- Safety recovery: a pre-launch attempt for `bootstrap-0.0.4-human-live-2` moved original Mods to its owned backup but could not activate staging. Automatic restoration then treated a bound null PID as a running game. Audit proved no process, absent live destination, exact owned backup, and matching transaction lock/token. The project-owned restore was invoked without the null parameter and verified the complete original manifest; status is `Restored`, with no lock or staging residue. The harness now filters null/nonpositive IDs and has a regression test.
- Three initial save attempts (`bootstrap-0.0.4-native-live-1`, `bootstrap-0.0.4-cotw-live-1`, and `bootstrap-0.0.4-cotw-live-normalized-1`) failed in `Player.PostLoad`; each exact transaction restored. Archive evidence showed the human save depends on the same Bag of Tricks, Call of the Wild, Cheat Menu, and Craft Magic Items set used by the clean reproduction.
- Added and exact-hash-bound the `human-reproduction` compatibility profile. Run `bootstrap-0.0.4-human-live-1` then loaded `KBP_AUTOMATION_WORKING` through the normal save-slot action. Baseline remained SHA-256 `afca8ac5e42219bc50f428eb334a657cbcc2e31e8f2eb39c6ab53691cbb076d3`.
- Live evidence proves `Main.Load`, `OnToggle(true)`, UMM `OnUpdate`, zero required Harmony patches, independent F10 arming, retained controller construction, EventBus subscription, five lifecycle callbacks, and campaign UI readiness all occurred.
- Earliest failure moved to HUD placement: native layout participation overrode the row anchor, producing `rootBottom=-579.0969;clusterTop=-534.0093`. The row remained absent after 77 retry attempts, so the run is diagnostic FAIL.
- The guarded process was stopped by exact PID after the internal timeout; transaction status is `Restored` and `restorationVerified=true`. Evidence: `runtime-evidence/bootstrap-0.0.4-human-live-1`; output-log SHA-256 `afd2513c3667802b05ea035ded08d2cab3313bffe8fc9213d032e1745bfb11db`.
- Repair sets `ignoreLayout=true` only on the KBP HUD root and commits runtime failures once. Gates now pass source 24/24, behavior/protocol 60/60, harness 6/6, package 4/4, deployment WhatIf 5/5, and build 1/1.
- Exact next action: commit, clean-build, and repeat the human-reproduction live scenario from a fresh process.

## 2026-08-12 — R2 correction qualification and guarded installation

Status: 0.0.3 INSTALLED FOR AUTHORITATIVE HUMAN RETEST; campaign/save-backed mechanics remain blocked by the protected-save boundary.

- Implementation checkpoints: `79e13b5a1e75485ff1df27d55fdd278b47dd1f8d` (retained HUD, transactional modal, confirmed execution), `31c86b6417a5ab15d7bc0031c05e4a402f2a16ef` (invalidated acceptance records), and release-source commit `d5a20aa7ddbb2ec7d131a4bed44f1ca65ecaaa65` (0.0.2 replacement preflight).
- Exact 0.0.3 release: package SHA-256 `42f823d6b8454ffe4497f4f652752a07d50738d5990c5a5243d091ba92d363e0`, DLL SHA-256 `5d95368ee237e658e06b4948209f805568a417ea150eb36c3023df9b155f0950`, MVID `f3f691a4-d691-4112-90a4-7beb9f06aad2`; deterministic builds 2/2 and package validation 4/4.
- Source gates: source validation 21/21, behavior/protocol 57/57, runtime-harness filesystem 6/6, deployment WhatIf 5/5, installer WhatIf 5/5, warning-free exact-reference Release build, and `git diff --check` PASS.
- Exact-release native runs `r2-0.0.3-release-native-1/2` passed 12/12 each with identical catalog `50d091a3f17499885b483723ca69acb357e8ae153b301ccb672aa1425e5d4f2d` and Harmony `b5605e22bde458a238d63c6ffe33a99eb712bd22bf3cbc74c42d443ad479efb4` hashes. Exact Call of the Wild runs `r2-0.0.3-release-cotw-1/2` passed 26/26 each with identical catalog `cdc8d34c8f90f746f18dc278dcadf1580ed3d66700b71d54258ab26a6d80d3e2` and Harmony `a883dd60218a1f9e989a4e6b03d99318242d401d33f914cd6c068f767b308427` hashes. Every transaction restored exactly.
- Campaign-only UI run `r2-0.0.3-release-ui-boundary` loaded the exact 0.0.3 identity and returned structured `BLOCKED` at `campaign-ui-unavailable` (4/5 precondition assertions), then restored exactly. It did not certify HUD geometry, modal visibility, click ownership, Long, or Bless from the main menu.
- Guarded install `r2-0.0.3-local-install` replaced only validated 0.0.2 with 0.0.3. Installed Info/assembly versions are `0.0.3`/`0.0.3.0`; installed DLL/MVID match the release; `otherModsVerified=true`, `settingsPreserved=true`, lock absent, game/UMM closed. Evidence: `C:\Dev\KingmakerBuffPlannerLab\runtime-evidence\install-r2-0.0.3-local-install\install-result.json`.
- The external profile remained byte-identical at SHA-256 `3723e3181c56bff6427a15b2ba85ffd76fd40e98f3f482253b15910f038d6b48`. It still contains Long → Bless (`90e59f4a4ada87243b7b3535a06d0638`) targeting `8d7086b2-a4d5-43d5-aed6-51c789971b53`; no schema migration, discard, or remap occurred. No provider was persisted by 0.0.2, so the prior provider cannot be reconstructed; 0.0.3 reports the live resolved provider, resource lifecycle, expected `BlessBuff` `87b8c6270ea85c743afc734dfe99afee`, targets, and confirmed/failure outcome on retest.
- Guarded push WhatIf passed, then the project-owned helper pushed and verified feature-branch evidence checkpoint `fc94060a861db6356a5bdb8d2520f377ec52b0c5` without merging or publishing a release.
- Exact next action: hand off the installed 0.0.3 build for the mission's mandatory 11-point human campaign retest. Do not claim R2 UI or Bless PASS until that verdict exists.

## 2026-08-12 — R2 human rejection, exact intake, and confirmed causes

Status: 0.0.2 HUD/modal/execution acceptance INVALIDATED; R2 correction IN PROGRESS

- Starting branch/HEAD/version: `codex/kingmaker-buff-planner` / `a1e30a8d9e55eef3aac959e66039fe6ab0d578f3` / source and installed `0.0.2`. The only starting worktree entry is the user-supplied untracked `planning/HUD-MODAL-EXECUTION-R2-CORRECTION-MISSION.md`.
- Installed identity is proven rather than inferred: DLL SHA-256 `c2598e0d31e464eaf8446e15280cbe13b3eeb4e56b0de92e20cc8f29fb458e84`, MVID `e43f060b-a2b7-48db-b19f-b45704ef77c4`, matching the prior 0.0.2 release identity. Kingmaker and UMM are closed. All latest runtime transactions report `Restored` with `restorationVerified=true`; no deployment lock or unresolved Git operation is present.
- R2 human screenshots SHA-256: HUD overlap `9622b0c37746af5d37ed0d0d8823f2831cca691037f878c75a4f2cae8b58d848`; tooltip/click-through `a0480a9993027256bf828ccac4c4a2c8c36b2bd2cac8709ffea3a0c9d1c03302`; invisible F10 modal `65895452c61f57b55f217063089f787501623e1d16081343ef7c2d848088493c`. The evidence proves the four planner objects occupy native turn-based/pause hit and tooltip regions, and proves `FullScreenUi` can hide the HUD without a rendered planner.
- HUD root cause: `BuffPlannerHudButtonController.CreateNativeButton` clones the complete native formation `ButtonPF` GameObject. It removes known tooltip triggers but retains unknown native child graphics/components and hit geometry, then places a four-button right-extending row from one button's anchored position. The visible icon is deliberately `raycastTarget=false`; the cloned hierarchy, not an intentionally bounded planner graphic, owns the hit surface. The row has no dedicated raycast canvas or proof that its visible center is the top EventSystem hit. Relocation alone cannot repair this structure.
- Modal root cause: `BuffPlannerScreenController.Open` calls `_state.Open()` first, which immediately acquires `BuffPlannerInputLease` and raises native `FullScreenUi`, before session refresh, `StaticCanvas` validation, view construction, layout, rendering, or visibility validation. `BuffPlannerScreenView` only records constructor-time component flags; it never forces layout, checks world corners/screen coverage, raycasts the rendered root, or revalidates after native HUD-mode transition. The state machine equates lease presence with `IsOpen`, so F10 can report open and suppress gameplay without any presentation proof.
- Execution root cause: animated execution adds `CastExecutionStatus.Fired` immediately after `AddToQueue`, before `UnitCommand` start/completion or effect observation. The UI then foregrounds `fired=` and can return `Completed` whenever no `Failed` record exists, even if `SuccessfullyObserved` is zero. This made a queued Bless command appear successful without the Bless fact.
- Exact external profile: `Mods\\KingmakerBuffPlanner\\UserSettings\\kingmaker-buff-planner-a9d1cfe775e8e5830e55ab18.json`, SHA-256 `3723e3181c56bff6427a15b2ba85ffd76fd40e98f3f482253b15910f038d6b48`, schema 2, exact campaign ID `11e251be-321b-47bd-ad3e-6d221cccd081`. The Long routine contains one preserved Bless assignment, ability/source GUID `90e59f4a4ada87243b7b3535a06d0638`, source kind `Spellbook`, target unit ID `8d7086b2-a4d5-43d5-aed6-51c789971b53`, and no provider preference/ban/priority/cap. Its prior backup has the same Bless assignment but no wanted target; 0.0.2 updated the target without schema migration. No assignment was dropped or remapped.
- Exact Bless structural expectation: native Bless ability `90e59f4a4ada87243b7b3535a06d0638` expects `BlessBuff` GUID `87b8c6270ea85c743afc734dfe99afee` on every planned target. Provider identity cannot be reconstructed from the profile because provider preferences are intentionally absent and the selected automatic provider is derived from the live party snapshot; the failed build did not persist execution diagnostics. R2 must surface the resolved provider, target, reservation, command/rule, resource delta, expected effect, and confirmation/failure in durable runtime/UI diagnostics.
- Rejected theories: the overlap is not merely a bad anchored position; the modal is not acceptable because a GameObject exists; a queued/submitted cast is not applied; the schema-2 profile did not lose Bless.
- Exact next action: replace the cloned HUD hierarchy with fresh retained-mode buttons and top-hit validation, implement presentation-first modal transactions with rendered-coverage diagnostics and rollback, then replace execution accounting with confirmed terminal outcomes and regression tests.

## 2026-08-12 — Human UI rejection and repair intake

Status: prior UI gate INVALIDATED; repair investigation IN PROGRESS

- Starting branch/HEAD/version: `codex/kingmaker-buff-planner` / `ec153837401c8815b1909cb15e85ab658a1ee26a` / `0.0.1`; worktree initially contained only the user-supplied repair mission.
- Human evidence: installed overlay screenshot `6a1b6de2d98e68731ef6d695d69facb52497c77fcdfb16cefff82905e44000ba`; BubbleBuffs HUD/full-screen UX references `c3c55e9ad0b295094c78d547410e4f808baba16ea9f95e2b554261ecbbfc7ea8` / `cec431dbe2ca1809b37ce1e7d2e5dcd72bcbfe9cd8658d6a40c8d76adbadaf2a` (read-only UX references, no assets/code reusable).
- Authoritative defects: debug-style text strip, world click-through/movement, apparently silent Long, non-opaque non-service setup, and F10 overemphasis.
- Exact source cause: `BuffPlannerUiRoot` uses fixed `OnGUI` rectangles and `GUI.Window`; it creates no EventSystem raycast target and acquires no native UI mode.
- Exact assembly cause: installed `Assembly-CSharp.dll` SHA-256 `3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb`, MVID `07fa1e4d-8618-41b3-9b8d-faa17d3b26f7`; `PointerController.InGui` calls `EventSystem.current.IsPointerOverGameObject()`. Native `FullScreenTabsWindow` raises the full-screen event; `StaticCanvas` starts/stops `GameModeType.FullScreenUi`, hides/restores HUD, and native service canvas raycasts are enabled only while shown.
- Gate defect: former smoke returned a hardcoded routine count, arithmetic fit, and explicitly asserted zero blockers/subscriptions. It never dispatched pointer events or observed world command/selection/camera boundaries.
- Long defect: the quick coroutine has no HUD-visible feedback channel; zero-step execution status exists only inside the closed window, with no stage instrumentation.
- Tools: added `scripts/Inspect-KingmakerUiContracts.ps1`, a read-only exact-assembly IL contract inspector; no external dependency added.
- Runtime/save state: game closed; 0.0.1 installation unchanged; no save touched; no deployment lock.
- Rejected theory: click-through is not adequately explained or repaired as an isolated raycast omission. Native mode/controller deactivation plus a raycast/event surface and scoped restoration are both required, and silent execution needs independent instrumentation/feedback.
- Exact next action: guarded no-save hierarchy/input-contract probe, then production HUD/screen/input lease implementation and corrected deterministic/runtime gates.
- First probe attempt `20260812-ui-native-contract-probe` did not launch: `New-KbpRuntimeRequest` retained the old scenario `ValidateSet`. The transaction restored exactly. The inner allowlist was corrected before retry; this was orchestration validation, not game/runtime behavior.
- Second probe `20260812-ui-native-contract-probe-2` launched through the guarded no-save harness and restored the live `Mods` tree exactly, but the main menu never instantiated `StaticCanvas`; this rejects treating main-menu evidence as campaign HUD/service-window evidence. No save was opened or written.
- Replacement source now uses four cloned native `ButtonPF` controls anchored to exact `IngameMenuController.m_FormationButton` hierarchy, original programmatic icons, HUD-visible quick-result feedback, a fully opaque full-canvas uGUI service window, native full-screen event/mode acquisition, selection suppression, a disposable input lease, and a pointer sink consuming click/drag/scroll/cancel.
- The former false UI gate is retired. `final-no-save-core` no longer claims campaign UI coverage; `ui-root-smoke` now requires a real campaign UI and checks one setup plus three quick buttons/listeners, native anchor, opaque blocker/raycaster, native mode, exact pre/post input state, 20 open/close cycles, rebuild uniqueness, dispatched pointer events, zero player movement/ability/selection events, group-tab change, and exactly-once empty-Long feedback.
- Version advanced to 0.0.2. Source-only checkpoint: source validation 19/19, behavior/protocol 56/56, runtime harness filesystem 6/6, package allowlist 4/4, deployment WhatIf 5/5. Interim package SHA-256 `68d685f344c51319c5d8a7713c4293f8f2d293df6370f1a58eff86c233569a54`, DLL SHA-256 `93795bf2de26fc1ef34f1114f7108771b9ddfdb907688bc0ea0515b1f8b2c7d5`; these are dirty-worktree development artifacts and are not release identities.
- Added a guarded local replacement installer with exact release-manifest validation, game/UMM closure checks, global deployment lock, planner-only backup, external-profile preservation, staged hash verification, non-planner byte identity, rollback, and durable evidence. Actual installation remains pending final clean-head release qualification.
- Exact next action: commit the 0.0.2 UI/input implementation checkpoint, rebuild from exact clean HEAD, run corrected no-save/catalog regressions and the campaign UI gate as far as the authorized environment permits, then finalize docs/release/install evidence.
- Implementation checkpoint `849259e2cbd3a382dd0d7cb72f1354dd01549dd7` committed the 0.0.2 HUD/full-screen/input repair and guarded installer.
- Call of the Wild preflight then failed closed because its live directory had regenerated `loaded_blueprints.txt` and no longer matched the immutable profile. No live third-party file was changed. Checkpoint `3bd519b000f3126b19462888aefeabe29374873d` routes staging from the existing read-only lab fixture, whose whole-directory identity is `c0b163d79faf5a4220f6cadefe731d5fff8484e02ba2e7fa467243d19577b45b` (264 files, 55,258,405 bytes), while preserving exact primary DLL/info hashes.
- Final clean-head 0.0.2 local package at `3bd519b`: package `651d9ce3f92649f86d6e619e46fe3293ace1019e10e3b086c2a8c3617452b68f`, DLL `f039f436fb948c7acb203e60979dec3bb500e03e85ff8f6a73ae6753b293b850`, MVID `5f57af25-8876-400a-99b9-5971d8bfd8f4`.
- Guarded runs passed with exact restoration: native `ui-repair-0.0.2-final-native-1/2` 12/12 each; Call of the Wild `ui-repair-0.0.2-cotw-1/2` 26/26 each. Per-profile catalog and Harmony evidence repeated byte-for-byte.
- Corrected UI run `ui-repair-0.0.2-ui-main-menu-boundary` reached only the main menu, recorded `Campaign UI is required for the full-screen input-isolation scenario`, exited, and restored `Mods` exactly. This is the required rejection of the former false acceptance pattern, not a mechanics PASS.
- Exact next action: commit documentation/failure-envelope changes, rebuild final clean HEAD, repeat applicable tests, create deterministic release package, run installer WhatIf, guarded-install 0.0.2, verify installed/non-planner identities, push feature branch, and hand off human checklist.
- First final `Build-Release.ps1` attempt failed on its required second rebuild because the newly added in-process reflection-only MVID read held the first DLL open. The deterministic gate was preserved; `Build-Local.ps1` now performs MVID inspection in a short-lived child PowerShell process so the assembly lock terminates before repetition.
- The first installer WhatIf exposed inherited `$WhatIfPreference` leaking into read-only package ZIP enumeration. The installer now suppresses WhatIf only during validation/preflight and restores it immediately before its single `ShouldProcess` boundary, matching the guarded runtime deploy pattern.
- Final deterministic release commit `447bbd288c803a4aec609db84a4c6076cbfe94f3`: package SHA-256 `1f328e26fdf2524fc85e8482077e5330bc5f7a48ce0d8841bd372997685d652f`, DLL SHA-256 `c2598e0d31e464eaf8446e15280cbe13b3eeb4e56b0de92e20cc8f29fb458e84`, MVID `e43f060b-a2b7-48db-b19f-b45704ef77c4`; two builds matched and package validation passed 4/4.
- Installer WhatIf passed 5/5. Guarded install `ui-repair-0.0.2-local-install` then replaced validated 0.0.1 with exact 0.0.2, preserved `UserSettings`, verified all non-planner mods byte-identical, retained the prior planner-only backup, removed its lock/staging state, and wrote evidence at `runtime-evidence/install-ui-repair-0.0.2-local-install/install-result.json`. Post-audit: installed DLL hash exact, install status `Installed`, `otherModsVerified=true`, `settingsPreserved=true`, no Kingmaker/UMM process, no deployment lock.
- Exact next action: commit final durable handoff records, run complete source/package/install/push WhatIf gates, push the feature branch with the guarded helper, and hand off human campaign UI checklist. Do not claim human/campaign UI PASS or save-backed completion.
- The exact installed/release commit `447bbd2` was checked out temporarily without modifying history. Exact-package native runs `ui-repair-0.0.2-release-native-1/2` passed 12/12 each; exact-package Call of the Wild runs `ui-repair-0.0.2-release-cotw-1/2` passed 26/26 each. Every transaction restored the already-installed 0.0.2 tree exactly.
- Exact-package corrected UI run `ui-repair-0.0.2-release-ui-boundary` produced the intended structured `BLOCKED` / `campaign-ui-unavailable` result with five identity/precondition assertions, then restored exactly. It did not reinterpret the main menu as campaign input evidence.
- Returned to clean feature branch HEAD `acf355b4c17291b69772b9e53fd7640676aa6f61`; it had already been guarded-pushed with exact remote verification. Final records update and one final guarded push remain.

## 2026-08-11 — Phase 0 intake

Status: IN PROGRESS

- Branch: `codex/kingmaker-buff-planner`
- Intake HEAD: `c7913b1cbca699cde5b24b1bcd1d36344402bb0c`
- Remote branch and `origin/main` at intake: same SHA
- Worktree at intake: clean; no repository lock or concurrent agent found
- Mission source/copy SHA-256: `3682d33c3c37e4f8cf67983f2a147599164e7da0df5b9d884c427f9ab1c17308`
- Active version: not assigned; Phase 1 not yet scaffolded
- Last successful gate: authoritative contract and mission fully read; standalone repository identity established
- Exact local target: Kingmaker 2.1.7b, Unity 2018.4.10f1, UMM 0.28.2, Harmony12 1.2.0.1, net47/C# 7.3
- Reference validation: BubbleBuffs, BuffIt2TheLimit, PathfinderAutoBuff, and KingmakerRebalance/COTW licenses and immutable identities recorded
- Exact-assembly work: action-graph, spellbook, resource, `AbilityData`, `RuleCastSpell`, and `UnitUseAbility` contracts inspected
- Rejected theory: a transferred laptop UMM version is the desktop target; exact local UMM is 0.28.2
- Rejected theory: `RuleCastSpell` spends resources; exact IL shows native command code triggers the rule and then calls `AbilityData.Spend()` once when appropriate
- Runtime/profile state: no transaction active; runtime roots empty; no game process; live external state untouched
- Known constraint: no `KBP_` disposable save; save-backed scenarios cannot truthfully run
- Current files being changed: governance, architecture, contract inventories, matrices, journal, blockers, and resume state
- Exact next action: finish read-only harness intake, create redacted fingerprint schema/exact private fingerprint, then scaffold Phase 1

## 2026-08-11 — Phase 0 checkpoint

Status: PASS

- Branch: `codex/kingmaker-buff-planner`
- Commit: `ff54df0c06b4a366f715a4cac2654e358cc84c66` (`docs: record autonomous mission intake`)
- Work completed: first coherent intake commit; exact mission copy, environment/reference fingerprint, architecture/source matrix, discovery/resource contracts, coverage/runtime/compatibility matrices, blockers, journal, and resume records
- Validation: `git diff --cached --check` PASS (0 defects); prohibited payload review PASS (0 payloads)
- External state: none altered; no deployment/runtime transaction
- Current uncertainty: desktop UMM deviation and missing `KBP_` save remain recorded, not concealed
- Exact next action: commit the four remaining mission-required architecture/runtime documents before production scaffold

## 2026-08-11 — Phase 1 source/build/package scaffold

Status: IN PROGRESS

- Branch/HEAD: `codex/kingmaker-buff-planner` at `4ca6008d873577e8e6263b54658620b649f81cd1`
- Active version: 0.0.1
- Work completed: classic net47/C# 7.3 project, exact UMM 0.28.2 lifecycle, Info.json, atomic strict request/result skeleton, build/package/source validation, deterministic project-owned test runner
- `scripts/Test-SourceOnly.ps1`: source PASS 14/14; protocol PASS 11/11; suite PASS 1/1
- `scripts/Build.ps1 -Configuration Release`: PASS 1/1, zero warnings
- `scripts/Build-Local.ps1` repeated twice: package validation PASS 4/4 each; identical hashes
- Pre-checkpoint DLL SHA-256/MVID: `3b21bec7b283ab3f760e1c7fe81de6b9d06794696d323e35c9c2d498c4a78cee` / `e07bf29a-cd45-44bf-870c-6cfa19988822`
- Pre-checkpoint package SHA-256: `f109c51b8afcd0af931c556ad5999ea62c1b88f951178da8d563253c18de4d21`
- Failure repaired: generated build-info semicolons were split by MSBuild item syntax; encoded semicolons and line items now generate valid C#
- Failure repaired: ZIP timestamps are timezone-free DOS wall-clock values; validator now compares the deterministic wall-clock representation
- UMM dependency finding: UMM 0.28.2 references runtime-host Harmony 2.3.1/net48 internally. It is marked `ExternallyResolved` so net47 compilation uses the exact UMM public API without resolving or shipping the host’s transitive internals; no warning is suppressed
- Runtime/profile state: no transaction active; no external state altered
- Exact next action: checkpoint scaffold, rebuild from clean exact commit, then implement and source-qualify the guarded deployment/runtime transaction

## 2026-08-11 — Guarded runtime transaction and Steam safety

Status: IN PROGRESS

- Branch/HEAD: `codex/kingmaker-buff-planner` at `aa3c4c521394a94fbab54526f22c907580ade0cd`
- Active version: 0.0.1
- Clean checkpoint rebuild before harness changes: source 15/15, protocol 12/12, runtime transaction 5/5, deployment WhatIf 5/5
- Whole-`Mods` transaction: project lock/token, state, isolated staging, backup, live sentinel, mutation observation, exact manifest restore, and fail-closed recovery
- Synthetic scenarios PASS 5, FAIL 0: existing tree, absent tree, staged mutation, running-process refusal, foreign-lock refusal
- Public `Deploy-Local -WhatIf`: PASS 5 compared roots, FAIL 0; live `Mods` and all runtime roots unchanged
- Steam finding refined: startup attempted protected-save downloads, then the same session logged off and App 640820 recorded `Sync Disabled` with `offlineMode=true` after transfers; current NO-SAVE launch preflight can be proven
- Privacy decision: raw Steam/account log lines are not copied into evidence; only sanitized state and timestamps are retained
- Runtime state: no transaction active; no game launched; live `Mods` unchanged
- Exact next action: checkpoint/rebuild the guarded harness, run top-level runtime WhatIf, then request the guarded fresh-process mod-load run

## 2026-08-11 — First guarded mod-load attempt and recovery

Status: FAIL

- Source commit: `3ae93f8653afa90bb606ffccea1c24d5869ba22e`
- Active version: 0.0.1
- Package/DLL SHA-256: `8c9d041bc120ae583bf808ce96ce436df308655b6397e2abbeceb978f230547b` / `f18ce1a81fb8df7b9142bd89af9a3e521a748a7c82d9b3ade3a57a2f133cefed`
- Runtime evidence ID: `20260811T1931581708021Z-mod-load-smoke`
- UMM evidence: exact 0.28.2 manager loaded 1/1 mods; Kingmaker Buff Planner 0.0.1 and exact embedded commit loaded/enabled
- Failure: `RuntimePaths` equivalent logic interpreted a trailing UMM mod path one level too high and looked for `Mods\Kingmaker.exe`; atomic result status FAIL, stage `unhandled-exception`
- Safety behavior: game requested clean exit; orchestrator observed it during the exit race and conservatively withheld restoration
- Recovery: after proving Kingmaker absent and sentinel/token ownership exact, guarded `Restore-Local.ps1` completed; status Restored, `restorationVerified=true`, original/live manifest equality true, lock absent
- No save was selected, loaded, or written
- Regression: explicit path helper tests trailing and non-trailing paths; protocol suite now PASS 14/14; orchestrator waits up to 30 seconds for its process in `finally`
- Exact next action: checkpoint fix, rebuild exact package, repeat top-level WhatIf, then run fresh-process mod-load qualification again

## 2026-08-11 — Second mod-load attempt, validator mismatch

Status: FAIL

- Source commit: `c0423d3068506b50a255cc264e93b5e1c5e48708`
- Evidence ID: `20260811T1935262721216Z-mod-load-smoke`
- Package/DLL SHA-256: `108ae1b8c8f702729759f35c6e422a1390c576455d7ca1370199fd048aabea60` / `491447f43c748fd2e091d7dc474eebc135aa7d4d0a5c4ea1f9485eddd821e2cb`
- In-game result: PASS, 5 assertions, MVID `16d7db94-a319-4242-b036-e303d8ca9ddf`; exact game executable, UMM, Harmony, DLL, package, version, and commit hashes recorded
- Orchestration failure: expected UMM display version `0.28.2`, observed exact runtime API version `0.28.2.0`
- Restoration: PASS in `finally`, original manifest verified; no lock and no game process remain
- Staged mutation observed: true, consistent with UMM runtime cache behavior; future states retain the observed staged manifest before quarantine disposal
- Fix: validator now requires `0.28.2.0` and reports exact field mismatches
- Qualification decision: not counted as one of the required two orchestration PASS runs
- Exact next action: checkpoint validator/evidence improvement, rebuild clean package, run WhatIf and two fresh-process PASS attempts

## 2026-08-11 — Phase 1 fresh-process qualification

Status: PASS

- Source commit: `d3f4dc1fec9970b1c3c8eed5100052edd996c870`
- Active version: 0.0.1
- Package/DLL SHA-256: `885113c4f8e1bb3a271579188823ceb3704a3b1f531ddce32efe26fa5f295764` / `1470d6f3bc45d7612f7668e87ce862ff7d89aa415e5634581e8b23924a4ba235`
- MVID: `e268ff99-af2e-4def-8511-746cbd1b5106`
- Source gates: validation 15/15, protocol 14/14, transaction 5/5, deployment WhatIf 5/5, package 4/4
- Runtime PASS 1: `20260811T1938252394711Z-mod-load-smoke`, assertions 5/5, restoration exact
- Runtime PASS 2: `20260811T1939275269790Z-mod-load-smoke`, assertions 5/5, restoration exact
- Runtime platform: Kingmaker 2.1.7/2.1.7b executable identity, UMM 0.28.2.0, Harmony12 1.2.0.1
- Staged UMM cache mutation recorded on each run; original live tree restored without it
- Final external state: no Kingmaker process, no deployment lock, live/original manifest equality true, no save accessed
- Last successful gate: Phase 1 minimal loadable standalone mod complete
- Exact next action: Phase 2 normalized effect-expression domain and generic action-graph scanner with realistic pure fixtures

## 2026-08-11 — Phase 2 structural discovery and deterministic catalog

Status: PASS

- Branch/source commit: `codex/kingmaker-buff-planner` / `07dc2380abbac74228eed88ce73113aeeabe61db`
- Active version: 0.0.1
- Source gates: validation 15/15, protocol/domain 20/20, runtime transaction 5/5, deployment WhatIf 5/5, package 4/4, warning-free Release build
- Package/DLL/MVID: `b128386d8d6b6715a4d51190faf1d971304bd0fb748c7c0d4f57d6293ec9b20c` / `61b63cfa352ae9bc9e15b8aa10a08ff9f2fe2ac3ff2c5ee059f38d2f4e0df975` / `7f7ba872-03ce-4554-ae1d-3a5942e62e8d`
- Runtime PASS runs: `20260811T1958580589645Z-native-buff-catalog` and `20260811T2000040593873Z-native-buff-catalog`, each 8/8 assertions and `restorationVerified=true`
- Determinism: both native-only processes produced catalog SHA-256 `bcacbe69bc71c85c5299b8fe8254c18baa33d66e9e3ecf53f6d4aa6b37094878`
- Catalog: 1,722 abilities; 1,353 preliminary candidates; 1,095 effect-bearing graphs; 755 abilities/455 candidates with explicit unknown-action diagnostics; zero scanner exceptions
- Failure repaired: the first exporter root serialized as `{}` under the game's Json.NET defaults; explicit DTO wire contracts and root reconciliation added
- Failure repaired: a later inspection showed nested expressions serialized as `{}`; explicit expression contracts, per-row discriminator validation, and a regression test added
- Qualification boundary: Phase 2 structural catalog is PASS; no candidate is yet claimed fully supported until provider/resource/planning/execution audits complete
- External state: game absent, runtime lock absent, original whole `Mods` tree exactly restored; no save selected or accessed
- Exact next action: implement Phase 3 normalized party/provider/resource snapshot domain and pure snapshot tests, then add the guarded save-backed scenario only when a project-owned fixture exists

## 2026-08-11 — Phases 3–5 source implementation checkpoint

Status: PASS for source/pure behavior; runtime gates DEFER — EVIDENCED

- Branch/HEAD: `codex/kingmaker-buff-planner` at `40b233a52aebf1f87d9fc671ae24d9cf86f7150e`
- Active version: 0.0.1
- Provider/resource commit: `18776f1a650e311c4400c22d0f2764665cc6b046`
- Planner/effect detector commit: `5cbc9bb86fe9fcb79c16f8297c5a8754f34eda05`
- Persistence commit: `40b233a52aebf1f87d9fc671ae24d9cf86f7150e`
- Source gates: validation 15/15, protocol/domain/persistence 37/37, runtime transaction 5/5, deployment WhatIf 5/5, package validation 4/4
- Proven pure behaviors: stable variant/metamagic/provider identities; no spontaneous pool multiplication; primary/linked opposition spend; domain isolation; explicit unlimited casts; deterministic priorities/bans/caps; prepared-before-flexible tie-break; mass one-cast cost; typed AllOf/conditional-AnyOf presence; exact skip marker; material availability/count reservation
- Persistence: schema 2 external profile keyed by hash of exact `Player.GameId`; three bounded prior-valid backups; atomic fsync/replace; schema-1 migration; malformed, duplicate, unknown, and campaign-mismatch validation; no campaign save facts
- Runtime boundary: `party-provider-scan`, prepared/spontaneous plans, active-effect policy, profile reorder/reload remain deferred because the live inventory contains no authorized `KBP_` save
- External state: no game process, no runtime lock, no transaction; no live mod or save mutation
- Rejected shortcut: treating compilation/pure fixtures as save-backed party/resource/execution qualification
- Exact next action: implement Phase 6 standalone diagnostic setup UI and source-level lifecycle/controller tests, while retaining runtime UI gates as deferred until an authorized fixture exists

## 2026-08-11 — Phase 6 runtime UI and Phase 7–8 source engines

Status: Phase 6 partial PASS; executor source PASS; save-backed executor gates DEFER — EVIDENCED

- UI source commit: `4eca8b2894e9451398d2046ea8f74d70efe365f8`
- Strengthened UI runtime commit: `c65fec1c83dd9bdae3ea5dd0b445436eff933102`
- Animated executor commit: `41174bb61c72d2f6246460afaada71086ec24385`
- Instant executor commit/current HEAD: `ebca55bab80eb2dc54cb1a725fff7b853101daa1`
- Source gates: validation 15/15, protocol/domain/UI/execution 41/41, transaction 5/5, deployment WhatIf 5/5, package 4/4
- UI runtime: `20260811T2036033407315Z-ui-root-smoke`, 9/9 assertions, 2 cycles, 12 open render frames, 1 root, 2560x1440, exact restoration
- Runtime package/DLL/MVID for UI proof: `ed21469ffe335f6111a477ef3bda0d4690a82ae1bf446882662726b769f6ca9f` / `ae459a27720feec946bb29efb12b3dd742b15291f835efbf575db022785032d9` / `c488303c-b96e-4346-a3fb-31ee28ddd5cc`
- Animated engine: no global command patch; native command queued without interrupting unrelated commands; final validation, scoped polling, effects/reporting
- Instant engine: final revalidation; one `RuleCastSpell`; one `AbilityData.Spend()` iff not UMD-failed; batches default to 8; no direct buff/enchantment application
- Uncertainty retained: exact resource/effect equivalence, invalid/no-spend, material spend, sticky touch, scene transitions, and campaign UI require an authorized save fixture
- External state: restored; no game, lock, or save mutation
- Exact next action: add compatibility profile automation and Call of the Wild generic-discovery qualification, then continue native candidate classification without hiding unknowns

## 2026-08-11 — Phase 9 complete native structural audit

Status: PASS for classification/reconciliation; runtime equivalence DEFER — EVIDENCED

- Branch/runtime source: `codex/kingmaker-buff-planner` at `fba6e24`
- Source gates: validation 15/15, behavior 43/43, runtime transaction 5/5, deployment WhatIf 5/5, package 4/4
- Exact player-accessible inventory: 974 candidates from player class/race/feat roots out of 1,722 native abilities
- Reconciled disposition: automatic 396; generic reflection 1; explicit adapters 13; overrides 3; excluded 561; unsupported/unclassified 0
- Generated schema-4 catalog SHA-256: `1c2881de5c600c430709fac075e0f4fb223d0e050ba52d07bfa7451cf97be0fa`
- Deterministic guarded runs: `20260811T2126328544602Z-native-buff-catalog` and `20260811T2127318144905Z-native-buff-catalog`; byte-identical, exact restoration, no save
- Package/DLL: `766514afc64d96cd719b2237d3435156987f05ba46d6f10b0f09f0806647ca79` / `0e0423f4d33f733421a9181299b661b608b8a328e16ba479661c66c82318cb35`
- Repaired theories: broad spell/effect candidacy; summon after-buffs as source effects; sticky carrier buffs; hostile self/current-target markers; cooldown-only healing markers; flattened selected/random alternatives
- Exception layer: strict packaged schema-1 registry, three friendly include overrides and two direct-healing cooldown exclusions; structural discovery remains primary
- Qualification boundary: all 413 included rows await save-backed resource/effect/executor equivalence; no runtime PASS inferred
- External state: game absent, lock absent, whole original `Mods` tree restored exactly
- Exact next action: checkpoint generated audit/docs, then Phase 10 HUD routine execution and service composition

## 2026-08-11 — Phase 10 routine composition and first HUD smoke

Status: source behavior PASS; no-save HUD smoke 1/2 PASS; full Phase 10 gate IN PROGRESS

- Branch/runtime source: `codex/kingmaker-buff-planner` at `420d7a1f1f20f49706a34d953df5f0d39f67e4a8`
- Implementation commits: `9191d4a` executable routine workflow; `420d7a1` runtime HUD assertions
- Source gates: validation 15/15; behavior 45/45; runtime transaction 5/5; deployment WhatIf 5/5; package 4/4
- Routine planner shares resource pools, material inventory, and provider cast caps across every source in one deterministic routine
- Player controls: persistent Long/Important/Short HUD buttons, setup preview/run controls, execution-mode and combat-policy controls, preview counts, and actual execution reports
- Runtime PASS: `20260811T2144351145396Z-ui-root-smoke`, assertions 11/11, 3 routine buttons, critical controls on-screen, 2 open/close cycles, 12 rendered frames, singleton root, 2560x1440
- Package/DLL/MVID: `e544b7b2940a455c9ac886237ae5d42420c8b32b6657736af06661c369406e72` / `bd3248bb56314fa68d8ecaf16761410c114d2578df24fcdd1da4cdcd1e35bdfb` / `cfa3b527-3186-4c0a-ba07-21fbaa49bf36`
- Transaction: `Restored`, `restorationVerified=true`; exact original whole `Mods` manifest restored; no save selected or modified
- Qualification boundary: this is the first of two required HUD smokes and one resolution. Campaign interaction, other required resolutions/scales, setup polish gaps, and save-backed routine execution remain open
- Exact next action: complete setup filters/sorting/provider-resource/unsupported-fallback detail and reset affordance, then repeat clean no-save HUD smokes

## 2026-08-11 — Phase 10 final no-save HUD qualification

Status: PASS for the mission-defined no-save gate; configured save-backed execution DEFER — EVIDENCED

- Branch/runtime source: `codex/kingmaker-buff-planner` at `cfce05c921735c33617342e9b409eeae556a16f9`
- Source suite: validation 15/15, behavior 46/46, harness 5/5, WhatIf purity 5/5, package 4/4
- UI completion: configured/unconfigured, duration, hidden, and source-category filters; name/level sorting; localized description/duration; unsupported saved-source display; provider caster level, remaining casts, pool and rejection reason; unfulfilled target states; bounded clear confirmation; pre/post result panels
- Instant fallback completion: sticky-touch providers are marked per step; hybrid executor uses animated fallback when allowed and fails before fire/spend when blocked
- Runtime PASS 1: `20260811T2201533093853Z-ui-root-smoke`, 15/15 assertions
- Runtime PASS 2: `20260811T2202528930958Z-ui-root-smoke`, 15/15 assertions
- Both: one final root after one forced reconstruction, two open cycles, 12 rendered frames, 3 HUD routines, 3 layout profiles (1920x1080@1.0, 2560x1440@1.25, 3840x2160@1.5), zero full-screen blockers, zero event subscriptions, actual 2560x1440 process
- Package/DLL: `c2aaac56568366e275302650dbaecd15d984158b5af4f98a670bd90b478937ba` / `961ac1a3b2c5f9194fb67413e12ba0c5e034ff2d11f2e240f16d1d02cf4e75f6`
- Both transactions: `Restored`, `restorationVerified=true`; no save selected or modified
- Qualification boundary: source behavior and no-save Phase 10 gate PASS. Configured routine firing/effects/resources remain deferred to the missing project-owned `KBP_` fixture
- Exact next action: Phase 11 exact optional-mod manifests and generic discovery profiling, beginning with locally installed Call of the Wild

## 2026-08-11 — Phase 11 compatibility foundation

Status: source and guarded-staging contracts PASS; Call of the Wild runtime catalog pending

- Branch/base HEAD: `codex/kingmaker-buff-planner` at `cfce05c921735c33617342e9b409eeae556a16f9`
- Added strict schema-1 profiles for native-only, Call of the Wild, Tabletop Added Rules, and combined configurations; unavailable local references fail closed instead of fabricating support
- Exact Call of the Wild fixture: version `1.14.4c-2.1`; 266 files; 66,201,967 bytes; full directory manifest SHA-256 `26ce134fda9a6421519959d9cc9c3f8c5d4cf3288f48ba7f768df47c7704541a`; DLL SHA-256 `4ebf8e1ed3e66ffed72ea33ea325595629423dacd5bffa23e3c9109144b26915`
- Transactional harness now verifies the read-only fixture, copies it into transaction-owned staging, re-verifies the staged copy, activates the complete staged tree, and restores the original whole `Mods` tree exactly in `finally`
- Runtime protocol binds profile ID, exact optional assembly expectations, and representative blueprint GUID expectations; results expose profile, assembly, and optional catalog counts
- Blueprint ownership is derived from the exact staged Call of the Wild `loaded_blueprints.txt` inventory without a compile-time gameplay-mod dependency
- Gates: source validation 15/15; protocol/domain 48/48; runtime transaction 6/6; deployment WhatIf 5/5; package validation 4/4; production build 1/1
- Rejected shortcut: treating the optional assembly loading as proof that its abilities were discovered or classified
- External state: no game, lock, transaction, live mod, or save mutation
- Exact next action: commit this foundation, build/package that commit, and run the guarded Call of the Wild structural catalog to derive representative blueprint assertions and audit every optional unsupported row

## 2026-08-11 — Call of the Wild diagnostic catalog

Status: PASS as diagnostic evidence; final exact-profile repetition pending

- Run `20260811T2218236669629Z-native-buff-catalog` loaded exact Call of the Wild `1.14.4c-2.1` and exact Kingmaker Buff Planner commit `0a5dd4a85ba0e58dc8b9425ced90f76829df18d3`
- Catalog SHA-256 `b943093a8edbfa9c62187a5f795ea1263291adbdc8853212c8d80676bcec9951`; 9,064 abilities, 5,907 candidates, 7,342 Call of the Wild-owned abilities, 4,937 optional candidates, 2,096 optional included, 0 optional unsupported
- Optional support classes: 2,008 automatic, 61 bounded generic-reflection wrappers, 27 explicit adapters; 5,246 excluded by definition
- Evidence-derived representatives: Dazzling Blade `0027cbfe0a484380ab76df1ad3d7326a` (automatic apply buff), Regenerative Sinew `03963bcf8dd64abea3757311c1e8a79c` (bounded wrapper), Bless Weapon `151b1f365c4217e5062a1fe50f7a63d3` (worn-item enchantment), Globe of Invulnerability `4421fff35fed4afb9ea20cbd6e6a7c0d` (area-effect buff)
- No optional adapter was added: the existing structural contracts and bounded wrapper policy classified every in-scope optional candidate
- Transaction restored exact original `Mods`; no save was selected or written; game and lock absent afterward
- The run did not yet enforce representative GUIDs or emit the required Harmony owner/order inventory, so it is retained as diagnostic rather than final Phase 11 qualification
- Exact next action: checkpoint strict representatives plus Harmony inventory instrumentation, then repeat the exact Call of the Wild profile twice from fresh processes

## 2026-08-11 — Harmony inventory runtime defect

Status: runtime FAIL repaired; regression PASS; exact restoration PASS

- Run `20260811T2226321948779Z-native-buff-catalog` failed at `unhandled-exception` because the exporter initially treated legacy Harmony12 `GetPatchedMethods` and `GetPatchInfo` as static APIs
- Exact assembly inspection proved both methods are public instance methods on `Harmony12.HarmonyInstance`; `Create(string)` remains the public static factory
- The exporter now creates an inventory-only instance and invokes the exact installed instance API; a new assembly-backed regression test calls the installed `0Harmony12.dll` and reconciles target/patch counts
- Updated source gates: validation 15/15, behavior/protocol 51/51, transaction 6/6, deployment WhatIf 5/5, package 4/4
- Failed-run transaction restoration verified exact; no save was selected or written; game and lock absent afterward
- Rejected shortcut: removing Harmony evidence or accepting an empty placeholder inventory to make the compatibility gate pass
- Exact next action: commit the repair and rerun the exact-profile qualification twice

## 2026-08-11 — Call of the Wild final repetition and native zero-patch edge

Status: Call of the Wild PASS twice; native-only runtime defect repaired

- Exact commit `fa5a525842fc095514d76da4869fe06f2d65defc`, package `e133d1002e0e0193579f98b7f1e3b104206cb9062cc2065811561ebb2bf45d39`, DLL `00a7bfa85cb8fbd867ce40094d720c1b889629324913a8b08e3b95581d4e813a`
- Call of the Wild runs `20260811T2229574550340Z-native-buff-catalog` and `20260811T2231510699549Z-native-buff-catalog` each passed 21/21 assertions and restored exactly
- Both emitted byte-identical catalog SHA-256 `357e2148c6f4610c3456a9082369fe4bea77580e0faee4de55e637c409bfc8f8` and Harmony inventory SHA-256 `a883dd60218a1f9e989a4e6b03d99318242d401d33f914cd6c068f767b308427`
- Harmony inventory: 207 targets, 228 ordered patch records; owners CallOfTheWild 225, UnityModManager 2, UnityModManager.UI 1; zero multi-owner targets and zero Buff Planner overlaps
- Native-only run `20260811T2234085703022Z-native-buff-catalog` exposed that UMM does not load Harmony when no staged mod consumes it; the catalog was written but inventory failed before result assembly
- Repair: the inventory exporter now loads only the exact installed `0Harmony12.dll` path when the assembly is absent, validates its assembly identity, and then inventories the valid zero-or-more patch state
- Failed native transaction restored exactly; no save selected; game and lock absent
- Exact next action: commit, rebuild, and repeat the native-only profile twice

## 2026-08-11 — Native profile repetition and UMM identity audit

Status: native-only PASS twice; compatibility identity gate strengthened before final report

- Native runs `20260811T2236376737183Z-native-buff-catalog` and `20260811T2237377143159Z-native-buff-catalog` each passed 10/10 and restored exactly
- Both emitted byte-identical catalog SHA-256 `0b758785ef211fcaf50ae481ea48b5da278aa0a6410ab1b034edf5edf8f3d869` and Harmony inventory SHA-256 `b5605e22bde458a238d63c6ffe33a99eb712bd22bf3cbc74c42d443ad479efb4`
- Native counts remained 1,722 abilities / 974 candidates / 413 included / 561 excluded / 0 unsupported; Harmony recorded three UMM-owned patches and zero multi-owner or Buff Planner overlaps
- Final report audit found that staged exact hashes plus assembly load did not independently prove the optional UMM entry ID/version or reject duplicate entries/assemblies
- Runtime identity validation now requires exactly one Buff Planner assembly and UMM entry, exactly one expected optional assembly and UMM entry, exact optional UMM version, exact optional assembly hash, and matching loaded counts
- Rejected shortcut: describing an assembly hash match as full proof of the UMM identity/version requirement
- Exact next action: commit the strengthened gate and repeat native-only and Call of the Wild twice on one exact commit

## 2026-08-11 — Phase 11 final compatibility qualification

Status: PASS for every locally available no-save profile; unavailable and save-backed boundaries recorded

- Exact commit `57ed740d6fd6bbdf68dcdfe8c26368c744a3c91f`, package `29ee2ddb86f6ace36d9b9ec1cc7e75a2468f81721956836e39dbdae26752deb2`, DLL `2c79eefe2afc9a93ec0574a0056c7c9331ebb1add170561f6da4c72468687b13`, MVID `18be2ec9-702a-4ba1-ae15-306765e4231d`
- Call of the Wild runs `20260811T2241040368066Z-native-buff-catalog` and `20260811T2242392501436Z-native-buff-catalog`: 26/26 each; exact UMM ID/version and unique entries/assemblies; 7,342 optional abilities, 4,937 candidates, 2,096 included, 0 unsupported; four representative contracts; catalog hash `7b54f3f9f6d90d339c4cabeedb04c9d15bcb4d51d8e7d830150a18ab6eced659`
- Native-only runs `20260811T2244134771182Z-native-buff-catalog` and `20260811T2245180617144Z-native-buff-catalog`: 12/12 each; 1,722 abilities, 974 candidates, 413 included, 561 excluded, 0 unsupported; catalog hash `50f66299912bef24a50984d9d8398ba2bb340a4f85b551a0ad6ff97c41393f3d`
- Call of the Wild Harmony inventory `a883dd60218a1f9e989a4e6b03d99318242d401d33f914cd6c068f767b308427`: 207 targets / 228 records / 0 multi-owner / 0 Buff Planner overlap; native inventory `b5605e22bde458a238d63c6ffe33a99eb712bd22bf3cbc74c42d443ad479efb4`: 3 / 3 / 0 / 0
- Every run used a fresh process, passed its compatibility-specific WhatIf/preflight, restored the original whole `Mods` tree exactly, and selected or wrote no save; final process count 0 and lock absent
- Tabletop Added Rules and combined profiles: `UNAVAILABLE-LOCAL-REFERENCE`; Shield Other: `FEATURE-NOT-PRESENT-IN-SNAPSHOT`; no external download or unrelated-project mutation
- Save-backed optional planning/execution remains `DEFER — EVIDENCED`, not PASS, because no authorized `KBP_` fixture exists
- Exact next action: commit reports and proceed through Phase 12 hardening, deterministic final packaging, final core repetitions, guarded branch publication, and handoff

## 2026-08-11 — Phase 12 release and publication tooling

Status: implementation/source PASS; clean-head execution pending checkpoint commit

- Added lab-local `codex-policy/Push-KingmakerBuffPlanner.ps1` with exact root, branch, clean-tree, unresolved-operation, single expected origin, prohibited payload, potential secret, size, current-branch-only push, and post-push SHA equality guards
- Added repository test `scripts/Test-GuardedPush.ps1`; its real WhatIf requires a clean tree and will run after this checkpoint
- Added `scripts/Build-Release.ps1`: clean-tree requirement, two deterministic local builds, package/DLL equality, release copy, allowlist validation, local-only manifest, and draft-notes copy
- Replaced future-tense README and added installation/use plus local-only draft release notes; no public release action is authorized or implemented
- PowerShell parser: 3/3 scripts zero errors; source suite: validation 15/15, behavior/protocol 51/51, transaction 6/6, package 4/4, deployment purity 5/5
- Rejected shortcut: direct `git push`; all publication must pass the lab-local project-specific helper
- External state: no game or deployment lock; no save accessed; no live mod mutation
- Exact next action: commit tooling/docs, run guarded-push WhatIf, produce and validate the deterministic clean-head release ZIP, then audit and execute final runtime gates

## 2026-08-11 — Phase 12 clean release and composed core scenario

Status: release tooling PASS; composed scenario source PASS; runtime pending checkpoint

- Guarded push helper WhatIf passed 6/6 from clean commit `4c4693b511627da0950ce470ac025f3f876bb244`, without changing HEAD/status or contacting/mutating the remote
- Clean-head release builder ran two identical builds: validated ZIP `artifacts/release/0.0.1/KingmakerBuffPlanner-0.0.1.zip` SHA-256 `2df128d74a08c0ce2dd77f7f3e784912fd291a75d02d9c9f47791619372844b5`, DLL `1904c5cb5c66999b64ebc2bbf3d4818778163553816bff7bde55326b965f6726`; publication status local-only
- Definition-of-Done audit confirmed that three separate no-save runtime gates should be composed for the final fresh-process repetition instead of counting packaging or a main-menu load
- Added `final-no-save-core`: exact identity and uniqueness, full catalog/expression reconciliation, Harmony inventory, UI singleton/reconstruction/layout/blocker/subscription checks, and normal transactional restoration in one process
- Added optional unique `-RunId`; evidence/transaction reuse is rejected before mutation. Source suite now passes validation 15/15, behavior/protocol 52/52, transaction 6/6, package 4/4, deployment purity 5/5
- Qualification boundary remains: the composed scenario is NO-SAVE and cannot prove the mandatory save-backed resource/effect/executor scenarios
- Exact next action: commit, build exact package, pass compatibility-specific WhatIf, and run the composed native core twice from fresh processes

## 2026-08-11 — Phase 12 composed core repetition and final audit

Status: all applicable no-save gates PASS; save-backed core remains unmet

- Exact clean commit `3af45f3329df300dc0616da9393480abee8547ce`, package `c2ea8a3dbbfb1cbe670be422b33e11a8afddfeaac4ae27902d69f8c5f6febc19`, DLL `a4b56a59104f5ddcac8a4184ebc4f779216f83aaeb4c0b7e199da9dcfa650413`, MVID `193901f8-0863-4622-8885-f35880e5daf9`
- `phase12-no-save-core-1` and `phase12-no-save-core-2` each passed 22/22 in fresh processes: identity/uniqueness, 1,722-ability/974-candidate catalog, zero exceptions, Harmony inventory, UI root/reconstruction, 12 frames, 2 cycles, 3 layout profiles, 0 blockers, 0 subscriptions
- Catalog hash `df2a48e61677723d1687b828d261ba4c103d4351b0f393d1e97276b84d7b8cb6` and Harmony hash `b5605e22bde458a238d63c6ffe33a99eb712bd22bf3cbc74c42d443ad479efb4` repeated byte-for-byte
- Both transactions restored exactly; final game process count 0; deployment lock absent; no save selected or written
- Added exhaustive `planning/DEFINITION-OF-DONE-MATRIX.md`. All save-backed planning/resource/effect/execution/persistence rows remain core and unmet, with source evidence separated from runtime proof
- The exact remaining safety condition is absence of a distinct `KBP_AUTOMATION_BASELINE` / `KBP_AUTOMATION_WORKING` pair; every present save is protected
- Exact next action: commit the audit, rebuild and rerun the composed core twice on final HEAD, push only the feature branch through the guarded helper, then record the section 26.2 hard stop
## 2026-08-12 — live UI bootstrap recovery diagnosis and source checkpoint

Status: ROOT CAUSE PROVEN; 0.0.4 SOURCE PASS; LIVE QUALIFICATION PENDING

- Human intake superseded the prior 0.0.3 handoff: green UMM status did not correspond to a usable live campaign UI.
- Newest clean diagnostic capture: `incoming/ui-bootstrap-0.0.3-failure/diagnostics-20260812T111644855Z`; installed/release identity is exact, with DLL `5d95368e...`, MVID `f3f691a4-d691-4112-90a4-7beb9f06aad2`, and source commit `d5a20aa7...`.
- Exact UMM 0.28.2 IL and logs prove Load, toggle, active update, retained root, and an F10 screen attempt. The live phase-A record proves a fully sized/opaque/raycaster-backed root whose same-creation-frame EventSystem hit list was empty.
- Earliest common fault: immediate raycast-ownership validation after graphic construction. The screen destroyed itself with an error; the HUD used the same sequence and destroyed itself silently.
- Implemented 0.0.4 lifecycle diagnostics, full stack traces, independent update-path F10, EventBus area/scene callbacks, deferred readiness and bounded retry, and a UMM snapshot.
- Added guarded exact-save loading and physical-F10 live scenario. Baseline `afca8ac...` is immutable; Working `961c4721...` is the only selectable save.
- Gates: validation 23/23; behavior/protocol 59/59; filesystem harness 6/6; package 4/4; deployment WhatIf 5/5; warning-free exact-reference build 1/1.
- Rejected: moving icons, changing opacity, stale-DLL theory, absent UMM callback theory, and treating another detached UI build as qualification.
- Exact next action: commit this source checkpoint, rebuild from clean HEAD, then execute `bootstrap-0.0.4-native-live-1` in a fresh process.
# UI parchment/BubbleBuffs polish intake — 2026-08-12

- Created `codex/ui-parchment-bubblebuffs` from exact MVP checkpoint `21c4dd702868e5cfc89963ba50bb64420f18915d`; qualified 0.0.6 release source remains `e656812572adea8bc312419372b61ee8c4834e5a`.
- Preserved package `ce7492b...`, DLL `6144256c...`, MVID `bff11809-aa53-42c2-8ab7-ef3564450e61`, release manifest, and draft notes under `artifacts/release-candidate-backups/mvp-0.0.6-21c4dd702868e5cfc89963ba50bb64420f18915d/`.
- Preflight found no Kingmaker process, runtime lock, or unresolved transaction. Installed 0.0.6 Info and DLL match the qualified package exactly.
- Unchanged baseline: source 30/30, behavior 62/62, runtime filesystem 7/7, deployment WhatIf 5/5, source-only 1/1, package 4/4. Installer WhatIf passes when given actual prior version 0.0.6; its wrapper's stale hardcoded 0.0.2 produces the recorded preflight-only failure and no mutation.
- Human screenshots and BubbleBuffs commit `f4871f763a23251284422ef0945a85e9f3fb788e` were studied. Findings and explicit non-copy boundary are in `planning/PARCHMENT-BUBBLEBUFFS-UI-FORENSICS.md`.
- Frozen contracts: discovery/classification, identities/schema, resource/planning/execution/effect semantics, HUD input behavior, modal lease, and guarded runtime transactions.
- Exact next action: extend the diagnostic-only native UI contract probe, build a clean diagnostic package, and run the guarded disposable campaign to inventory exact 2.1.7b theme candidates before Phase A presentation edits.

## Phase A native theme shell — 2026-08-12

- Exact inventory capture `ui-polish-0.0.6-native-inventory-2` recorded 1,967 service visuals, 455 buttons, 150 portrait visuals, and the legacy Text font. Its UMM-overlay timeout was pre-HUD and non-behavioral; the owned process exited and exact guarded restoration passed.
- Centralized exact optional paths and every fallback in `PlannerUiTheme`: parchment, header/card chrome, normal/pressed buttons, toggles, portrait frame, selected ornament, body/header fonts, brown text, burgundy, antique gold, green, amber, red, and disabled gray.
- `BuffPlannerScreenView` keeps the existing overlay/layout/callback/input lifecycle while consuming the new theme roles. No mechanics or HUD source changed.
- Full post-phase mechanical suite: source 30/30, behavior 62/62, runtime filesystem 7/7, deployment WhatIf 5/5, source-only 1/1. Exact next action: checkpoint Phase A, then introduce UI-only card/status view models and blueprint-icon resolution for Phase B.

## Phase B icon-first buff cards — 2026-08-12

- Added explicit presentation-only models for buff cards, target portraits, casting-source summaries, routine summaries, and settings. They format player language and deterministic neutral/green/amber/red state without altering stored identities or planner decisions.
- Replaced text-only catalog button content with a 76px Kingmaker card: real `BlueprintAbility.Icon` when present, stable neutral `?` fallback, name, L/I/S badge, availability, configured target summary, status ribbon, and selected ornament/fallback overlay.
- Raw provider keys and `Fact` no longer appear in card presentation. Source kinds map to Spell/Ability/Item, resource state maps to At will/prepared/available or direct player-facing failure text.
- Added behavior coverage for neutral/warning/success cards, source summary privacy, target-state mapping, readiness text, and settings language. Full post-phase mechanical suite: source 30/30, behavior 63/63, runtime filesystem 7/7, deployment WhatIf 5/5, source-only 1/1, Release build 1/1, package 4/4.
- Exact next action: checkpoint Phase B, then add legal/fulfilled portrait view construction, selected-buff icon hierarchy, bulk target actions, hover-only preview, and concise plan status for Phase C.

## Phase C portrait target editor and details hierarchy — 2026-08-12

- Added read-only presentation accessors over existing provider reachability and typed active-effect snapshots. Target legality, wanted state, fulfillability color, and indirect party-beneficiary preview do not alter requests or planner state.
- Portrait cards now lead target editing with actual small portraits, native optional portrait selection chrome, green/amber/red/neutral overlays and ✓/!/×/indirect markers. `Select All Valid` and `Clear Targets` update the existing assignment list and save once.
- Catalog pointer enter/exit previews target colors for the hovered source without selecting it or saving. Deterministic tests prove target view construction is mutation-free.
- Selected details now lead with the actual spell/ability icon, player-facing source type/level/duration, description, portrait editor, and concise casts/coverage/active-skip/attention plan language.
- Full post-phase mechanical suite: source 30/30, behavior 63/63, runtime filesystem 7/7, deployment WhatIf 5/5, source-only 1/1, Release build 1/1, package 4/4.
- Exact next action: checkpoint Phase C, then simplify filters, routine readiness, Settings, and Casting Source disclosure while retaining all existing commands.
# UI polish and source consolidation — 2026-08-12

- Created `codex/ui-source-consolidation` from clean `47d1777`; preserved qualified 0.0.8 package SHA-256 `22ce0c0e44c6f6b1f895199e58fe1afe5f639e6b38443e062fd6f4204ec8dbb2` under `artifacts/release-candidate-backups/ui-polish-start-0.0.8-47d1777/`.
- Documented a display-name-independent normalized-effect fingerprint. It includes effect GUID/kind/target and expression/branch semantics; it excludes caster/provider/resource/path/reference wrapper identity. Unresolved effects remain exact-source entries.
- Implemented aggregate catalog rows, legacy assignment rebinding/union, all-member provider planning, and unchanged automatic provider ranking/resource selection. Added direct/indirect/neutral/invalid/unfulfillable portrait tokens and stronger full-state visuals; centered grid geometry; added non-raycast HUD cluster/native frame styling without changing root/button geometry or actions.
- Deterministic checkpoint passes source validation 30/30, behavior 71/71, runtime filesystem 8/8, package 4/4, deployment WhatIf 5/5. Rejected display-name grouping as mechanically unsafe and provider-row persistence as incompatible with one-card UX.
- Exact next action: commit, bump 0.0.9, add physical evidence fields/assertions, then perform the full guarded qualification and install.
# 0.0.9 runtime fixture audit — 2026-08-12

- First runtime preflight rejected human-reproduction because BagOfTricks `Settings.xml` differs from the prior inventory by exactly one byte; all other 40 entries and DLL/Info identities match. Native-only then proved inappropriate for this save and timed out at campaign load, with verified restoration.
- Refreshed only the compatibility profile's manifest hash and total bytes to describe the already-live read-only fixture; no third-party mutation occurred. Next: clean build and human-reproduction Animated rerun.
# 0.0.9 exact-package runtime qualification — 2026-08-12

- Exact source/package/DLL/MVID `a9f18f8` / `703d8500...` / `fd1cc4c...` / `b5eceb04-7f6a-4f46-9cbe-2f093a20f285` passes Animated 74/74, Instant 74/74, native 12/12, and Call of the Wild 26/26. All live transactions restored.
- The live fixture now shows 10 cards from 11 aggregate abilities: Bless is one card with two abilities/providers and implicit selection; Resistance is visibly singular. Direct target screenshot shows the strong green full-state treatment. The one-target disposable save cannot exhibit a second indirect portrait, so its lighter `IndirectCovered` rendering is behavior-tested and remains a human multi-member check.
- HUD physical evidence retains four listeners, original button rectangles, owned raycast centers, zero native activation, stable tooltip, and adds native skins/inset frames/cluster backing. Dedicated capture shows the row immediately above the native lower-left cluster.
- Exact next action: checkpoint docs, deterministic release packaging, guarded 0.0.8 -> 0.0.9 install, then final handoff records.
# 0.0.10 visual-clarity candidate — 2026-08-13

- Branch `codex/ui-clarity-presentation`; candidate source `73de462b885bc7b24162d8670bc2be1b806baf37`; version 0.0.10. Qualified 0.0.9 remains preserved under `artifacts/release-candidate-backups/ui-clarity-start-0.0.9-6dcdfa5/`.
- Added plan-derived direct/indirect/unavailable/invalid/neutral target presentation, selected-buff availability/planned-use text, native-derived HUD alignment, centered/optically corrected glyphs, and native legacy text/pixel-snap rendering. Consolidation, provider ranking, execution, persistence, hotkey, input lease, and HUD mechanics remain frozen.
- Rejected evidence: runs `animated-1`/`animated-3` exposed a UMM dismissal that also opened the Escape veil; `animated-2` hit a managed filesystem denial but was recovered through the guarded restore with exact pre-run DLL hash; `animated-4` exposed an over-broad fractional geometry assertion; `animated-5` proved presentation but sampled the pre-dismiss Escape mode. Each transaction restored exactly. The harness now has one bounded post-UMM Escape recovery and samples gameplay baseline immediately before the physical hotkey.
- Candidate package/DLL/MVID: `19683ab7a01c9e583e8d2b8cd3f790b6ce6ca03284ab324fd42e4b035cf3da1b` / `92b2dcf09937c3d277af5e5235310e8a28c9737400911baa36535e7b88d47444` / `0c5f4132-baed-4a4b-90c5-0b5764125224`.
- Gates: source 32/32, behavior 75/75, filesystem 8/8, package 4/4, deployment WhatIf 5/5. Candidate physical: Animated 77/77, Instant 77/77, native 12/12, Call of the Wild 26/26. All four final candidate transactions restored exactly.
- Screenshot inspection caught and repaired a clipped `Planned: 1 cast` line; the final target-state screenshot shows both `Available: At will` and `Planned: 1 cast  1 selected target`.
- Remaining uncertainty: the authorized save has one target and cannot physically show a second light-green `COVERED` portrait or a controlled invalid portrait. Deterministic multi-recipient tests prove the plan mapping; human visual acceptance remains authoritative.
- Exact next action: commit this release-source documentation, build from the clean exact commit, rerun exact release qualifications as required, build deterministic release, guarded-install only KBP, and record final hashes/run IDs.
# 0.0.10 release/install handoff — 2026-08-13

- Final release source `14719e816c31d4efadf829733d499774c6f5e741`; package `46d741b7dd16120e5687069c215a5cc270b9ec1e8430fd764dd36a2bdb05f013`; DLL `bcd6ed91e4d6898dec74e69f501389adb15728cd03fe0a0915522e5a1a18c55e`; MVID `8bb28075-83cf-41d2-ad3d-e883886c4961`; version 0.0.10.
- Exact-source final runs: Animated 77/77, Instant 77/77, native 12/12, Call of the Wild 26/26; every transaction restored exactly. Deterministic release 2/2 reproduced ZIP and DLL.
- Guarded install `ui-clarity-0.0.10-final-install` is Installed; settings preserved; every non-planner mod verified unchanged; installed DLL/MVID exact. No process or deployment lock remains.
- Human visual uncertainty remains: judgment of HUD/native text feel at 1920x1080 and 1600x900, plus multi-member `COVERED` and controlled invalid portrait appearance. No merge, push, or public release is authorized.
- Exact next action: human completes the 0.0.10 checklist at the top of `docs/MANUAL-ACCEPTANCE.md` and returns full-resolution screenshots for any visual failure.

## 2026-08-20 - Per-cast enhancements and metamagic rods

- Status: PASS deterministic/build validation; manual runtime effect qualification remains.
- Installed CallOfTheWild evidence: version 1.14.4c-2.1; assembly SHA-256 4EBF8E1ED3E66FFED72EA33EA325595629423DACD5BFFA23E3C9109144B26915; MVID 8caab254-aacf-4811-8093-44b9184e6e53.
- Bounded type/string inspection found no Brown-Fur Transmuter, Powerful Change, or Share Transmutation implementation in the installed optional-mod assembly.
- Brown-Fur integration status: FEATURE-NOT-PRESENT. No selector is exposed because that would imply a capability the installed reference does not implement.
- Metamagic rods use the native MetamagicRodMechanics activatable/buff path. Planner code does not synthesize duration or manually spend charges.
- Verification at 2026-08-20 00:17:33 -04:00: Test-SourceOnly PASS; source 32/32, protocol 80/80, runtime harness filesystem 8/8, package 4/4, deployment WhatIf 5/5.
- Runtime game scenario: not performed; no guarded KBP_AUTOMATION_WORKING launch was established during this issue.
# 0.0.12 HUD lifecycle hotfix intake — 2026-08-24

- Branch/HEAD/version: `codex/kbp-hud-lifecycle-hotfix-0.0.12` / `4a83aec19e0f6098e23b2965b3992c328136c576` / 0.0.11; fetched `origin/main` is the same commit; starting worktree was clean.
- Commands: `git fetch origin main --tags --prune`; `git diff v0.0.10..v0.0.11 -- ...`; scoped source/disposal searches; recent Kingmaker and UMM log inventory. No validation suite has run yet, so pass/fail counts are pending.
- Root cause confirmed: one-shot invalidation consumes retryable readiness and provisional-candidate outcomes; 120-frame candidate disposal cannot re-arm the unchanged outer host; installed liveness ignores the inner hosting chain.
- Additional log evidence: current `output_log.txt` lines 3342-3392 show unload cancellation followed by candidate creation against a transient loading HUD and repeated validation failures. No candidate-expiry line or post-disappearance hotkey attempt exists in the available log.
- Rejected: reverting scoped discovery, restoring a global search, deleting deferred validation, or attributing the defect to non-UI systems.
- Uncertainty: fresh campaign qualification depends on an exact authorized `KBP_AUTOMATION_BASELINE` / `KBP_AUTOMATION_WORKING` pair; fixture availability will be re-audited after deterministic repair.
- Exact next action: implement explicit install/candidate outcomes, suspended unload state, bounded retry, and hosting-chain liveness; then add deterministic tests.

# 2026-09-18 - Z native-assignments mission (0.1.0 candidate)

- Branch `codex/kingmaker-buff-planner-z-native-assignments` from pushed
  diagnosis HEAD `164737e`; `main` at anchor `fd0e6dc`; baseline suite green
  (42/42, 150/150, 8/8, 4/4, 5/5).
- A: chooser overflow repaired (single height owner + optional scrollbar +
  refresh-stable offsets); kept separately reviewable in `a588538`.
- B: native theme capability layer with bounded donors, partial fallback,
  full-state-only sprite borrowing, one click-sound route; UNQUALIFIED-LIVE.
  A Kingmaker process started mid-qualification; the deployment guard stopped
  the run correctly and was not bypassed.
- C: schema-5 child assignments (identity/order/pins/targets/enhancement
  policy), explicit-order allocation, one per-pool accounting with traces,
  lossless archived migration, no silent pruning; canonical fixtures proven
  (four-cast mixed example, 9/3/3/6, pin refusal, legacy order).
- D: PartialExecutionGate shared by Apply and HUD quick-run plus explicit
  Apply Ready Casts Only; Casting Order & Resources view with competing
  demand and one-run-per-routine forecast.
- E: owned spellbook button with bounded guarded handoff through the native
  close affordance; pure state machine proven; all live spellbook lanes
  BLOCKED on the absent `KBP_AUTOMATION` fixture.
- F: version 0.1.0 from actual metadata; docs updated; candidate package
  built deterministically (see QUALIFICATION for hashes).
- Final gates: source 42/42, protocol 159/159, harness 8/8, package 4/4,
  WhatIf 5/5, Release PASS. No merge, tag, push, or publication.

# 2026-09-19 - 0.1.1-rc1 testing preview published

- Owner authorized push/tag/publish. One focused pass confirmed the five
  product surfaces are wired to production callers (theme surface applied
  at planner root + rebuilt rows; chooser/order scroll contracts; full
  assignment editor; planner-authoritative accounting + sequential
  forecast; spellbook opener lifecycle with disclosed one-way return).
  Runtime-test host verified inert without the explicit launch flag and
  validated request file under the lab evidence root.
- Release engineering: prerelease versioning with validator support;
  guarded publisher feature-branch prerelease switch (narrow, tested);
  honest preview notes. All gates green; guarded push; published; asset
  re-downloaded, hash-matched, package-validated.
- Machine state at handoff: Kingmaker closed; live Mods = owner original
  (0.0.19, 16 mods); zero unresolved transactions/locks; fixture pair
  304/305 + seed intact for future lanes.

# 2026-09-19 - RC1 owner acceptance failed; RC2 product recovery

- Owner installed v0.1.1-rc1 and reported: native appearance absent,
  spellbook entry absent, chooser appeared to permit unlimited rod
  allocation across spells, and rows showed numeric metamagic labels
  (`268435456 Spell`, `524288 Spell`, `33554432 Spell`, `8192 Spell`).
  Treated as failed owner acceptance; live Mods folder found at 0.0.19
  (owner rolled back).
- Source review at `5da102f` confirmed five production defects (P1-P5)
  and they were repaired on `codex/kingmaker-buff-planner-z-native-assignments`
  (fix `ab155c2`, version `5d94502`, install guard `3625534`):
  native donor lookup now StaticCanvas-scoped with owned-scope
  application; explicit owned paper-surface registry reaching nested
  modal frames and rebuilt rows; bounded retry for missing donors;
  tolerant/refusing spellbook window locator with a corner-anchored
  caption-fitted natively-styled button; plan-derived chooser/card
  enhancement budgets (native now/requested/allocated/unmet/projected,
  affected casts, this-assignment coverage, reorder behavior, no second
  counter); `Assignments & Resources` caption + selected-spell
  `Edit Assignments`; CallOfTheWild `MetamagicExtender` fail-soft
  display-name contract (offline-verified: 268435456=Persistent,
  524288=Piercing, 33554432=Selective, 8192=ThrenodicSpell) with
  item-derived fallback and digit-sanitizing `EffectName`.
- Six released-failure regressions added; suite now protocol 178/178,
  source 42/42, harness 27/27, package 4/4, WhatIf 5/5, publisher gate
  3/3; deterministic Release build 2/2 produced
  `KingmakerBuffPlanner-0.1.1-rc2.zip` SHA-256
  `f6aa4de188b08392acecdb04759ca0cebf2ad329732a5d8a014e0ea863981a00`.
- Runtime lane (bounded, one attempt): guarded install over the observed
  prior 0.0.19 first exposed a prerelease CLR-version parsing defect in
  the install identity guard (transaction rolled back exactly; fixed per
  the source gate's derivation rule), then the corrected install and
  `live-ui-bootstrap` were refused because an owner-controlled Kingmaker
  process was running (PID 1896). Zero mutations; no game interaction.
  Rendered appearance, visible spellbook button, and in-game budgets are
  disclosed as source-verified only in the rc2 notes with a five-minute
  owner check; A7 actual charge spending remains untested.

# 2026-09-19 - v0.1.1-rc2 published

- Guarded publisher (prerelease, feature-branch switch): source 42/42,
  protocol 178/178, harness 27/27, WhatIf 5/5, publisher gate 3/3,
  deterministic Release build 2/2 at final HEAD `a30c07e`. Tag
  `v0.1.1-rc2` == HEAD == origin branch head; v0.0.19 keeps Latest; main
  unmerged. Two earlier publisher attempts aborted at the running-game
  guard while the owner played; the third ran in a closed window.
- Asset `KingmakerBuffPlanner-0.1.1-rc2.zip` SHA-256
  `c5f888b91252bfa0dcf4f286a934772c6d15b692e8632b6c30b5db4e85ff649e`
  re-downloaded from the release page; hash matches; package validation
  4/4 on the downloaded copy. Release notes disclose the unverified
  rendered/live lanes and carry the five-minute owner check.
- Local machine: guarded install transaction `rc2fix-liveui-3` holds rc2
  (f6aa build of the same fixes) over the prior 0.0.19 with an exact
  backup; PR #1 body/title updated to the corrected preview.

# 2026-09-19 - RC2 review corrections (rc3 candidate)

- Review of published rc2 confirmed: "this spell" notes aggregated the
  routine (C1), the assignment chooser built choices from the Automatic
  child and could not remove unavailable selections with honest policy
  captions (C2), budget detail could overflow its fixed areas (C3), and
  the documented rollback command targeted the deployment-transaction
  state instead of the installation record (C4). All repaired.
- C1: SpellCoverage with canonical+aggregate identity matching and
  unit-aware notes (targets funded/skipped, communal casts, charges).
- C2: assignment-scoped Create (selections, policies, per-assignment
  applicability via GetAssignmentProviderOptions), CanSelect/CanDeselect
  on choices, removal-without-availability in SetEnhancement, honest
  REQUIRED/OPTIONAL vs REQUIRED (targeting) captions wired to the view.
- C3: bounded sticky summary (<=300) and row notes (<=160); full pool
  detail on tooltips and in Assignments & Resources.
- C4: guarded Restore-InstallLocal.ps1 preserving post-install profiles;
  isolated-state tests 4/4 added to the suite; records corrected.
- Observations: rebuild-boundary theme retry, complete native button
  states on the spellbook entry, plan-summary/Edit-Assignments rect
  separation.
- Gates: source 42/42, protocol 181/181, harness 27/27, rollback 4/4,
  package 4/4, WhatIf 5/5, publisher gate 3/3. Version 0.1.1-rc3.

# 2026-09-19 - v0.1.1-rc3 published

- Guarded publisher (prerelease, feature-branch switch) at final HEAD
  `2aad5d4`: source 42/42, protocol 181/181, harness 27/27,
  Restore-InstallLocal 4/4, WhatIf 5/5, publisher gate 3/3,
  deterministic Release build 2/2. Tag `v0.1.1-rc3` == HEAD == origin
  branch head; v0.0.19 keeps Latest; main unmerged.
- Asset `KingmakerBuffPlanner-0.1.1-rc3.zip` SHA-256
  `52ab5d94b77c559ce90bb9742cc4efd05355b6d3ea50ebcbaa42bc5b35bf0313`
  re-downloaded; hash matches; package validation 4/4 on the downloaded
  copy. One publisher attempt aborted at the running-game guard while
  the owner played; the retry ran in a closed window.
- Local Mods now hold the EXACT published rc3 via guarded transaction
  `rc3-published-install-1` (prior rc2 backed up; 0.0.19 original still
  archived under the rc2 transaction). Rollback chain documented in
  AUTONOMOUS-RESUME. PR #1 body/title updated to rc3.

## Session 5 checkpoint — 2026-09-29 night — review F1–F5 + E1 of f0483fc repaired; §6 Share UI + execution bridge in

- Branch `codex/kingmaker-buff-planner-everyday-use` pushed `f0483fc..4790768`
  through the guarded helper. Commits: `7f62b18` (F3 immutable discovery +
  isolated probe), `61af5f8` (F2/F4/F5 exact-source contract, legality vs
  affordability, fail-closed ledger), `9eb983f` (F1 recovery owner + E1
  boundary-projection assertions), `30a68c4` (plan record + .zcodeignore),
  `4790768` (Share UI control + execution-only native bridge).
- Protocol suite **380/380** at 4790768 (`artifacts/tests`, invoked with
  KBP_TEST_GAME_PATH). Source validation 42/42, harness 38/38, package 4/4
  (prior beta zip 214b795b…8b20564 byte-identical), deploy WhatIf 5/5,
  Build-Local PASS sha256 e6b715e0d4ab50c00a310b9437cc41a86b8598894f47545a943ecda26fc50dd2
  (package 50e9633e…df4b8420). Launcher -File WhatIf BLOCKED mid-gate by the
  running-UMM guard while the owner's UnityModManager (PID 14008, opened
  12:38) stays open — honest environment refusal, reruns when quiet; all
  other gate stages green. Evidence: artifacts/gate-session5-final2.log,
  artifacts/build-session5b.log.
- Causal mutants all verified caught: unknown-pool skip (F5), zero-balance
  Apply refusal (F4), dropped exact-source contract (F2), dropped recovery
  registration (F1), removed unverified-modifier refusal (converter). F3's
  IL scanner proves itself on the probe (positive control) and asserts zero
  activatable mutation in every ordinary discovery method.
- Share execution bridge (source-complete, native qualification pending):
  converter executes a targeting modifier only through the verified
  enhancement identity (session map modifier|caster → the integration's own
  snapshot id); the step's proven enhancement lease arms the exact verified
  toggle for the one cast and restores on every terminal path; the
  projection hash covers modifier identity + reservoir cost; fail-closed
  without the mapping, probe refuses, disabled selections arm nothing.
- Rejected theories this session: "graph fixture zero casters was a
  production identity bug" (it was the fixture; already resolved prior
  session, re-verified). Uncertainty: E18/E19 native armed-cast behavior and
  E03 route live smoke are unqualified until the unattended batch; UMM must
  close first.
- Exact next actions: (1) rerun `scripts/Test-SourceOnly.ps1` in a quiet
  window (launcher -File WhatIf is the only unrun stage) at 4790768;
  (2) combined Share+Powerful Change reservoir live proof (E19) and the
  armed shared cast (E18) through the unattended dispatcher batch;
  (3) E01–E27 matrix completion, scroll-frame and right-click judging from
  presented frames; (4) verified private delivery with a unique everyday-use
  filename; prior beta package untouched.

## Session 6 checkpoint — 2026-09-29 late — review R579-1/2/3 of 5795005 repaired (c8535b0)

- Correction to the previous checkpoint's gate accounting (per review):
  Test-SourceOnly.ps1 CONTINUES past Test-RuntimeLauncherFileWhatIf.ps1
  with Test-FixtureInventoryEvidence.ps1, Test-RestoreInstallLocal.ps1 and
  Test-PublishReleaseGate.ps1. The UMM-blocked runs did NOT establish those
  three stages at the 4790768 candidate — they are NOT-ESTABLISHED-BY-THAT-
  RUN (not failed, not passed). The next full quiet-window gate must run
  the complete script end to end.
- R579-1: the compiler resolves the complete executable enhancement
  contract (modifier-backed Share enhancement via ExecutionEnhancementIds,
  applicability-checked) BEFORE strategy freezes, through the existing
  CastEnhancementExecutionPolicy; Share alone selects the verified
  provider-direct route (native-command contract routes likewise); Share +
  Powerful Change resolve one route with the shared reservoir charged
  exactly once; no execution identity keeps the base route. Regression:
  share-alone-selects-the-provider-direct-strategy (compiler + projected
  step + cost).
- R579-2: ActivationLease cleanup reports CleanupFailure (restore
  exceptions, policy-aware postcondition mismatches; consumed one-shots not
  resurrected; other states still cleaned); CastEnhancementPreparation
  surfaces it; BOTH executors report it as ResidualStateUnsettled and halt
  later casts; clean cleanup stays ordinary success. Probe restores after
  every attempted mutation and verifies final state. Regression:
  enhancement-cleanup-is-observable-and-halts-later-casts (true
  runtime-adapter stubs, Animated + Instant).
- R579-3: the recovery store REFUSES over-capacity registration (the
  relinquishing transition is refused with ownership retained) instead of
  evicting; Adopt is transactional (entry removed only after successful
  construction). Regression: recovery-preservation-never-drops-intent
  (nine recoveries, ninth refused with ownership, pad1 adopted exactly,
  factory-failure window preserved).
- Protocol suite 383/383 at c8535b0. Mutant replays for these three
  repairs were NOT rerun this pass (the regressions assert the repaired
  behaviors directly: base-strategy difference, observable-failure vs
  clean, refusal vs preservation); the previous session's recorded mutant
  evidence stands for its own repairs.
- Honest open items: the complete Test-SourceOnly gate (all stages) at this
  candidate in a quiet window; Build-Local refresh at c8535b0; the live
  qualification batch (E18 Share-alone and Share+Powerful Change in both
  execution modes with observed spending/effects and plain-cast isolation,
  E19 combined reservoir, E03 route smoke, scroll frames, right-click) and
  the E01-E27 matrix; verified private delivery. The owner's UMM window
  was respected throughout.

## Session 7 checkpoint — 2026-09-29 latest — review C853-1/2/3 of c8535b0 repaired

- C853-1: lease cleanup extracted to the pure, seam-backed
  EnhancementLeaseCleanup (linked into both csprojs) and now verifies the
  POLICY-EXPECTED FINAL VALUE (an OFF rod restored to OFF is CLEAN — the
  old compare-against-the-decision misreported it), keeps consumed
  one-shots consumed, restores nothing from unreadable consumption, and
  verifies rod stops by reading IsRunning back.
- C853-2: failed preparations carry the disposed lease's cleanup outcome
  (Fail(cleanupFailure)); both executors report it as terminal unsettled
  state without attempting the cast; the Animated finally captures and, on
  disposal-only exits, reports the enhancement outcome itself.
- C853-3: the capacity bound is REMOVED — Register always preserves,
  teardown hands off like any transition, replacement owners recover. The
  adoption regression's injected failure moved INSIDE
  constructWithRecovery after verifying the received intent.
- Protocol suite 384/384 at this commit. NOT yet done (next session, in
  order): Build-Local refresh + the COMPLETE Test-SourceOnly gate (all
  stages) in a quiet window at this exact HEAD; mutant replays for the
  C853 repairs were not rerun (the OFF-rod regression fails against the
  pre-repair algorithm by construction); then the authorized live
  qualification batch (E18 Share alone AND Share+Powerful Change, both
  modes, spending/effects/plain-cast isolation; E19; E03 smoke; scroll
  frames; right-click), E01-E27 matrix, verified private delivery.

## Session 8 checkpoint — 2026-09-29 latest — review R736-1/2 of 736e248 repaired

- R736-1: one shared IActivatableStateAccess (duplicate removed from the
  adapter); the source validator's consumed-group guard now spans the
  extracted cleanup file as well. PRODUCTION BUILD EVIDENCE: Build-Local
  PASS — source 42/42, Release sha256
  6fd7e91eadc1bcd3c09daa67a54b9f47a4722ecd38af1da5397ff21fd140106d,
  package sha256
  ccd8159ffb935c70b4caea1e96eb8287b21adb40390d3c3c2dbd47126fc36dca
  (artifacts/build-session7.log).
- R736-2: the Animated finalizer REPORTS the enhancement cleanup outcome
  on disposal-only exits (deduped on normal completion). Regression
  disposes a suspended in-flight iterator with a failing lease: exactly
  one unsettled record with the original detail beside the abandonment
  record; no later cast; clean cancellation invents nothing.
- Focused corrections: rejected-preparation regression (both details
  reach the report; no StartAnimated; later casts halt); the lying setter
  genuinely lies (postcondition mismatch asserted); unreadable
  consumption proves no positive one-shot write (write-counted stub) and
  still restores an independent ordinary state.
- Protocol suite 384/384. Still outstanding, unchanged: the COMPLETE
  Test-SourceOnly gate (all stages, launcher WhatIf included) on this
  frozen candidate in a quiet window; then the authorized live batch
  (E18 Share alone AND Share+Powerful Change, both modes, observed
  spending/effects, plain-cast isolation; E19; E03; scroll frames;
  right-click), E01-E27 matrix, verified private delivery.

## Session 9 checkpoint — 2026-09-30 — downstream gate receipts; launcher stage alone pending

- R736 disposition received (both findings closed; no new source repair
  requested). Proceeding to the complete mandatory gate, then the
  authorized native qualification.
- Downstream stages run INDIVIDUALLY at HEAD ee00ec1 (none touches the
  game, UMM, or the build manifest - verified by script inspection):
  Test-FixtureInventoryEvidence 3/3, Test-RestoreInstallLocal 16/16
  (rollback evidence recorded), Test-PublishReleaseGate 3/3. Logs:
  artifacts/gate-stage-*.log. Per the disposition these are their own
  receipts; the complete end-to-end Test-SourceOnly run still happens in
  the quiet window.
- Manifest note: a Build-Local at ee00ec1 produced a different DLL hash
  (ee189893...) than the reviewed 6eb58ff build (6fd7e91e...) - the build
  is not byte-reproducible across commits. Per the disposition, that
  rebuild is NOT the qualification candidate. The launcher stage's
  manifest check (manifest.commit == HEAD) is satisfied only by the
  final-HEAD procedure: when the owner's UMM window closes, the sequence
  is final HEAD -> Build-Local -> complete Test-SourceOnly end to end,
  and THAT build (with its hashes/MVID) is the qualified candidate.
- The owner's UMM process (PID 14008, opened 2026-09-29 12:38) remains
  running; the launcher guard is respected, polling continues.

## Session 10 checkpoint — 2026-09-30 — COMPLETE mandatory gate PASS on the frozen candidate

- The owner closed UMM; the recorded quiet-window procedure ran exactly:
  final HEAD d3e515c -> Build-Local (manifest commit == HEAD, validated)
  -> complete Test-SourceOnly.ps1 END TO END, first time with the launcher
  stage included.
- Candidate identity: HEAD d3e515c2cdcff5ea7c49dfd19b385df45824ab28;
  DLL sha256 2ad99629542526453071b3f29a7d238fd3fb9cd8ef86b01db810eeb160401fb6;
  package sha256 4f522eb4a0f4ac9a5ba4d25bfb92cd86d2b2391a6b1c1adf401772f95bca5820.
- ALL stages PASS (artifacts/gate-final-complete.log): source validation
  42/42; protocol 384/384; runtime harness 38/38; package validation 4/4
  (candidate hash); deployment WhatIf purity 5/5; LAUNCHER -File WhatIf
  purity 12/12; fixture inventory 3/3; Restore-InstallLocal 16/16;
  guarded publisher gate 3/3; Source-only suite PASS=1 FAIL=0.
- Exact next action: the authorized live qualification batch on this
  frozen candidate through the dispatcher (E18 Share alone AND
  Share+Powerful Change in both execution modes with observed native
  spending, target effects and plain-cast isolation; E19 combined
  reservoir; E03 route smoke; scroll-frame and right-click judgment from
  presented frames), then the E01-E27 matrix and verified private
  delivery. Prior beta package 214b795b...8b20564 remains untouched.

## Session 10 addendum — freeze record + live-batch implementation map

- FREEZE RECORD for the gate-passed candidate:
  runtime-backups/qualification-frozen/d3e515c2cdcff5ea7c49dfd19b385df45824ab28/
  (commit d3e515c, package 4f522eb4... lowercase, dll 2ad99629...,
  MVID 722e3a6a-29b3-4269-a1f5-f40f585769e7, package bytes copied and
  re-hashed to match). All later E-batch runs pin this identity.
- Live-batch implementation map (next work block; new scenario source is
  REQUIRED - the existing drivers have no Share gesture):
  1. Scenario pair `live-share-qual-select` / `live-share-qual` in
     RuntimeTestProtocol.IsQualificationScenario + launcher ValidateSet.
     The select run drives PRODUCTION commands on the Advanced fixture:
     SelectGraphBuff/Caster/Source -> ToggleDraftTargetingModifier(Share)
     -> AddGraphCasting(ally); records the compiled projection (strategy
     ProviderDirectRuleCast or NativeCommandRequired per the installed
     contract), the reservoir demand, and the target identity; submits
     nothing. E19 variant additionally selects Powerful Change on the
     casting (ToggleFocusedEnhancement) for combined-demand accounting.
  2. The qual run is allowance-bound (schema-5 pattern from
     New-KbpRunAllowance): binds the select run's ordered projections +
     working save + frozen identity; armed submission through the
     production Apply path; observes the ally effect, the Arcane Reservoir
     AND native-slot spending from a fresh discovery read, then performs
     one plain ordinary cast to prove toggle-state isolation (no residual
     arming) - in BOTH instant and animated modes.
  3. Protocol tests for the new contracts in the source-only suite; then
     Build-Local + COMPLETE Test-SourceOnly at the new commit; a NEW
     freeze record for that commit; dispatcher jobs (instant + animated)
     through dispatch/build-jobs.ps1 with the new hashes; unattended runs;
     evidence to the E01-E27 matrix (E16-E20 rows) plus the E03 route
     smoke, scroll-frame and right-click judging runs.
  4. Then the verified private delivery (unique everyday-use filename;
     prior beta 214b795b...8b20564 untouched).
- Tree remains clean at the gate-passed candidate; no source work started.

## Session 10 addendum 2 — SharedPersonal recipe design (pinned, not yet implemented)

Concrete design established by reading the recipe/driver framework (next
work block implements exactly this):

- Recipe id `shared-personal` in CastingQualificationRecipe: IsKnown true;
  ForecastSteps 2; MinimumCastings 2; NOT group, NOT two-phase, NO disable
  step (sequences like zero-cost-mixed's plain flow, two castings).
- SelectSharedPersonal(inputs, campaignId):
  1. Share snapshot = first inputs.Enhancements with AffectsTargeting and
     EnhancementId prefix "share-transmutation|" (rejection reason
     otherwise: no-share-snapshot). Caster/whitelists/reservoir pool from
     it; recipients from the registered Share modifier's capability (find
     inputs.TargetingModifiers ShareCastingModifier instance - expose a
     read accessor if needed) or structurally (targetable, friendly, alive,
     conscious, != caster, without the effect).
  2. Provider option: caster + selected ability guid in the snapshot's
     AbilityWhiteList + spellbook in SpellbookWhiteList + personal
     (ReachableTargetIds == [caster]) + DirectRuleCast base strategy.
  3. qual-cast-1 = shared casting: that option, ally target,
     TargetingModifiers [share-transmutation enabled];
     qual-cast-2 = plain isolation casting: a verified-free plain buff from
     EligibleOptions (zero-cost-mixed rules) on a fresh recipient.
  4. Forecast both (CastingQualificationForecast.Project); require step 1
     Ready with the share enhancement id among applied ids, an
     EnhancementPool line on the reservoir pool, and the strategy the
     installed contract selected (ProviderDirectRuleCast when the direct
     provider id is present, else NativeCommandRequired); step 2 plain.
- Driver: author step 1 through the PRODUCTION graph commands
  (SelectGraphBuff/SelectGraphCaster/SelectGraphSource ->
  ToggleDraftTargetingModifier(share) -> AddGraphCasting(ally); verify the
  persisted record carries the per-casting modifier selection), step 2 via
  the driver's ordinary add path; judge: ally effect present, Arcane
  Reservoir pool AND the native slot decremented exactly the reserved
  amounts (fresh discovery read), plain step 2 executes normally (lease
  restored - no share arming on the plain cast), toggle ends in its
  pre-run state.
- Launcher: add the recipe to the -Recipe ValidateSet; allowance schema-5
  binds the ordered forecast projections generically (verify only).
- Then: protocol tests for SelectSharedPersonal (synthetic inputs with a
  Share snapshot + modifier, mirroring the existing recipe tests);
  Build-Local + COMPLETE Test-SourceOnly at the new commit; NEW freeze
  record; dispatcher jobs instant+animated; E18/E19/E20 evidence.

## Checkpoint 2026-10-02 (stopping point) — everyday-use v1.2 candidate 3c1c5d4

- Branch: codex/kingmaker-buff-planner-everyday-use; HEAD
  3c1c5d4a5193d3d84aa205e234c0a9b09b4face7 (pushed through the guarded
  helper at this stopping point).
- Candidate identity: package Sha256
  1b6d67c0f7fd5ba8ba8d4a9047073500e0a5c3e01a76851c6e13ae410a2d5665; DLL
  c727c5e2565adff320d9c53a313e815f57c479e9d198dcb6188542214462f7a3; MVID
  6fb77f64-c7f7-4fbb-8340-5e6ca6c839f6; freeze record
  runtime-backups/qualification-frozen/3c1c5d4.../FREEZE.json (bytes
  copied + verified). Prior candidate 8a53ced8 (its own full gate PASS)\  also remains frozen with its r12 partial evidence.
- Full gate PASS at this exact tree: artifacts/gate-3c1c5d4.log (source 42,
  protocol 390, harness 38, package 4, deploy WhatIf 5, launcher WhatIf
  12, fixture 3, restore 16, publisher 3).
- Defects found and repaired across r6-r12 (each with a source
  regression):
  1. r6: the launcher's UMM-dismiss escape raced the host's programmatic
     overlay close and opened the native Escape menu behind the
     workspace; the fullscreen veil absorbed the cold-moon click. The
     scenario now probes EscMenuWindow and closes it physically.
  2. r7: the veil probe used activeInHierarchy (the hidden window keeps
     its GameObject active) and the recovery escapes oscillated the
     menu; the probe now reads UIWindow.IsShow (beta-a4f78d6fr7).
  3. r8: the moon click reached the run service and was refused by the
     runtime-test session's native-casting lock - the casting-first
     route had no allowance exception. Added the parallel single-use
     grant chain (CastingFirstPlanDigest/CastingFirstCastGrant/
     CastingFirstAllowance; AllowanceBoundCastingDispatchBoundary;
     launcher -CfAllowancePath/-PhysicalExpectation; allowance kind
     cf-physical; jobs ui-phys-select -> allow-phys -> ui-phys-cast).
  4. r8: the graph renders the SELECTED source's castings, so the seeded
     chip was invisible; the seed now selects its own source (pure
     browsing command).
  5. r10: the host's request validation demanded the physical scenario's
     exact parameter set and rejected the new physicalExpectation member
     at boot ("Runtime request rejected: invalid-request:live-save-
     parameters" in output_log; the game sat behind the UMM overlay
     while the launcher timed out). The members are listed with their
     own strict rules; the physical scenario got its request-contract
     test (beta-f1d957efr10-phys-sel-01..03 evidence).
  6. r11: the launcher's post-run judge still demanded the pre-v1.2
     classic gesture set and rejected a perfect selection run
     (beta-f0cf4f16r11-phys-sel-01: zero violations, chip inspected,
     lock-refused press). The judge now covers the six cf-* actions, the
     conditional pre-steps, and both moon expectations; the launcher
     WhatIf fixtures cover both (plus the CastingActions meta-check).
- Environmental events (not candidate defects): r10 w1080 Ctrl+C'd by
  the owner mid-boot; beta-f1d957efr10-phys-sel-02 abort not honoured
  (game closed gracefully, transaction restored); r12 w1080-01 hung at
  exit after a clean result (result committed; process terminated as
  the bounded last resort after WM_CLOSE was ignored; restoration
  hash-verified).
- Owner policy change (2026-10-02, written mid-mission): the dispatcher
  no longer holds on an RDP viewer. It runs on ANY Active session of the
  pinned account; the owner holds dispatch with a dispatch\owner-pause
  flag file (absent = unpaused). A self-clearing 3-minute input-idle
  wait remains because Win32 foreground activation - required by the
  hover probes' mouse-move delivery - is denied under an RDP-attached
  session even when input is idle, and succeeds on the physical console
  (proven by r12 w1080-02/-03 failing exactly and only at the hover
  phases after every PostMessage-delivered action passed). The two
  hover-dependent jobs (ui-windowed, ui-advanced) are queued as
  CONSOLE-REQUIRED at the end of the batch; everything else runs under
  RDP. KBP-ConsoleAttach v2 is unchanged.
- Jobs: r12 partial (beta-8a53ced8r12-reload-01 done+verified; the rest
  interrupted by the RDP foreground denials above). r13 is BUILT on the
  frozen 3c1c5d4 candidate (dispatch/jobs.json, run IDs
  beta-3c1c5d4ar13-*) and deliberately NOT dispatched at the owner's
  2026-10-02 stopping-point request.
- 7. Foreground activation under RDP (r12): plain SetForegroundWindow is
  denied by the OS foreground lock under an RDP-attached session even
  when input is idle, so every verified physical input failed closed.
  With the owner's explicit authorization the launcher now attaches to
  the foreground/target input queues, restores a minimized window,
  activates and detaches - no synthetic shell input; every caller still
  verifies the foreground target (commit 3c1c5d4, gate PASS).
- Stopping point: guide updated (autosave/moon wording, Share row),
  docs/E01-E27-ACCEPTANCE-MATRIX.md written from actual evidence with
  honest NOT-RUN cells, this journal updated, AUTONOMOUS-RESUME/BLOCKERS
  updated, all pushed. Remaining: dispatch r13, fill the matrix cells,
  private delivery with verified bytes and retrieval instructions.

## Checkpoint 2026-10-03 — Claude takeover: r13-r15, D1-D13 + H1-H5, delivered candidate 8d7681d

- Branch `codex/kingmaker-buff-planner-everyday-use`; delivered (tested) source
  commit `8d7681d03752f3f7170f25f7d45029f71c46a884`, pushed through the guarded
  helper. Version string 0.2.0-rc6 (unchanged development convention; builds
  are told apart by commit, hash and MVID). Records commits follow on top
  (documentation only; no code change after the tested commit).
- Candidate identity (Build-Local at 8d7681d, `artifacts/build-local-8d7681d.log`):
  package `5b24e2eafee69b18898894b6e9a5cfb9b2c8e625a561494cb2234766097d8d17`,
  DLL `deee7b1de54daee9e890f6680c8e0d4db09674b12c394e2d2d6c2d3e460cf65b`,
  MVID `1e762004-8200-430e-853e-d61456a627ae`; frozen with byte-verified copies
  under `runtime-backups/qualification-frozen/8d7681d0.../FREEZE.json`.
- Full mandatory gate at that exact tree, `artifacts/gate-8d7681d.log`: source
  validation 42/42, protocol 398/398, runtime harness 38/38, package 4/4,
  deployment WhatIf 5/5, launcher WhatIf 13/13, fixture 3/3,
  Restore-InstallLocal 16/16, guarded publisher 3/3. Earlier gates:
  `gate-9b788e8.log` FAILED (launcher WhatIf meta-check still pinned six
  gestures); `gate-bff840a.log` PASS.
- Gate timing: ~4 h, almost all in four lab-wide purity windows (deployment 1,
  launcher 3). Before each full gate the launcher WhatIf logic was validated
  in ~150 s with a temporary, uncommitted copy whose purity windows run their
  action directly (hidden via .git/info/exclude, deleted afterwards).

### r13 (bound to 3c1c5d4, dispatched at the start of this session)

- 24 jobs done and verified: reload-01, imp-01, the finite (instant,
  animated), group, enhanced, rod-extend and ability-pool chains with their
  inspections and selections. This is PRIOR-BUILD evidence (3c1c5d4).
- `ui-phys-select` (beta-3c1c5d4ar13-phys-sel-01): in-game PASS; the
  launcher's own judge threw reading the absent `expectedScreen` of an
  owner-display request under strict mode. Reconciled (failed-reconciled),
  repaired in a6c8b95 with WhatIf owner-display cases (a mutation run of the
  old judge reproduced the throw).
- Share chains (12 jobs) deferred: the r13 harness could not express the
  shared recipes (B1-B6 in 45c46c6).
- `ui-windowed` (beta-3c1c5d4ar13-w1080-01): every product assertion PASS;
  hover sweeps 8-10 hit nothing. H1 (below). Reconciled; `ui-advanced`
  deferred to r14 (same input path, changed UI). Restoration verified after
  every run (transactions 344/344 Restored, no KBP/Gunslinger locks, no
  Kingmaker, protected saves clean).

### Defects found and repaired (each with a regression)

- D1 settings page offered a Classic/casting-first toggle calling casting-first
  "experimental" and asking for acceptance -> PlannerSettingsText (one-way
  switch only from a stored Classic choice). e185cc4.
- D2-D5 Accept/Save ceremony wording in the footer readiness line, mode
  toggle, HUD tooltips and refusal messages. e185cc4.
- D6/D7 footer save status was set once at construction (stale "saved",
  raw machine strings, overlapping the budget line) and no recovery action
  existed -> live Saved/Saving.../Not saved with Retry save / Reload. e185cc4.
- D8 the HUD gear ran Long; D9 Run caption. e185cc4.
- D10 the Escape that closed the planner also reached the native
  `EscPressed` binding (the game menu opened under the closing planner;
  phys-sel-01 ended in EscMode) -> the planner marks Escape taken and the
  InputMatched prefix suppresses EscPressed (assembly-backed IL check of
  binding 27/EscPressed). d49f15a.
- Share harness B1-B6 + finite slots + shortage step + preview/persistence/
  draft-disarm checks (the shared recipes could not run). 45c46c6.
- E12 cold moon: the physical run now presses the moon BEFORE any planner
  session exists, from a plan an earlier (throwaway) session stored with
  Long AND Important castings; judged: Long only, once, under a consumed
  single-use grant, effects and costs observed, editor never opened, clean
  close. 0ee5fa0.
- E02/E26 import: ambiguity kept (every Automatic-caster casting a Draft with
  no caster), a fresh session from disk equals the imported intent with no
  re-import, exactly one byte-exact archive, repeated after close. fe82855.
- D11 the right-click description panel NEVER rendered (SetAnchors edge
  insets on a point anchor: width -1280, height 0; Close button the same;
  content had no layout height). r11 and r13 physical-cf-inspect.png show
  only the dim overlay; the old record judged activeSelf, so the old matrix
  marked E05/E06 PASS wrongly. Rebuilt on the standard scroll view; the
  physical run now judges on-screen size, native text equality, a physical
  wheel over the description that must not move the graph, and a labelled
  long-native-text probe the wheel must scroll; the launcher re-reads it.
  268e291 (with a legible header mode label).
- H1 (harness) the launcher stretched Unity coordinates over the client; on
  the owner's new 1920x1200 RDP desktop Unity letterboxes a 1920x1080
  surface (60 px bars; every sample: unityCursor = 1200 - clientY - 61) ->
  aspect-preserving mapping + mapping in each ack; WhatIf compiles the
  launcher's own helper and checks the observed geometry. 9b788e8.
- H2 (harness, NOT repaired) the "windowed" transaction writes Unity
  FullScreenMode 0 = ExclusiveFullScreen; every w1080 run (r10-r13) reported
  fullScreen=True. Evidence is labelled 1920x1080 fullscreen; windowed is not
  claimed (consistent with checkpoint 5).

### Rejected theories

- "Hover under RDP fails because foreground activation is denied": not this
  time - every hover action was delivered and acknowledged; the misses were
  geometric (H1).
- "The w1080 run is windowed": Unity says fullscreen in every run (H2).
- "E05 passed in r11": the frame shows no panel (D11).

### r14 (bound to bff840a, gate PASS artifacts/gate-bff840a.log, pushed)

- done and verified: beta-bff840a2r14-reload-01, -phys-sel-01 (cold moon
  refused by the lock; the description panel now visible: 760x520, body equal
  to the native Resistance text, long-text probe scrolled 1.0>0.975, graph
  unmoved, Escape closed description then planner, game menu stayed closed),
  -imp-01 (ambiguity kept, fresh-session reconstruction equal, one archive),
  -insp-shared-personal, -sel-shared-personal (Brown-Fur Transmuter -> ally,
  Share intent persisted, preview left the caster unchanged), -insp-finite.
- failed-reconciled (no game launched in either, nothing staged):
  allow-phys - H3, the cf-physical writer still demanded the pre-v1.2
  seed note; cast-shared-personal-instant - H4, the shared-personal purpose
  was 441 characters against the launcher's 400 bound.
- Found in the r14 frames/records: D12 (description titled "#1 heighten-0",
  the provider key's last segment) and D13 (graphWheelEvidence
  not-applicable:no-overflow in r11, r13 and r14 - the graph never overflowed,
  so physical graph scrolling had never been demonstrated). Also the digest
  record counted every routine's castings, so the grant cap was looser than
  Long.
- r14 stopped between jobs with the dispatcher's owner-pause hold (set and
  removed by me, the running job finished first); the remaining 32 jobs
  deferred so every native result is produced on the repaired candidate.
- Repairs: 648608f (D12 native spell title; D13 Short routine seeded with 14
  parallel castings, Short tab clicked physically, only a real scroll passes,
  frames before/after; H3 typed cold-seed evidence; exact Long grant cap) and
  8d7681d (H4 shorter purpose, writer-side 400 guard, WhatIf writer cases for
  both shared recipes in both modes - the old writer fails them). Protocol
  398/398; fast launcher WhatIf 13/13 at 8d7681d before the full gate.

### r15

All 41 jobs done and verified on 8d7681d (`dispatch\jobs.r15-final.json`;
run ids `beta-8d7681d0r15-*`; transactions 380/380 Restored afterwards, no
locks, no Kingmaker, Gunslinger ended/restored, protected saves clean in
every run). Highlights:

- phys-cast-01 (E12): cold session, editor never opened, allowance valid with
  a cap of exactly 1, grant consumed after 1 attempt, exactly one Long run
  (completed, 1 submission, seed-long-1 EffectConfirmed), Long effect landed,
  Important and the 14 Short castings untouched, editor stayed closed; then
  the Short tab, the graph wheel (1.0 -> 0.771), the right-click description
  ("#1 Resistance", native text), its long-text wheel and the two Escapes.
- Share (E16-E20), Instant and Animated: the personal transmutation landed on
  the ally through the Brown-Fur provider transaction once; spontaneous-4
  slot 4 -> 3; reservoir 16 -> 15 (Share) or 16 -> 14 (Share + Powerful
  Change, Str +6 instead of +4); the plain witness cast spent a slot and no
  reservoir; the shortage step refused the routine whole with nothing spent;
  caster toggles identical before and after every step.
- Finite (both modes): in-flight Stop honest, repeat harmless, recast exact;
  group, enhanced, rod-extend and ability-pool chains PASS; reload-01 and
  imp-01 PASS; w1080-01 (fullscreen, H2) and adv-01 PASS including hover
  ownership and the Advanced global-accounting proof (6-5-6, rod 3-2-2-3,
  atomic refusal observed).
- Dispatch note H5: allowance jobs reused the same run id in every batch, so
  r13/r14 claim files blocked r15's claims; the stale `allow-*` claims were
  archived (not deleted) to `dispatch\claims-archive\allowance-claims-before-r15`
  after a graceful `stop`, and `dispatch\build-jobs.ps1` now makes allowance
  run ids batch-unique (dry-built; jobs.json untouched).
- r15 desktop was 1920x1080 (acknowledgements record bars=0,0), so H1's
  letterbox mapping was not exercised live; its WhatIf regression covers it.

### Delivery (2026-10-03)

- Private draft release 399014941 (draft, no tag created, not merged): asset
  `KingmakerBuffPlanner-0.2.0-rc6-everyday-use-v1.2+8d7681d0.zip` (id
  607817987) uploaded from the frozen bytes, downloaded back and verified
  (size, package, DLL in ZIP, MVID, embedded commit/version, entries); the
  prior beta asset (214b795b..., 661250 bytes) re-downloaded identical before
  and after. Receipt: `docs/evidence/everyday-use-v1.2-delivery-receipt.md`.
- Draft notes and title updated. A REST PATCH of title/body without
  `tag_name` reset the draft's planned tag name to an `untagged-...`
  placeholder; restored at once to `v0.2.0-rc6-casting-graph-preview`
  (target main, still a draft, no git tag, nothing published). Retrieval by
  that tag name re-checked afterwards (701341 bytes, package hash equal).
- The matrix is rebuilt on the ORIGINAL E01-E27 rows; every native verdict
  cites r15 runs on the delivered candidate.
- Final lab state: no Kingmaker, dispatcher stopped (no live claim), all
  transactions Restored, no KBP/Gunslinger locks, Mods restored by each run's
  transaction, protected saves clean, owner-pause/stop flags absent.



## 2026-10-07 — WP2A implementation checkpoint

Focused branch codex/kbp-not-ready-deep-linking-2026-10-07 starts at current origin/main b707c1f47859f2ecae517b2cd162d20ca18c7583; version remains 0.3.0. Original checkout/WP1 preserved. Shared structured blockers, canonical focus, transient navigation, repair recomputation and measured one-shot reveal implemented. Focused regressions PASS=11 FAIL=0; source validation PASS=42 FAIL=0; production build PASS=1 FAIL=0, no warnings. Candidate/runtime identity is not yet frozen. Commands, development DLL hash, rejected approaches, ownership audit and exact next action are in docs/WP2A-NOT-READY-NAVIGATION.md. Discovery/casting contracts and native coverage remain unchanged. Next: blocked-only physical scenario, complete mechanical gate, clean candidate and guarded HUD reveal qualification.

## 2026-10-07 — WP2A guarded scenario checkpoint

Branch codex/kbp-not-ready-deep-linking-2026-10-07, HEAD before checkpoint
d339811c44c6a8ae74c0d76ece8642f84b68d104, version 0.3.0, focused worktree
dirty. Focused C# PASS=14 FAIL=0; prior complete C# PASS=411 FAIL=0;
independent physical evidence gate PASS=18 FAIL=0; source validation
PASS=42 FAIL=0 and production build PASS=1 FAIL=0, no compiler warnings.
The blocked-only physical fixture extends the guarded existing scenario
and cannot carry a casting allowance. Exact commands, push helper hash,
rejected charter annotation and next action are in
docs/WP2A-NOT-READY-NAVIGATION.md. No runtime, install or save mutation.
Next: complete source/mechanical gate on committed clean tree, clean
candidate identity, guarded physical HUD/viewport qualification.
### WP2A reachability checkpoint, 2026-10-07

Branch codex/kbp-not-ready-deep-linking-2026-10-07; pre-commit HEAD
8ec8cbf00c2030e4b86b8b0424795a8f816a37ce; version 0.3.0.
Real compiler/session regression proved a missing catalogue reveal target
when a saved blocked buff disappears from discovery (14 pass / 1 expected
failure). Focused repair: unavailable selected row and atomic geometry
preflight, with no authoring/readiness change. Retest 15 pass / 0 fail;
production validation 42/42 and build 1/1, no compiler warnings.
Evidence, development hash, rejected theory and exact next action:
docs/WP2A-NOT-READY-NAVIGATION.md. Full gate restarted for the new candidate;
runtime visibility and restoration qualification remain pending.
### WP2A structured-open checkpoint, 2026-10-07

Branch codex/kbp-not-ready-deep-linking-2026-10-07; pre-commit HEAD
c7c3600fde5bb0b25a7f2b580dc9ea76eb095817; version 0.3.0.
HUD auto-opening now consumes structured casting blockers directly;
global opening policy is preserved. Real-gate/presentation-independence
regression passes; focused suite 15/15, no compiler warnings.
Prior full gate's completed components: 413/413, 38/38, 18/18; archival
comparison stopped to qualify the final committed contract.
Evidence and exact next action: docs/WP2A-NOT-READY-NAVIGATION.md.
### WP2A last-problem lifecycle checkpoint, 2026-10-07

Branch codex/kbp-not-ready-deep-linking-2026-10-07; pre-commit HEAD
7a63d6b6794f7259a7d123be4ab9936ec33073c0; version 0.3.0.
Real-service changing-resource regression reproduced an incorrect middle
selection after repairing the last problem: 14 pass / 1 expected failure.
Navigation now selects the new last even when new blockers appear.
Focused retest 15/15, no compiler warnings. No runtime mutation.
Checkpoint, rejected assumption and exact next action:
docs/WP2A-NOT-READY-NAVIGATION.md. Complete source/runtime qualification
remain pending on the newly committed candidate.
## Checkpoint: first physical run and verifier contract repair

Branch codex/kbp-not-ready-deep-linking-2026-10-07; exact HEAD
783af83684146cbbd9abda13e5ac62dd3818fdf8; version 0.3.0.
The clean candidate completed scripts/Test-SourceOnly.ps1 with zero failures:
42 source / 413 C# / 38 filesystem / 18 problem evidence / 4 package /
5 deployment purity / 13 launcher purity / 3 fixture inventory /
16 rollback / 3 publisher-gate checks; suite PASS=1 FAIL=0.
No compiler warnings. Evidence: artifacts/wp2a-source-gate-5.log.
The archive comparisons read eight snapshots totalling about 322 GiB;
their assertions and targets were unchanged.

Build-Local after the full gate reproduced ZIP
d843cab807272c9702d8d4f86bc62827c525f15e13aa0b90f2b491121eb068b9,
DLL 8358d91b7d5839ef9d159a785ded467c58ee7c0865eaa4ea151946ac65f829d0,
MVID 89113394-8e2d-42d3-bd33-eac7eb9701e5. Clean build log:
artifacts/wp2a-final-build-783af83.log; manifest under artifacts/local-runtime/0.3.0.
This identity is preserved under artifacts/qualified-wp2a-783af83.

Exact scenario WhatIf passed, with no mutation. After the lab's measured
180-second input-idle guard and the owner's "Use the next idle window"
instruction, the owned launcher ran live-workspace-physical,
PhysicalExpectation problems, full-user, Automation, DisplayMode owner,
instant, timeout 1200, run wp2a-783af83-problems-01. No allowance was supplied.

Game result PASS; physical record violations empty. Physical moon opened a
cold closed planner at Long / Resistance / Linzi -> Hedwirg. The first late
Draft wp2a-blocked-late began masked offscreen; measured graph scroll moved
1.0 -> 0.115682006. Chip point (937.504,147.660172) on a 1920x1080 surface;
visible fraction approximately 1.0. The catalogue row and Long tab were
onscreen, inspector was at top, and the visible reason was:
"Not ready: this casting is a Draft; finish its choices and mark it Ready".
Actual Next and Previous clicks showed 1 of 2 -> 2 of 2 -> 1 of 2, with
correct boundary controls. Screenshots problem-1/2/3.png were visually
inspected (first at this checkpoint). Nested Escape cleared inspection,
then closed the planner and released the input lease. Document/profile,
all resource/effect signatures, Undo and review authorization stayed
unchanged; dispatch attempts and runs started both zero.

Outer orchestration FAILED solely at independent verifier schema handling:
successful OS acknowledgements omit deliveryFailed; the session intent
signature is campaign + U+0002 + normalized profile JSON, not SHA-256.
The original failed completion is retained and is not reported complete.
Restoration verified, game exited, protected saves compared clean, allowed
changed saves empty, transaction Restored. Evidence:
C:/Dev/KingmakerBuffPlannerLab/runtime-evidence/wp2a-783af83-problems-01/.

File-backed regression reproduced rejection of the actual valid contracts.
After repair, Test-ProblemNavigationEvidence PASS=23 FAIL=0 and independent
recheck of the original physical record PASS=1 FAIL=0
(artifacts/wp2a-actual-evidence-schema-green.log). Invalid/empty/unstructured
signatures and failed physical deliveries remain rejected. Exact string
equality and every visibility/native/save assertion remain mandatory.
Production C# is unchanged by this verifier repair.

Rejected assumptions: successful acknowledgements contain a false failure
flag; intent signatures are hashes; a profile signature is unprefixed JSON.
The verified ProfileIntentSignature implementation defines the representation.

Uncertainty: a fresh complete outer orchestration on the corrected verifier
is still required. Exact next action: commit the harness regression/repair,
build its prerequisite package, run the unchanged complete source gate to
zero failures, rebuild the clean candidate, repeat the physical blocked-only
scenario at the next measured eligible idle window, verify all restoration
and protected saves, then record/push the final evidence. No other package,
PR, merge, tag, release or permanent installation.

## Checkpoint: shared-lab qualification overlap, 2026-10-08

Branch codex/kbp-not-ready-deep-linking-2026-10-07; exact HEAD before this
documentation checkpoint 0d730845cb17e81a8279f405d11b0fd3f639ee68;
version 0.3.0; remote main remains b707c1f47859f2ecae517b2cd162d20ca18c7583.
The tracked worktree was clean and the focused remote matched HEAD at the
continuation audit. No Work Package 1 changes or other work package.

Command: scripts/Test-SourceOnly.ps1 under Windows PowerShell 5.1.
Gate 6 (artifacts/wp2a-source-gate-6.log) was interrupted, wrapper exit
1073807364, during launcher archive purity; the gate did not complete.
Gates 7 and 8 (matching numbered logs) each passed source 42 / C# 413,
then refused a foreign Kingmaker process and exited 1.
Gate 9 (artifacts/wp2a-source-gate-9.log) passed source 42 / C# 413 /
filesystem 38 / problem evidence 23 / package 4, then deployment WhatIf
refused foreign Kingmaker PID 11240; exit 1. No compiler warnings.
These are incomplete qualification attempts, not full-gate passes.

The unchanged full gate previously passed at clean 783af83 with suite
PASS=1 FAIL=0 (artifacts/wp2a-source-gate-5.log). Its archive checks read
eight snapshots, about 322 GiB, in approximately six hours. The Gunslinger
lab's repeated launches make brief idle gaps inadequate. No assertion,
archive target, safety policy or ownership control was weakened.

Current prerequisite build on clean 0d73084:
artifacts/wp2a-prerequisite-build-0d73084.log;
source PASS=42 FAIL=0 / build PASS=1 FAIL=0 /
package PASS=4 FAIL=0 / local build PASS=1 FAIL=0.
ZIP 842999863887d09b329c335196986dc6d299ae56486655bf0d2825dc4b1fc77f;
DLL e78d0df1fb566d4dfa3edb6060d07f08455b6ebe86143264b6389808635c9a0f;
MVID a7ae5eb7-d2ad-4b2c-ab36-25f1a1db3a15.
Manifest: artifacts/local-runtime/0.3.0/
KingmakerBuffPlanner-0.3.0-local-runtime.zip.build-local.json.
This prerequisite is not the final post-gate candidate.

The earlier physical run and its original failed outer completion are
preserved under C:/Dev/KingmakerBuffPlannerLab/runtime-evidence/
wp2a-783af83-problems-01/. Its game PASS, actual visible card/reason/
Problem 1 of 2, physical Next/Previous/Escape, exact intent/profile equality,
zero dispatch and unchanged native signatures remain evidence. The
corrected independent recheck passed; the failed completion was not edited.
Restoration verified and protected saves compared clean. Continuation
audit found every planner deployment transaction Restored (399).
No new physical trial or live deployment occurred during these overlaps.

Rejected assumption: a short gap between foreign trials is enough for
the full archival purity gate. Uncertainty: when the other lab will finish,
and whether fresh complete orchestration will pass on the corrected
verifier. The owner's instruction remains "Use the next idle window".

Exact next action: preserve both labs' legitimate state; wait for sustained
quiet without foreign ownership; build a clean prerequisite for the
documented HEAD; complete unchanged Test-SourceOnly with zero failures;
build the final clean candidate and record its exact identity; run the
guarded blocked-only physical scenario after measured input idle >=180s;
verify actual visibility, no native effects or debits, complete outer
orchestration, exact restoration and protected saves; record final evidence
and guarded-push the clean branch. No PR/merge/tag/release, permanent
installation or later work package. Current runtime qualification remains
pending.

## Checkpoint: gate 10 refused by foreign runtime; handoff remains pending

Branch codex/kbp-not-ready-deep-linking-2026-10-07; exact pre-documentation
HEAD f031f87e71aca99c09118495b9659e24bdcaace1; version 0.3.0.
That commit was clean and pushed using the owned helper. Documentation
validation PASS=42 FAIL=0; guarded push helper PASS=6 FAIL=0.
Logs: artifacts/wp2a-continuation-doc-validation.log and
artifacts/wp2a-continuation-guarded-push.log.

After twenty observed quiet minutes, unchanged scripts/Test-SourceOnly.ps1
started at 2026-10-08T16:02:37.8228860Z under Windows PowerShell 5.1,
PID 8828. Source PASS=42 FAIL=0; C# PASS=413 FAIL=0; filesystem PASS=38
FAIL=0; problem evidence PASS=23 FAIL=0; package PASS=4 FAIL=0.
At the deployment WhatIf boundary the guard refused foreign Kingmaker
PID 5420. Wrapper exit 1; complete gate NOT passed. No compiler warnings.
Evidence: artifacts/wp2a-source-gate-10.log and
artifacts/wp2a-source-gate-10-start.json.
The foreign lease identified
runtime-20261008T163555Z-c8ea60b6503940a6b04467deafc9d927.
No new WP2A live deployment, physical input or save mutation occurred.

Clean prerequisite identity, not a final qualified candidate:
commit f031f87e71aca99c09118495b9659e24bdcaace1;
package artifacts/local-runtime/0.3.0/KingmakerBuffPlanner-0.3.0-local-runtime.zip;
ZIP 249b2d5a10e233b412285af36a31fe07716c9fdd08a1696123968246a53a5449;
DLL ae95357a5699ec38fd149f0416828756e0d6567cd1cbb483ac5ebc43242bb4b7;
MVID f0ca5ab8-0325-41c7-9781-b08df7b4dc8c;
manifest at the package path plus .build-local.json.
Build log artifacts/wp2a-prerequisite-build-f031f87.log:
source 42 / build 1 / package 4 / local package 1, all zero failures.
Production C# remains identical to the fully source-qualified 783af83.

The preserved first physical record contains exact before/after document
equality (15,082 characters). Its UTF-8 SHA-256 fingerprint is
e685c17f9a52edd1654e0b022934142fd8ef05c356783664ffdbf7462edcb262
both before and after; the actual signature remains campaign + U+0002 +
normalized profile JSON, not this reporting fingerprint. The profile file
SHA-256 stayed 46c5c9a25864a0990504a553995bc8188c8f492123edfb0861b4d8554cf8ddea.
Physical moon opened Long / Resistance / Linzi -> Hedwirg at
wp2a-blocked-late: chip (937.504,147.660172), visible fraction ~1.0,
catalogue (197.776047,626.4199), inspector at top. Graph 1.0 -> 0.115682006;
the chip was masked before reveal. Problem 1 of 2 -> 2 of 2 -> 1 of 2,
with correct boundary controls. Raw reason unresolved-saved-request was
translated to "Not ready: this casting is a Draft; finish its choices and
mark it Ready". Dispatch attempts/runs started 0; native signatures,
Undo and authorization unchanged. The original failed outer completion,
positive game result, independent recheck and verified restoration remain
separate facts. They are not promoted to a fresh complete run.

Self-review of the implementation:
1. No casting identity/order comes from BlockingReasons, ReviewReason or
   human-readable refusal prose. Existing global opening-category policy
   remains; it extracts no casting identity.
2. Structured CastingBlocker entries follow compiled execution order.
3. Disabled/already-satisfied omissions are outside the blocker list.
4. Planner and HUD use the same WorkspaceApplyResult/session Apply boundary.
5. FocusGraphCasting is the canonical source/routine/focus operation.
6. Selected filtered rows remain included; unavailable saved buffs retain
   a non-authoring reveal placeholder. Physical late-card reveal is proven.
7. Reveal is consumed once; unchanged refreshes preserve scrolling.
8. Manual selections, Done and nested Escape leave problem mode.
9. Navigation does not alter document/profile, Undo, save/review state or
   execution/resource state. Real-service regressions and physical equality
   cover these boundaries.
10. Global refusals create no casting navigation request.
11. Repairs recompile/regate; retain a remaining current blocker or move to
    the next/new last, and exit when none remain.
12. Ready Casts Only keeps the original omissions and enhancement policy.
13. A new successful submission clears pending navigation/reveal.
14. The first physical record has clipped screen points, substantial card
    overlap and inspected screenshots. A fresh complete candidate run is
    still pending; focus ID alone is not treated as visibility.
15. The previous live installation was restored; all 399 own deployment
    transactions were Restored at the continuation audit.
16. The WP2A physical trial compared protected/ordinary owner saves clean;
    no allowed changed saves, violations or blocking records. This source
    attempt made no live save changes.

Rejected assumption: a twenty-minute quiet interval proves the other lab
has finished. Uncertainty: a sustained installation window and a fresh
complete run on the corrected verifier. Implemented and regressed;
full source qualification of the current candidate and runtime
qualification remain pending. Not native-qualified, released or
owner-accepted.

Exact next action: wait for the other lab to finish or owner coordination;
do not seize its lease, kill its process or rerun between short gaps.
On a confirmed quiet window, build a clean prerequisite for the documented
HEAD, finish unchanged Test-SourceOnly with zero failures, build the final
clean candidate, record/freeze exact identity, run the guarded problems
scenario after measured desktop input idle >=180 seconds, verify actual
visibility and complete outer orchestration, restore/reconcile/protect
saves, record evidence and guarded-push. No PR, merge, tag, release,
permanent install or later work package.

## WP2A review correction — 2026-10-08

Branch codex/kbp-not-ready-deep-linking-2026-10-07; pre-correction HEAD
8d4e4f3c6f9810a1b02606f82bf1722f5256b9cf; version 0.3.0, no version bump.
Fixed reviewed P2 focus divergence: Duplicate and Reload leave problem mode;
refresh defensively restores a lost active problem focus through the canonical
FocusGraphCasting boundary and requests a single reveal. Fixed P3 wording:
known group origins are named; genuinely unresolved origins remain "group".

Five new real-service/temp-file regressions failed against the previous
production code (focused PASS=15 FAIL=5); final focused PASS=20 FAIL=0,
complete C# PASS=418 FAIL=0. No compiler warnings. Duplicate retains existing
autosave and one Undo operation; navigation adds no edit or write. Exact
commands, failures, evidence, rejected test assumption and full diff review
are in docs/WP2A-NOT-READY-NAVIGATION.md's engineering-review checkpoint.

Implemented and regressed, qualification pending. Production C# has changed,
so the old 783af83 complete gate does not qualify this correction. The other
lab still owns Kingmaker (18:27 UTC, PID 17384). No new live deployment/input
or save mutation; prior restoration and original failed outer completion
preserved. Next: clean commit/guarded push, clean prerequisite build, sustained
quiet window, unchanged full gate, final identity-bound build and fresh guarded
HUD trial, restore/protect saves and record evidence. No foreign interference,
PR/merge/tag/release/permanent install or later work package.

## WP2A pushed review fixes and qualification freeze — 2026-10-08T22:37Z

Checkpoint HEAD adbddd14d66861e26247ebb7e4f39158a2db7c6e,
fix(ui): keep blocked navigation aligned with inspector focus; branch
codex/kbp-not-ready-deep-linking-2026-10-07, base b707c1f47859f2ecae517b2cd162d20ca18c7583,
version 0.3.0. Clean/pushed verified. P2/P3 implemented and regressed:
focused 20/0, complete C# 418/0, source validation 42/0, no compiler warnings;
new tests red 15/5 before the correction. Owned push-helper checks 6/0;
transcript-backed guarded push PASS/up-to-date. Original stderr-wrapper
failure after a successful push is preserved and explained in the WP2A report.

Clean adbddd14 prerequisite: Build-Local source 42/0, build 1/0, package 4/0,
local 1/0. ZIP 8af5b5d887bff40ef1dea90d48e7c3e18398b04f9f5aa41d787b12f5f29199c0;
DLL caf1bc50e691ee846a185bcde8dd928b6622cc5251bf07d078a378445e72285a;
MVID 81b584b4-6fee-43eb-9f16-61a3984dcd17. ZIP/manifest/logs frozen at
artifacts/prerequisite-wp2a-adbddd1; f031f87 prerequisite preserved.
This is not final qualification. Exact commands/paths/hashes/rejected wrapper
assumption are in docs/WP2A-NOT-READY-NAVIGATION.md.

Owner answered "Keep waiting for the other lab to finish." Repeated foreign
launches after brief gaps are recorded in the ignored ownership-watch log.
At 22:37 UTC no lease/game was present, but there was no finish signal.
Rejected: quiet installation proves lab completion. No new full gate/live
WP2A run; no foreign change, physical input, save mutation or native claim.
Previous original outer FAILED trial is preserved; restoration/protected
comparison passed and 399 own transactions were Restored at the 18:37 audit.

This documentation freeze fixes stale resume actions before the final gate.
Next: commit/guarded-push, clean matching prerequisite, continue waiting; after
lab completion run unchanged full source gate (planned gate-11 log), post-gate
exact build, freeze artifacts/qualified-wp2a-review-final, fresh guarded
wp2a-review-final-problems-02 after actual input idle >=180 seconds, verify
screen/reason/navigation/unchanged authored and native evidence, complete
outer orchestration, restoration/claims/protected saves. Write final measured
handoff in the identity-bound generated evidence; leave the qualified clean
source commit unchanged so gate, build, runtime and pushed HEAD match.
At this snapshot: implemented/regressed; final source/runtime qualification
pending. No PR/merge/tag/release/permanent install/later work package.


## 2026-10-11 native UI review correction and bounded native actions

DATA/NUI feature branch `codex/kingmaker-buff-planner-native-ui-finish-2026-10-10`;
reviewed starting HEAD 0844421b222824acbc649773db51565dbc547431. Fixed the owner's
P2 stale refusal consumer at 3af7171a70f95ef13da3359245d00b030bc62843: native UI
uses KBP_NATIVE_UI_FIXTURE, other family cases retain their matcher, every child
must exit unsuccessfully. Actual shared -File path 8/0 (1.542 s), direct argument
checks unchanged 24/0 (0.263 s), syntax 3/0. No broad preceding work selected.

Clean source/build HEAD 673d1e3a62356af3d1b4d5dcbd19f233fd521734 adds native
Metamagic toggle/return observations, exact private mode getter, owned cleanup
and read-only key-route preconditions. Schema 3 requires them; schema 1/2 verdicts
retain their meaning. Test-Development -Only native-ui-record,native-window,
spellbook-handoff,native-source-tabs: source 43/0, builds PASS, C# 6/0 (7.712 s).
Guarded-push tests 6/0 (2.042 s). DLL ca3d6bc5a4a674397e1baab60601c972dc008086d93c247c7451ca97fb8a7250,
MVID a956e985-a762-4994-84e6-07f586a947ec, version 0.5.0, unpackaged/NOT_RUN.
Contract and validation logs are artifacts/native-ui-review-2026-10-11; final
publication receipt separates documentation HEAD from clean product source.

Rejected: direct argument PASS proves the older child consumer; restoring stale
producer prose; force=true proves physical dispatch; pause support proves a
paused switch; cleanup repairs an observed FAIL into PASS. Frozen 4dbfa33/package
and four original PASS receipts preserved. Its old gate was not polled or restarted;
completion is still unobserved after the prior one-time audit. Receipt stays PARTIAL.

Next: review the coherent diff and live prerequisite call graph; after verified old
gate exit/clean ownership at an explicit runtime boundary, select the smallest guarded
two-size native observation batch on exact clean candidate bytes and inspect captures.
Declare prerequisite cost first; no automatic broad campaign. Physical/paused/real
availability and fixture limitations are in the
[current review checkpoint](docs/NATIVE-UI-FINISH-0.5.0-REVIEW-CHECKPOINT.md).

## October 11 capture sequencing review correction (after 9dd8997)

Source7410f92604621aabfba97e26cb1c9f6f17044b63 holds fresh engine captures
through a later frame and complete readable PNG; following mode/popup/hover,
save and switch changes run in later steps. Ten-second timeout records failure
and preserves cleanup. Source43/0, builds PASS, selected C# 9/0 (5.108625s).
Build-Local package 4/0 validation, creation 1/0 (3.361913s); same DLL bytes as
focused build. ZIP 1d75a0038d2f99eaa55ebc9b774a2c9e72211e8af0991258fd24fd1728299088,
DLL 568dec0091a13f65cecfeb4a262c3f762cbae75b04dbfe996f437f97df65d1c6,
MVID 95959d77-29f9-488a-87cd-a55fb5ca5eb4. Packaged, NOT_RUN in game.

One-time 17:56Z audit established old frozen gate FAILED at the older
FileWhatIf:104 decision-refusal assertion, log last write 17:08:42Z; numeric
exit unrecorded. Original PID/owned children gone, no locks/foreign lease,
495 transaction statuses Restored; no cancellation or rerun. Fallback and four
original game/restoration PASS records preserved with their original identities.

A read-only 1,038-file manifest sample took 8.410868 s. Current 374,395 files across
required live-purity targets imply about 101 minutes for before/after manifests.
The selected two-size game batch is deferred beyond the ordinary 30-minute
ceiling; no live receipt reused, guard narrowed or watched path changed.
Rejected: larger pre-capture delay fixes an immediate subsequent mutation;
file existence proves capture completion; offline PASS establishes visual quality;
old aggregate failure invalidates or relabels the original separate game receipts.
Receipt remains PARTIAL. Exact records and next separately budgeted guarded
1920x1080/1280x720 batch followed by image review:
[capture checkpoint](docs/NATIVE-UI-FINISH-0.5.0-CAPTURE-CHECKPOINT.md).

## Human-feedback rc5 complete preparation and blocked live milestone — 2026-10-14

- Branch `codex/kingmaker-buff-planner-human-feedback`; product/observer/
  runtime-harness source `ec3d5f865707e540b00fccabd3f1a98f04aa3095`, version
  0.5.1-rc5. The product commit was guarded-pushed before the live attempt.
- Corrected the native planning sequence: two independent ordinary adds now
  precede explicit focus, a real `CanMoveLater` check, reorder and Undo. The
  shared regression passes the minimum three-recipient/one-seed and larger
  four-recipient/two-seed shapes and restores the initial plan signature.
- Added `windowed-1920x1200`, lock-time physical-display and game-settings
  snapshots, Unity/native/PNG dimension correlation, and restore-before-Mods
  verification. Changed user display state fails closed and is never rewritten.
- Focused results: display 10/0; launcher direct 28/0 and file arguments 8/0;
  relative/literal hash helper 8/0; selected development source 43/0, build
  1/0, behavior 32/0; package source 43/0, build 1/0, validation 4/0 and
  creation 1/0; guarded push 6/0; parsers and `git diff --check` clean.
- Local ZIP
  `artifacts/local-runtime/0.5.1-rc5/KingmakerBuffPlanner-0.5.1-rc5-local-runtime.zip`
  SHA-256 `63c12d519dd49d514f6ddd31ea0514b9a8af5644680aa1dde82ddc77e63bfb03`;
  DLL `8bbf4f1a515cdbd186f8cdd515250fd12c864d2f643a38945f84d786b61e9f92`;
  MVID `95f36b3c-7e36-4005-9880-898841e1fd72`; exclusive qualification freeze
  record `6db2544b9694a111359a6f9be062c7d9b05f89a26616fd73c2cacf59f2fa1ee2`.
- Owned operation `kbphf-rc5-20261014-01` ran 12:44:54Z–13:47:50Z and
  exited 1 in the first five-target purity phase. Its preflight measured
  physical 1920x1200 and revalidated `advanced-inspect-20260924-01`. After the
  expensive before-snapshot, the first 1920x1200 WhatIf measured physical
  1920x1080 and refused before deployment: `nothing was changed`.
- Classified as an external/environment display change during the prerequisite,
  not a product runtime failure and not a purity PASS. No retry, game launch,
  transaction, allowance, actual RunId, screenshot or policy cast occurred.
  Owner-context cleanup audit: no Kingmaker process, foreign lease, unresolved
  transaction, proposed RunId path or save violation; game registry remained
  the pre-existing 1920x1080 fullscreen values.
- Durable supervisor result/transcript SHA-256:
  `5b107665e748f54bbbb03ef50f1fdfb7a364d4de81a4856d229b3f90da540c6f` /
  `c237e0d39c156413c74598ffd80c0617be3e11d3edb82cca2b2c18defa4fa24b`.
  Exact evidence and rejected reuse are in
  `docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md`.
- Rejected: changing or overwriting the newer physical display state; retrying
  the failed purity window; treating source/package validation as purity;
  treating the absent game run as restoration, screenshot or policy evidence.
- Exact next action: owner restores and holds physical 1920x1200, then
  explicitly selects one fresh approximately 7 h 30 m two-purity/four-game
  batch with fresh RunIds. The failed 62m56s attempt is not reusable.

## Stable 0.5.2 publication - 2026-10-14

- Owner authorized default-branch merge and full release, selected stable
  0.5.2 or higher, and explicitly requested minimal testing rather than the
  multi-hour aggregate.
- Feature `2194d0f0f597ebe8b8423f91f8e1fb6b1f65fdb7` merged without conflict
  into actual remote-main lineage at `a94e0e586685f8577d32357f289090bc28f1148b`.
  Project guard WhatIf and guarded pushes passed for feature and `main`.
- Minimal exact-merge checks: publisher contract 3/0; source validation 43/0;
  deterministic release build twice with source 43/0, build 1/0, package 4/0
  each; final release build 3/0 and package 4/0.
- Published public stable Latest `v0.5.2` at 19:47:53Z. ZIP
  `84dd4b6cfabb84664029d53af0be0740b982dda6f1d800a230ac81d185290d70`;
  DLL `8c6f6a4198de826a886111f64d33b17683173e8bb979164bf63be12d21f19e82`;
  MVID `4a2c100a-2b5d-400e-8251-3560f7a3e616`.
- Independent download hashes and GitHub asset digests agree. Strict package
  validation passed 4/0 after the first outside-artifacts invocation correctly
  refused and the same bytes were placed under the required evidence root.
- Broad `Test-SourceOnly`, purity inventories and game runs were not performed;
  no runtime PASS was inferred. No install, launch, Mods transaction or save
  access occurred. Exact evidence and next ordinary owner test are in
  `docs/evidence/release-0.5.2-receipt.md`.

## Mr. Bard branding candidate 0.5.3 (local only) - 2026-10-15

- Branch `codex/kingmaker-buff-planner-mr-bard-branding` from `origin/main`
  `d46a7f6` (v0.5.2 + its record), in isolated worktree
  `KingmakerBuffPlanner-BRAND`. Owner mission: public branding only, no
  publication.
- `299cfda`: UMM DisplayName `Mr. Bard's Kingmaker Buff Planner`, Author
  `Mr. Bard`, version 0.5.3 on every authoritative surface, assembly
  title/product and the UMM page's bootstrap diagnostics label renamed;
  Validate-Source and validate-package also require the exact branded
  DisplayName/Author and the unchanged EntryMethod. `537a528`: README,
  installation/player-guide install text, CHANGELOG, a local-only 0.5.3
  release-notes draft and `docs/NEXUS-RELEASE-COPY.md`.
- Unchanged: UMM Id, AssemblyName, EntryMethod, namespaces, Harmony IDs,
  `Mods\KingmakerBuffPlanner`, `UserSettings` files, plan schema 6 and
  candidate format 6.4, package allowlist. Persistence never stamps product
  version or display name, so 0.5.2 plans load unchanged.
- Checks: `Test-Development.ps1` (persistence, import, migration,
  planner-mode, settings-page, rollback-format prefixes) source 44/0, build
  1/0, tests 24/0 in 7.1 s; `Test-PublishReleaseGate.ps1` 3/0;
  `Build-Release.ps1` at `537a528`: two deterministic builds, package 5/0,
  release 3/0. Negative manifest cases (old name, old author, changed entry
  method, changed Id) are refused by validate-package; old name/author by
  Validate-Source.
- Local ZIP `artifacts\release\0.5.3\KingmakerBuffPlanner-0.5.3.zip`
  `cfe6fb21af957edd3fdc02df933b956d5620aca2d49ee13fc3a29c8eba063293`;
  DLL `b45832fb9a3f6ffc0853f9fbf36bd5ef7d357aba0ac8fad5cf4477448dba9fd3`;
  MVID `254b6c3b-c85f-4a3c-af96-f62c9b57e4d0`; embedded commit `537a528`.
  Same four entries and top-level folder as the downloaded v0.5.2 asset
  (`84dd4b6c...`); `NativeEffectOverrides.json` and `THIRD-PARTY-NOTICES.md`
  byte-identical; only Info.json and the DLL differ.
- Not run: `Test-SourceOnly`, purity windows, any game launch, install, Mods
  transaction or save access. No push, tag or release. This entry is
  documentation after the build; the artifact keeps commit `537a528`.
- Next: owner review; before release, merge to `main`, rebuild there, change
  the release-notes draft's local-only status, run the guarded publisher.

## Owner-authorized 0.5.3 release candidate (MIT, publisher disposition) - 2026-10-15

- Owner mission of 2026-10-15 authorizes merging, tagging and publishing
  stable 0.5.3 without a further playtest, adding MIT, and branding
  AssemblyCompany. Branch `codex/kingmaker-buff-planner-mr-bard-branding`
  in worktree `KingmakerBuffPlanner-BRAND`, candidate HEAD `874624a`.
- `9aabc3e`: root `LICENSE` (standard MIT, `Copyright (c) 2026 Mr. Bard`)
  staged by Build-Local; the package allowlist expects
  `KingmakerBuffPlanner/LICENSE` (five entries) and validate-package requires
  it byte-identical to the repository file (6/0); Validate-Source requires
  LICENSE and THIRD-PARTY-NOTICES.md and checks the MIT text and holder
  (47/0). `50919c3`: AssemblyCompany `Mr. Bard`; AssemblyCopyright unchanged.
- `070843c`: guarded publisher gains `-ConfirmOwnerAuthorizedPreRuntimeRelease`,
  mutually exclusive with `-ConfirmHumanAcceptance` and valid only with
  `-Publish`. It runs `Validate-Source.ps1`, the complete offline C# suite and
  `Test-PublishReleaseGate.ps1` instead of `Test-SourceOnly.ps1`, requires the
  current release-notes section to state the owner authorization and the
  not-run-in-game state, and writes verification text naming those checks.
  All branch, clean-tree, origin, tag, no-replace, build and package gates are
  unchanged; draft and human-acceptance paths still run Test-SourceOnly. Logic
  in `scripts\PublishRelease.Common.ps1`; gate tests 8/0 (was 3/0); mutations
  (publisher calling the aggregate directly, a live step in the owner plan)
  are refused.
- `4f38b18`: release notes, CHANGELOG, README, installation guide and Nexus
  copy finalized for the owner-authorized release; Nexus permissions are MIT.
- `874624a`: the complete offline C# suite failed 542/2 here and identically
  on released `d46a7f6` (one matched reproduction in a temporary detached
  worktree, since removed). Classified as obsolete source-text fixtures from
  `5688cc5`/`debd406`, not product defects; updated to the current
  `RunStatus(..., view.OnePassShortCount, ...)` and
  `CastingRunPolicy.Resolve(session, requestedMode)` wiring, with the Resolve
  body pinned (a mutation dropping the remembered-mode default fails).
- Checks on `874624a`: owner-authorized focused validation (exact publisher
  plan) source 47/0, C# 544/0, publisher gate 8/0 in 26 s; `Build-Release.ps1`
  two deterministic builds, package 6/0, release 3/0 in 7 s.
- Branch ZIP `artifacts\release\0.5.3\KingmakerBuffPlanner-0.5.3.zip`
  `30f210df6b5185f37373768cefa86d5a1e197c8c1c3d776a11f9119324266be3`; DLL
  `52a20d7b4fd10e7a30638ef3a8eb5dbd8c5bb2e1a59fbdfe1356abdde13a79f4`; MVID
  `ec3c3ba9-d13f-43d8-832f-2445cde4ad86`; embedded commit `874624a`. Entries:
  Info.json, KingmakerBuffPlanner.dll, LICENSE, NativeEffectOverrides.json,
  THIRD-PARTY-NOTICES.md. This is a branch check only; the publisher rebuilds
  on the merge commit.
- Not run: Test-SourceOnly, purity windows, runtime harness, any game launch,
  install, Mods transaction or save access. No push, tag or release yet.
- Next: from a fresh clone of GitHub `main` with the branch imported (no local
  tags), merge, guarded-push `main`, then
  `Publish-Release.ps1 -Publish -ConfirmOwnerAuthorizedPreRuntimeRelease`.

## Stable 0.5.3 publication - 2026-10-15

- Owner-authorized stable release published 2026-10-15T22:22:12Z:
  https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.5.3
  (latest, non-draft, non-prerelease). Release commit `3ec93b4` (merge of
  `ff6cac4` and `0b46bb5`); annotated tag `v0.5.3` peels to it.
- First attempt on `ff6cac4` failed closed before tagging (offline C# 543/1:
  a fresh clone lacked the built production DLL that one test inspects).
  `0b46bb5` builds HEAD with `Build.ps1` before the suite and pins the order in
  the gate tests (8/0).
- Publisher (owner-authorized path) on `3ec93b4`: source 47/0, production
  build, offline C# 544/0, gate 8/0, two deterministic release builds, package
  6/0. ZIP `951311dd97f62b662a5895067ce27c39ef9ade5763d21b33753cb5a4a1988ef3`,
  five entries including the MIT `LICENSE`; download verified identical.
- Not run: Test-SourceOnly, purity windows, runtime harness, game launch,
  install, Mods or save access; no in-game run of 0.5.3. Receipt:
  `docs/evidence/release-0.5.3-receipt.md`. Nexus upload not performed.

## Controller navigation source repair — 2026-10-20

- Owner supplied a 39.59-second recording; visible focus disappears while
  `Catalogue > Spells` remains in the footer. Original engine cause is unproven.
- Branch `codex/kingmaker-buff-planner-controller-navigation`, base
  `df61617dc592df54bd3285c48d7eafe5aa66373c`, product source
  `e9dee2156de48a60e64f283fea4a4d3416e316c6`. Version 0.6.4-alpha.1 unchanged.
- Added spatial directions/no wrap, horizontal aim through wide rows, stable
  focus restoration, scroll visibility reconciliation, and persistent root
  border rendering. Retained existing action callbacks and input boundaries.
- Actual pure model and 13 new behavior cases plus three existing neighboring
  cases compiled under C#7.3/warnings-as-errors and ran on .NET8: **16/0**.
  Six changed C# files parsed in C#7.3: **6/0**. `git diff --check` passed.
  Final focused run plus syntax completed in about 1.45 seconds. A new partial
  row/filter overlap assertion first failed 15/1; original failure retained,
  then the scroll-container restriction passed 16/0. Commands/logs/hashes are
  recorded in the source handoff. No Unity stubs or native PASS claims.
- Windows device offline; required game assemblies and the external guarded
  push helper unavailable. No production DLL/package, game, install, save,
  push, PR, merge, or release. This is a local reviewable source checkpoint.
- Exact next action: transfer source bundle to isolated Windows checkout;
  Test-Development.ps1 -Only 'controller-workspace-', then guarded native
  focus/scroll/rebuild checklist with exact candidate identity and restoration.
  Full [record](docs/CONTROLLER-NAVIGATION-REPAIR-2026-10-20.md).

## Controller navigation Windows integration — 2026-10-20

- Owner requested implementation on a branch from the default branch and a PR.
  Imported the handoff bundle (SHA-256
  `a51bbcc834b1435192151df528e3fe0fba7507c7fc8b47fd6e55c995318a9a7a`)
  into an isolated worktree. Its required base `df61617` is an ancestor of
  current `origin/main` `6914ef2`.
- Branch `codex/kingmaker-buff-planner-controller-navigation-review` began at
  `6914ef2`; source cherry-pick `0887225` and handoff-document cherry-pick
  `8acf31c` applied without conflicts. Main's intervening files concern stable
  version 0.6.4 and release notes, not the modified navigation source.
- `git diff --check origin/main...HEAD`: pass. Supervised command
  `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Development.ps1 -Only 'controller-workspace-'`:
  source **47/0**, production build **1/0**, focused tests **18/0** in 10.5
  seconds. Local ignored log:
  `artifacts/validation/controller-navigation-development.log`. DLL SHA-256
  `aac0ca90bf9f5574cf25da9e6748085020558725bb9cce35b2b9098d7851472b`.
- Version is 0.6.4. Handoff's portable 16/0 and C# syntax 6/0 remain
  attributed to its original environment. No game launch, install, save
  mutation, release packaging, or native visual qualification occurred in this
  Windows integration. The earlier recording does not prove the new rendering.
- Rejected theory: the original recording's catalogue scroll sequence proves
  a general auto-reveal failure. It shows focus loss with logical Spells focus;
  the source separately exposed an offscreen confirm path.
- Exact next action: review documentation links and diff, commit this
  integration record, run the guarded push helper and open a PR to main. Native
  acceptance stays pending under the focused checklist in
  `docs/CONTROLLER-NAVIGATION-REPAIR-2026-10-20.md`.

## PR #14 Inspector text scrolling review correction — 2026-10-20

- Review of PR head `11163092846cfa7a22ee13c7be8eb30fc25e996b` against
  `6914ef2` identified a P2 regression: a text-only Inspector notice section
  had no visible button, so right-stick scroll and the next frame revealed the
  old acknowledgement button, reversing the requested scroll. This is a
  source-level reproduction, not a Unity or physical-controller observation.
- Branch `codex/kingmaker-buff-planner-controller-navigation-review`, source
  commit `fec94dfd7b548eb7c093d6f2fb4404caaf435ed6`: retain pane-level reading focus with a viewport border;
  neither manual scroll nor frame reconciliation reveals an offscreen button.
  Confirm/Inspect are inactive in this state, and a newly visible button
  restores actionable focus. Added a focused Inspector notice regression.
- First `Test-Development.ps1 -Only 'controller-workspace-'` after the edit:
  source **47/0**, build **1/0**, focused tests **18/1**. The failure was an
  existing empty-scope assertion; `Confirm` now reports no controls before the
  reading-position message when the scope is empty. The next focused run passed
  tests **19/0** on the edited tree.
- Final source-stamped command on `fec94dfd7b548eb7c093d6f2fb4404caaf435ed6`:
  `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Development.ps1 -Only 'controller-workspace-'`:
  source **47/0**, production build **1/0**, focused tests **19/0**, 6.3
  seconds. DLL SHA-256
  `128da9e32a38dd00fb48930a64979c0c943af0ce27a7af314b61a79ce1ddfac2`.
  Local ignored evidence:
  `artifacts/validation/controller-navigation-review-fec94df.log`.
- `git diff --check` passed. Rejected approach: revealing the retained
  acknowledgement button whenever no visible control exists, since that
  cancels the user's reading scroll. Version remains 0.6.4. No game launch,
  installation, save mutation, package or release; native focus rendering is
  still uncertain. Exact next action: commit these records, use the guarded
  push helper for PR #14, then perform the focused native checklist before
  declaring visual acceptance.

## 0.6.5-alpha.1 controller navigation prerelease — 2026-10-20

- Owner requested an alpha for native testing after the PR #14 Inspector
  review correction. Prepared version `0.6.5-alpha.1` on branch
  `codex/kingmaker-buff-planner-controller-navigation-review`; product/tag
  commit `1f5d1af5c8ea3f92bc41e0e3165ecef57cdf5341`.
- Prepublication source validation **47/0**, release-note version and
  owner-authorized pre-runtime wording check, relative-link check **3/0**,
  `git diff --check` passed. Guarded push tests **6/0**; the project-owned
  helper pushed the product commit.
- The first publisher invocation stopped before validation and publication:
  historical local tags in the long-lived worktree would be clobbered by
  `git fetch --tags`. Rejected tag deletion or overwrite. A clean isolated
  clone at `private/release/065-alpha-controller-navigation` had the exact
  pushed HEAD and no local tag conflict.
- Successful repository publisher command:
  `scripts/Publish-Release.ps1 -Publish
  -ConfirmOwnerAuthorizedPreRuntimeRelease -AllowFeatureBranchPrerelease
  -ReleaseNotesPath docs/RELEASE-NOTES-0.6.5-ALPHA.1.md`. Source **47/0**,
  complete offline C# **597/0**, publisher gate **8/0**, two deterministic
  builds, strict package **6/0**. Ignored log:
  `private/release/065-alpha-controller-navigation/artifacts/validation/publish-0.6.5-alpha.1.log`.
- Published `v0.6.5-alpha.1` as non-draft prerelease. Annotated tag object
  `ed8ad1f312d529706d115bad3a947123a216bbe9` peels to product commit.
  ZIP SHA-256 `6d8e4985dbecb7355fff4a73aea16f284a17ab60b91a1cbf917aa273ec8f0cd1`;
  DLL SHA-256 `b39620ed4f71e303e19acfd5211d8765176781c095837a4ef09e213ced7798f0`;
  MVID `ba9b2683-8edc-4c3b-8032-6a0847086a85`.
- Independent GitHub checks confirmed prerelease/non-draft status, stable
  v0.6.4 still Latest, and downloaded ZIP/checksum matching local bytes:
  **2/0**. No game, installation, save or profile mutation occurred. Native
  focus rendering remains uncertain. Exact next action: owner runs the
  focused six-second Spells and text-only Inspector scroll sequence with this
  exact ZIP, retaining the matching UMM/Unity log. Full
  [record](docs/RELEASE-0.6.5-ALPHA.1-RECORD.md).

## 2026-10-26 - limited-use source and casting-report development checkpoint

Branch `codex/kingmaker-buff-planner/resource-classification-repair`; clean base
`e7b544f6b86bdd552737a99539dd34eb228c89b0`, tested source/test HEAD
`eafb950a886c7ede741f0541d37b2140d9d4b500`, version 0.6.6. Original controller
checkout/worktrees preserved. Native item fixture proves Resource=null with
finite count and exact native Spend; this does not identify the reporter's item.
Discovery/binding now share native contracts; item charges share one live-object
pool, exact source tokens survive rescans, and unsupported/unread contracts are
refused. Tokens are saved but require explicit reselection after reload. Both
submission boundaries refuse stale unlimited reservations before side effects;
reports retain observed use/effects while preserving failure and protective halt.
Final selector 17/0, source 47/0, build 1/0 in 5.8s; DLL SHA-256
`7e8a75c8cc45b5e77c0c02d419d67d1bce8c4ec8a1d7da58b9bdce66de0f0370`.
[Full commands, exact selected tests, rejected theories, iteration failures,
raw contracts, acceptance matrix and next action](docs/LIMITED-USE-REPAIR-CHECKPOINT.md).
Native acceptance NOT_RUN behind mandatory current-product purity's separate
budget; read-only lab/Steam/protected-save checks passed. No merge/push/PR/tag,
package/install/launch/release/tester contact. Next: freeze tested product for
separately budgeted guarded native acceptance and obtain full reporter evidence.

## 2026-10-27 UTC - 0.6.7 stable release published and verified

Owner explicitly requested merge and release. PR #15 merged candidate
`34b9e1e36053c40c8e63a804e36ec777a1740d71` into main/product
`e60917511232c20f57bc833b8216222d7b07b081`; annotated v0.6.7 peels to product.
Guarded publisher used OwnerAuthorizedPreRuntime; GitHub stable Latest at
01:19:39 UTC. Complete offline suite 602/0, source 47/0, publisher 8/0,
guarded push 6/0, deterministic release build 3/0 with two identical builds,
package validation 6/0 per invocation and independent downloaded ZIP/DLL checks.
ZIP SHA-256 `76da15c0dfb7c5f23aa99b030225a7edf48c987011bab83e2275a4c80d69705f`;
DLL `5f31f6a3be49a2c29bdc5e3de699bcde7f1fe60892ad70febf7a87339626b275`.
The first source gate caught the unsynchronized mission mirror; it was copied
byte-identically without weakening the validator. A subsequent full-suite run
failed 597/5 on Animated qualification evidence order/detail. The correction
restores successful evidence compatibility while retaining observed use through
failed commands/readers; affected neighbors pass 19/0. Original failures remain
in the [release evidence and full record](docs/RELEASE-0.6.7-RECORD.md).
No native game PASS, installation, save mutation or tester contact is claimed.
Session-bound item selection/reselection and unidentified reporter source remain
explicit release limits. Next: focused disposable published-ZIP trial, or a
separately budgeted guarded native qualification; preserve frozen product clone.

## 2026-11-06 UTC - final refinement after 0.6.11 (0.6.12 unreleased)

Branch `codex/kingmaker-buff-planner-final-refinement` from main `fe7e2d0`.
Candidate `433d98be3f6c1da0b5fad911cb8ad25edb6dca16`; DLL
`a903cdddaf06c63a32a3c4b9c36d9e4986945f6664f5561e348882779a3408c2`, local ZIP
`e190307935805b272f863e735d4e99b2ba82850f261bccd6a04c7d47e8990e18`.
Owner requests: policy button, tooltips, removed idle footer/Saved, native scroll
Clear dialog, post-Clear refresh. The Clear wording was a misattribution of
genuinely spent sources, not a stale view. H1 (3 s Infectious Charms markers
deciding lasting coverage) and H2 (frozen nearby owners) reproduced on unpatched
source 0/4 and fixed structurally from the installed ContextActionApplyBuff and
Call of the Wild contracts. Rejected: hardcoded Heroism GUIDs, ignoring
conditional additions, re-resolving the nearby owner once before queueing.
Baseline 79/0; merged focused 154/0; full offline 701/0; source 47/0; package
6/0. No native run (launcher purity prerequisites exceed this refinement's
budget; automation fixture lacks a Heroism provider). Next: owner review of the
draft PR, then a separately budgeted guarded native UI and Heroism check of the
frozen candidate. [Checkpoint](docs/FINAL-REFINEMENT-0.6.12-CHECKPOINT.md).

## 2026-11-06 UTC - PR #21 review corrections (0.6.12 unreleased)

Review of 2970940: four P2, one P3. Reproduced the H2 gaps at 2970940 (pred-far,
pred-no-geo, in-range-wrong, e-missing accepted; 0/8). Rejected: checking the
nearest unit at the final poll (recreates the timing problem) and trusting the
prediction. Secondary confirmation now uses application-boundary geometry of the
native filter, first-sighting at that read, nearest-first consistency and
observability of every eligible unit. Reader schema 10, modal-aware tooltips and
stale Clear notice corrected. Candidate e483daf; focused 177/0, full 704/0,
reader 19/0, package 6/0. Native NOT RUN. Next: owner review; then a separately
budgeted guarded native UI/Heroism check of the frozen candidate.

## 2026-11-06 UTC - second PR #21 review corrections (0.6.12 unreleased)

Review of bd9d01c: items 1-5 confirmed fixed; two P2 remained. Reproduced at
bd9d01c (rf-new-mark unconfirmed after a pending read + in-place refresh;
bd-missing accepted at 9.0 m of 9.144 m). Rejected: dropping the same-read check
(would undo the previous repair) and keeping the tolerance-shrunk required count.
Applications are now dated at the read that saw the identity become new or
refreshed; with room left, every unit within radius + tolerance must be marked.
Candidate 54d26f1; focused 179/0, full 706/0, reader 19/0, package 6/0. Native
NOT RUN. Next: owner review, then a separately budgeted guarded native check.

## 2026-11-06 UTC - 0.6.12 stable release published and verified

Owner merged PR #21 (`8685366`) and requested a release with an incremented
version. Release-preparation commit `cedb623` (notes, README, dated changelog)
pushed to main through the guarded helper; v0.6.12 published as Latest by the
guarded publisher (OwnerAuthorizedPreRuntime). Source 47/0, complete offline
706/0, gate 8/0, deterministic builds 3/0, package 6/0 local and downloaded.
ZIP `205703a736661b51b687c50b6bbdacce9fdb692fcc2faa60cf274ab834ad970e`; DLL
`805a1719d00fcbdb53384d985a70b1a525f59bb968b683669863ea4413cf25de`. No native
run, installation or save change. Next: owner playtest with the checkpoint
checklist. [Release record](docs/RELEASE-0.6.12-RECORD.md).

## 2026-11-06 UTC - prepared-slot spend repair (after 0.6.12, unreleased)

Owner 0.6.12 log (`cedb623`): Long halted at the second prepared Heroism with
`FailedValidation:provider-ability-not-found` before submission; a second Long
cast it from the same slot. Decompiled installed `Spellbook.SpendInternal`
spends the LAST available equal slot of the level, and `AbilityData.Equals` is
value equality, so the first cast consumed the second casting's reservation.
Rejected: overspending, index compaction, effect confirmation. Branch
`codex/kingmaker-buff-planner-prepared-slot-repair` from main `de80e87`;
product `ff2a237`, version 0.6.12 unchanged. A run step may now resolve an
equivalent slot left by an earlier confirmed casting of the same run; precise
missing/exhausted refusals; consumed-slot diagnostics. Strict extraction
reproduced the failure (prepared-spend 2/5); after: focused 65/0, complete
offline 713/0, source 47/0, Release DLL `83851fec...d056`. Native NOT RUN; no
package, install or save change. Next: owner review, then one uninterrupted
native Long through both Heroisms and the successor.
[Checkpoint](docs/PREPARED-SLOT-SPEND-REPAIR-CHECKPOINT.md).

## 2026-11-06 UTC - 0.6.13 stable release published and verified

Owner merged PR #22 (`5cef7c2`) and requested a build and release. Release-
preparation commit `a9ba4c4` (version 0.6.12 -> 0.6.13, notes, README, dated
changelog) pushed to main through the guarded helper; v0.6.13 published as
Latest by the guarded publisher (OwnerAuthorizedPreRuntime). Source 47/0,
complete offline 713/0, gate 8/0, deterministic builds 3/0, package 6/0 local
and downloaded. ZIP
`3e0399f3aeb5b89573e10336804f425a9f7cad9c39aa4d160b7a50e1b51dbe11`; DLL
`b638b0c46a790f4ad6a4c54dae30c90534ff52e1c94e072d77a79a6a63214719`. No native
run, installation or save change. Next: owner playtest, one uninterrupted Long
with the repeated-Heroism plan. [Release record](docs/RELEASE-0.6.13-RECORD.md).

## 2026-11-08 UTC - durable item-source selection (after 0.6.13, unreleased)

Branch `codex/kingmaker-buff-planner-durable-item-source`, base `5122e3a`, product
`472e2f5502ec798f3e86ef9a45aade2e21b77a0d`, version 0.6.13 unchanged. 2.1.7b serializes no ItemEntity identity, so saved
castings moved from a per-object session token to an explicit equipped-item rule, with a slot
qualifier for an explicit choice between identical copies. Rejected: a save-contract hook, a
marker effect, repurposing a native field, and auto-migrating old tokens. Baseline regression
0/1 at `5122e3a` (`caster-not-capable`); source 47/0, build 1/0, complete offline 727/0. Native
NOT RUN: the owner's game was running and the Automation fixture lacks a charged item. Exact
next action: owner review, then the native steps in
[the checkpoint](docs/DURABLE-ITEM-SOURCE-CHECKPOINT.md).

## 2026-11-08 UTC - PR #23 review correction (durable item source)

Product `5ebb83b186e9d9b922710dd63d9b29f8ca17729f` on `codex/kingmaker-buff-planner-durable-item-source`, version 0.6.13
unchanged. Review of `55e3603` found the two-copies-to-one transition lost the saved slot rule:
a recipient click added a persisted duplicate, execution stopped enforcing the slot, and the
inspector described the plain rule. Baseline 14/3 at `55e3603`; source 47/0, build 1/0, complete
offline 731/0. Native NOT RUN. Exact next action: re-review, then the native steps in
[the checkpoint](docs/DURABLE-ITEM-SOURCE-CHECKPOINT.md).

## 2026-11-08 UTC - 0.6.14 stable release published and verified

PR #23 accepted by the owner; main fast-forwarded through the guarded helper to release-preparation
commit `2eab694aeef5aec11b73ee63cf0072f6e07d78ce`, version 0.6.14. v0.6.14 published as Latest by the guarded
publisher (OwnerAuthorizedPreRuntime). Source 47/0, complete offline 731/0, gate 8/0, deterministic
builds 3/0, package 6/0 local and downloaded. ZIP
`be0a2ffa72586c611cc146592011261b59510aac1f56fccfc389c55f0d343ebb`; DLL
`4d1453cd9e6a76257d15366328e4f155f9f14eccd86ac8a1803c805700c4c998`. No native run, installation or
save change. Next: owner playtest using the native steps in
[the checkpoint](docs/DURABLE-ITEM-SOURCE-CHECKPOINT.md). [Release record](docs/RELEASE-0.6.14-RECORD.md).
