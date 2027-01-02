# Mr. Bard's Kingmaker Buff Planner 0.6.27-alpha.1

Owner-authorized pre-runtime alpha for testing one change: saved plans move out
of the mod folder. This exact release has not been run in the game. It is a
GitHub prerelease, and 0.6.26 remains the latest stable release. Most players
should wait for the stable version.

## What changes

- Plans, their backups and the planner choice are kept in
  `%USERPROFILE%\AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\KingmakerBuffPlanner`.
  The first start copies the old files there and leaves the originals alone.
  Replacing the mod folder after that no longer deletes plans.
- **Saved plans** in the mod settings (Ctrl+F10) opens the folders, brings in a
  backup, compares copies and starts a new plan. Whatever it replaces is kept.
- A plan that is missing, damaged, locked, from a newer planner or from another
  campaign is no longer treated as "no plan". Nothing is saved over it until you
  choose.

## Before you install

Exit Kingmaker and copy the whole `Mods\KingmakerBuffPlanner` folder, including
`UserSettings`, to a place outside the game and mod manager folders. Check that
the copy contains your plan files, and keep it until you have finished testing.

## Suggested test

Play on a new save slot, so that your own saves stay as they are.

1. With your current version, note how many castings each routine has with the
   full party. Exit the game and make the copy described above.
2. Install this ZIP over the existing folder. Do not use Uninstall or Revert
   first. Start the game and load the campaign.
3. The planner should say once that your plan was copied. Compare every routine
   with your note.
4. Go to the capital, or anywhere else the party becomes smaller. Open the
   planner. Castings of absent characters are hidden and counted. Change one
   visible casting.
5. Gather the full party again and check that every casting is back and your
   change is there. Restart the game and check once more.
6. Exit the game, delete `Mods\KingmakerBuffPlanner`, and install the ZIP again.
   The plan should still be there. Only the planner's language choice is reset.

If a plan is missing or wrong, do not rebuild it. Exit the game and keep the new
`KingmakerBuffPlanner` folder, your copy, and the Unity Mod Manager log.

## Going back to 0.6.26

Older versions do not see the new folder. Exit the game, install 0.6.26, and copy
the files from the new `UserSettings` folder into
`Mods\KingmakerBuffPlanner\UserSettings`.

[Installation and use](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.27-alpha.1/docs/INSTALLATION-AND-USE.md)
