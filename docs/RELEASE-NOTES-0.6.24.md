# Kingmaker Buff Planner 0.6.24

## Item spell names

Buffs granted by equipment now carry the name of the spell they cast.
Communal Stoneskin from a ring is listed as Communal Stoneskin, not as
"Ring of Power". When two item spells share a name, the planner shows
the granting equipment so each choice can be told apart.

## Cast available

A player reported that casting a buff from a wand and then the same buff
from a spell slot (Reduce Person, for example), or recasting an active
Wind Walk, stopped the routine and skipped the spells after it.

With Cast available, the routine now continues past a cast when the game
spent exactly that cast's wand charge, spell slot or resource but did not
confirm a new effect, which happens when the game keeps the existing buff.
That cast is still reported as not confirmed. Later spells that do not
depend on it still run. A spell that may depend on it is not attempted,
and the log names the cast it may depend on.

The routine still stops when a cast has not settled, when the spend is
missing or larger than expected (including another spell's prepared
slot), when cleanup is uncertain, or when a prerequisite fails. Require
full plan and cancellation behave as before.

Unity Mod Manager 0.31.1 or later is required.

This is an owner-authorized pre-runtime release.
This exact release has not been run in the game. The reported wand and
spell-slot Reduce Person sequence, a Wind Walk recast and the item names
in the catalogue are outstanding in-game checks.

[Casting repair record and in-game checks](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.24/docs/CASTING-INTERRUPTION-REPAIR.md)
