# Release 0.6.24

The owner authorized the merge of PR #33 and this release on December 6,
2026, after the fourth source review of `d8154c8` and its correction in
`8063a75`. The guarded helper fast-forwarded `main` to the PR head, and
GitHub marked PR #33 merged. GitHub lists v0.6.24 as the latest stable
release.
[PR #33](https://github.com/howardreith/KingmakerBuffPlanner/pull/33)
[GitHub release v0.6.24](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.24)

| Identity | Value |
| --- | --- |
| PR #33 | Head `04b3c9efb6a911f2194e3f48be15a6a7d4513052`, fast-forwarded onto `main`, merged `2026-12-06T21:20:28Z` |
| Release source and tag target | `04b3c9efb6a911f2194e3f48be15a6a7d4513052` |
| Annotated tag object | `21b071fd66498e6486c3c03c063c0a519dad261a` |
| Published at | `2026-12-06T21:22:32Z` |
| UMM install ZIP SHA-256 | `622e1e33dff3f89a1d79a0cf1d8895d07b932d119810aa58a5fab7ee67bd30ef` |
| DLL SHA-256 and MVID | `56cdfffb9497ac84700965ca3f16cab41fab74cd8b6fc4e3b0bc5c0aa0244b0c`, `a9fe67f8-513d-4424-8605-bce52d563c72` |
| Checksum asset SHA-256 | `c72bbfbc1f5f09ea641a47cc0c7e51b4ffe9c9f75f89b778846a5480f8486490` |

Windows PowerShell 5.1 ran the following from a fresh clone,
`private/release/0.6.24-stable`, on clean, fully pushed `main`:

```powershell
.\scripts\Build-Local.ps1
.\scripts\Publish-Release.ps1 -Publish -ConfirmOwnerAuthorizedPreRuntimeRelease -ReleaseNotesPath docs/RELEASE-NOTES-0.6.24.md
.\scripts\validate-package.ps1 -PackagePath artifacts/downloaded-release/KingmakerBuffPlanner-0.6.24.zip
```

| Check | Result |
| --- | --- |
| Development run at `04b3c9e`, every registered prefix plus `-Check PhysicalSearchEvidence` | PASS 919 / FAIL 0; evidence PASS 20 / FAIL 0 |
| Source validation | PASS 47 / FAIL 0 |
| Complete offline C# suite (publisher) | PASS 919 / FAIL 0 |
| Publisher gate (OwnerAuthorizedPreRuntime) | Validate-Source.ps1, OfflineCSharpSuite and Test-PublishReleaseGate.ps1 PASS |
| Deterministic release build | PASS 3 / FAIL 0 with two identical builds |
| Strict package validation | PASS 13 / FAIL 0 locally and on the downloaded ZIP |
| Asset verification | The GitHub asset digests, the downloaded files, the local ZIP and `SHA256SUMS.txt` agreed |

The local logs sit beside that clone. `private/release/0.6.24-build-local.log`
has SHA-256
`812d96916b369e162d137c3375b85917b70b13d12553e0a992f719f07d3ccc06`.
`private/release/0.6.24-publish.log` has SHA-256
`b950fa004969f1e8b976d185bbe356e94bf3af333ce763d2a46cb2c7b7ff5e14`.

This owner-authorized pre-runtime release has not been run in the game.
Three in-game checks remain outstanding:

- the player's sequence: a wand Reduce Person, then a spell-slot Reduce Person, with Call of the Wild;
- a recast of an active Wind Walk under Cast available;
- the item spell names in the catalogue.

[Casting repair record](CASTING-INTERRUPTION-REPAIR.md)
