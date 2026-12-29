# Test results, version 1.0.0

29 December 2026. Windows 11 Pro build 26300, Claude Desktop 20.3155.1 (MSIX).

## Automated

| Suite | Passed | Failed |
| --- | --- | --- |
| Program: core (instances, folders, links, removal, update watch) | 22 | 0 |
| Program: usage (figures, resets, notices) | 14 | 0 |
| Program: system (window identity, shortcuts, install, pipe) | 9 | 0 |
| Program: screens (drawn off-screen, light and dark) | 3 | 0 |
| PowerShell script | 30 | 0 |

The program suites last ran against the release configuration. Website check: 0 failures (tags, links, anchors, structured data).

## By hand, with a throwaway signed-out Claude in a test folder

| Check | Result |
| --- | --- |
| Extra Claude has its own taskbar button and title | Pass: "Claude 2 - Test", ID `Twinstance.Claude2` |
| Opening it again gives no second window | Pass |
| A sign-in type link reaches Claude 2, an unsafe link is refused | Pass |
| Quit closes every process of it | Pass, 1.8 s |
| Normal Claude keeps running throughout | Pass |
| First-run question, then "Run without installing" | Pass (crashed before the fix) |
| Install, and install again over the running app | Pass |
| Uninstall removes program, settings, Start menu entry and Windows entry; Claude data stays | Pass |

These used the debug build, because only that build can be pointed at a test folder. All were run after the review fixes.

## Read-only, on real data

Two signed-in accounts were found, with figures of different ages. No settings were written.

## Not tested

- The release file `Twinstance.exe` was built, but not started or installed.
- Taking over real 0.1 instances and their pinned taskbar icon. Whether the pinned icon and the window join into one button.
- A complete browser or e-mail-link sign-in through sign-in links.
- Reopening after a real Claude update (the rule itself has a test).
- That Claude Desktop uses the separate Claude Code folder once signed in.
- Windows 10, Arm, Cowork in an extra Claude, a real screen reader.
- The GitHub workflows with the new program, and PSScriptAnalyzer (not installed on this PC; the workflow runs it).
