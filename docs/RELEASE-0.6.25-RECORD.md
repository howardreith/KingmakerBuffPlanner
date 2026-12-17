# Release 0.6.25

The owner merged PR #34 on December 17, 2026, and authorized this release
from the merged `main`. The owner supplied the release preparation patch,
which was applied with one addition: the UMM 0.31.1 range in
`docs/INSTALLATION-AND-USE.md` now runs through 0.6.25, as it did in the
0.6.24 preparation. PR #35 carried that commit. The guarded helper
fast-forwarded `main` to it, and GitHub marked PR #35 merged. GitHub lists
v0.6.25 as the latest stable release.
[PR #34](https://github.com/howardreith/KingmakerBuffPlanner/pull/34)
[PR #35](https://github.com/howardreith/KingmakerBuffPlanner/pull/35)
[GitHub release v0.6.25](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.25)

| Identity | Value |
| --- | --- |
| PR #34 | Head `ccc4e94fbf9720a52801986853ca8e7da6eb4997`, merge commit `7ed7e18d1676dbad87181fc054d7ae2634135169`, merged `2026-12-17T18:46:07Z` |
| PR #35 | Head `5e713f094781b62ff749c8a92d229eca550dc5d9`, fast-forwarded onto `main`, merged `2026-12-17T19:01:50Z` |
| Release source and tag target | `5e713f094781b62ff749c8a92d229eca550dc5d9` |
| Annotated tag object | `6bc73a8cc109031bc61d3ca3fcd7530eeeca8da8` |
| Published at | `2026-12-17T19:03:19Z` |
| UMM install ZIP SHA-256 | `124c59784b9bb181761742c1794115a961cf27beb7d85e08fd89046d06ff9b99` |
| DLL SHA-256 and MVID | `437b9b859843fb3e1e4b755692bf43526c9c45bc23d15d46a3fc5cf4fcdf393c`, `963b9dc2-8290-400d-8c9e-f2b2be9f58fb` |
| Checksum asset SHA-256 | `272d1a5c869c4a3a1e432fd859cbfb930292092be0c6998c43ec4a16fb9fcc9f` |

Windows PowerShell 5.1 ran the following from a fresh clone,
`private/release/0.6.25-stable`. The development run and source validation
ran on the committed preparation branch. The remaining commands ran on
clean, fully pushed `main`:

```powershell
.\scripts\Test-Development.ps1 -Only '<every registered prefix>' -Check PhysicalSearchEvidence
.\scripts\Validate-Source.ps1
.\scripts\Build-Local.ps1
.\scripts\Publish-Release.ps1 -Publish -ConfirmOwnerAuthorizedPreRuntimeRelease -ReleaseNotesPath docs/RELEASE-NOTES-0.6.25.md
.\scripts\validate-package.ps1 -PackagePath artifacts/downloaded-release/KingmakerBuffPlanner-0.6.25.zip
```

| Check | Result |
| --- | --- |
| Development run at `5e713f0`, every registered prefix plus `-Check PhysicalSearchEvidence` | PASS 922 / FAIL 0; evidence PASS 20 / FAIL 0 |
| Source validation | PASS 47 / FAIL 0 |
| Complete offline C# suite (publisher) | PASS 922 / FAIL 0 |
| Publisher gate (OwnerAuthorizedPreRuntime) | Validate-Source.ps1, OfflineCSharpSuite and Test-PublishReleaseGate.ps1 PASS; gate tests PASS 8 / FAIL 0 |
| Deterministic release build | PASS 3 / FAIL 0 with two identical builds |
| Strict package validation | PASS 13 / FAIL 0 locally and on the downloaded ZIP |
| Asset verification | The GitHub asset digests, the downloaded files, the local ZIP and `SHA256SUMS.txt` agreed |

The local logs sit beside that clone. `private/release/0.6.25-build-local.log`
has SHA-256
`016df0676d9a467dcbb9f1bfcb6788c7202a1b733123b383a6387dd4f846855a`.
`private/release/0.6.25-publish.log` has SHA-256
`bbbba740cb3c67fa97c13e199c81e68a41227a056a0c564fb8cb46b8dd12f797`.

This owner-authorized pre-runtime release has not been run in the game.
These in-game checks remain outstanding with Fumi's Codex enabled:

- catalogue search for Stoneskin, Communal;
- its description on mouse hover and with a controller;
- choosing between the spellbook and the equipped item as the source;
- saved plans, including Classic variant choices.
