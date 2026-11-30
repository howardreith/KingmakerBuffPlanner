# Planner resolution scaling checkpoint

The 0.6.22 development candidate on
`codex/kingmaker-buff-planner-resolution-scaling` passes focused offline
validation. Use the corrected tested product commit
`e51cd6bc35c9f0f2a8d01a33d3ad4dcc78a2ce9a` for binary identity.
Native visual and input acceptance remain pending. [PR #31](https://github.com/howardreith/KingmakerBuffPlanner/pull/31)

The owner-authorized 0.6.23 release combines this repair with Acid Maw.
The release record names the immutable release bytes for future native
checks. [Release 0.6.23 record](RELEASE-0.6.23-RECORD.md)

## Controller reader review correction

Independent source review of PR head
`818a3d300ac2b11cffa682df321775c3abe3f5bc` identified one P2. A long
controller description could rewrap after an ultrawide-to-4K transition
while retaining its opening content height. The reader now measures the
same text at the settled logical viewport width before scroll restoration
clamps its offset. It stays open and keeps its return-focus key. The
independent source re-review of `6ee0896` closed the P2 and found no new
actionable issues. The owner accepted the checkpoint and authorized the
merge and 0.6.23 release with native checks outstanding.

```powershell
.\scripts\Test-Development.ps1 -Only 'ui-resolution-scaling-controller-reader'
.\scripts\Test-Development.ps1 -Only 'ui-resolution-scaling,controller-workspace-spatial,controller-results-scroll,clear-plan-view,footer-refinement-tooltip'
```

| Check | Result | Evidence |
| --- | --- | --- |
| Detached reproduction | PASS 0 / FAIL 1 on the reviewed behavior with the fixture seam, before remeasurement was connected to resize | `artifacts/resolution-reader-baseline.log`, SHA-256 `a993730bf25b71e5e5e1b4230eb36cbdab83c513937a582d7833db6ff264ebf8` |
| Corrected focused run | PASS 32 / FAIL 0 in 8.8 s. Source validation 47/0 and Release build 1/0 | `artifacts/resolution-reader-development.log`, SHA-256 `6a23e1b9dfa12ed0d686f5294396a3d9ac991fb8ee2df2ad3fe50394b9277229` |
| Corrected DLL | 0.6.22 from `e51cd6bc35c9f0f2a8d01a33d3ad4dcc78a2ce9a` | `artifacts/build/Release/KingmakerBuffPlanner.dll`, SHA-256 `96da08feb489fb9201b68028ae606b1f8e057bddf6b887d3e59f1e6606e20731` |

The detached regression drives the production navigator resize and close
paths with a width-dependent text measurement at the Unity boundary. It
checks the preserved offset, paging to the last line, clamping on the
reverse transition, and return focus. Actual TMP wrapping, rendering and
controller input remain in the native checklist.

## Initial implementation and self-review

Each planner root has one constant-pixel-size Unity canvas scaler. It uses
the rendered window size and, for a camera-backed canvas, the active camera's
pixel rectangle. The smaller of the width and height ratios to 1920×1080
sets the scale above the 1× floor. Invalid dimensions retain the last factor
and defer resize work. A returning viewport settles once even if its last
usable size matches.

Graph and header fallbacks use logical dimensions and their own mouse or
controller insets. The workspace reuses its current view model to reflow
geometry. Classic remeasures its bound cards and aligns its uGUI graphics in
screen pixels through the canvas. Neither resize path needs a new plan or
discovery pass. A resize preserves logical scroll offsets within the new
extent and keeps open dialogs and the focused control. A clipped controller
target retains its key while the pane displays focus and hidden controls
cannot activate or open an inspection. Parchment receives the logical
height, so the independent sheet border calculation composes with the root
scale. The native spell description and the separate controller routine
menu keep their own canvases.

Self-review covered root lifecycle, input coordinates, scroll and focus,
paper fallback and donor binding, and evidence compatibility. Corrections
included keeping the exact controller key when a resize clips its control,
blocking Inspect until the control is visible again, retaining the native
confirmation ornament thickness on resize, and updating the unknown-schema
fixture after assigning schema 11. Classic uses Unity's pixel alignment
instead of rounding logical rectangles or resetting transforms. Earlier
records retain their candidate and schema. The installed workflow's Buff
Planner enrollment is for the separate UMM baseline branch. This branch is a
direct-development candidate reviewed through the draft PR.

The old assumptions that canvas units always equal pixels and that every
logical rectangle must be integral were rejected. The historical 720p
downscaling concern is addressed by the 1× floor. Renderer, masking, input
and texture quality on the actual game builds still need visual inspection.
The reporter's original screenshot and exact presentation were unavailable.
[Historical clarity investigation](../planning/UI-CLARITY-TEXT-AND-COVERAGE-FORENSICS.md)
[Unity Canvas Scaler manual](https://docs.unity3d.com/2018.4/Documentation/Manual/script-CanvasScaler.html)
[Unity pixel alignment API](https://docs.unity3d.com/2018.4/Documentation/ScriptReference/Canvas-pixelPerfect.html)

## Initial candidate evidence

The initial tested product commit was
`35d7a86b6ee835efa16b099a10436d284917a0b2`, based on
`29e6d14e7fa229be76dd2a94283f28bc4f9351ab`. These commands ran in Windows
PowerShell 5.1 from the isolated checkout
`artifacts/resolution-scaling-worktree` under the primary checkout.

```powershell
.\scripts\Test-Development.ps1 -Only 'ui-resolution-scaling,presentation-view-models,graph-layout,wp7,paper-042,footer-refinement,clear-plan-view,native-ui,native-source-tabs,controller-workspace-spatial,four-column-grid,catalog-filter-selected'
.\scripts\Test-NativeUiOutcomeReader.ps1
.\scripts\Test-GuardedPush.ps1
git diff origin/main..HEAD --check
```

| Check | Result | Evidence |
| --- | --- | --- |
| Focused C# selector | PASS 67 / FAIL 0 in 8.5 s, including 8 resolution cases | `artifacts/resolution-development-candidate.log`, SHA-256 `a10100ae95c2e7dc0fe8e1142fcb7dee2750b627c8b31dd0a1974d840297c040` |
| Source and Release build | PASS 47 / FAIL 0 and PASS 1 / FAIL 0 | Same log. Initial DLL SHA-256 `d0b9f832a1eb4e7bb8e898d60a14a1a38ccc92c34d8825dfea7e793cda3fe993`. The corrected build now occupies the local DLL output path. |
| Native UI evidence reader | PASS 25 / FAIL 0, synthetic records for schemas 8 through 11 | `artifacts/resolution-native-ui-reader.log`, SHA-256 `982fe79606d20f5c826bb6baca7b0f0273deb145b8f59620019b2f69f5faa4b1` |
| Guarded helper dry run | PASS 6 / FAIL 0 after running with network access and a process-local trust entry for this checkout | `scripts/Test-GuardedPush.ps1` |

The initial combined run on `f76c63a232f3e07fb190e08ad27976a6d5f268ad`
was 48/1. Its legacy fixture used 11 as the unknown schema. The updated
fixture refuses 12 and the new cases affirm valid and invalid schema-11
scaling evidence. The earlier log is `artifacts/resolution-development.log`.
The build used the installed Kingmaker Unity assemblies. Reflection on the
installed `UnityEngine.UI.dll` confirmed the protected `CanvasScaler.Handle`
that applies the change synchronously. That assembly's SHA-256 is
`4dee942e8974492511733e5482f89fde39e3964008f072ec9c12d05e40a9080d`.

Native evidence hooks now check the actual Classic instance's root scaling,
screen projection, pixel alignment and transform preservation, and the actual
workspace instance's scale and projection in native UI schema 11. Offline
tests exercise the policy, geometry, detached controller input and evidence
rules. They cannot create or render the Unity canvases. No local runtime ZIP
or release qualification was produced.

## Native acceptance matrix

The initial read-only admission snapshot reported 1920×1200 physical pixels.
At that checkpoint Steam safety found Kingmaker running (PID 42428). The
separate admission blocker, transaction `zhcn19-zh-auto-01`, still reported
`ModsRestoredPendingDisplay` when checked for the reader correction. There
are zero candidate screenshots or physical input observations. The earlier
transaction belongs to its original investigation. [Existing recovery instructions](LOCALIZATION.md#mods-recovery-for-zhcn19-zh-auto-01)

| Actual size required | Expected scale | Workspace | Classic | Reason / evidence |
| --- | ---: | --- | --- | --- |
| 1280×720 | 1× | NOT RUN | NOT RUN | Prior transaction blocks guarded launch |
| 1920×1080 | 1× | NOT RUN | NOT RUN | Same transaction blocker |
| 1920×1200 | 1× | NOT RUN | NOT RUN | Same transaction blocker |
| 2560×1440 | 4/3× | NOT RUN | NOT RUN | Same transaction blocker and beyond the observed display |
| 3440×1440 or supported ultrawide | 4/3× at 3440×1440 | NOT RUN | NOT RUN | Same transaction blocker and no ultrawide viewport observed |
| 3840×2160 | 2× | NOT RUN | NOT RUN | Same transaction blocker and no 4K viewport observed |

| Interaction or comparison | Result | Required evidence |
| --- | --- | --- |
| Both modes, all sizes | NOT RUN | Native-size frames showing scale, text, icons, rows, catalogue and inspector fit, graph and chip alignment, footer and paper borders |
| Baseline vs candidate at 1080p and 4K | NOT RUN | Matched viewport and representative plan in both modes |
| Mouse and keyboard at 720p and 4K | NOT RUN | Search, scroll, catalogue and target/chip hit tests, resources, confirmation, tooltip, native spell description and nested Escape where available |
| Controller at baseline and 4K | NOT RUN | Author one reversible edit, navigate and inspect, verify separate 1280×720 routine menu |
| Open controller description from ultrawide to 4K and back | NOT RUN | Record the same open reader, preserved and clamped scroll position, reachable last line, and return to the original focus on Back |
| Live same-aspect and aspect transitions | NOT RUN | Preserve selection, focused key, filters, scroll, modal, and plan, with pre/post frames and aligned hit targets |
| Mode switch, close and reopen | NOT RUN | One owned scaler per root and input released to native UI |
| Long labels and existing Simplified Chinese | NOT RUN | Native-size frames with readable captions, paper edges and visible actions |

## Owner checklist

1. Start with the existing transaction recovery instructions and verify
   runtime admission with the prior game closed. Use an authorized display
   session. Retain the same frozen product commit for all candidate rows.
   Build the local runtime package once at that clean commit with
   `scripts/Build-Local.ps1` and retain the build manifest, DLL hash and ZIP
   hash. Satisfy the existing launcher safety/source checks and live
   `-WhatIf` purity requirements under the validation policy.
2. Start with the supported 720p workspace capture. In Windows PowerShell
   5.1, use the verified loader and compatibility profile for the actual lab
   installation. This example uses the launcher defaults for those values.

   ```powershell
   .\scripts\Invoke-KingmakerRuntimeTest.ps1 -Scenario live-workspace-native-ui -NativeUiStage qualify -DisplayMode windowed-1280x720 -TimeoutSeconds 600 -RunId resolution-native-720 -WhatIf
   .\scripts\Invoke-KingmakerRuntimeTest.ps1 -Scenario live-workspace-native-ui -NativeUiStage qualify -DisplayMode windowed-1280x720 -TimeoutSeconds 600 -RunId resolution-native-720 -Confirm:$false
   ```

   Repeat only when admission and the receipt permit it. The launcher also
   supports `windowed-1920x1080`, `windowed-1920x1200` and
   `windowed-2560x1440` with distinct run IDs.
3. Use the supervised guarded `live-workspace-manual` route to switch
   between Classic and the workspace and exercise real input on
   `KBP_AUTOMATION_WORKING`. At each admitted size, match actual game pixels
   and the `[KBP-UI-SCALE]` log to the screenshots. Record the mode,
   source commit, DLL/ZIP hashes, and one input observation per tested
   gesture. For 4K and ultrawide the existing launcher has no fixed-size
   selector. Use the owner route only when the running game already renders
   at the desired size in a supported session. The manual route has no
   transactional display override. Leave live resize rows pending if the
   session cannot exercise them inside an approved display transaction.
   [Supervised manual procedure and terminal markers](MANUAL-USABILITY-HANDOFF.md)
4. Record PASS, FAIL or NOT RUN against each row and link its evidence.
   End the session through the guarded terminal marker and verify Mods,
   protected saves and any applicable display restoration before another run.
   [Validation policy](VALIDATION-POLICY.md)
