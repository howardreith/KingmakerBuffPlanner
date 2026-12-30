# Kingmaker Buff Planner 0.6.26

## Castings for the current party

With part of the party away, for example one character alone in the
capital, the Casting workspace showed the whole party's plan and marked
the absent casters' castings "Needs a caster". It now shows, counts and
casts only what applies to the characters who are with you.

Your plan stays saved. A casting is hidden while its caster, its target
or the character its group spell is centred on is away, and it returns
to its place when they do. "40 hidden (outside party)" opens a read-only
list of the complete plan. The HUD buttons and the controller menu count
the same castings.

Clear plan still clears every routine. Its question says how many hidden
castings that includes, and one Undo restores them. If the planner
cannot tell who is in the party, it does not cast or edit until it can.

## Forgotten spells

When a spontaneous caster no longer knows a spell, its castings now stay
in the plan with the reason. Before, they were removed. Castings of a
prepared spell are still removed, with Undo, when the last prepared copy
leaves the spellbook.

Unity Mod Manager 0.31.1 or later is required.

This is an owner-authorized pre-runtime release.
This exact release has not been run in the game. The outstanding in-game
checks cover a real visit to the capital and back, casting a routine
while some castings are hidden, the complete-plan list and Clear plan
with mouse and controller, and retraining a spontaneous caster.

[Player guide](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.26/docs/CASTING-FIRST-PLAYER-GUIDE.md#characters-outside-the-current-party)
