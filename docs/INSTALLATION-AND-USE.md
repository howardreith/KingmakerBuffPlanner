# Installation and Use

Mr. Bard's Kingmaker Buff Planner was published as Kingmaker Buff Planner through 0.5.2. Its UMM ID, DLL, `Mods\KingmakerBuffPlanner` folder and `UserSettings` profiles are unchanged by the rename. It is released under the MIT License; the release ZIP includes `LICENSE` and `THIRD-PARTY-NOTICES.md`.

## Read this before you update

> **Before updating, reverting or reinstalling Buff Planner**, exit Kingmaker. Copy the entire `Mods\KingmakerBuffPlanner` folder, including `UserSettings`, somewhere outside the game and mod manager folders. Check that the copy contains your profile files. Keep it until you've checked your routines with the full party after restarting the game. Kingmaker saves don't contain these plans. If your plan looks empty, keep both copies and avoid making edits or clearing the plan until you've checked for hidden castings and backups.

This matters for every version up to and including 0.6.26. They keep your plans inside the mod folder. In Unity Mod Manager, **Uninstall** and **Revert** delete that folder, and so does replacing it by hand.

Versions after 0.6.26 keep plans outside the mod folder. They copy your old plans there the first time the game starts with the new version. A plan that was deleted before that first start cannot be brought back without a backup.

## Requirements

- Pathfinder: Kingmaker Enhanced Plus Edition 2.1.7b.
- Unity Mod Manager installed for Kingmaker. Published releases through 0.6.20 declare 0.28.2 in their `Info.json`. Releases 0.6.21 through 0.6.26 declare and compile against 0.31.1 and require 0.31.1 or later. Native testing for these releases is documented in the release records. [UMM compatibility](UMM-COMPATIBILITY.md)
- The release ZIP for Mr. Bard's Kingmaker Buff Planner. Call of the Wild is optional and is not bundled.

## Install

1. Exit Kingmaker and make the backup described above.
2. Extract the release ZIP into Kingmaker's `Mods` directory, over the existing folder. Do not delete the old folder first. The resulting path must be `Mods\KingmakerBuffPlanner\Info.json`.
3. Start Kingmaker through Steam in the normal way and confirm Unity Mod Manager lists the planner once, with the version of the ZIP you installed. 0.5.2 and earlier are listed as Kingmaker Buff Planner; from 0.5.3 the same entry is listed as Mr. Bard's Kingmaker Buff Planner.
4. Load a campaign. Open the planner with the HUD's gear button, the spellbook's BUFF PLANNER button or Ctrl+Shift+B.

In native controller mode, use the selectable Buff Planner card in the RT/R2
campaign menu or the controller spellbook footer. Follow its displayed mapped
controls for semantic focus, search/text entry, exact casting authoring and Back.
The quick shortcut remains available for saved routines/Stop. Version0.6.0 is
owner-authorized before native qualification: this exact release has not been
run in the game. Test no-cast authoring/return in a disposable plan first;
[controls and evidence limits](CONTROLLER-AUTHORING-CAPABILITIES.md).

Do not copy game DLLs, Harmony, Unity Mod Manager, Call of the Wild, or another mod into the `Mods\KingmakerBuffPlanner` folder.

## Plan and run

The planner is the casting-first planner; [the player guide](CASTING-FIRST-PLAYER-GUIDE.md) describes it in full. Each casting is one cast with its own caster, exact spell source, target and enhancements; every edit saves itself. The HUD's moon, diamond and sun buttons run the Long, Important and Short routines with one click, and every run reports what it cast, skipped or refused and why. The first open imports a classic plan from an earlier version once and archives the original.

Each campaign has its own plan file with up to three earlier versions beside it. Plans are never written into Kingmaker saves. The planner never overwrites a plan file it cannot read.

## Where your plans are

| Version | Folder |
| --- | --- |
| Up to 0.6.26 | `Mods\KingmakerBuffPlanner\UserSettings` in the game folder |
| After 0.6.26 | `%USERPROFILE%\AppData\LocalLow\Owlcat Games\Pathfinder Kingmaker\KingmakerBuffPlanner` |

The new folder holds:

- `UserSettings`: the plans in use.
- `Recovery`: exact copies of the files from the mod folder, and of every plan you replaced. Nothing here is deleted automatically.
- `Import`: where you put a backup that you want to bring in.
- `State`: short notes on what was stored, so that a missing plan is noticed.

To find it in the game, press Ctrl+F10, open this mod's settings and look for **Saved plans**. **Open the plans folder** takes you there.

## Update

1. Make the backup described at the top.
2. Exit the game and install the new ZIP over the existing folder, by hand or with Unity Mod Manager.
3. Start the game and load your campaign. The planner says once that your plan was copied.
4. Check each routine with the full party. Castings for absent characters are saved but hidden.

The old files in the mod folder are left as they are. After this first start you can replace the whole mod folder without losing plans. The planner's language choice is the exception: Unity Mod Manager keeps it in the mod folder.

## Bring in a backup

Use this if your plan is missing after an update and you have a copy of the old folder.

1. Start the game and load the campaign the plan belongs to. Do not rebuild the plan first. If you already did, it is kept as a copy.
2. Press Ctrl+F10, open this mod's settings and find **Saved plans**.
3. Press **Open the import folder** and copy your old `UserSettings` folder, or the whole old `KingmakerBuffPlanner` folder, into it.
4. Press **Look for copies again**. Each usable copy is listed with its date and the number of castings in each routine.
5. Press **Use this copy**, compare the two counts, and confirm.

The planner keeps the plan that was there, stores the copy, reads it back, and only then says it is done. If anything fails, the earlier plan stays. Your backup is never changed. Do not copy old files over the plans folder yourself, and do not put an old DLL back.

If you have no backup, press **Start a new plan**.

## Messages you may see

| Message says | What to do |
| --- | --- |
| The mod folder holds a different plan | An older planner probably saved it. Compare the counts under **Saved plans**, then keep the stored plan or use the other copy. |
| A plan was saved before, but its file is gone | Use one of the listed copies, or start a new plan. Nothing is saved until you choose. |
| The old plan could not be read | It is kept. Use another copy, or start a new plan. |
| The plans folder is not available | Check that the folder is not read-only and the disk is not full, then restart the game. |
| Replacing the plan was interrupted | Restart the game. It finishes or undoes the exchange; both plans are kept. |
| The plan file was changed by something else | Press **Reload** to open the file now on disk. |

## Go back to an older version

Versions up to 0.6.26 do not know the new folder. They show whatever is in `Mods\KingmakerBuffPlanner\UserSettings`, which may be old or empty.

1. Exit the game and install the older version.
2. Copy the files from the new `UserSettings` folder into `Mods\KingmakerBuffPlanner\UserSettings`.

When you update again, the planner keeps using the plan in the new folder. If the older version saved a different one, it tells you and lets you choose.

## Uninstall

Exit the game and remove the mod with Unity Mod Manager, or delete `Mods\KingmakerBuffPlanner`. With a version after 0.6.26, your plans stay in the new folder and are used again if you reinstall. Delete that folder too if you want them gone. Kingmaker saves do not depend on the mod or its plans.

## Qualification boundary

0.6.0 uses the established owner-authorized pre-runtime publication route:
source validation, the complete offline C# suite, publisher gates, deterministic
builds and strict package checks, not a native acceptance assertion. The
controller F01-F10 matrix remains NOT_RUN. No accompanying Gunslinger/CotW
change is required. See [current release notes](RELEASE-NOTES-0.6.0.md) and
[release record](RELEASE-0.6.0-RECORD.md). The following version-specific results
are historical and do not transfer to new bytes.

0.5.3 is an owner-authorized rename and licensing release of the 0.5.2 planner: offline source validation, the complete offline C# behavior suite, deterministic release builds and strict package validation ran for it, but it has not been run in the game. 0.5.2's boundary is in its release notes. 0.5.0 is the native UI finish: the planner, HUD row, spellbook button and spell description drawn and behaving as the game's own (see the release notes); its guarded in-game runs and what they did not cover are in `docs/QUALIFICATION.md`. 0.4.3 is the owner-accepted 0.4.2 build (`7a0842f`) with only the version number and documentation advanced; its source gate, guarded in-game runs and what they did not cover are in `docs/OWNER-FEEDBACK-0.4.2-HANDOFF.md`. 0.4.1 is the owner-accepted 0.4.0 candidate (rc4 `009b6dd`) with only the version number and documentation advanced; its qualification (the full source-only gate and guarded in-game runs on disposable test campaigns, with what each run did and did not cover) is recorded with exact run ids in `docs/REMAINING-WORK-0.4.0-HANDOFF.md`; earlier qualification is in `docs/E01-E27-ACCEPTANCE-MATRIX.md` and `docs/QUALIFICATION.md`. Routines never run during combat, and Instant mode never falls back to an animated cast.
