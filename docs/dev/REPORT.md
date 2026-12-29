# Final technical report, version 1.0.0

29 December 2026. Nothing is published yet.

## Result

| Goal | State |
| --- | --- |
| Own taskbar button, icon and title per Claude | Done, tested live |
| Separate data and sign-in; open, quit, restart, rename, remove | Done, tested |
| Links to the right window | Done; delivery tested, a full sign-in not |
| Usage dashboard, history, notices | Done, from figures Claude saved on the PC |
| One-file install, update, uninstall | Done; tested with the debug build |
| Website, README, guides, issue forms | Done; the site must go live together with the release |

## How it works

One WPF program on .NET Framework 4.8, no packages, about 220 KB. It starts the unmodified Claude with `--user-data-dir`, labels
its windows through documented Windows properties, and stays in the notification area. Reasons and rejected options:
[ARCHITECTURE.md](ARCHITECTURE.md).

## Limits

- Usage figures are not live, can be hours or days old, and can be missing. Claude's files are undocumented and may change.
- Windows sends Claude links to one program. Only the user can choose Twinstance for them, in Windows Settings.
- Labels, notices and reopening need Twinstance to be running.
- All Claudes on a PC share the Quick Entry shortcut, Claude in Chrome and Claude's start-with-Windows setting.
- If the user closes an instance outside Twinstance and Claude updates within two minutes, it is opened once too often.
- The file is not code-signed, so Windows may warn before the first start.
- It does not get around usage limits, and never will.

## Open

1. Install the release file on a PC with 0.1 instances and check the pinned icon.
2. One real sign-in through sign-in links.
3. First GitHub workflow run with the new program.
4. The rest of the untested list in [TEST-RESULTS.md](TEST-RESULTS.md).
