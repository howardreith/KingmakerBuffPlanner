# Release 0.6.27

The owner tested 0.6.27-alpha.1 by hand in the game, reported on January 1, 2027
that all steps passed, and authorized the stable release. GitHub lists v0.6.27 as
the latest stable release. Nothing was uploaded to Nexus and the
[upgrade advisory](UPGRADE-ADVISORY-DRAFT.md) is not posted.

[PR #40](https://github.com/howardreith/KingmakerBuffPlanner/pull/40) ·
[PR #41](https://github.com/howardreith/KingmakerBuffPlanner/pull/41) ·
[GitHub release v0.6.27](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.27)

| Identity | Value |
| --- | --- |
| PR #40 | Head `aa8e5f131586b3c41fc594346dac316b96b0cee3`, merge commit `908dae85c3cde596034a5b81790c617369f7c81a`, merged `2027-01-02T02:12:12Z` |
| PR #41 | Head `8dadad9621d3e17196dd045def05adfda3cba0d0`, merge commit `1e3dfe15871daa57b3b1a321bd19e8987ff1480a`, merged `2027-01-02T02:12:35Z` |
| Release source and tag target | `1e3dfe15871daa57b3b1a321bd19e8987ff1480a` |
| Annotated tag object | `488045bff3288594ac1ea11f25a9af99b5ba8e26` |
| Published at | `2027-01-02T02:15:10Z` |
| UMM install ZIP SHA-256 | `d9fc1f3a643b8dc588f03a0ed6fe974245e7991259a1225917a9b5659ca02ab0` |
| DLL SHA-256 and MVID | `bb6e20cb84295695cba13b97d09719972d2db896d1139ca85f8d55053d8c124a`, `6c7b7554-d451-44e3-976f-c55aceaf63ef` |
| Checksum asset SHA-256 | `4b38333781858d1b61a449a8a842411688f1935b795f48bca1a9c4c49d1377b4` |
| Tested alpha | `v0.6.27-alpha.1` at `2fa36af7a25eb9516c87ffe27bac8bedfaca94b8`, ZIP `82b5f9f97a70b98349244eafe4ccb8127277730f2dcd5be0d52ccac57382da44` |

The sources of the alpha and of the release differ only in the version number
(`Version.props`, `Info.json`, `AssemblyInfo.cs`).

All checks ran offline on DATA with Windows PowerShell 5.1. The release was
published from a fresh clone of `main`.

| Check | Result |
| --- | --- |
| Complete offline C# suite (publisher) | PASS 1024 / FAIL 0 |
| Source validation | PASS 47 / FAIL 0 |
| Publisher gate tests | PASS 8 / FAIL 0 |
| Deterministic release build | PASS 3 / FAIL 0 with two identical builds |
| Strict package validation | PASS 13 / FAIL 0 locally and on the downloaded ZIP |
| Asset verification | The GitHub asset digests, the downloaded files and `SHA256SUMS.txt` agreed |
| At `aa8e5f1`: runtime harness, recovery ownership, local-install restore | 39/0, 183/0, 20/0 |

The first publishing attempt stopped before building: the publisher looks for
"not been run in the game" on one line, and the notes wrapped there. The notes
were rewrapped with the same words.

## What the owner's test covers

The steps are in the [alpha's notes](https://github.com/howardreith/KingmakerBuffPlanner/blob/v0.6.27-alpha.1/docs/RELEASE-NOTES-0.6.27-ALPHA.1.md):
update over the existing folder, compare the routines, a capital visit with an
edit, the full party and a restart, and replacing the whole mod folder. The
owner reported the result; no logs or files were collected.

## Not done

- This exact build has not been run in the game.
- Importing a backup, damaged or locked plans, and an interrupted replacement
  were tested offline only.
- Guarded in-game runs, the launcher self-test and the full release gate wait
  until the owner closes `zhcn19-zh-auto-01`. An attempt on 2027-01-01 was
  refused because another lab's game started during the check; nothing was
  written.
