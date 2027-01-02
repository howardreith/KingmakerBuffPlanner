# Changelog

## 0.6.27 - 2027-01-01 - Plans kept outside the mod folder

> **Before updating, reverting or reinstalling Buff Planner**, exit Kingmaker. Copy the entire `Mods\KingmakerBuffPlanner` folder, including `UserSettings`, somewhere outside the game and mod manager folders. Check that the copy contains your profile files. Keep it until you've checked your routines with the full party after restarting the game. Kingmaker saves don't contain these plans. If your plan looks empty, keep both copies and avoid making edits or clearing the plan until you've checked for hidden castings and backups.

- Plans, their backups and the planner choice are kept in your user data folder, so replacing the mod folder no longer deletes them. At the first start the old files are copied there and left unchanged in the mod folder. Plans deleted before that first start need a backup.
- New **Saved plans** section in the mod settings (Ctrl+F10): open the folders, bring in a backup, compare copies by castings per routine, or start a new plan. Whatever is replaced is kept.
- A plan that is missing, unreadable, locked, from a newer planner or from another campaign is no longer treated as "no plan". Nothing is saved over it until you choose.
- If something else changes the plan file while the planner is open, the planner does not overwrite it.
- A damaged backup no longer pushes a good one out.
- Plans, file format and campaign keys are unchanged. An older version does not see the new folder; see [Installation and Use](docs/INSTALLATION-AND-USE.md).
- Development tooling: test runs are recognised before any plan is read and never use the player's plans.
- Owner-authorized release after the owner's hand test of 0.6.27-alpha.1. [Release notes](docs/RELEASE-NOTES-0.6.27.md)

## 0.6.26 - 2026-12-29 - Castings for the current party

- The Casting workspace, HUD buttons and controller menu show, count and cast only the castings that apply to the characters in the party. The others stay saved and return when the party does. "N hidden (outside party)" opens a read-only list of the complete plan.
- "Needs a caster" now means only that no caster was chosen.
- Clear plan says how many hidden castings it includes. If the party cannot be read, nothing is cast or edited until it can.
- When a spontaneous caster forgets a spell, its castings stay, blocked with the reason, instead of being removed.
- Development tooling: an interrupted test run is restored only from its own validated records, and one unverifiable lab run can be closed after the owner's review.
- Owner-authorized pre-runtime release. [Release notes](docs/RELEASE-NOTES-0.6.26.md)

## 0.6.25 - 2026-12-17 - Spellbook names with Fumi's Codex

- Fixed a case where the planner listed Stoneskin, Communal as "Ring of Power" even with no ring equipped. The catalogue uses the spell's own name and description before you choose a caster.
- When an item and a spellbook grant the same spell, both planners show the spell name. The item stays searchable and selectable.
- Classic keeps valid saved variant choices when the display name changes.
- Owner-authorized pre-runtime release. [Release notes](docs/RELEASE-NOTES-0.6.25.md)

## 0.6.24 - 2026-12-06 - Item spell names and Cast available

- Buffs granted by equipment are named after the spell they cast, so Communal Stoneskin from a ring no longer appears as "Ring of Power". When item spells share a name, the granting equipment is shown so each choice can be told apart.
- Cast available keeps going after a cast whose effect the game did not confirm but whose spend settled exactly (for example a recast of an active Reduce Person or Wind Walk). Later independent spells still run; a spell that may depend on the unconfirmed one is not attempted, and the log names the cast it may depend on. An unsettled cast, an extra or missing spend, cleanup uncertainty or a prerequisite still stops the run. Require full plan and cancellation are unchanged.
- Owner-authorized pre-runtime release. [Release notes](docs/RELEASE-NOTES-0.6.24.md)

## 0.6.23 - 2026-11-29 - Resolution scaling and Acid Maw

- The Casting workspace and Classic scale automatically with the rendered window. UI scale stays at 1× at 1080p, 1920×1200 and smaller sizes, rises to 4/3× at 2560×1440 and 3440×1440, and reaches 2× at 4K.
- Open controller spell descriptions rewrap when resized, preserve their scroll position within the new bounds, and return focus to the original control on close.
- Acid Maw routes the cast through the ranger or druid and applies the planned buff to their assigned companion. Both planners reserve one ordinary spell-slot charge and recheck the caster's ownership before submission. Saved companion assignments carry forward.
- Owner-authorized pre-runtime release. [Release notes](docs/RELEASE-NOTES-0.6.23.md)

## 0.6.22 - 2026-11-26 - Greater Magic Fang repair

- Greater Magic Fang can be cast on several pets in one run, including pets of other party members. Before, only the first casting went ahead (often on the Druid's own pet) and every later one was stopped. The planner had expected all five enhancement tiers at once; it now expects the duration buff and the single tier the caster's level gives (+1 per four levels, up to +5), including Call of the Wild's replacement tiers.
- Magic Fang enhancements on unarmed strikes and extra natural weapons (a bite from an additional limb, polymorph limbs) are now seen, so those casts can be confirmed.
- An existing Magic Fang is still recast rather than skipped; the recast spends a slot or spell.
- Owner-authorized pre-runtime release; not yet verified in a running game. [Release notes](docs/RELEASE-NOTES-0.6.22.md), [record](docs/GREATER-MAGIC-FANG-REPAIR.md).

## 0.6.21 - 2026-11-26 - Unity Mod Manager 0.31.1 baseline

- Declares and compiles against Unity Mod Manager 0.31.1 (pinned references); planner behavior unchanged from 0.6.20. [Release notes](docs/RELEASE-NOTES-0.6.21.md).

## 0.6.20 - 2026-11-22 - missing beneficial buffs

- Good Hope and Firebelly appear among castable buffs again. Their game data marks them "harmful to allies" although they cannot target an enemy; evidence-backed entries in the override file now set that flag aside for exactly their own buffs (and the Call of the Wild / Gunslinger variants that apply them). Every other ability marked harmful to allies, including Irresistible Dance, stays excluded.
- The wizard's Abjuration resistance selections (Acid, Cold, Electricity, Fire, Sonic) and the transmuter's Physical Enhancement selections are offered as personal buffs. Planning two of them in one routine is refused, because each choice replaces the others; re-selecting the active one is skipped, and a skip that an earlier switch in the same routine would undo is refused instead of being counted as covered. The older Classic planner applies the same rule.
- Blessing of Luck and Resolve (Mass), Feather Step (Mass), Firebrand, Heroic Invocation and Enlarge/Reduce Person (Mass) can be planned as group casts centred on a party member. No ground point is ever chosen.
- Not yet verified in a running game. [Record](planning/MISSING-BENEFICIAL-BUFFS-AUDIT.md).

## 0.6.19 - 2026-11-19 - Simplified Chinese planner

- Added Automatic, English and 简体中文 preferences for planner text. Game-provided names follow the game language.
- Existing-buff duration checks use ability data across languages.
- Restored keyboard navigation after language switches and suppressed queued controller commands during IME composition.
- Owner-authorized pre-runtime release. [Release notes](docs/RELEASE-NOTES-0.6.19.md).

## 0.6.14 - 2026-11-08 - durable item-source selection after 0.6.13

- A casting from an item (such as Blessed Signet) now stays connected after saving, loading,
  changing area and resting. It uses the item of that type the caster has equipped, and each
  run still spends that one item's own charges.
- With identical copies equipped, choose a copy once under Change caster/source; the choice
  is remembered by equipment slot. A casting never silently picks between copies.
- Castings saved by older versions show "Source needed" and are repaired once in place with
  Change caster/source, keeping their other settings. The "(select again after loading)"
  warning is gone.
- Owner-authorized pre-runtime release. No native game run exists for this
  version. [Checkpoint](docs/DURABLE-ITEM-SOURCE-CHECKPOINT.md)

## 0.6.13 - 2026-11-06 - prepared-slot spend repair after 0.6.12

- Two castings of the same prepared spell from one caster (for example two
  Heroisms on different recipients) no longer stop a routine at the second
  one with `provider-ability-not-found`. The game spends the last equal
  prepared slot of a level, not the one the planner reserved, so the second
  casting now uses the equivalent preparation the first casting left. It
  never takes a later casting's slot, an unplanned slot or a different
  preparation, and a real shortage still follows Cast available / Require
  full. Refusals now say whether the preparation is spent or missing, and
  cast details name the slots the game actually consumed.
- Owner-authorized pre-runtime release. No native game run exists for this
  version. [Checkpoint](docs/PREPARED-SLOT-SPEND-REPAIR-CHECKPOINT.md)

## 0.6.12 - 2026-11-06 - final refinement after 0.6.11

- The footer's Require full plan checkbox is a native button that states the
  current policy ("Plan: Cast available" / "Plan: Require full") and toggles the
  same saved choice. Every footer action and the Clear dialog's buttons have
  hover and keyboard/controller-focus tooltips, including disabled reasons.
- The idle status line and "Saved" text are gone and their row is removed; the
  catalogue, casting graph, recipients and inspector gain about 97 units of
  height at 1920x1200 (computed). Save failures still appear, with Retry save,
  in an error-only header notice; runs still require the latest edit saved.
- Clear plan uses the game's own message-box scroll paper, a centred native
  title and ordinary native buttons.
- After Clear, a source that is genuinely spent reads "No prepared uses
  remaining." instead of blaming the (now empty) plan. Nothing is refunded.
- Infectious Charms: the three-second follow-up markers no longer decide whether
  an existing Heroism counts as already active, and confirmation follows the
  nearby unit the game actually selects when the spell lands.
- Owner-authorized pre-runtime release. No native game run, render or physical
  input exists for this version. [Checkpoint](docs/FINAL-REFINEMENT-0.6.12-CHECKPOINT.md)

## 0.6.8 - 2026-11-04 - duplicate item sources and stale casting repair

- Exposes every genuinely available identical item copy and capable owner under
  one buff entry. Multiple copies on one caster require an exact choice and
  retain their independent charge pools and execution bindings.
- Keeps stale Item and legacy free-Fact selections visibly unresolved. The
  unresolved inspector offers a numbered Remove action near the top; changing
  casting focus resets scroll while same-casting refresh preserves position.
  Exact removal, autosave, Undo and recipient ambiguity protection are retained.
- Keeps canonical catalogue identity separate from each ability's own discovered
  expression, preserving probe and qualification selection across equivalent
  spell forms and distinct spells without weakening foreign-reference refusal.
- Owner-authorized pre-runtime release. This exact release has not been run in
  the game; native rendering, physical input and gameplay spending are unverified.

## 0.5.3 - 2026-10-15 - Mr. Bard branding and MIT license

- Owner-authorized stable release. Unity Mod Manager now shows the mod as
  **Mr. Bard's Kingmaker Buff Planner** by **Mr. Bard**. The UMM ID,
  `KingmakerBuffPlanner.dll`, entry method, namespaces, Harmony IDs,
  `Mods\KingmakerBuffPlanner` folder and `UserSettings` profile files are
  unchanged, so it installs over 0.5.2 as the same entry and keeps existing
  plans.
- Released under the MIT License (`Copyright (c) 2026 Mr. Bard`). The ZIP adds
  `LICENSE` beside `THIRD-PARTY-NOTICES.md`; package validation requires it to
  match the repository file byte for byte.
- The assembly title/product/company and the UMM page's bootstrap diagnostics
  label carry the new name. Planner, HUD, spellbook and game-log labels
  ("Buff Planner") are unchanged.
- Source and package validation additionally require the exact branded
  DisplayName/Author and the unchanged entry method.
- The guarded publisher gains `-ConfirmOwnerAuthorizedPreRuntimeRelease`, an
  explicit owner-authorized disposition separate from
  `-ConfirmHumanAcceptance`: it runs focused offline validation instead of the
  broad source-only aggregate and says exactly which checks ran.
- No gameplay, planning, execution, persistence or UI behavior change. 0.5.3
  has not been run in the game; 0.5.2's records apply to 0.5.2's bytes only.

## 0.5.2 - human-feedback refinement

- Replaces the overflowing Resources overlay with a modal native parchment
  table: selected/all-routines scopes, grouped accounting, fixed columns,
  bounded scrolling, focus/close handling and truthful save state.
- Makes normal caster/source and recipient clicks a continuous authoring flow.
  Existing castings are changed only through explicit one-shot Change recipient
  or Change caster/source controls; exact variants and group origins retain
  their distinct semantics.
- Scopes Share and other draft choices to buff, caster, exact provider and
  routine without changing choices already saved on castings.
- Persists Require full plan / Cast available per profile and routes both the
  planner and HUD through the existing strict/ReadyCastsOnly gate and executor.
- Caches revision/input-specific calculations, retains fresh execution
  validation, adds stage timings, and restores ordinary button casing to Run.
- Focused source, behavior, display-transaction and package checks pass. The
  retained rc5 live milestone stopped before launch when the physical display
  changed during its purity prerequisite, so the new human-feedback paths do
  not claim fresh in-game observation. See
  `docs/HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md`.

## 0.1.1-rc1 - testing preview

- Testing preview of the precise casting assignments feature set described
  in 0.1.0 below, plus: per-assignment identity preserved end to end
  (same provider under different assignments keeps each assignment's
  effective targeting, in both creation orders), assignment-specific
  picker legality with resolver-enforced pins, sibling-owned picker
  refusals that never drop coverage, caster-true forecast projection,
  complete write-ahead fixture recovery, and the spellbook opener repair
  (opener invoked after native release, deferred presentation awaited,
  recovery to a usable interface).
- Automated gameplay acceptance remains unrun: the disposable save's mod
  dependencies are absent from the harness's minimal staging, and the full
  installed mod set does not finish booting inside the automated
  environment. Manual testing is the acceptance path for this preview.

## 0.1.0 - precise casting assignments and one allocation result

- Adds schema-5 child casting assignments beneath each catalog source: stable
  identity, explicit routine-wide order, caster/spellbook/provider pins as
  hard constraints, ordered explicit targets, and required-by-default
  enhancement selections with an explicit omit-when-unavailable policy that
  never drops targeting modifiers such as Share.
- Makes allocation run in the explicit assignment order with one
  authoritative per-pool accounting (available, requested, allocated, unmet,
  forecast) traced to assignments; budgets per actual cast, never reserves
  for already-active skips, and diagnoses enhancement/native pool-key
  collisions instead of double-spending.
- Migrates schema-4 profiles losslessly to one legacy-equivalent automatic
  assignment per source, archives the exact pre-migration original outside
  the rotating backup chain, keeps migration idempotent, and never silently
  prunes configured intent when casters, items, or enhancements become
  unavailable.
- Adds the Casting Order and Resource Usage view with Earlier/Later controls,
  competing configured demand from other routines, and the read-only combined
  forecast carrying balances across one occurrence of each selected routine.
- Blocks implicit partial application behind a gate shared by planner Apply
  and the HUD quick-run; adds the explicit Apply Ready Casts Only control.
- Adds an owned spellbook Buff Planner button with a bounded guarded handoff
  through the spellbook's own close affordance (live placement pending).
- Repairs enhancement and caster-policy chooser overflow with owned content
  height, a visible scrollbar, reachable final rows, and refresh-stable
  scroll positions.
- Adds the native theme capability foundation: independent parchment, button,
  text, input, scrollbar, ornament, and sound donors with bounded recovery,
  partial-donor fallback, full-state-only sprite borrowing, measured
  captions, and one native click-sound route.

## 0.0.19 - instant Share Transmutation integration

- Adds a versioned, reflection-only bridge to the Brown-Fur provider's native
  direct-cast transaction. Supported Share Transmutation assignments now use
  `RuleCastSpell` in Instant mode without constructing or queuing a synthetic
  `UnitUseAbility`.
- Makes routing capability-aware at both the Share targeting modifier and the
  complete selected-enhancement policy. Share plus a qualifying Powerful
  Change selection uses one provider transaction; an older or incompatible
  provider safely retains mandatory Animated execution with an explicit reason.
- Preserves exact source `AbilityData.Spend()` ownership in Buff Planner and
  exact Arcane Reservoir debit ownership in the provider. Provider preflight,
  reservation, or commit rejection cannot fall through to an unenhanced cast
  or consume the planned spell source.
- Tracks provider completion through delayed native effect processes, reports
  provider failure distinctly, disposes scoped enhancement state on iterator
  cancellation, and prevents a later cast from starting while transaction
  state remains unresolved.
- Adds focused four-recipient coverage, including the third and fourth Share
  casts and a subsequent ordinary instant buff, plus explicit Animated,
  ordinary manual/provider, self-cast, combined-enhancement, rejection, and
  cleanup regressions.

This is a local candidate. Save-backed gameplay validation and public release
publication have not been performed or inferred from deterministic tests.

## 0.0.18 - reliable instant sticky-touch delivery

- Separates supported beneficial sticky-touch delivery from abilities that
  genuinely require a native queued command. Instant profiles now execute the
  structurally validated delivery blueprint directly through `RuleCastSpell`.
- Preserves the exact planned source `AbilityData` and prepared-slot token,
  charges that source exactly once through native `Spend()`, and never charges
  both the carrier and delivery ability.
- Adds state-based transaction completion, delayed effect confirmation, held
  touch cleanup, and distinct submission/rule/spend/effect diagnostics.
- Makes deliberate or enhancement-required Animated execution observe both the
  carrier and its generated delivery command before advancing.
- Adds four-target prepared and spontaneous regressions, no-double-spend and
  UMD coverage, animated two-stage lifecycle coverage, and failure-cleanup
  coverage.

Published at `2026-09-02T02:23:47Z` from annotated tag `v0.0.18` and exact
release commit `1477979fa8b44e220adc3ece0afc85581a8b5811`. Save-backed Freedom
of Movement execution remains blocked because the protected automation
baseline/working save pair is absent; the owner accepted that explicit evidence
boundary without relabeling it as runtime PASS.

## 0.0.17 - communal coverage, Share Transmutation, and Infusion

- Restores one-cast party/allied-area recipient maps for structurally proven
  communal effects, including per-anchor radius coverage and the existing
  indirect `COVERED` portrait state, while hostile/ambiguous geometry fails
  closed.
- Adds one routine/assignment-aware effective-targeting seam shared by portrait
  legality, stale-target pruning, preview, provider selection, planning, and
  native execution preflight.
- Adds optional, exact-profile Brown Fur Share Transmutation support without a
  compile-time gameplay-mod dependency. Share is an independent toggle, uses
  native `AbilityData` targeting, forces native animated execution, and leaves
  successful Arcane Reservoir debit to the provider's transaction.
- Replaces category-only enhancement compatibility with explicit exclusivity
  and native activation groups. Share composes with one Powerful Change choice,
  and shared-pool costs are summed before planning and again at execution.
- Inherits passive Alchemist Infusion targeting from native
  `AbilityData.CanTarget`; no Infusion toggle or planner surcharge is added.
- Adds deterministic structural, planning, presentation, persistence,
  execution-lease, shared-resource, optional-contract, and Infusion regressions.

Published at `2026-09-02T00:17:46Z` from annotated tag `v0.0.17`. Save-backed
runtime behavior remains explicitly unverified because the exact protected
automation save pair is absent; no player save was used.

## 0.0.16 - catalog semantics and native HUD maintenance

- Normalizes optional Call of the Wild preparation/casting companion spellbooks
  at the party snapshot boundary, so a preparation-only Arcanist book cannot be
  selected by catalog, policy, planning, or execution while ordinary prepared,
  spontaneous, multiclass, and exhausted cast-capable books remain available.
- Adds branch-aware restorative-action semantics. Pure healing, restoration,
  condition-removal, resurrection, dispel, and cleanup paths whose only lasting
  leaves are internal markers no longer become catalog buffs; a substantive
  persistent beneficial leaf on a safe branch still qualifies.
- Propagates conservative allied area recipient semantics through per-anchor
  coverage maps, so structurally allied communal/mass effects use one anchor
  cast and visibly cover their legal nearby recipients without making enemy or
  ambiguous areas party-wide.
- Adds profile-derived L/I/S routine-membership chips to every card, including
  active-routine emphasis, secondary cross-routine indication, text tooltips,
  and a compact legend. Existing assignments and persistence schema 4 remain
  authoritative.
- Rebuilds the lower-left HUD controls as owned `ButtonPF` instances styled
  from the exact live native formation button, with neutral alpha-mask glyphs,
  native `TooltipTrigger` parchment presentation, and one native
  `CharacterScreenOpen` sound per successful setup transition.

Published 2026-09-01 from annotated tag `v0.0.16`.

## 0.0.13 - Brown-Fur Powerful Change diagnostic repair

- Discovers Powerful Change from the live caster fact and six validated native
  score-toggle contracts supplied by the optional Brown-Fur implementation.
- Qualifies genuine Transmutation spells from the exact Arcanist spellbook by
  structural positive ability-score bonus carriers; Bull's Strength is not a
  name or spell-GUID special case.
- Models caster/spellbook/variant applicability and the six score selections as
  one shared Arcane Reservoir usage pool.
- Arms the provider's real one-shot toggle and requires a native animated
  `UnitUseAbility` command so its own transaction adjusts the original modifier,
  spends exactly one reservoir point, and consumes the selection.
- Emits focused `[KBP][Enhancement]` qualification/rejection diagnostics and
  fails safely when the optional blueprints or their proven contract are absent.
- Adds deterministic coverage for all six ability scores, polymorph carriers,
  missing capability, ordinary casters, wrong spellbooks, unrelated spells,
  mass variants, shared uses, native routing, and one-shot cleanup.

The owner accepted the validated candidate, and version 0.0.13 was published on
2026-08-27 from tag commit
`3c329cfff3530fe8397012565c238a81d55cec1d`. The exact published bytes are
guarded-installed. Direct cross-mod numerical cast evidence is not claimed; the
focused runtime diagnostic procedure remains documented.

## 0.0.12 - HUD lifecycle retry repair

- Replaces the ambiguous Boolean HUD installation result with explicit attempt,
  candidate-validation, and lifecycle states.
- Retries temporarily unavailable inner HUD controls at one bounded attempt per
  30 active-HUD frames without polling while the campaign HUD is absent.
- Reports provisional-candidate expiry to the owner, waits for the HUD to settle,
  and recreates the four controls without requiring an outer-HUD identity change.
- Detects inactive, detached, reparented, or replaced owned roots, inner anchors,
  native clusters, active HUD hosts, and raycasters before treating installation
  as live.
- Suspends host-triggered discovery during area unload and mod disable, preventing
  candidates from being created against transient loading HUDs.
- Preserves deferred placement, alignment, glyph, and raycast validation and keeps
  discovery scoped beneath `StaticCanvas.HUDController`; no global Unity search
  was restored.
- Adds transition-level diagnostics and deterministic retry, expiry, staleness,
  lifecycle, and steady-state performance regression coverage.

The owner accepted the guarded-installed campaign repair on 2026-08-24. Version
0.0.12 is published from tag commit
`a48bfae2185a50f1c50d9151666e0b5ce0a0bc3e`; version 0.0.11 remains a separate
immutable release and was not overwritten.

## 0.0.11 - Runtime performance repair

- Stops polling the entire Unity object graph every frame when the campaign HUD is absent.
- Dispatches HUD discovery only after enable, lifecycle, host-identity, host-active-state, or planner-hotkey invalidation.
- Resolves the native in-game menu only beneath the exact active `StaticCanvas.HUDController` instead of using global `Object.FindObjectOfType`.
- Adds an opt-in, aggregate one-second runtime performance probe and a deterministic unchanged-frame/host-transition regression contract.
- Updates guarded runtime identity and fixture records for the exact current local UMM and optional-mod environment without installing or mutating third-party mods.
- Separates disposable protocol-test fixtures from the guarded production evidence root and reports setup failures as controlled nonzero test exits instead of unhandled CLR exceptions.

No 0.0.10 artifact was replaced. Version 0.0.11 is published from tag commit `3661f5c31a1060bca67758c2369b2ef361a339c9`.

## 0.0.10 — Visual clarity and plan coverage

- Aligns the HUD row to the native lower-left button grid and centers glyph alpha bounds in fixed safe areas without changing hitboxes or listeners.
- Derives direct, unavailable, indirect, invalid, and neutral portrait states from the selected consolidated buff's real cast-plan steps and outcomes.
- Replaces ambiguous routine-wide coverage fractions with selected-buff availability, planned casts, and explicit/additional recipient counts.
- Removes the planner CanvasScaler, retains the proven modal canvas, reuses the native Arial/UI material path, disables best-fit, and pixel-snaps owned text/cards after layout.

## 0.0.8 — Four-column routine planner

- Replaces the narrow technical catalog with one pooled, vertically scrolling four-card grid.
- Makes portrait clicks directly add or remove targets in the active Long, Important, or Short routine.
- Reduces catalog controls to Search, All/Spells/Abilities/Other, and Selected only.
- Migrates hidden entries to visible while preserving routine targets and automatic provider behavior.
- Replaces F10 with configurable Ctrl+Shift+B (or Ctrl+Shift+P) and isolates the chord from native B/P actions.
- Restores the HUD buttons to a dark tile with antique-gold glyph treatment without changing their interaction geometry or lifecycle.

## 0.0.7 — Kingmaker-native planner presentation

- Replaced the diagnostic-looking setup screen with a centralized Kingmaker parchment, burgundy, antique-gold, and brown-text theme using exact 2.1.7b native candidates with safe fallbacks.
- Replaced text rows with alphabetical icon-first buff cards showing routine, availability, selection, and neutral/ready/partial/blocked status.
- Made party and pet portraits the primary target editor with legal, requested, fulfilled, blocked, and indirect-beneficiary overlays plus Select All Valid and Clear Targets.
- Simplified primary filters to Search, Configured only, Show hidden, Reset, and a closed Advanced Filters drawer.
- Renamed provider/resource presentation to Casting Source, collapsed it by default, and moved priorities, disablement, spellbook identity, and caps under Advanced Casting Source.
- Removed the duplicate footer Mode button; Settings now contains the only Animated/Instant control alongside combat, existing-buff, and fallback choices.
- Added exact native-theme inventory, icon/control diagnostics, five hashed visual-acceptance screenshots, and an explicit physical Animated/Instant runtime parameter.
- Preserved discovery, planning, resource accounting, persistence schema/identities, confirmed-effect execution, HUD input isolation, modal lifecycle, and guarded staging contracts.

## 0.0.6 — live row-rendering recovery

- Repaired both empty scroll panes by keeping their visually hidden Unity Mask source opaque so it writes the stencil consumed by row/detail graphics.
- Added and removed a high-contrast same-Content diagnostic canary after an actual live screenshot A/B isolated the viewport path.
- Enforced explicit positive row/detail heights and report matched versus actually bound rows.
- Capture real campaign screenshots with five expected names/rectangles, selected details, CanvasRenderer/font/material/mask evidence, hash, and independent pixel contrast.
- Corrected generic material validation to check inventory sufficiency only when Kingmaker reports a consumable component requirement; native Bless now confirms and spends normally.
- Preserved HUD icons, stable tooltips, pointer isolation, F10, opaque modal, lifecycle restoration, persistence, native discovery, and Call of the Wild support.

## 0.0.5 - catalog, HUD input, quick-action, and tooltip repair

- Trace every live catalog/filter/layout stage and surface binding or empty-state reasons instead of a blank pane.
- Show available non-hidden beneficial entries on first open, with Reset Filters and Refresh recovery actions.
- Display each filter's active mode and cover default, all-hiding, and Reset Filters behavior in the deterministic suite.
- Size scroll content explicitly and validate visible row/detail geometry in the actual campaign.
- Stabilize one clamped, wrapped, non-raycastable HUD tooltip outside button layout participation.
- Suppress Kingmaker world clicks only while the pointer is inside an active planner-owned HUD or full-screen region.
- Refresh quick actions independently and report exact refusal, validation, execution, and confirmed-effect outcomes.
- Align CLR assembly/file/informational versions with 0.0.5 and validate them against `Version.props` before packaging.

## 0.0.4 — 2026-08-12 (recovery in progress)

- Moved the F10 fallback into the UMM update callback so HUD construction cannot disable hotkey diagnostics.
- Added structured `[KBP-BOOT]` load/toggle/update/EventBus/scene/area/HUD/modal/F10 diagnostics, full exception stacks, and a UMM bootstrap snapshot.
- Deferred HUD and modal raycast-ownership validation across Unity frames and kept transient failures retryable without acquiring gameplay input.
- Excluded the planner row from the native menu layout after real-campaign evidence proved that layout participation overrode its above-cluster anchor.
- Converted native HUD world centers through the raycaster event camera before EventSystem hit tests and synthetic pointer dispatch.
- Made live-scenario failures commit one atomic diagnostic result instead of escaping into every UMM update frame.
- Corrected guarded restoration to ignore a bound null process ID instead of falsely reporting an unnamed running Kingmaker process.
- Made fresh-process live qualification physically dismiss UMM's configured ShowOnStart blocking overlay before proving HUD ownership and delivering physical F10.
- Captured input/mode baseline before physical F10 and recorded exact UMM cache-assembly identity separately from the primary optional-mod fixture file.
- Added an exact disposable-save live-campaign scenario that delivers a physical F10 key, exercises 20 open/close cycles, and checks object uniqueness and save hashes.

## 0.0.3 — 2026-08-12

Human verdict: **FAILED** — UMM showed the assembly active, but the loaded campaign had no Setup/Long/Important/Short row and F10 produced no visible planner. Its earlier no-save and synthetic results did not qualify live campaign initialization.

- Replaced cloned native HUD objects with four fresh retained-mode buttons in the exact Setup/Long/Important/Short row, anchored above the native cluster with top-raycast ownership validation.
- Made full-screen opening presentation-first and transactional; an invisible/zero-size/non-raycast root now aborts before input acquisition, and every later validation failure rolls back.
- Replaced “fired” success accounting with queued/submitted/started/spent/effect-confirmed terminal outcomes. Missing expected facts now report `TimedOutUnconfirmed` and fail the routine.
- Audited the installed schema-2 profile: the Long Bless assignment and target were preserved without migration; the next execution records the automatically resolved provider and exact Bless fact result.
- Strengthened deterministic and guarded runtime contracts to reject HUD overlap/click-through, invisible modal state, input-before-presentation ordering, and unconfirmed casts.

## 0.0.2 — 2026-08-12

- Replaced the rejected floating IMGUI text strip with one native-anchored setup icon and Long, Important, and Short quick-action icons.
- Added an opaque, proportional, full-screen planner with catalog filters, routine tabs, buff details, party/pet portraits, provider/resource controls, plan summary, results, and settings.
- Added scoped Kingmaker full-screen mode and selection isolation plus a raycasting canvas and pointer consumption for click, drag, scroll, and cancel.
- Added explicit quick-action feedback and stage diagnostics; empty Long now reports `No Long buffs are configured.`
- Corrected the automated UI gate so the main menu cannot certify campaign UI behavior.
- Added a guarded 0.0.1-to-0.0.2 local replacement installer with planner-only backup, profile preservation, non-planner identity verification, and rollback.

## 0.0.1 — 2026-08-11

- Initial standalone development build. Its UI acceptance result was subsequently invalidated by human playtesting and must not be treated as current evidence.
