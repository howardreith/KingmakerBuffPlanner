# Casting interruption and item-name repair

Local development checkpoint, 2026-12-06. Branch
`codex/kingmaker-buff-planner-casting-interruptions` from `origin/main`
`f0eb85d` (0.6.23, version unchanged). Product and tests
`1e5980878788db37c173e65702d5aa3831b8b485`. Release publication is a
separate task.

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

Reduce Person (`ReducePersonBuff`) and Call of the Wild's Wind Walk
(`WindWalkBuff`, personal, hours per level) use Replace. A cast over either
gives a fresh instance that the planner can confirm. The game has 55
Prolong buffs (Haste among them) and 33 Ignore buffs. Mods may add more.
A recast of one of those over a longer existing instance spends its slot
or charge, but the effect is never confirmed. The coordinator treated that
as a stop for the rest of the run. A genuine already-active skip spends
nothing and never stopped anything.

**Cast available** now continues past a failure only when it is settled
and confined to its own entry:

- the executor's single stopping record is the new settled terminal. The
  Instant transaction or Animated command completed and did not time out.
  Only the expected application is unproven;
- no refusal, submission or execution failure, count violation, unexpected
  spend, residual state or uncertain cleanup was recorded;
- the observed spend matches the reservation exactly.

The entry stays a failure and keeps its actual spend. Its prepared copy is
accounted for like a confirmed casting's, so later castings from the same
preparation resolve correctly. A later entry is withheld (not attempted,
nothing spent) if its expected effects apply, remove or test the same effect
on the same unit as a failed or withheld entry. The same applies if its
reach cannot be resolved. A withheld entry taints later entries the same
way. Timed-out or pending commands, refusals before submission (late
shortages), **Require full plan** and cancellation keep the existing stop.
The Classic runner (`HaltingPlanRunner`) is unchanged; routine runs do not
reach it.

The run log reports such an entry as "effect not confirmed: the game may
have kept an existing effect; resource use observed". A withheld entry is
reported as "not attempted: it may depend on an earlier cast whose effect
was not confirmed". The `[KBP-CF-RUN] casting` record adds `settledFailure`
and `withheld`.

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

On the old execution code, `settled-unconfirmed-continues` and
`dependent-cast-withheld` failed in both modes (`fired=cast-1`, halted on
the retained recast). `unsettled-failure-halts` and
`require-full-plan-still-halts` passed there and still pass. Source
validation passed 47 checks with 0 failures. Release DLL at clean
`1e59808`:
`309c48fdb05afa95e4d8bd6acedac1c07bcbfc67c9bd7fd26f54f5f91851c30b`.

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
buff. A failure other than the settled kind still stops by design. Native
check: in Instant and Animated, run a routine that ends with an unrelated
funded buff, after a recast over a longer Prolong buff (for example Haste)
on one target. The final buff must still be cast.
