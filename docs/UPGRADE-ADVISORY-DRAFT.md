# Upgrade advisory (draft for owner review, NOT POSTED)

Status: prepared 2026-12-31 for the owner. Nobody has posted this anywhere. Posting it is the owner's decision.

Applies to every public release up to and including 0.6.26, for anyone who is about to update, revert, reinstall or uninstall.

## English

> **Before updating, reverting or reinstalling Buff Planner**, exit Kingmaker. Copy the entire `Mods\KingmakerBuffPlanner` folder, including `UserSettings`, somewhere outside the game and mod manager folders. Check that the copy contains your profile files. Keep it until you've checked your routines with the full party after restarting the game. Kingmaker saves don't contain these plans. If your plan looks empty, keep both copies and avoid making edits or clearing the plan until you've checked for hidden castings and backups.

The profile files are the ones whose names start with `kingmaker-buff-planner-`.

## 简体中文

> **在更新、还原或重新安装 Buff Planner 之前**，请先退出《开拓者：拥王者》。将整个 `Mods\KingmakerBuffPlanner` 文件夹（包括 `UserSettings`）复制到游戏文件夹和模组管理器文件夹以外的位置，并确认副本中有您的配置文件。重新启动游戏后，请在全队到齐时检查各个常规流程，确认无误之前不要删除副本。游戏存档不包含这些计划。如果计划看起来是空的，请保留两份文件，在检查隐藏的施法和备份之前，不要编辑或清空计划。

配置文件的名称以 `kingmaker-buff-planner-` 开头。

## Why it is needed (established)

- Up to 0.6.26 every plan file lives inside the mod folder, in `UserSettings`.
- The release ZIPs of 0.6.25 and 0.6.26 contain no `UserSettings`, so a fresh copy of the folder starts without plans.
- In the public Unity Mod Manager source ([pinned commit](https://github.com/newman55/unity-mod-manager/blob/9f1365aa82a906a1d5d3b9aad6cdaed2fbd8970c/UnityModManagerApp/Mods.cs)), **Update** unpacks over the existing folder and leaves other files alone. **Uninstall** deletes the whole folder. **Revert** uninstalls first and then installs the older version, so it deletes the plans as well.
- Deleting the folder and extracting the new ZIP by hand loses the plans in the same way.

## What a later version cannot do

A new DLL first runs after the files have been replaced. It can protect plans that are still there. It cannot bring back the only copy of a plan that was already deleted.
