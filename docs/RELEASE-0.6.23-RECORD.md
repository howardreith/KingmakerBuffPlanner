# Release 0.6.23

The owner accepted the source re-review of PR #31 and authorized the merge
and release on November 29, 2026. The re-review closed the controller reader
P2 and found no further actionable issues. PR #32 had already merged Acid
Maw. GitHub confirmed v0.6.23 as the latest stable release.
[Scaling PR #31](https://github.com/howardreith/KingmakerBuffPlanner/pull/31)
[Acid Maw PR #32](https://github.com/howardreith/KingmakerBuffPlanner/pull/32)
[GitHub release v0.6.23](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.23)

| Identity | Value |
| --- | --- |
| Scaling PR #31 | Reviewed head `6ee0896f1c7a42a7db2ca95cf170f67e15a91e02`, merge `cf65cf8683e7ea9ef01dd04493946311bb6ddfaf` |
| Acid Maw PR #32 | Already on `main` at `d1c09cf7d3be6354d25e7f7863b2d1fc28e4dbdc` |
| Release source and tag target | `0c6dbeed2167fb9bdd759615646805e12b10172f` |
| Annotated tag object | `625a99ca4680c60ecc74d075d1c59f577843b779` |
| Published at | `2026-11-30T03:34:01Z` |
| UMM install ZIP SHA-256 | `bab047a448972f96ee1e45d0799a429ef90f3b47b63db67158a1d30e9ec1ce02` |
| DLL SHA-256 and MVID | `d49e52b6d39fa953f3dcad21dbe7f5ed28660e46b1eaffd9b15ebbb4c212d3fc`, `1c8b40db-840a-4b36-b6d4-95b0c6ae257e` |
| Checksum asset SHA-256 | `887cf9b230a40bf99214208cb0f1ba721b204e7158626d59dc48aa40ba467f83` |

Windows PowerShell 5.1 ran the following from the isolated checkout
`artifacts/release-0.6.23-worktree`. The integration branch was
`codex/kingmaker-buff-planner-release-0.6.23`. The guarded helper
fast-forwarded `main` to the candidate after its dry run. The publisher ran
from clean, fully pushed `main`.

```powershell
.\scripts\Test-Development.ps1 -Only 'acid-maw-,ui-resolution-scaling,controller-workspace-spatial'
.\scripts\Test-GuardedPush.ps1
.\scripts\Publish-Release.ps1 -Publish -ConfirmOwnerAuthorizedPreRuntimeRelease -ReleaseNotesPath docs/RELEASE-NOTES-0.6.23.md
```

| Check | Result |
| --- | --- |
| Focused integration | PASS 36 / FAIL 0 |
| Source validation | PASS 47 / FAIL 0 |
| Complete offline C# suite | PASS 893 / FAIL 0 |
| Guarded push and publisher gate tests | PASS 6 / FAIL 0 and PASS 8 / FAIL 0 |
| Deterministic release build | PASS 3 / FAIL 0 with two identical builds |
| Strict package validation | PASS 13 / FAIL 0 locally and on the downloaded ZIP |
| Asset verification | The GitHub asset digests, downloaded files, local ZIP and `SHA256SUMS.txt` agreed |

Local evidence relative to that checkout is
`artifacts/release-integration-focused.log` (SHA-256
`0c54f8d4a687f1b10c7cb5efe7e82779b34200db11594e06fe3923698ceabb90`),
`artifacts/release-0.6.23-publisher.log` (SHA-256
`4beb2a8c98525cda9b82bafac20ea34b6960b0234695582195d8c18d6a1e781f`),
and `artifacts/release-0.6.23-verification.log` (SHA-256
`52f23f51903cd818ab97366a273a0562702b08e4aa748b42b0233b29d8080a16`).
The build manifest and download validation report are under
`artifacts/release/0.6.23`.

This owner-authorized pre-runtime release has not been run in the game.
Display and controller acceptance remain NOT RUN, including the open
description resize case. Acid Maw still needs a guarded cast in both
Animated and Instant modes to observe the assigned companion buff and one
slot spent. After submission, a change in pet ownership can still affect
which companion the engine buffs. [Resolution scaling matrix](RESOLUTION-SCALING-CHECKPOINT.md#native-acceptance-matrix)
[Acid Maw gameplay checks](ACID-MAW-REPAIR.md#gameplay-status)
