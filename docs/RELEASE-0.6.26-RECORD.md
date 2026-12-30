# Release 0.6.26

On December 29, 2026 the owner asked for the open work to be merged and
released. PR #38 and PR #36 were merged at the heads named below, after
both had been merged locally and tested together. The resulting `main` had
the same tree as that test merge, `4cb579c12d53db674a2d07ac43382541a636f5e0`.
PR #39 carried the release preparation; the guarded helper fast-forwarded
`main` to it. GitHub lists v0.6.26 as the latest stable release.
[PR #36](https://github.com/howardreith/KingmakerBuffPlanner/pull/36)
[PR #38](https://github.com/howardreith/KingmakerBuffPlanner/pull/38)
[PR #39](https://github.com/howardreith/KingmakerBuffPlanner/pull/39)
[GitHub release v0.6.26](https://github.com/howardreith/KingmakerBuffPlanner/releases/tag/v0.6.26)

| Identity | Value |
| --- | --- |
| PR #38 | Head `d531c1cd0c391e54890ed7d2ba3b44740f7aa375`, merge commit `f11f5d9af3f9064708a41ec5f386f113ade37767`, merged `2026-12-30T04:18:19Z` |
| PR #36 | Head `5b861b8fbd9938a0543e5c224a3ae7aea17298f9`, merge commit `93caabaacb9f1549bf006e8a3bf3539dad95093d`, merged `2026-12-30T04:18:29Z` |
| PR #39 | Head `fa7d18d9adb76011b52206b0864271b2e6b71ae9`, fast-forwarded onto `main`, merged `2026-12-30T04:21:15Z` |
| Release source and tag target | `fa7d18d9adb76011b52206b0864271b2e6b71ae9` |
| Annotated tag object | `964aa246e0712d2e946b24b94a4d6950e445f49f` |
| Published at | `2026-12-30T04:23:41Z` |
| UMM install ZIP SHA-256 | `39289420a48d2bf44f9477b548fe38370741a7b65a36afadb96a013c0e2b95c8` |
| DLL SHA-256 and MVID | `2fb39bebd1bd37a7631dcd4b87c7c7696edbe0156c880cf046a1d57d57f7f142`, `e04f06cf-094e-4590-8d86-3736f34fedba` |
| Checksum asset SHA-256 | `43611a8f2f51894b16a82d99d619bb7e79068f167bde4d99c029446cdac453be` |

All checks ran offline on DATA with Windows PowerShell 5.1, in a fresh
clone, `private/release/0.6.26-stable`:

```powershell
.\scripts\Test-Development.ps1 -Only '<every registered prefix>' -Check PhysicalSearchEvidence
.\scripts\Validate-Source.ps1
.\scripts\Build-Local.ps1
.\scripts\Publish-Release.ps1 -Publish -ConfirmOwnerAuthorizedPreRuntimeRelease -ReleaseNotesPath docs/RELEASE-NOTES-0.6.26.md
.\scripts\validate-package.ps1 -PackagePath artifacts/downloaded-release/KingmakerBuffPlanner-0.6.26.zip
```

| Check | Result |
| --- | --- |
| Test merge of #38 and #36: development run, every registered prefix | PASS 983 / FAIL 0 |
| Test merge: recovery ownership, administrative closure, runtime harness | 183/0, 190/0, 38/0 |
| Test merge: display and Mods recovery, Heroism preparation, local-install restore, display transaction, launcher arguments | 24/0, 25/0, 20/0, 10/0, 40/0 |
| Development run at `fa7d18d`, every registered prefix plus `-Check PhysicalSearchEvidence` | PASS 983 / FAIL 0; evidence PASS 20 / FAIL 0 |
| Source validation | PASS 47 / FAIL 0 |
| Complete offline C# suite (publisher) | PASS 983 / FAIL 0 |
| Publisher gate (OwnerAuthorizedPreRuntime) | Validate-Source.ps1, OfflineCSharpSuite and Test-PublishReleaseGate.ps1 PASS; gate tests PASS 8 / FAIL 0 |
| Deterministic release build | PASS 3 / FAIL 0 with two identical builds |
| Strict package validation | PASS 13 / FAIL 0 locally and on the downloaded ZIP |
| Asset verification | The GitHub asset digests, the downloaded files, the local ZIP and `SHA256SUMS.txt` agreed |

The local logs sit beside that clone. `private/release/0.6.26-build-local.log`
has SHA-256
`e5bfff9e1cedb6339615d75fea4943de1edf24e76de786cf2179d4d0e1d50626`.
`private/release/0.6.26-publish.log` has SHA-256
`842dfa46c2af0302115039c6f72ac5516c7c5621b7e92538d0d76d5eca197f62`.

This owner-authorized pre-runtime release has not been run in the game.
The lab still refuses guarded runs until the owner closes transaction
`zhcn19-zh-auto-01`. Outstanding:

- a real visit to the capital and back;
- a successful cast with hidden castings, with the spending and log checked;
- the complete-plan list and Clear plan with mouse and controller, in both
  languages and at both sizes;
- a retrained spontaneous caster;
- the guarded scenarios `live-workspace-party` and `live-workspace-removal`;
- the three launcher layers (`-File -WhatIf`, the refused `-File` run and the
  selection-only probe `-WhatIf`), `Test-LoaderBaseline.ps1` and
  `Test-RuntimeLoaderIdentity.ps1`.

[Steps for the game checks](CURRENT-PARTY-CHECKPOINT.md#not-verified-in-the-game)
