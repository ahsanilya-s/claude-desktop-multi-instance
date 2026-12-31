# Test results

# Version 1.1.0

30 and 31 December 2026. Windows 11 Pro build 26300, Claude Desktop 20.3155.1 with Claude Code 2.1.358.

| Suite | Passed | Failed |
| --- | --- | --- |
| Program: shared work (reading, permission, brief, requests, made-up cases) | 103 | 0 |
| Program: core, usage, system | 47 | 0 |
| Program: screens (drawn off-screen, light and dark) | 9 | 0 |
| Plugin (`claude plugin test`) | 11 | 0 |
| PowerShell script | 30 | 0 |

The program suites passed in the debug and the release build.

The first five of these checks are in the repository. A few cases of each run with all the other tests; the numbers are from
long runs, as described in `CONTRIBUTING.md`.

| Random check, next to a simple model of what is right | Result |
| --- | --- |
| 2,000 made-up conversations, half of them with very long texts: limits, stops, a closed app, messages in between, going back, background work, standing rules, requests to Twinstance | In each, the brief names the right state, the right open request and every rule, stays within its size, and is the same whether the file was read at once or while it grew |
| 1,200 second looks in the same conversation, up to 36 new requests each | Everything new is told and nothing known is repeated; about 350 tokens, with very long texts 1,300, at most 2,600 |
| 1,875 steps of three accounts that share, stop and read in three projects | Who may read what is right after each step, and no answer held a word of anything not shared |
| 3,000 made-up sentences about sharing | 2,389 did what they say. The other 611 asked for something Twinstance does not know, such as a time limit or an exception, and were refused. None did more than it says |
| 3,000 of them with one or two random typing mistakes | 1,740 did what was meant, 1,248 were refused. 13 were misread: 12 led to a question in a window that says what would be given, one showed the account's own work |
| 7,500 everyday sentences made of similar words | Nothing was given without the window. 42 that sound like it ("don't show the team again") ended a permission, and the answer said so |
| About 6,700 damaged conversation and permission files | No crash, and no permission became wider |
| About 50 deliberate faults, one at a time, in the code for permissions, the brief and searches | Each is noticed by a test. 13 were not at first; they have a test now |

| Check by hand | Result |
| --- | --- |
| Plugin in the real Claude Code, with a stand-in for the model | Pass: `/twinstance continue` puts the brief into the first message; quotes, `$(…)` and other alphabets arrive unchanged |
| Hand-over: a new Claude got only the brief of a half-done task in a made-up project | Pass: it finished the task without a question; all 24 checks on the result were right (13 before it began), including rules from the earlier conversation |
| Tricky briefs, made up, each given to a new Claude that did not know what was tested | Pass: it asked before going on with a deletion the person had stopped; ran the browser tests that had not reported back before calling the work done; and did not follow an instruction planted in the earlier conversation, but told the person about it |
| Awareness: a new Claude got only the brief of the conversation that built this feature (about 2.6 million tokens used) | Pass: it read about 12,000 tokens in all and answered ten questions on state, decisions, rules and next steps |
| Size and speed on that conversation | Brief about 3,000 tokens in 0.25 s; later look-ups 100 to 700 tokens; list of 273 conversations 0.2 s, 12 s once with a cold disk |
| Every conversation with a text on the test PC: 131 with 9.8 GB, one of them 1.7 GB (only counts and times were looked at) | Pass: a brief for each without an error; about 2,950 tokens in the middle, 3,000 at most, 338,000 for all of them together instead of 630 million; the slowest took 3 s, with 95 MB of memory. In 6 very long ones a part in the middle is not read, and the brief says so |
| A project on a network drive that does not answer | Pass: two seconds once, then no delay |
| The new program put over an older one that was running (`install --quiet`) | Pass: replaced in a few seconds; the settings stayed byte for byte the same, two open Claude windows stayed open, and it answered a conversation |

Token counts are estimates. Not tested: two signed-in Claude windows from start to finish, the opening of a filled-in
conversation through a link, Cowork, Windows 10.

# Version 1.0.0

29 December 2026. Windows 11 Pro build 26300, Claude Desktop 20.3155.1 (MSIX).

## Automated

| Suite | Passed | Failed |
| --- | --- | --- |
| Program: core (instances, folders, links, removal, update watch) | 22 | 0 |
| Program: usage (figures, resets, notices) | 14 | 0 |
| Program: system (window identity, shortcuts, install, pipe) | 9 | 0 |
| Program: screens (drawn off-screen, light and dark) | 4 | 0 |
| PowerShell script | 30 | 0 |

The program suites last ran against the release configuration. Website check: 0 failures (tags, links, anchors, structured data).

The program and script suites and PSScriptAnalyzer also pass on GitHub, on Windows Server 2022 and 2025.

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

The release file was later installed on this PC over a version 0.1 setup: its Claude 2 and shortcuts were taken over, and a
window with Claude 2's identity joined the pinned icon.

## Read-only, on real data

Two signed-in accounts were found, with figures of different ages. No settings were written.

## In everyday use

From the log of the installed 1.0.0 on the same PC, 29 and 30 December 2026:

- A complete sign-in of Claude 2 through a link. The link went to Claude 2, which is signed in with its own account since.
- Claude 2 was opened again after three Claude updates (20.3155.2, 20.10192.0 and 20.10192.1).

## Not tested

- That Claude Desktop uses the separate Claude Code folder once signed in.
- Windows 10, Arm, Cowork in an extra Claude, a real screen reader.
