# Buff Planner: player guide (0.6.0)

## Controller planner in 0.6.0 (native qualification NOT_RUN)

The new requirement is controller-only authoring, not mandatory mouse use. Source
now adds a real native campaign-menu card opening the planner, semantic region
focus, a controller search keyboard and shared authoring actions. D-pad/left
stick navigates; Left/Right changes regions; displayed bumper actions change
routine; Confirm selects only the focused control. Context inspects; right stick
scrolls; Back dismisses one layer. Run releases editing ownership and opens the
selected routine's confirmation/status surface before a separate Run press.

The spellbook entry opens the same planner; the existing shortcut remains quick
access. A retained Classic choice requires explicit controller-readable switch
consent, never a silent mode change. Autosave/recovery and all exact casting
semantics in the mouse guide remain shared. Full input/rendering/native card
acceptance is NOT_RUN. The owner authorized a full release without those native
observations; this exact release has not been run in the game. It is not a
controller-support-complete claim. See
[capabilities and gaps](CONTROLLER-AUTHORING-CAPABILITIES.md) and
[release notes](RELEASE-NOTES-0.6.0.md).
The mixed-input alpha limitations below are historical, not the active goal.

## Historical controller test alpha 0.5.4-controller.3

Includes the same-session workflow below. Escape/Back while typing should leave
text editing only, even if TMP cancels first; a second deliberate press dismisses
the next layer. Long results scroll by overlapping viewport-sized steps, not a
percentage of the whole report. Native usability is still unqualified; first
test Configure -> mouse click/scroll/text -> autosave -> Close -> count/status ->
Back without casting. [Alpha notes](CONTROLLER-ALPHA-0.5.4-CONTROLLER.3-NOTES.md).

## Local access-repair candidate (0.5.4-controller.2)

Not yet qualified in-game or publicly released. The intended new same-session
workflow is: controller campaign menu -> displayed Buff Planner shortcut ->
**Configure plans** -> edit the actual planner with mouse and keyboard ->
**Close** -> controller routine selector. Edits use existing autosave; no restart
or global input-mode switch. A failed save remains Not saved and blocks execution.
Create/edit plans with mouse and keyboard; run saved routines and request Stop
with a controller in native controller mode. This is NOT full gamepad graph editing.

Configure is the first row and default for an empty plan. Running an empty
routine reports that nothing is configured to cast. Use D-pad Up/Down and the displayed native Confirm/Back icons;
Confirm says Open planner, Run Long, Stop, etc. Explicit View results opens a
scrollable view; D-pad scrolls and Back returns to routines. Basic instructions
and the latest outcome no longer require explanation pages. Stop remains separate.

In the editor, use the physical mouse for selection/scrolling and keyboard for
search/text. Back first leaves active text editing, then dismisses the top
description/Resources/casting focus, then returns to routines. Close also returns
to routines after release. Run inside this controller-opened editor explains
returning to the selector, avoiding a run held behind the editor. Stop a running
routine before opening Configure. Ordinary mouse-mode authoring/Run is unchanged.

The controller spellbook additionally has a Buff Planner footer when a mapped
action is free (normally the right-stick click candidate; follow its actual
glyph). Y remains native book switching. The entry opens the actual editor,
not a spell-specific plan; it is inactive in Metamagic/context/modals. Editor
Close returns to routines, not a reconstructed book selection. A native fan
card and original-book return are deferred. Rendering, pointer use and native
controls still require the [new acceptance checks](CONTROLLER-UI-ACCEPTANCE.md).

## Local controller execution preview (0.5.4-controller.1)

Create/edit plans with mouse and keyboard; run saved routines and request Stop
with a controller in native controller mode.

This sentence describes the implemented preview workflow. Physical controller,
cold startup, rendering and real buff/resource qualification remain pending;
see [controller acceptance](CONTROLLER-UI-ACCEPTANCE.md). This is not full
controller editor support or a public release recommendation.

After authoring and saving your plan, use the game's supported controller-mode
workflow. Open its normal campaign menu (the Inventory/Character/Spellbook
cards), then press the button shown beside **Buff Planner — saved routines**.
Release the opening button. D-pad Up/Down focuses Long, Important, Short or
Stop; the displayed Confirm button runs that action. Focusing a routine does
not run it. Mode, availability policy and save status are shown above the rows.
Unreadable/unresolved data says **Not saved** immediately. Reopening keeps the
latest refused attempt visible instead of replacing it with an older completed
run; a later completed run supersedes that refusal.

While casting, Stop uses the existing rule: the cast in progress may finish,
then later casts stop. The selector itself does not pause the game. If the game
was already paused, casting waits; Back returns you to native pause controls.
Results and refusal details are paged with D-pad Left/Right. Back closes after
you release the controls, then you can continue playing.

Empty plans explain mouse/keyboard setup. Failed saves, unavailable castings
and other canonical refusals remain refusals: use the mouse editor for repair,
Retry save or Reload. A retained Classic choice requires mouse/keyboard setup
of the casting-first planner and import review; it is never switched silently.
There is no controller Setup button leading into a mouse-only editor.

Windows on DATA recognizes the owner's USB Xbox 360 controller. This alone
does not establish that the game recognized or executed its mapped inputs on
this candidate. Follow the game's displayed icons; no device/remapping claim
extends beyond the eventual observed test. Other controller families, Linux,
Steam Deck and consoles are unqualified. The mouse guide below retains the
established 0.5.2 authoring workflow.

## Mouse and keyboard authoring

This guide describes the casting-first planner in 0.5.2. It is the only normal
planner: there is
no Save button, no Accept Plan step and no Classic switch in the planner.
"What has been checked in the game" at the end says exactly which parts a
guarded in-game run has observed at this build, and which have not.

## Opening the planner

- **Ctrl+Shift+B**, or the HUD's **Setup (gear)** button, opens the
  planner. The mod's page in Unity Mod Manager (Ctrl+F10) is a normal entry
  point too and names both. The four HUD buttons are a row of the game's own
  button panel, above its first four columns (0.5.0).
- In the spellbook, **BUFF PLANNER** beside **METAMAGIC** closes the
  spellbook and opens the planner. It is there for every character,
  including one who cannot cast or has no Metamagic (0.5.0).
- The planner is one of the game's windows (0.5.0): opening the inventory,
  the character sheet, the spellbook or another game window - by its key,
  its HUD button or its tab - closes the planner and shows that window.
  Reopening the planner returns to the same buff and plan. Typing in the
  planner's search never triggers the game's keys.
- A game that still uses the Classic planner (chosen in an earlier version)
  keeps it until you choose **Switch to the casting-first planner** on the
  mod's settings page. The switch is one way: there is no route back to
  Classic inside the game. Your classic plan file is never changed.
- New and unset profiles start in the casting-first planner with **Instant**
  casting. An explicit **Animated** choice from an earlier version is kept.
- The planner opens on the game's own aged page over its table and plays the
  game's paper sound once, as the character sheet and the journal do (0.4.2).

## The first open after upgrading

The first time a campaign opens, its classic plan (if it has one) is
imported into a separate casting-first plan:

- the classic plan file is not modified, and a byte-exact copy of it is
  archived beside it (`kbp-casting-<hash>.orig`);
- anything the import cannot decide for you stays a **Draft** with its
  reason in words. A classic casting that let the planner choose "any
  caster" is imported with no caster: pick one under **Cast by** - the
  planner never guesses it from today's party;
- the imported plan saves itself, so closing the planner or restarting the
  game keeps it exactly as imported.

## Authoring castings

Each casting is exactly one cast: one caster, one spell source and variant,
one target (or one group origin), and its own enhancements. Nothing is
expanded, merged or substituted behind your back.

1. Pick a buff in the list on the left (search, or the All / Spells /
   Abilities / Other tabs). Spells with the same effect share one buff; every
   class ability is its own buff (0.4.2), so the Ninja's Shadow Clone is
   listed under Abilities beside, not inside, Mirror Image.
2. Pick a caster in the left lane. When the caster can cast the buff in
   more than one way, pick the exact source row (spellbook and level, item
   or ability); each row says what the whole plan leaves of that pool. A
   normal caster/source click always chooses the source for the **next**
   assignment, even while you are inspecting an existing casting.
3. Click a legal recipient on the right to add one casting. Keep clicking
   other recipients to add more castings with the same source and draft
   options; no Done step is required. Clicking a recipient already assigned
   this exact buff/variant in this routine removes that assignment, and Undo
   restores it. Two allies are two castings. A group/area spell remains one
   casting at its authored origin; clicking a covered member does not create
   a duplicate group cast.
4. Click a casting card to inspect its individual enhancements, recast policy,
   order and Remove control. Inspection does not change what ordinary
   caster/source or recipient clicks mean. To edit that one casting, choose
   **Change recipient** or **Change caster/source**, then make the one intended
   choice; the edit control turns itself off after success. **Done** or Escape
   leaves inspection, but is not part of normal multi-recipient assignment.
5. The **Casting options** panel on the right (0.5.2) shows, in order:
   **Done**; who casts it on whom ("Linzi » Hedwirg") and from which
   source; explicit **Change recipient** and **Change caster/source** controls;
   its state ("Ready", "Active · Will skip", "Active · Will
   recast", or why it is not ready); **Recast if active**; its
   **Enhancements**, each with what it does, its source and what is left
   (one that cannot be used says why); what it spends ("If cast" when the
   run will skip it, because it spends nothing then) with **Resource
   details**; **Cast earlier** / **Cast later**; and **Remove casting**.
   With nothing selected it shows **New casting**: only the next step, and
   **Recast if active** for the castings you add next. To move a casting to
   another routine, select that routine above, add it there and remove the
   old one.
   There is no Disable or Duplicate any more: remove a casting you do not
   want. A casting an earlier version left **Disabled** still loads, is
   never cast, blocks nothing, and can be removed.
6. **Undo** undoes the last edit (and saves).

**Group castings** (0.4.0) are one cast centred on one party member (or
the caster). The cast affects whoever the spell's area reaches from that
centre when it is cast; the panel shows who is expected to be reached, but
nobody is "required" and a member standing outside the area never blocks
the cast. Plans saved by 0.3.0 with required recipients still load; those
choices are archived beside the plan (`*.pre-0.4.0.orig`) the first time
the plan is saved and no longer constrain anything.

**Enhancements** show only what is meaningful for that exact caster,
source and spell (for example Extend or Brown-Fur Powerful Change when they
apply; Piercing or Persistent are not offered for a beneficial spell such
as Good Hope). An enhancement you chose earlier that no longer applies stays
visible on the casting with the reason, so you can remove it; it is never
dropped silently.

**Share Transmutation** (Brown-Fur Transmuter, from the KingmakerGunslinger
mod): for an eligible personal transmutation, after choosing the exact
caster and source, choose **Share with an ally** before clicking the
target, then click each ally you want. Share stays selected while the buff,
caster, exact provider and routine remain unchanged, so one batch can add
several recipients. It clears when any part of that draft context changes;
choices already saved on earlier castings do not change. The choice appears
only for a caster and source that can use it; a saved casting whose Share no longer applies keeps
it visible with the reason so you can untick it. Without Share the spell stays self-only. The
Arcane Reservoir cost is budgeted together with the spell's own cost; when
either is short the casting is blocked as a whole. Turning Share off on a
casting keeps its ally target visible and blocked (so you can repair it or
Undo); it does not change castings you already made.

## Characters outside the current party

*From 0.6.26.* You keep one saved plan for the campaign. The planner shows,
counts and casts only what applies to the characters who are with you now,
for example when one of them is alone in the capital.

- A casting is hidden while its caster, its target (a pet included) or the
  character its group spell is centred on is outside the party. It is never
  given to someone else. It keeps its place, uses no slots or charges, and is
  not reported as a problem. When everyone it needs is back, it applies again.
- A group spell centred on its own caster stays. Its reach is worked out for
  the characters who are here.
- **40 hidden (outside party)**, at the right of the routine tabs, opens the
  complete plan, starting at the selected routine. The list says who each
  hidden casting is waiting for as far as the planner knows. It is for reading
  only, and it says so if your latest edit is not saved yet.
- A line's **#13** is its place in the saved plan, so numbers can skip. While
  something is hidden, the casting details also give its place among the lines
  you can see. **Earlier** and **Later** move past the next visible line.
- If a whole routine is hidden, the planner says **No castings for the current
  party**, and running it casts nothing. You can still add castings.
- **Clear plan** clears every routine and says how many hidden castings that
  includes. One **Undo** restores them all. If the party changes before you
  confirm, nothing is cleared, the question closes and you can open it again. If the planner cannot
  read the party, you cannot edit the plan until it can. **Undo** still works.
- **Needs a caster** now means only that no caster was ever chosen. Someone
  who is here but cannot cast (no slots left, spell not known, target
  unconscious) is still shown with the real reason.

## Everything saves itself

Every deliberate edit - adding, moving, retargeting, changing a caster or
source, choosing enhancements, Undo, changing a setting or the casting
mode - is saved the moment you make it. Browsing, hovering, reading a
description and selecting never write anything.

A successful save says nothing. If a save fails, a notice at the top says
why, your edits stay in the planner, the
last good file on disk is kept, and runs refuse until the newest edit is
saved. The notice then offers **Retry save** (or **Reload** when the stored
plan itself could not be read).

## When a spell leaves a spellbook

If you un-prepare the last prepared copy of a spell, the castings that
depended on it are removed too (0.4.2). This happens the next time you open
the planner or press a routine, with the spellbook closed. The edit saves
itself, and a notice at the top says what it did, for example: "Removed 2 Mind Blank
castings: no longer prepared in Felix's and Leinna's spellbooks. Undo
available." **Undo** brings them back, and they then stay until that
spellbook changes again, or until you restart the game or use the
planner in another campaign. The plan from before such a removal is kept beside it
(`*.pre-spellbook-removal*.orig`).

A spontaneous caster who no longer knows a spell (retraining) keeps its
castings (from 0.6.26; earlier versions removed them). They stay visible and
say that the caster no longer knows the spell. Choose another caster or
source, or remove them. If the caster learns the spell again, they work as
before. If the caster still knows the spell but no longer has the metamagic
version you chose, the planner says that instead and never swaps in the plain
spell.

Nothing is ever removed for:
- a spent slot or a caster with no uses left (the spell is still in the book);
- a caster who is dead or unconscious;
- a casting hidden because someone it needs is outside the party. It is
  checked afresh when they return;
- loading;
- a spellbook the planner could not read with certainty;
- combat, or a running routine.

Another prepared copy of the spell keeps its castings.

## Reading a spell's full description

Right-click a buff in the list, the selected buff's header, or a casting
card: the game's own spell description window opens over the planner, the
same window the spellbook opens (0.5.0). A casting shows its caster's own
spell; a buff with no caster and source chosen shows the base spell. Long
descriptions scroll in the window. **Escape** (or the window's close
button) closes it first, then the selected casting, then the planner; the
planner's Escape never opens the game's own menu. Reading descriptions
never changes the plan.

The planner is drawn with the game's own fonts, paper, frames, buttons and
checkboxes, borrowed from the running game (no game art ships with the
mod); if any of them cannot be found, the planner falls back to the
earlier look for that part.

## Running a routine

- On the HUD, the **moon** runs **Long**, the **diamond** runs
  **Important** and the **sun** runs **Short** - one left-click each. The
  planner does not open. The planner's own **Run** button runs the routine
  selected in the planner (the planner closes while the party casts).
- Every route uses the same checks: the latest saved plan, the party as it
  is at that moment, and every casting re-checked before it is cast.
  Nothing runs on a stale plan and no routine needs an acceptance step.
- **Unavailable castings (0.6.10).** **Cast available** is the default:
  run the affordable castings in your authored order, and explain every uncast
  entry in the normal game log. Your exact caster, source, targets, enhancements
  and assignments stay saved for later. Nothing substitutes another source or
  weakens an enhancement. Already-active and disabled entries keep their meaning.
  If the game keeps an existing effect when a cast completes (for example a
  recast over a longer-lasting buff), that entry is reported as not confirmed,
  with its spent slot or charge. Later independent castings still run. A later
  casting of the same effect on the same character is not attempted. Refusals,
  unfinished casts and uncertain cleanup still stop the routine
  ([details](CASTING-INTERRUPTION-REPAIR.md)).
- **Require full plan** is an unchecked checkbox beside Resources and Mode in
  the execution footer. Check it to prevent starting when a needed casting is
  unavailable; otherwise-ready castings are then withheld without spending.
  The saved choice applies to HUD, mouse and controller Run, previews and Resources.
  This checks readiness before execution; a native failure after starting can
  still stop the routine after earlier casts have spent resources.
- **One-time upgrade.** Supported profiles older than format 6.5 switch to
  Cast available once, including files that serialized Require full plan.
  Old files did not record whether strict mode was deliberately chosen, so
  strict users must enable it once after upgrading. Later saves and updates
  preserve your choice. The upgrade changes no assignments or other preferences,
  writes through normal autosave/Run persistence, and must save before casting.
  Combat, save, import, identity, session-lock and dispatch safeguards still apply.
- **Never during combat (0.4.0).** A routine pressed while the party is in
  combat is refused with "Buff routines cannot run during combat." Nothing
  is spent and no casting is singled out; press again once combat is over.
  This is no longer a setting.
- **Instant or Animated (0.4.0).** The planner's **Mode** button chooses.
  Instant never falls back to a normal animated cast: a casting that cannot
  be cast instantly is Not Ready while Instant is chosen, and the planner
  shows it with the reason. Choose **Animated** to cast it with the game's
  normal casting. The old "animate buffs that cannot be instant" checkbox is
  gone.
- **Already active.** With **Recast if active** unticked (the default) a
  casting is skipped only when its recipient already has an effect at least
  as good (the card says "Active · Will skip"); a weaker or expiring effect
  is recast ("Active · Will recast"), and so is any casting with **Recast
  if active** ticked.
- **Stopping.** Press the running routine's HUD button again: the cast in
  progress finishes and nothing after it starts. Changing area, disabling
  the mod or closing the game stop a run at once.
- **Results (0.6.10).** A started run logs its terminal summary once,
  followed by visible named lines for every uncast entry, including its caster,
  recipient/group and reason. A no-op or refusal logs once even if the planner
  is already open. Availability refusals never force the planner open or steal
  input; an open planner keeps its notice and card feedback. Explicitly opening
  the planner still works. Confirmed, already-active, disabled, unavailable,
  withheld, failed/unconfirmed, interrupted and not-attempted outcomes stay
  distinct. The game still logs successful spells itself. Diagnostic evidence
  remains in the Unity Mod Manager log (`[KBP-CF-RUN]`).
- **The footer** has **Resources**, the availability policy, **Mode**,
  **Clear plan**, **Undo** and **Run Long** / **Run Important** / **Run Short**.
  The tooltip of each says what a click does now or why it cannot. Save problems
  and refusals show as a notice at the top.
  **Resources** opens an opaque, scrollable parchment table. Choose the selected
  routine or all routines without rest; rows are grouped by caster/shared owner
  and show Available now, Saved need, Would spend and Short under the current
  policy. Close it with Close, Escape or by opening a peer window.

## Files

Everything the planner stores is in
`%USERPROFILE%\AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\KingmakerBuffPlanner`,
in the folder `UserSettings`. Versions up to 0.6.26 kept the same files in
`Mods\KingmakerBuffPlanner\UserSettings`; they are copied from there once and
the old files are left unchanged. **Saved plans** in the mod settings (Ctrl+F10)
opens the folder and lists the copies of your plan.

| File | Content |
| --- | --- |
| `planner-mode.json` | The planner mode (casting-first unless an older Classic choice is still stored) |
| `kingmaker-buff-planner-casting-<campaign>.json` (+ `.bak1..3`) | The casting-first plan and its settings |
| `kingmaker-buff-planner-<campaign>.json` | The classic plan, never modified by the casting-first planner |
| `kingmaker-buff-planner-review-<campaign>.json` | Which problems you accepted |
| `kbp-casting-<hash>.orig` | Byte-exact archive of the classic plan taken at import |

A plan file this version cannot read (for example one written by a newer
build) is never overwritten: the planner says so and refuses to save until
it is resolved. The same holds when a saved plan has disappeared: nothing is
saved until you use a copy or start a new plan.

## Installing and rolling back

> **Before updating, reverting or reinstalling Buff Planner**, exit Kingmaker. Copy the entire `Mods\KingmakerBuffPlanner` folder, including `UserSettings`, somewhere outside the game and mod manager folders. Check that the copy contains your profile files. Keep it until you've checked your routines with the full party after restarting the game. Kingmaker saves don't contain these plans. If your plan looks empty, keep both copies and avoid making edits or clearing the plan until you've checked for hidden castings and backups.

Then install over the existing folder and confirm Unity Mod Manager lists the version you installed. 0.5.2 is
listed as Kingmaker Buff Planner; from 0.5.3 the same entry is named
Mr. Bard's Kingmaker Buff Planner and keeps the same folder and profiles.
Its log line
`[KBP-BOOT] Main.Load exited;version=<version>;commit=<commit>` names the
source commit. Updating, importing a backup, going back to an older version and
uninstalling are described step by step in
[Installation and Use](INSTALLATION-AND-USE.md).

## What has been checked in the game

The 0.5.2 human-feedback source passed focused source/build/behavior checks,
including the exact Seamantle and Resinous Skin/Share sequences. The retained
rc5 live milestone stopped before game launch when the physical display changed
during its guarded purity prerequisite. It therefore supplies no fresh rendered
Resources, assignment, policy-execution or latency observation for these new
paths. Historical 0.5.0 evidence still covers the unchanged native appearance
and HUD. See the [exact rc5 receipt and limitation](HUMAN-FEEDBACK-REFINEMENT-0.5.1-RC5.md).

0.5.0 (guarded runs `kbpnui-*` on 2026-10-10/11 on the disposable automation
campaign only, at the session display (1920x1200, later 1920x1080) and at
1280x720; full record with run ids, builds and captures in
`docs/QUALIFICATION.md`):

| What | Checked in the game |
| --- | --- |
| HUD row and frame | Yes: four cells on the native panel's first four columns, the frame enclosing them, the old rail hidden; idle and hover use the game's own cell art; tooltips unchanged |
| Spellbook pair | Yes: METAMAGIC and BUFF PLANNER at one height and baseline for two casters; BUFF PLANNER alone for a character who cannot cast; it opens the planner |
| Spell description | Yes: the game's own window from a right-click, drawn above the planner; Escape closes it, then the selection, then the planner; the plan unchanged |
| Other windows | Yes: the inventory, character sheet and spellbook each closed the planner and showed; pause and selection unchanged; reopening kept the buff |
| Typing in the search | Yes: with the search focused, the game's own key handler stands down |
| Save failure | Yes: a plan file held by another program showed "Not saved" with Retry save; Retry save saved; Undo restored the plan |
| Planning | Yes, without moving the mouse: select, move, Cast later, Done, add, change caster and remove, each undone; the plan ended exactly as it started |
| Game log | Yes: a refused Long press added one line; the routines of the guarded casting run added their result lines |
| Physical mouse and keyboard | No: the checks press the same controls without moving the mouse or pressing keys |
| Remapped keys, prepared casters, pets, metamagic variants | No |

0.4.3 (the owner-accepted 0.4.2 build `7a0842f` - 0.4.3 adds only the version
number and documentation - guarded runs `kbp042-*` on 2026-10-09/10, disposable
test campaigns only; full record in `docs/OWNER-FEEDBACK-0.4.2-HANDOFF.md`):

| What | Checked in the game |
| --- | --- |
| Aged page, table and ink | Yes at 1920x1200 (`kbp042-paper-01`): the game's own page (`Card_Big`) and table resolved and drew untinted; the inventory, character sheet and map were captured in the same session for comparison; the spell description is on the same page |
| Opening sound | The game's paper sound was posted once per open: 1/1 on opening, still 1/1 after two refreshes and the spell description, 2/2 and 3/3 after two close-and-reopen cycles. Whether it is audible: the owner's check |
| Castings of a spell removed from a spellbook | Yes (`kbp042-removal-05`, repeated on the final build as `kbp042-removal-06`, without mouse input): the game's own removal took Resistance out of Tartuccio's book; exactly its two castings were removed, saved and archived, the planner showed "Removed 2 Resistance castings: no longer known in Tartuccio's spellbook. Undo available.", and Linzi's casting of the same spell stayed |
| Spent slots keep castings | Yes: every level-1 slot of Linzi's book was spent with the game's own spend; her castings stayed and no resource changed when the routine was pressed (her planned spells are cantrips, so a buff whose own uses run out is checked in code only) |
| Unrelated problems are not waived | Yes: an unrelated Draft casting stayed and still blocked; the Long routine evaluated only what was left |
| Un-preparing a prepared spell | No: no mutable test party has a prepared caster (proven against the game's own spellbook code) |
| Shadow Clone | No: no test party has a ninja. Its card, legality and plan are proven against the ability's own native blueprint |

0.4.1 (the owner-accepted 0.4.0 candidate rc4 `009b6dd` - 0.4.1 adds only the version
number and documentation - guarded runs `kbp040-rc4-*` on 2026-10-09, disposable test
campaigns only; full record in `docs/REMAINING-WORK-0.4.0-HANDOFF.md`):

| What | Checked in the game |
| --- | --- |
| Spellbook Buff Planner button | Yes: opened the planner three times from the native spellbook, closed with Escape; a simulated failure reopened the spellbook |
| Routines during combat | Yes, Instant and Animated, casting-first and Classic: refused with "Buff routines cannot run during combat.", nothing spent, saved or opened; the next press after combat behaved normally |
| Direct graph editing | Yes (mouse): add, same-portrait remove, move, change caster, Undo, Escape leaves the selection then closes; edits saved themselves. Group re-centring and Share visibility: not in the test party (checked in code) |
| Magic Circle against Alignment | Yes, Instant and Animated: cast on an ally, slot spent once, circle confirmed, nothing left held |
| Buff catalogue | Yes: catalogue exports before/after for three mod profiles; Hideous Laughter, the Heal skill's Treat Affliction / Treat Deadly Wounds and Inspiring Recovery no longer listed; Targeted Bomb Admixture, Light, Daylight, Elemental Bastion and Call of the Wild's hex wards listed; every removal adjudicated in `planning/CATALOG-AUDIT-0.4.0.md` |
| Scroll paper and spell scroll | Yes at 1920x1080 and 1280x720 windowed; the description scrolls on its own; Escape closes it first, never the game menu |
| Instant "Not Ready" for an animated-only casting | No: no test party has such a source after the Magic Circle repair (checked in code) |

0.3.0 and earlier:


Every row below was observed by a guarded run of the qualified candidate
(source commit `8d7681d0`, batch r15, 2026-10-03) on disposable test
campaigns, never an ordinary save; the 0.2.0 and 0.3.0 release commits add only the
version number and documentation to it. The full record with run ids is
`docs/E01-E27-ACCEPTANCE-MATRIX.md`.

| What | Checked in the game |
| --- | --- |
| Moon click with the planner never opened | Yes: Long ran once from a plan stored by an earlier session, only Long (Important and Short castings untouched), the effect landed, the planner stayed closed, nothing extra was submitted |
| Right-click description | Yes: the panel shows the spell's own game text and name; the wheel scrolls long text and not the graph; Escape closes it, then the planner, never the game menu |
| Continuous scroll | Yes: an overflowing plan scrolled under the mouse wheel on one uninterrupted parchment |
| Autosave, reopen and save reload | Yes: three castings, a retarget and Undo survived closing, reopening and reloading the save with no save step |
| Upgrade from a classic plan | Yes: imported once, classic file unchanged and archived, "any caster" castings kept as Drafts with no caster |
| Share Transmutation (and with Powerful Change) | Yes, Instant and Animated: the personal transmutation landed on the ally once; slot and Arcane Reservoir charged exactly (Share 1; Share + Powerful Change 2); a plain cast by the same caster afterwards was normal; a casting its source could not fund was refused whole |
| Spell slots, Stop, repeat, Always recast | Yes, Instant and Animated |
| Group spells, Powerful Change, Extend rod, single-use ability pools | Yes (Instant) |
| Shared resources across buffs and rods; all-or-nothing reservation | Yes (Advanced test campaign) |
| Windowed display | No: every 1920x1080 run was fullscreen |
| Important and Short HUD buttons clicked physically | No (they share the moon's code path; source-tested) |
| Quitting to the desktop and restarting the game | No (a save reload and a fresh load from disk were checked) |
| A save failure in the game | No (source-tested with real files) |
| Metamagic spell variants, pets, multi-use ability pools, area change during a run | No |
