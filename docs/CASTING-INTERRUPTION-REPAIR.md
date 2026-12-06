# Casting interruption and item-name repair

Local development checkpoint, 2026-12-06. Branch
`codex/kingmaker-buff-planner-casting-interruptions` from `origin/main`
`f0eb85d` (0.6.23, version unchanged). Product and tests
`1e5980878788db37c173e65702d5aa3831b8b485`, review corrections
`916eacb`, `3190e5e`, `b366318` and `8063a75`
([PR #33](https://github.com/howardreith/KingmakerBuffPlanner/pull/33)).
Release publication is a separate task.

## Player report

Communal Stoneskin appeared as "Ring of Power". A wand cast followed by
the spell-slot version, or both sources of Reduce Person on one target,
broke the routine and bypassed later castable spells. The player suspected
skipping an active Wind Walk (a mod spell). Their versions, UI, execution
mode and log are unknown.

## Item-granted names (`a769619`, `2e81d17`)

The reviewed patch (`8a19129`, `cf1d5cb`) was applied with `git am` as
`a769619` and `2e81d17`. The catalogue named an item
source after its granting equipment. It now uses the cast ability's name.
The equipment stays searchable and is shown in the inspector. When distinct
items grant same-named spells, the equipment name tells the rows apart.
`1e59808` adds a check that choosing each same-named row (signet, wand,
spellbook) selects that exact provider. The selection banner shows the
spell and the distinguishing source.

No installed mod or 2.1.7b localization contains "Ring of Power". The
base-game `RingOfPowerStoneItem` ("Power Stone") casts Bull's Strength, not
Stoneskin. The most likely source is a player-named crafted ring that casts
Stoneskin, Communal. The repair covers any item whose name differs from its
spell. This attribution is an inference, not an observation.

## Why later spells were bypassed (`629c7aa`)

The 2.1.7b `BuffCollection.AddBuffInternal` IL, read with `ildasm`, applies
a repeated buff according to `BlueprintBuff.Stacking`:

| Stacking | Repeat application |
| --- | --- |
| Replace (default) | removes the old buff and adds a new instance |
| Prolong | keeps the instance; extends only a later end |
| Ignore | keeps the instance unchanged |
| Summ | adds the new duration to the end |

In the base game, Reduce Person (`ReducePersonBuff`) and Call of the Wild's
Wind Walk (`WindWalkBuff`, personal, hours per level) use Replace. A cast
over either gives a fresh instance that the planner can confirm. The game
has 55 Prolong buffs (Haste among them) and 33 Ignore buffs. Mods may add
more. A recast of one of those over a longer existing instance spends its
slot or charge, but the effect is never confirmed. The coordinator treated
that as a stop for the rest of the run. A genuine already-active skip spends
nothing and never stopped anything.

Call of the Wild changes Reduce Person (`CleanUp.fixPolymorphSizeChangesStacking`).
Every buff with a `Polymorph` or `ChangeUnitSize` component gains a
specific immunity to each size buff (Enlarge and Reduce Person among them).
`ReducePersonBuff` has `ChangeUnitSize`. While a wand's Reduce Person is
active, a spell-slot Reduce Person on the same target therefore spends its
slot and leaves the old buff unchanged: the settled case below. This is a
plausible cause of the player's report; their installed versions and actual
outcome remain unknown.
[Call of the Wild source](https://github.com/Holic75/KingmakerRebalance/blob/1332fb0db844b7863f484ca978bea2349fe49769/CallOfTheWild/CleanUp.cs)

**Cast available** now continues past a failure only when it is settled
and confined to its own entry:

- the executor's single stopping record is the new settled terminal. The
  Instant transaction or Animated command completed and did not time out.
  Only the expected application is unproven;
- no refusal, submission or execution failure, count violation, unexpected
  spend, residual state or uncertain cleanup was recorded;
- the native available count, read before submission and at the terminal,
  fell by exactly one (or stayed unlimited for a free source). The cast
  count sees only the cast spell, so a spend also needs proof in its own
  currency: a prepared spell, even from a single slot, must have consumed
  exactly one valid preparation of the cast spell and nothing else (for a
  specialist's opposition-school preparation, a main slot and its linked
  slot); an ability costing several resource points must show its raw
  balance fallen by exactly the reserved units. Only a slotless one-unit
  cost rests on the count alone. Missing, partial or extra evidence stops
  the run.

The entry stays a failure and keeps its actual spend. Its prepared copy is
accounted for like a confirmed casting's, so later castings from the same
preparation resolve correctly.

A later entry is withheld (not attempted, nothing spent) if it applies,
removes or tests an effect that a failed or withheld entry was expected to
apply or remove on the same unit. A failed entry's reach includes the
planner's own reach for removal analysis: a group burst's units that only
lose an effect, and units it possibly reaches. Each reached unit's
expression is bound as the planner binds it for that recipient (caster
facts and the unit's fixed facts, such as creature type), so a branch that
cannot run on a unit changes nothing there. What an entry merely tests
never withholds anything. An entry whose
reach cannot be resolved is withheld. A withheld entry's expected changes
withhold later entries the same way. Its log detail names the unconfirmed
casts it may rest on (`withheld-dependent:<casting ids>`). Timed-out or pending commands, refusals before submission (late
shortages), **Require full plan** and cancellation keep the existing stop.
The Classic runner (`HaltingPlanRunner`) is unchanged; routine runs do not
reach it.

The run log reports such an entry as "effect not confirmed: the game may
have kept an existing effect; resource use observed". A withheld entry is
reported as "not attempted: it may depend on an earlier cast whose effect
was not confirmed". The `[KBP-CF-RUN] casting` record adds `settledFailure`
and `withheld`.

An Animated touch spell whose carrier and delivery both finished
successfully, with no held charge, now completes as a successful command
whose effect is unconfirmed (`sticky-touch-delivery-settled:`). Before, it
reported a timeout after the 12-frame confirmation window. A delivery that
finishes just before the frame limit still gets its whole observation
window. A command still in flight at the limit remains a timeout.

## Review of `9795235`

The PR #33 review reproduced four problems, all fixed in `916eacb`:

| Finding | Correction | Case that fails with the correction reverted |
| --- | --- | --- |
| P1: a one-use cast that took 3 → 1 still continued | exact single-cast count required | `cast-available-extra-spend-halts-*` |
| P1: Good Hope's cleared ally missing from the dependency check | projection carries the planner's reach | `cast-continuation-area-removal-withholds-dependent-*` |
| P2: a shared creature-type check withheld an independent spell | changes and tests tracked separately | `cast-continuation-shared-type-check-does-not-withhold-*` |
| P2: a finished Animated touch reported a timeout | settled delivery is a completed command | `cast-continuation-settled-touch-delivery-is-not-a-timeout` |

The reach is dependency metadata beside the projection, outside its
identity: it is never executed.

## Review of `cc68787`

The second review reproduced three more problems, all fixed in `3190e5e`:

| Finding | Correction | Case that fails with the correction reverted |
| --- | --- | --- |
| P2: two Mass Blessings overlapping only on an undead ally (no Undead Arcana) withheld the second | per-recipient binding in the converter's footprint (`CastingDependencyFootprint`) | `cast-continuation-unaffected-overlap-does-not-withhold-*` |
| P2: a two-point cost reads 2 → 1 casts for 5 → 3 and 5 → 2 points | raw resource balance must fall by exactly the reserved units | `cast-continuation-multi-point-spend-needs-raw-balance-*` |
| P3: a touch delivered on poll 3,599 timed out on poll 3,600 | a finished delivery completes its observation window past the limit | `cast-continuation-touch-delivered-at-the-limit-completes-its-window` |

The footprint, like the reach, travels beside the projection and outside
its identity.

## Review of `3099fee`

The third review reproduced one regression and one diagnostic error, both
fixed in `b366318`:

| Finding | Correction | Case that fails with the correction reverted |
| --- | --- | --- |
| P2: a recast that consumed exactly a linked pair of prepared slots stopped the routine | prepared spells prove their spend in slots (`PreparedSpendEvidence.SinglePreparationSpent`); point-cost abilities keep the raw balance | `cast-continuation-linked-prepared-slots-settle-*` (stops after the recast, as at `3099fee`) |
| Diagnostic: cast 4, depending only on cast 3, named cast 1 | tainted pairs keep the failures they trace to | `cast-continuation-withheld-cause-names-its-failure-*` |

`cast-continuation-single-preparation-evidence` covers the slot judgement:
the exact pair passes; a partial, extra, restored, foreign, mismatched or
unread change does not.

## Review of `d8154c8`

The fourth review reproduced one gap, fixed in `8063a75`: a one-slot
recast that kept the old buff while the game also consumed another
spell's prepared slot still continued. The slot check returned false, but
the spend rule accepted any one-unit reservation from the cast count,
which fell by exactly one because the lost slot belongs to another spell.
Every reservation of prepared-slot tokens now needs the slot proof.

| Case | With the correction | With it reverted |
| --- | --- | --- |
| `cast-available-foreign-slot-loss-halts-*` (count 3 to 2, foreign slot gone) | stops; the next spell is not attempted | fails in both modes (`fired=cast-1,cast-2`) |
| `cast-available-settled-unconfirmed-continues-*` (exact one-slot spend) | continues | continues |
| `cast-continuation-single-preparation-evidence` (spend rule for one slot) | passes | fails |

The repeat-world fixture now reports slot evidence through the production
`PreparedSpendEvidence.SinglePreparationSpent`, so the exact one-slot
spend continues on proof rather than on the count. The shared-type case now relies on the same binding: both
unbound expressions still test the ally's creature type, and the binding
resolves that fixed fact. The two Good Hope and Mass cases use native
2.1.7b blueprints with the production compiler, gate, converter, executors
and coordinator.

## Validation

All commands ran `scripts/Test-Development.ps1` in the worktree. None
launched, staged or installed anything.

| Input | Selection | Result |
| --- | --- | --- |
| `2e81d17` (names patch) | the three named catalogue tests plus `item-source-`, `duplicate-items-`, `playtest-area-wording` | 27 passed, 0 failed |
| new tests, `f0eb85d` execution code | four new `cast-available-` regressions, both modes | 4 passed, 4 failed |
| new tests, fix | same | 8 passed, 0 failed |
| `1e59808`, clean tree | every registered prefix plus `-Check PhysicalSearchEvidence` | 900 passed, 0 failed; evidence 20 passed, 0 failed; 45 s |
| `1e59808`, clean tree | `cast-available-`, `heroism-repeat-`, `item-source-`, `duplicate-items-`, `workspace-source-label-disambiguation`, `playtest-area-wording` | 75 passed, 0 failed |
| `916eacb` with one review correction reverted at a time | `cast-continuation-`, `cast-available-extra-spend-halts-` | spend: 2 failed; reach: 2 failed (`cast-continuation-area-`); tests vs changes: 2 failed; touch: 1 failed |
| `916eacb`, clean tree | every registered prefix plus `-Check PhysicalSearchEvidence` | 907 passed, 0 failed; evidence 20 passed, 0 failed |
| `916eacb`, clean tree | the focused selection above plus `cast-continuation-` | 82 passed, 0 failed |
| `3190e5e` with one second-review correction reverted at a time | `cast-continuation-` | binding: 2 failed; raw balance: 2 failed; touch deadline: 1 failed |
| `3190e5e`, clean tree | every registered prefix plus `-Check PhysicalSearchEvidence` | 912 passed, 0 failed; evidence 20 passed, 0 failed |
| `3190e5e`, clean tree | the focused selection plus `cast-continuation-` | 87 passed, 0 failed |
| `b366318` with one third-review correction reverted at a time | `cast-continuation-` | slot evidence: 2 failed; withheld cause: 2 failed |
| `b366318`, clean tree | every registered prefix plus `-Check PhysicalSearchEvidence` | 917 passed, 0 failed; evidence 20 passed, 0 failed |
| `b366318`, clean tree | the focused selection plus `cast-continuation-` | 92 passed, 0 failed |
| `8063a75` with the fourth-review correction reverted | `cast-available-`, `cast-continuation-` | 40 passed, 3 failed (the foreign-slot case in both modes, the spend rule) |
| `8063a75` | the focused selection plus `cast-continuation-` | 94 passed, 0 failed |
| `8063a75`, clean tree | every registered prefix plus `-Check PhysicalSearchEvidence` | 919 passed, 0 failed; evidence 20 passed, 0 failed |

On the old execution code, `settled-unconfirmed-continues` and
`dependent-cast-withheld` failed in both modes (`fired=cast-1`, halted on
the retained recast). `unsettled-failure-halts` and
`require-full-plan-still-halts` passed there and still pass. Source
validation passed 47 checks with 0 failures. Release DLL at clean
`1e59808`:
`309c48fdb05afa95e4d8bd6acedac1c07bcbfc67c9bd7fd26f54f5f91851c30b`; at
clean `916eacb`:
`12b54d9c775b5a519eb5abc222670a892a166f6df96b203f58415d877b367882`; at
clean `3190e5e`:
`25c2d0dd09914dc20c90f9332ff7b488a5d99a741a2aa9b0c36961823a48cddc`; at
clean `b366318`:
`a4434657e075afbf40ee5f60da36339955be260ebd2e6f97f85507356915049c`; at
clean `8063a75`:
`82e320513718f1405f38933cb4308921226d9ecba4f0c0d12cc8fd20c5aa41bb`.

The tests use the real session, compiler, gate, converter, executors,
coordinator, host and report text with simulated native observations. They
check which spells ran, their recipients, the spent and unspent slots, the
retained instance and expiry, the released prepared copy and the log lines.

## Not established

No game was run. The approved automation fixture knows only cantrip
spellbook buffs. It has no wand, no Prolong or Ignore buff to recast and no
mutable prepared caster, so the player's native outcome remains unobserved.
The first unresolved observation is the stopping entry of the reporter's run.
These two Unity Mod Manager lines from that run would resolve it:

- `[KBP-CF-RUN] terminal;...`
- the first `[KBP-CF-RUN] casting;...state=Failed...`

The first word of the detail (`TimedOutUnconfirmed`, `FailedValidation`
and so on) gives the stop class. The `effect-evidence` before/after
identity, end time and `stacking=` field show whether the game kept the old
buff. A failure other than the settled kind still stops by design.

Native check, in Instant and Animated: a group spell such as Haste is
confirmed by any one newly affected ally, so it can pass on the old code.
Isolate the target, or first give every eligible ally in range a longer
Haste. Enable **Recast if active**, recast the shorter Haste, and end the
routine with an unrelated funded buff. Verify that Haste spends one use and
is reported unconfirmed, then that the final buff lands. With Call of the
Wild, a wand Reduce Person followed by a spell-slot Reduce Person on the
same target is the direct check of the player's case.
