# Simplified Chinese support

The language control is in the mod's Unity Mod Manager settings. **Automatic** follows Kingmaker's active `zhCN` locale and uses English for every other locale. Before the game's localization pack is ready, Automatic shows English and checks again on update. **English** and **简体中文** select the planner language independently. Spell, item, spellbook, class, school and companion text comes from Kingmaker or the content provider. Third-party content can therefore appear in English in a Chinese game.

UMM stores the stable preference in its mod settings. A missing or unrecognized value resolves to Automatic. A switch waits for active casts, pending quick actions, focused input, composition, mouse interaction and modal operations. The casting workspace can rebuild its view around the same authoring session. A Classic or quick-controller view adopts the change when closed. A game-locale change waits for an open workspace to close so the next discovery snapshot supplies fresh names and the search index uses those names.

## Text ownership and checks

| Player surface | Implementation and catalog coverage | Verification |
|---|---|---|
| UMM settings, hotkey explanation, mode and diagnostic controls | `Main`, `PlannerSettingsText`; `settings.*` and diagnostic strings | Locale matrix, catalog audit, R03–R04 |
| Casting workspace, catalog search, enhancements, source, target and policy controls | `CastingWorkspaceScreenView`, `CastingWorkspaceSession` and partials, `CastingGraphModels`, `CastingWorkspaceModels`; workspace, authoring and graph messages | Plan/edit round trip, Unicode search, view models, R01–R05 |
| Counts, resources, empty states, tooltips, Undo and Clear | `CastingWorkspaceResources`, `WorkspaceFooterModels`, `CastingWorkspaceScreenView.ClearPlan` and tooltips | Count and confirmation tests, resource table and modal contracts, R05 |
| HUD, spellbook entry and controller routes | `BuffPlannerHudButtonController`, `BuffPlannerSpellbookEntryController`, controller integrations, `ControllerRoutineModel`, `ControllerWorkspaceNavigator` | Entry/control wiring and native-UI contracts, R01–R05 |
| Application, execution and visible game log | `CastingRunPresentation`, `BuffPlannerUiRoot`, `CastingWorkspaceSession`; progress, counts, withheld casts, skips and refusal details | Native-log and execution fixtures. Historical English log readers require separate observation for Chinese |
| Save/load, legacy import, migration and failures | `PersistenceMessages`, session presentation and reason mappings; file recovery, review and refusal messages | Corruption, newer-format refusal, backup recovery and exact persisted-plan comparison |
| Retained Classic, routine execution and description cards | `BuffPlannerScreenView`, `PlannerViews`, `PlannerSetupModel`, `PlannerUiSession`, `PlannerPresentationModels`, `AssignmentPresentationModels`, `NativeDescriptionPresenter` | Classic view models, session/run and native description contracts, R05 |

Keep object and control names, Harmony and protocol identifiers, scenario evidence fields, blueprint and provider IDs, JSON members, enum tokens and reason codes stable. Translate where a result becomes a player message. Diagnostic logs and technical exception details retain their original wording. Existing plan/routine names are literals, including names such as “Long”. Newly created built-in captions carry an optional `hasDefaultCaption` bit so they can change language after reload. Format 6.6 identifies that addition to strict readers. Documents with only literal names continue to use 6.5 after editing. Switching language never writes a plan.

## Contributing catalog changes

The UTF-8 files [enGB.json](../src/KingmakerBuffPlanner/Localization/enGB.json) and [zhCN.json](../src/KingmakerBuffPlanner/Localization/zhCN.json) are embedded in the mod DLL. Add a semantic key to both files and pass typed values to one formatted message. Preserve positional placeholder multiplicity and supported rich-text tags. The catalog loader checks values once and falls back to English for an invalid Chinese entry. The package validator reads the two actual manifest resources and compares each with its source. The runtime uses the game's Source Han Serif SC assets and a planner-owned TMP fallback chain. No font distribution or network service is required.

Run `scripts/Test-LocalizationCatalogs.ps1` from the project root for computed and literal key coverage. Run `scripts/Test-Development.ps1 -Only 'localization-,duration-'` for behavioral and assembly-backed tests. The primary English edits move word order and counts into complete messages. The display layer supplies explanatory text around otherwise unknown technical reasons.

## Glossary and player review

| English | 简体中文 | Distinction |
|---|---|---|
| plan / routine | 计划 / 施法序列 | A plan contains routines such as 长效、重要、短效 |
| casting / caster / recipient | 施法条目（动作称为施法）/ 施法者 / 受术者 | An authored entry, the unit performing it, and the unit receiving the effect |
| spell source / spell slot / charge | 法术来源 / 法术位 / 充能（物品也使用游戏内的“发数”） | Keep source identity separate from spendable uses |
| remaining duration | 剩余持续时间 | Time left on the active effect |
| skip / recast / overwrite | 跳过 / 重新施放 / 覆盖 | Skip preserves an effect, recast describes a new cast, overwrite names the selected policy |

The translation received internal review. Installed Chinese strings informed terminology including 法术位、施法者等级 and 法术延时. Native-player review is still welcome for 施法序列, 受术者 and context-specific charge wording.

**中文玩家检查步骤**

1. 在 UMM 中选择“跟随游戏”，用中文游戏打开规划器。搜索游戏中实际显示的法术名，例如队伍拥有的“法师护甲”。检查法术说明、队友姓名和来源。
2. 在英文游戏中将规划器设为“简体中文”。从 HUD 和法术书打开，检查标题、资源表、完整提示、“清空计划”和“撤销”。再将中文游戏中的规划器设为 English，确认游戏提供的名称仍为中文。
3. 使用中文输入法实际组词，分别试选词、回车确认、Esc 取消、方向键、删除、粘贴和清空。记录任何意外关闭、施法或触发游戏快捷键的情况。粘贴和输入法组词分开记录。
4. 在可命名的位置使用中英文混合名称，保存并重开。切换语言后只进行一次有意的编辑，比较名称、序列顺序、目标与来源。用手柄打开相同页面，并在窄窗口检查长提示和滚动。

## Duration contract

`KingmakerDurationAdapter` inspects the concrete source's application graph and the effective caster level. It returns **base, unextended** rounds and extendability. Supported leaves include direct buff and equipped-item enchantment actions, native fixed seconds and deterministic duration values. Supported ranks use the native caster-level progression and clamps. A conditional requires both branches to prove the same estimate. Multiple leaves must agree. Unsupported delivery actions, mixed branches, random dice, unsupported ranks and bounded traversal exhaustion yield **unknown**. Explicit permanent effects are distinct. The adapter never casts the ability or reads localized duration prose.

Identity, recipient, strength, caster level, suppression and metamagic checks still apply. An active effect under two rounds fails. For a proven per-level duration the active instance must retain at least half the planned duration. Fixed or unprovable estimates do not enable that percentage rule. The sufficiency check and the “already covered longer” observation use the same final estimate. The source and rod Extend bits are combined once. The independent maximum-duration calculation for transient confirmation markers is unchanged.

## Candidate and evidence

**Current frozen candidate 0.6.19** · Product and harness source `7a732c4fed1fffc8d1cf740f9d54f5250c18313d`, worktree `KBP-ZHCN-AcceptanceRecords` on `codex/kingmaker-buff-planner-zhcn-0619-candidate`. Review records are committed separately. The validated package and manifest are under `artifacts/local-runtime/0.6.19/`.

| 0.6.19 artifact | Identity |
|---|---|
| DLL SHA-256 | `25e0c922d9acacaa6952b528d701a7a6be66596015adcddd46b6c2942598cea1` |
| ZIP SHA-256 | `34e90fe9cb9881cbe309b49fc1bb10380313c10ac5f17f163c1e585edc7f910e` |
| Assembly MVID | `7be8e4f8-1412-4bbc-a351-eca3059e7cd7` |

The no-cast native UI fixture now looks up Resistance by its blueprint GUID in the book and by its canonical source ID in the workspace. The successful English seed in `zhcn17-en-auto-01/native-ui.json` recorded the exact fact provider `ability|7bc8e27cba24f0e43ae64ed201ad5785`. A focused regression exercises a competing source with the same display name, English and Chinese captions, and an absent comparison source. This harness change accounts for the new DLL.

| 0.6.19 verification | Receipt in the frozen worktree |
|---|---|
| Focused suite 54/54, full C# suite 749/749 | `artifacts/zhcn19-focused.log` and `artifacts/zhcn19-source.log`. Same development prefixes as 0.6.18. |
| Build 1/1, package 8/8, local package 1/1, installed UMM 6/6 | `artifacts/zhcn19-build.log` and `artifacts/zhcn19-umm.log` |
| 1,086 keys per catalog and 1,083 call sites, zero errors | `artifacts/zhcn19-catalog.json` |
| Candidate pre-live aggregate | PASS, exit 0. `Test-SourceOnly.ps1` recorded aggregate 1/1, including deployment purity 5/5, child arguments 14/14, launcher file purity 13/13 and install rollback 16/16 in `artifacts/zhcn19-source.log`. |

### Mods recovery for zhcn19-zh-auto-01

History: the lock and receipts named below no longer exist, so the ordinary recovery described here can no longer finish this run. [LAB-ADMINISTRATIVE-CLOSURE.md](LAB-ADMINISTRATIVE-CLOSURE.md) has the later state and the proposed closure.

The Chinese/Automatic game-side checks passed on frozen 0.6.19. The original transaction failed completion on physical display verification. Its unchanged `runtime-evidence/zhcn19-zh-auto-01/run-completion.json` has SHA-256 `d118e4d30d705f9f59f4516b9b164e7e4536d334624385f7b85969fd973286ab`. The lock-time single-monitor snapshot remains in `runtime-state/transactions/zhcn19-zh-auto-01/display-physical.json`, SHA-256 `6d00fd4563a6749e990d9c1eebc52dac89b9e983b5fec5da5f66055960122e7e`. Paths beginning with `runtime-` are relative to the lab root.

Recovery harness `416032f3b967f3243dfd45b27ac6c913d1a01777` ran from the PR worktree `KBP-ZHCN-LiveReport`. In Windows PowerShell 5.1, `scripts/Test-DisplayTransaction.ps1` passed 10/10 checks, including the 16/16 filesystem cases in `Test-DisplayModsRecovery.ps1`. These exercised interruption before, between and after the renames, refusal before mutation, retries, WhatIf, ordinary restoration, and guarded finalization on a matching display. The test log is `artifacts/recovery-zhcn19/display-transaction.txt` in the PR worktree. The product DLL and ZIP retain their frozen identities.

After a live WhatIf and fresh ownership and backup checks, `scripts/Restore-Local.ps1 -RunId zhcn19-zh-auto-01 -RestoreModsOnly -Confirm:$false` restored the installation at 15:54 UTC on November 19. The separate receipt `runtime-evidence/zhcn19-zh-auto-01/mods-recovery.json` has SHA-256 `f06c767c16c5025cc6bc1f423202485a0b2ecd5d17770e092dd8ad69d297e439`. Independent post-recovery readback is in `artifacts/recovery-zhcn19/post-recovery.json`.

| Check | Observed result |
|---|---|
| Normal Mods | All 1,134 pre-run manifest entries match, including file hashes and timestamps. Manifest SHA-256 `d21e8c400a04f36f7813a73cb040384094e6ff8c02ca1ef9365ab5b4eb068f56`. All three external dependency checks pass. The live tree has no candidate sentinel. |
| Staged evidence | All 1,116 observed entries, including the sentinel and run mutations, match in `runtime-backups/zhcn19-zh-auto-01/Mods.staged`. Manifest SHA-256 `a9a113ff2f87724b4bc0b550e84f46417933e03171db70d3ecad8b99c30d0110`. The original backup was renamed back into place. |
| Other obligations | Kingmaker exited. The game registry matched the original values and the protected-save comparison against the 95-file baseline was clean. |
| Launch exclusion | Phase `ModsRestoredPendingDisplay`, `restorationVerified=false`. The original owned lock remains. `Assert-KbpNoUnresolvedTransaction` refused admission on `runtime-state/deployment.lock`. |

Superseded, as it needs that lock and those receipts: the desktop still reports one 1920×1200 display. Once all lock-time geometry fields match the original single 1920×1080 snapshot, run `scripts/Restore-Local.ps1 -RunId zhcn19-zh-auto-01` from the recovery-capable PR worktree. It rechecks ownership, original Mods, staged evidence, registry, saves and physical geometry before releasing the lock. Confirm `status=Restored`, `restorationVerified=true`, and normal launch admission before resuming acceptance on the frozen product. The failed launch receipt remains historical after finalization.

### Historical 0.6.18 evidence

**Frozen candidate 0.6.18** · Product and harness source `14c831269c28dd3a147ca989fc8ce69619746ab0`. The frozen worktree is `KBP-ZHCN-Acceptance` at `codex/kingmaker-buff-planner-zhcn-0618-candidate`. The build manifest and artifact are under `artifacts/local-runtime/0.6.18/`. Documentation commits on the PR branch describe these bytes.

| 0.6.18 artifact | Identity |
|---|---|
| DLL SHA-256 | `a14c29a6a2f7a2ec055e1a80285a92b8ac75c11156fd80d7f614b3479404ee85` |
| ZIP SHA-256 | `4311c0df2e6269f36527b8d34563d697482a7da667823fe7f0f733e69d710ae9` |
| Assembly MVID | `0e9e5fc9-4281-4069-bb92-88971026469a` |

Both Chinese startup attempts on 0.6.17 reached the game menu. The guarded fixture loader required the English “Load game” caption. The installed assembly's `MainMenuButtons.SetupButtons` obtains `UIStrings.MainMenu.LoadGame` and applies `UIUtility.GetSaberBookFormat`. The Chinese pack's corresponding text is 载入游戏. The repair qualifies the exact formatted Chinese identities for the three TMP members when the game locale is zhCN. The unique path, sibling, component, listener, descriptor and protected-save checks still apply.

In the 0.6.17 forced-Chinese workspace, the provider label needed 21.6 units in a 21-unit text box and rendered zero glyphs. The banner lost its guidance and detail. The English inspection hint overlapped the catalog at 1280×720. The new layout gives the banner and provider rows more height and reserves the inspection hint's measured height when the lane width changes. Duplicate-name source qualifiers now use four catalog keys. The Chinese save failure notice is shorter. Arrival at a workspace in a locale fixture checks the rendered text, hint clearance, and a search by a real provider name using the bound field. This search is programmatic.

| 0.6.18 verification | Receipt in the frozen worktree |
|---|---|
| 53/53 focused checks | `artifacts/zhcn18-focused.log` · `Test-Development.ps1 -Only 'localization-,workspace-source-label,controller-workspace,clear-plan-view,casting-workspace-persistence-round-trip,native-ui-'` |
| Source 47/47, build 1/1, package validation 8/8, local package 1/1 | `artifacts/zhcn18-build.log` · `Build-Local.ps1` |
| Installed UMM 6/6, 1,086 keys in each catalog, all 1,083 lookup sites resolved | `artifacts/zhcn18-umm.log` and `artifacts/zhcn18-catalog.json` · `Test-LocalizationSettings.ps1` and `Test-LocalizationCatalogs.ps1` |
| Candidate pre-live gate | PASS, exit 0. `artifacts/zhcn18-source.log` records 748/748 C# tests, deployment purity 5/5, child arguments 14/14, launcher purity 13/13, rollback 16/16 and aggregate 1/1. `Test-SourceOnly.ps1` |

**Guarded run `zhcn18-zh-auto-01`.** The fixed loader opened WORKING in zhCN/zhCN. The native name search for 光亮术 narrowed eight sources to three and restored the catalog. The banner detail, guidance and provider labels rendered. Hint preferred height was 18.72, its rectangle was 19 and the catalog started at 21. See `nui-localization-layout-search.json`, `nui-planner-from-spellbook.png` and `nui-facts-hud.json`. The run subsequently FAILED because authoring searched for the English display name Resistance and picked a different source with only two legal targets. The subsequent unseeded popup and catalog checks failed. `run-completion.json` (SHA-256 prefix `e759e8ac45c9fe52`) verifies exit, restoration and clean protected saves. The 0.6.19 harness retains the three-target precondition.

### Historical 0.6.17 evidence

**Frozen candidate 0.6.17** · Product and launcher source `d6e341fcc4951764f7b650cef481014507ef8e98`. Base `639b5d2a3119efa2d2db9323f663d6aa69cd1d65`. The package and manifest are in `KBP-ZHCN-InputReview/artifacts/local-runtime/0.6.17/`, frozen on `codex/kingmaker-buff-planner-zhcn-0617-candidate`. Later acceptance records live on the PR branch. The ZIP and staging DLL were rehashed on resumption and matched the manifest.

| 0.6.17 artifact | Identity |
|---|---|
| DLL SHA-256 | `6e900b4bcab34afb7a8badad413ec74ef8fb25e4d13c28bde301e526d4eb5329` |
| ZIP SHA-256 | `d8e4c8a561749e653a8e814fc026b8770e881f83b699a121aca9e0918b63ace8` |
| Assembly MVID | `861fd6cd-c084-4734-8285-7f20feec727d` |

The 0.6.17 request reader admits the launcher's two optional locale fields for controlled native UI runs. It checks supported values, screen and scenario scope, and continues to reject extra fields. The host compares both observed languages for Automatic and manual fixtures.

| Check | 0.6.17 result and receipt |
|---|---|
| Focused behavior | `Test-Development.ps1 -Only 'native-ui-scenario-admission,localization-,controller-workspace,clear-plan-view,casting-workspace-persistence-round-trip'` passed 39/39 on the product changes before the freeze (6.2 seconds, console receipt `c2e5e3`). The request reproduction initially failed 0/1 with `invalid-request:live-save-parameters`. |
| Build and archive | Source 47/47, build 1/1, package validation 8/8 and local package 1/1. See `artifacts/zhcn17-build.log` in the frozen worktree. |
| Packaged DLL and catalogs | `Test-LocalizationSettings.ps1` against the staged DLL passed 6/6. `Test-LocalizationCatalogs.ps1` found 1,082 entries in each language and 1,079 lookup sites with zero errors. Captured in invocation 71491, console receipt `41a078`. |
| Pre-live gate | Recovered the original `Test-SourceOnly.ps1` invocation 71491, exit 0. `artifacts/zhcn17-source.log` ends with aggregate 1/1 and independently records 746/746 C# tests for **0.6.17**. Launcher argument cases 40, source 47, filesystem harness 38, physical search 20, navigation 35, spellbook 50, deployment purity 5, launcher file purity 13, fixture inventory 3, install rollback 16 and publisher gate 8 all passed. |

### 0.6.17 runtime transactions

Evidence paths start at the lab's `runtime-evidence/<runId>/`. Each `runtime-result.json` identifies the loaded source, module and package. Each `run-completion.json` below verifies exit, installation restoration and clean protected saves. For the four controlled startups, the launcher also verified the game registry and physical display. The last column gives the completion receipt's SHA-256 prefix.

| Run | Result on 0.6.17 | Completion receipt |
|---|---|---|
| `zhcn17-en-auto-01` | PASS. Observed enGB/enGB, HUD tooltip, spellbook handoff, plan edits, resource scope change, Clear/Undo and close. See `nui-facts-hud.json`, `native-ui.json` and `nui-planner-from-spellbook.png`. Inspection hint overlapped the bottom catalog row. | `f3bc30d567433cee` |
| `zhcn17-zh-auto-01` | FAIL before WORKING selection. `scenario-precondition` could not resolve the exact Load Game button in the Chinese game. No workspace-language observation. | `d4e0d770b51656bc` |
| `zhcn17-en-zh-01` | Facts probe PASS, visual acceptance FAILED. Observed enGB/zhCN, readable Chinese native HUD tooltip, resource table and Clear/Undo dialog with English game names. The workspace frame showed missing provider and banner labels and English source qualifiers. | `be23ef01838a087d` |
| `zhcn17-zh-en-01` | FAIL at the same Chinese Load Game match with the English override requested. | `e5691aec0d2780ea` |
| `zhcn17-extend-select-02` | Selection FAILED. `qual-outcome.json` records `rod-extend-direct`, `selected=false`, `no-eligible-qualification-recipe`, `castingScenario=false`. The earlier 600-second request was refused before staging. | `82bc4768378d9079` |

### Historical 0.6.16 evidence

The guarded English/Automatic run `zhcn16-en-auto-02` loaded the 0.6.16 DLL and rejected the request with `invalid-request:live-save-parameters` before the workspace opened. The game exited normally. The launcher's completion receipt records `complete=false`, `gameResultStatus=none`, `kingmakerExited=true`, `restorationVerified=true`, and `protectedSavesClean=true`. The protected-save comparison found zero changes or violations. See `runtime-evidence/zhcn16-en-auto-02/{orchestration,run-completion,protected-saves}.json` in the lab and `KBP-ZHCN-Review/artifacts/zhcn16-en-auto-02.log` for the display, registry and installation rollback.

The historical 0.6.16 candidate came from `4bf737406060200661556452588308baeeef4851`, following reviewed PR head `cfac4bce02274b4f0e7f3ecb0f4aaf2659759c40` on the same base. The original 0.6.15 package and evidence remain in KBP-ZHCN. Its frozen worktree is KBP-ZHCN-Review on branch `codex/kingmaker-buff-planner-zhcn-input-candidate`. The review branch is `codex/kingmaker-buff-planner-zhcn-localization`.

| 0.6.16 artifact | Identity |
|---|---|
| DLL SHA-256 | `c61bd0a3b656059e78b0781fbe5906a8e8837aca821406a244c7da14416d7ef6` |
| Local runtime ZIP SHA-256 | `3750e4cac9f447d59ec33bbefcb69058014a588158a23c1421fb7acead5426c9` |
| Assembly MVID | `44647b34-1720-424d-ba49-1e17d3b65191` |
| Package and build manifest | `artifacts/local-runtime/0.6.16/` in KBP-ZHCN-Review |

During a language refresh the old workspace releases keyboard navigation before the replacement captures it. The replacement retains the authoring session and restores its search and category. Construction or presentation failure closes the failed view and releases the workspace input lease. Rewired command capture and dispatch both discard pending input during owned IME preedit and its grace frame. Confirm, Inspect and both routine-switch commands require a subsequent neutral frame before another press can act.

**Corrected-candidate offline verification.** Eight new behavior regressions exercise initially enabled and disabled native navigation, three successive replacements and close, failure during construction or presentation restoration, and all four controller commands across preedit, release, grace and rearming. They use the shipped lifecycle, installed EventSystem property and production command methods with detached UI and frame inputs. Focused selection passed 38/38 and the complete C# suite passed 746/746. Installed UMM settings passed 6/6. Package validation passed 8/8, including both catalogs. The audit resolved 1,079 lookup sites and all 1,082 keys per catalog with zero errors.

Evidence is local to KBP-ZHCN-Review under `artifacts/zhcn16-focused.log`, `zhcn16-source.log`, `zhcn16-build.log`, `zhcn16-umm.log`, `zhcn16-catalog.json`, `zhcn16-preflight.json` and `zhcn16-ime.json`. Commands include `Test-Development.ps1 -Only 'localization-,controller-workspace,clear-plan-view,casting-workspace-persistence-round-trip'`, `Build-Local.ps1`, `Test-SourceOnly.ps1`, `Test-LocalizationCatalogs.ps1` and `Test-LocalizationSettings.ps1 -CandidateDll artifacts/local-runtime/0.6.16/staging/KingmakerBuffPlanner/KingmakerBuffPlanner.dll`. The package is reused across downstream checks.

The corrected candidate's full pre-live aggregate passed 1/0. It includes 40 launcher argument cases, 47 source checks, the 746-test C# suite, 38 filesystem harness cases, 20 physical-search, 35 problem-navigation and 50 spellbook-entry evidence cases, 5 deployment purity checks, 14 child-argument checks, 13 launcher purity checks, 3 fixture inventory, 16 rollback and 8 publisher-gate checks. All reported zero failures. The first English admission attempt (`zhcn16-en-auto-01`) was interrupted after creating an empty evidence directory and before entering a staging transaction. There was no game process, lock, active candidate sentinel or transaction record on resumption.

### Historical 0.6.15 evidence

Base `639b5d2a3119efa2d2db9323f663d6aa69cd1d65`, frozen 0.6.15 source `b48e9ebebcff8747f8b5e76dd479fd0d91ebab28`. The PR branch is `codex/kingmaker-buff-planner-zhcn-localization`. The candidate worktree stays on the same source under `codex/kingmaker-buff-planner-zhcn-candidate`.

| Artifact | Identity |
|---|---|
| KingmakerBuffPlanner.dll | SHA-256 `2d58c34b5c14cfae8f61b704ff10c34a235da6622e10e0475cd39b54984fd316`, MVID `a13472e5-c19d-42e0-9668-a1f43264ffc6` |
| KingmakerBuffPlanner-0.6.15-local-runtime.zip | SHA-256 `769978fed783138309098752885fe7a03133dc79dbf66f58cc2c9aecb453a199` |
| Assembly-CSharp.dll | Installed Kingmaker 2.1.7b, SHA-256 `3b6450ffec440e296e586f71c711b195aed144b28d53e1cbb29406d18fef5afb` |
| Automation fixture | BASELINE `f13de02d7c59a70a34d335a413f0d90fc7e63cdcb327224ecf5885ed6e1f8300`, WORKING at preflight `c567fd46c79482df5c45fc4ef79173ce47a1e448912a307f13b867e0359af0af` |

Local evidence paths are relative to the frozen KBP-ZHCN worktree. The package and its build manifest are in `artifacts/local-runtime/0.6.15/`. The catalog receipt is `artifacts/zhcn-catalog-audit.json` and the pre-live transcript is `artifacts/zhcn-source-only.log`. The post-stop receipt `artifacts/zhcn-stop-evidence.json` records enGB, zero game processes, an absent deployment lock and sentinel, and the unchanged hashes of both fixtures.

| Checks | Result |
|---|---|
| L01–L03 | Locale matrix including startup, invalid and unsupported values, malformed optional catalogs, placeholder, markup, mapped reasons and count fixtures passed. Static audit covered all 1,082 keys per language across 1,079 lookup sites, including 19 computed sites |
| L04–L06 | Presentation invalidation, Unicode/native-name filtering and the English/Chinese/edit/save/reload/English fixture passed. Byte-level comparison before editing and JSON comparison after editing preserved unrelated fields |
| D01–D05 | Assembly-backed structural estimates, English/Chinese/blank duration parity, readiness, resource demand, forecast contract, two-round and half-duration thresholds, source/rod overlap, permanent/fixed/unknown/mixed graphs and existing-effect/transient fixtures passed |
| Build and offline | 47 source checks, one build, eight archive checks, one local package, 40 launcher argument cases, 62 focused tests and 738 full offline tests passed with zero failures in each. The 38 filesystem harness, 20 physical-search, 35 problem-navigation and 50 spellbook-entry reader cases passed |
| Installed UMM | Six isolated checks against the packaged DLL and installed UMM passed, including the actual Settings.xml path, freshly deserialized saved preferences, invalid value fallback without a rewrite, and the guarded startup XML fixture |
| Pre-live guards | Deployment WhatIf purity 5/0 and launcher child-argument checks 14/0 passed. The source-only aggregate was stopped before its non-WhatIf real-launch refusal case when an unrelated Steam launch window was observed. The full launcher purity receipt is pending. Standalone isolated fixture evidence 3/0, install rollback 16/0, publisher-gate tests 8/0 and display transaction 10/0 passed afterward |
| Live | **BLOCKED.** Steam displayed an unrelated “Launching...” window alongside Civilization V and a World Builder error dialog. The repository stop condition applied before staging. There were zero Kingmaker processes, no deployment lock and no candidate transaction. No game-language, game-save or installation changes were made. Asset inspection covered all 539 distinct Han characters in the catalog. Rendered glyphs, layout, clipboard input and IME composition still need observations |

Commands used for the candidate and focused regressions:

```powershell
.\scripts\Test-Development.ps1 -Only 'localization-,duration-,rollback-candidate,quick-result-has-no-floating,focused-casting-routine-order,planners-show-unusable,provider-choices-name,classic-run-advances,planner-mode-is-stated,planner-escape-never,spellbook-entry-pairs,direct-manipulation-sidebar,human-feedback-native-resources,presentation-view-models,clear-plan,run-presentation,native-ui-game-log,controller-workspace,casting-workspace-persistence-round-trip,live-existing-effect,cast-available-migration,infectious-charms-transient'
.\scripts\Test-LocalizationCatalogs.ps1
.\scripts\Test-LocalizationSettings.ps1 -CandidateDll .\artifacts\local-runtime\0.6.15\staging\KingmakerBuffPlanner\KingmakerBuffPlanner.dll
.\scripts\Test-RuntimeLauncherArguments.ps1
.\scripts\Build-Local.ps1
.\scripts\Test-SourceOnly.ps1
```

## Runtime acceptance

Run from the frozen worktree in Windows PowerShell 5.1. Each observation requires a unique run ID. Inspect the actual `gameLocale`, `plannerLanguage`, captured frames, loaded WORKING identity and transaction restoration records. The native facts probe does not cast. Only a separately admitted casting scenario can qualify gameplay.

Before 0.6.16 admission the previous unrelated launch window had cleared. The current-session Steam safety check passed. The physical input inventory found US English (0409:00000409) and no matching game controller. The BASELINE and WORKING hashes matched the values recorded above.

```powershell
$facts = @{ Scenario='live-workspace-native-ui'; NativeUiStage='facts'; DisplayMode='windowed-1280x720'; FixtureFamily='Automation'; CompatibilityProfileId='full-user'; TimeoutSeconds=900 }
& .\scripts\Invoke-KingmakerRuntimeTest.ps1 @facts -RunId zhcn-en-auto-01 -AcceptanceGameLocale enGB -Confirm:$false
& .\scripts\Invoke-KingmakerRuntimeTest.ps1 @facts -RunId zhcn-zh-auto-01 -AcceptanceGameLocale zhCN -Confirm:$false
& .\scripts\Invoke-KingmakerRuntimeTest.ps1 @facts -RunId zhcn-en-zh-01 -AcceptanceGameLocale enGB -AcceptancePlannerLanguage zhCN -Confirm:$false
& .\scripts\Invoke-KingmakerRuntimeTest.ps1 @facts -RunId zhcn-zh-en-01 -AcceptanceGameLocale zhCN -AcceptancePlannerLanguage enGB -Confirm:$false
```

R01–R05 require rendered screens and direct operation, including forced-Chinese UMM controls and the HUD's native tooltip under English startup. R06 additionally requires a Chinese IME and actual controller checks for R05 require a connected controller. At baseline Windows reported only US English input and no matching controller. R07 needs a verified normal and Extend-capable provider in WORKING, a fresh guarded selection and run-bound casting allowance for each authorized execution. Historical inventory of this WORKING fixture had no Extend source or rod. R08 requires signed-off restoration evidence for every transaction, including the pre-run game registry for controlled startups. Never mutate BASELINE or another save to prepare a test.

| ID | 0.6.19 live acceptance |
|---|---|
| R01 | **PENDING.** Repeat the English/Automatic workspace and its ordinary transitions on the corrected bytes |
| R02 | **PENDING gameplay; presentation observed.** `zhcn19-zh-auto-01` reported zhCN/zhCN, opened the workspace from the spellbook, and authored one ready 提升抗力 casting for 琳翠. The bound search field found 光亮术 (eight entries narrowed to three). The HUD, resource table, Clear/Undo and translated qualifiers rendered. `native-ui.json` records zero runs started. A representative admitted cast is pending |
| R03 | **PENDING.** Start in enGB with the forced zhCN fixture. Inspect UMM, TMP, uGUI, editable fields and the native HUD tooltip. Check English native content alongside Chinese planner text |
| R04 | **PENDING.** Start in zhCN with the English override. Switch repeatedly while the planner is open, check the selected routine and assignments, verify normal keyboard navigation after closing, then restart and check preference persistence. |
| R05 | **PENDING.** Inspect the Classic, HUD, UMM and controller routes, resources, status, Clear/Undo, long tooltips and scroll limits at the normal layout and constrained 1280×720 size. Physical controller operation is outstanding. |
| R06 | **PENDING.** Observe Chinese IME candidate selection, commit, cancel and focus transitions with controller commands pressed and held. Exercise clipboard paste, edit and clear separately. Save and reload a Unicode name and verify exact plan identities. |
| R07 | **PENDING.** The guarded selector found no eligible Extend recipe in WORKING. Supply an approved WORKING fixture and run a fresh selector. With run-specific admission, compare instant and animated normal/extended skips, recasts and resource counts across languages |
| R08 | **PENDING full restoration for `zhcn19-zh-auto-01`.** Original completion failed. Scoped recovery hash-verified normal Mods, dependencies, registry and saves. Its deployment lock and receipts have since been lost, so the physical display can no longer be verified and later launches are refused ([state and proposal](LAB-ADMINISTRATIVE-CLOSURE.md)). Earlier candidates retain their own per-run results. [Recovery receipt](#mods-recovery-for-zhcn19-zh-auto-01) |

The English-duration parser and the maximum transient lifetime were both rejected as mechanical estimators. A UI source assertion that required an inline English caption was updated to check the new binding and its actual English output. An early full offline run found ten such outdated checks. A subsequent run found a test naming supported revision 6 as “future”. The fixture now uses the next unsupported revision. The 738/0 result belongs to historical 0.6.15. The table above records the native observations for 0.6.19.
