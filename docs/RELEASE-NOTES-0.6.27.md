# Kingmaker Buff Planner 0.6.27

## Back up before this update

Up to 0.6.26 your plans are inside the mod folder. Uninstall and Revert in Unity
Mod Manager delete that folder, and so does replacing it by hand.

Exit Kingmaker and copy the whole `Mods\KingmakerBuffPlanner` folder, including
`UserSettings`, to a place outside the game and mod manager folders. Then install
this version over the existing folder. Do not use Uninstall or Revert first. Keep
the copy until you have checked your routines with the full party.

## Plans survive mod updates

The first start copies your plans, their backups and the planner choice to
`%USERPROFILE%\AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\KingmakerBuffPlanner`.
The old files stay where they are. From then on, replacing the mod folder no
longer deletes your plans. Only the planner's language choice is still kept in
the mod folder.

A plan whose only copy was deleted before this first start cannot be restored.

## Saved plans

Press Ctrl+F10 and open this mod's settings. **Saved plans** opens the folders,
brings in a backup, compares copies by the number of castings in each routine,
and starts a new plan. Whatever it replaces is kept.

A plan that is missing, damaged, locked, from a newer planner or from another
campaign is no longer treated as "no plan". The planner says what it found and
saves nothing over it until you choose.

## Going back

Older versions do not see the new folder. To return to 0.6.26, exit the game,
install it, and copy the files from the new `UserSettings` folder into
`Mods\KingmakerBuffPlanner\UserSettings`.

Unity Mod Manager 0.31.1 or later is required.

This is an owner-authorized release. The owner tested 0.6.27-alpha.1 by hand in
the game: updating from an earlier version, a visit to the capital, editing a
casting, the full party again, a restart, and replacing the whole mod folder.
0.6.27 has the same code with a new version number. This exact build has not been
run in the game, and the automated in-game checks were not run.

[Updating, backups and going back](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.27/docs/INSTALLATION-AND-USE.md)
