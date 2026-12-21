# Versioning

Vision uses `MAJOR.MINOR` for feature versions and `MAJOR.MINOR.PATCH` for bug-fix-only versions. **Every merge to
`main` raises the version, but only after the product owner has approved the number.** The version is set by hand in
`AppInfo.cs` on the branch; CI does not increment anything, it only reads the version and publishes a release for it.

Related: [release-process.md](release-process.md) · [development-workflow.md](development-workflow.md)

## Where the version lives

All in `AppInfo.cs`, changed together:

| Location | Example (current) | Used for |
|---|---|---|
| `[assembly: AssemblyVersion("…")]` | `1.15.0.0` | .NET assembly identity |
| `[assembly: AssemblyFileVersion("…")]` | `1.15.0.0` | Windows file properties |
| `[assembly: AssemblyInformationalVersion("…")]` | `1.15` | Product version shown by Windows |
| `public const string Version = "…"` in `AppInfo` | `1.15` | UI (`AppInfo.Signature`: "Vision v1.15 · Geliştiren: Ali Bedir"), About, **and CI** (release tag) |

CI extracts the version with the regex `public const string Version = "([0-9.]+)"`; keep that line's exact shape.

There is no separate build counter: the unused `AppInfo.DevBuild` constant and the `GelistirmeDerlemesi` assembly
metadata were removed on 25.11.2026 (they had stayed at 4 since early versions).

## Rules

**The product owner decides the number (decision of 25.11.2026).** Before every merge to `main`:

1. Propose a number with a one-line reason, using the defaults below.
2. Ask. Do not change `AppInfo.cs` before the answer.
3. Use exactly what the product owner says: "okey" → the proposed number; "1.12 ile mergele" → 1.12; "artırma" → no
   change.
4. Commit the version change on the branch, let CI build it, then merge.

Defaults to propose:

| Change merged to `main` | Proposal | Evidence |
|---|---|---|
| A feature version (one or more features / a feedback round) | **Minor +1**: 1.9 → 1.10 | Confirmed: v1.0 … v1.10 |
| Bug fix only, no new feature | **Patch +1**: 1.10 → 1.10.1 | Confirmed: 1.10.1 |
| Documentation / backlog only (`*.md`, `docs/`) | Ask as well; until 25.11.2026 such merges kept the version (PR #26, #28). If a new number is approved, the `AppInfo.cs` change triggers CI and a release with the same exe content | Confirmed rule, history |

- **Never republish the same number** for a different build. CI does not overwrite an existing release (it only
  refreshes its notes), and two different exes with one number make bug reports ambiguous. This was the explicit
  decision for 1.10.1.
- The **major** version stays 1. When the serial channel (a large new feature) arrived, the product owner chose 1.8
  rather than 2.0. A major bump needs the product owner's decision.
- Minor numbers are decimal, not fractions: 1.9 → **1.10** → 1.11.
- The version change is part of the feature branch, so the branch build (`build-<branch>`) already shows the new
  number for testing.

## Pre-release builds

Branch builds are published as GitHub pre-releases named `build-<branch>` (re-created on each push). They carry
whatever version the branch's `AppInfo.cs` has; they are test builds, not versions. They are deleted when `main` is
released.

## History

| Version | Tag | Content (short) |
|---|---|---|
| 1.0 | `v1.0` | First official release |
| 1.1–1.7 | `v1.1` … `v1.7` | Large file transfer, downloads, safety, tests, event log, boot records, reconnect order |
| 1.8 | `v1.8` | Serial channel |
| 1.9 | `v1.9` | Beta feedback round |
| 1.10 | `v1.10` | Serial fixes, VT100 screen |
| 1.10.1 | `v1.10.1` | Unique FTP temp names for parallel uploads; card name in transfer windows |
| 1.11 | `v1.11` | Auto-update from `\\18.210.6.81\Vision\`; card-first completion and history, Tab cycling, library suggestions; terminal search; explorer column sort and in-folder search; faster folder delete (no EFI scan); "Seri Kanal" |
| 1.12 | `v1.12` | Boot settings over a second hidden telnet connection (read all, edit in place, apply + verify, reboot / reboot 2 prompt); settings split into `config.xml` / `kartlar.xml` / `boot-kayitlari.xml` with migration and `.onceki` backup; update asks first, new share `\\18.210.6.81\HSEIR\Vision\`; explorer hides inaccessible devices (background probe); unsigned return values parsed; Sentinel page kept open in background (no connect/disconnect logs) |
| 1.13 | `v1.13` | "Bu sürümde neler yeni" window after an update (this version only; Eklenenler / Değişenler / Düzeltilenler); open Vision checks for updates once a day with a badge on Yardım and "Güncellemeleri denetle"; settings export / import (merge or replace) |
| 1.14 | `v1.14` | Reboot: screen switches to "restarting" as soon as the command is sent, card output held, no-drop fallback, elapsed time; "clear and reboot" clears after sending; terminal holds new lines while selecting with the mouse or reading scrolled up (no flicker, no stutter at 100,000 lines); command library / card tree flicker fix; Ctrl+Backspace / Ctrl+Delete word delete; "Yerel eko" removed; Ctrl+X (and other Ctrl keys) reach the card from the serial terminal and command line; Sentinel page kept as last snapshot when the card drops |
| 1.14.1 | `v1.14.1` | Reverts 1.14's immediate "restarting" on reboot send (no output hold, no 20 s no-drop warning): the screen stays live until the connection really drops; drop line with wait time and elapsed strip kept; "clear and reboot" clears right after sending, closing logs stay visible; Sentinel page / port probing only after this Vision's Start button (command-line start no longer triggers it) |
| 1.15 | `v1.15` | Field feedback on 1.14.1: WebView2 DLLs marked as downloaded (copied from another PC) load again, real reason shown when the Edge viewer fails; explorer no longer splits unreadable `ll` lines into phantom files; card's real answer on failed deletes; folder upload retries a copy whose answer could not be read; delete checks the card when the answer could not be read |

Full history: "Sürüm notları" table in [`../Yardim/Gereksinimler.md`](../Yardim/Gereksinimler.md) and
"Önceki sürümlerde gelenler" in [`../release/SurumNotlari.md`](../release/SurumNotlari.md).

## Wording in other files

`README.md` ("Sürümler") states the rule above. The comment in `AppInfo.cs` and the comment on the release step of the
workflow still say "küçük sürüm bir artırılır" on every merge, without the approval step and the patch case; they are
code / CI files and were left unchanged in a documentation-only change.
