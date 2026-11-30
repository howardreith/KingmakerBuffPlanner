# Kingmaker Buff Planner 0.6.23

## Resolution scaling

The Casting workspace and Classic now scale with the game window. Text,
icons, rows, and click targets grow together. The planner keeps its usual
size at 1080p, 1920x1200, and smaller resolutions. It scales to 4/3x at
2560x1440 and 3440x1440 and to 2x at 3840x2160.

You can keep a controller spell description open while the window size
changes. The description rewraps, the last lines remain reachable by
scrolling, and closing it returns focus to the original control.

## Acid Maw

Acid Maw now casts on the ranger or druid and keeps the assigned animal
companion as the buff recipient. Both planners recheck the companion's
ownership before submitting the cast and budget one ordinary spell-slot
charge. Existing saved companion assignments carry forward.

Unity Mod Manager 0.31.1 or later is required.

This is an owner-authorized pre-runtime release.
This exact release has not been run in the game. The in-game display and
input matrix and a live Acid Maw cast in each execution mode are outstanding.

[Resolution scaling checklist](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.23/docs/RESOLUTION-SCALING-CHECKPOINT.md#native-acceptance-matrix)
[Acid Maw validation and live check](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.23/docs/ACID-MAW-REPAIR.md#gameplay-status)
