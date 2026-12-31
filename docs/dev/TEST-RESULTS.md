# Test results

# Since version 1.1.0

31 December 2026, the same PC. Not released yet.

| Suite | Passed | Failed |
| --- | --- | --- |
| Program, all suites, debug and release build, at 150% and as if at 100% scaling | 160 | 0 |
| Samples | 7 | 0 |

| Check | Result |
| --- | --- |
| The layout of the code (`c808807`: 55 files, 10,305 lines became 24,620) | The release build is the same byte for byte before and after, the program (2 files) and its tests (4 files) |
| Long texts and patterns broken over several lines (`0f47d5c`) | The program before and after gave the same answers to 1,400 made-up sentences |
| Every text in 41 pictures of windows, at 150% and as if at 100% scaling: cut off, or less contrast than WCAG asks for | Two faults: a warning sign with 1.8 to 1, and at 100% the last letter of "15 min" in the settings. Both are mended, and the check is part of the tests |
| That check for cut-off texts, beside a full copy without limits: 4,000 made-up texts, on .NET Framework and .NET 10, at both scalings | The same answer each time, except for 6 texts at 150% that are within one unit |
| A settings file damaged twice, with a save in between | The list of windows was lost before; it is kept now, and a test says so |
| The same file read by another program all the time while `SafeFile` saved it 325 times | Plain reading: 114,743 times, never half a text, 554 times no file. `SafeFile.Read`: 18,297 times, always a whole text |
| Windows that appear while the samples run | None that can be seen |
| Notes, samples and ideas read against code, papers and web pages by two reviewers with the task to prove them wrong | 23 faults in notes and samples, about 30 in ideas. All are corrected; each fault in code has a check now |
| 25 deliberate faults, one at a time: 15 in the samples, 6 in the program, 4 in the check of its windows | Each is noticed. Two were not at first; their tests are better now |
| Reading one field from each line of a made-up log of 66 MB (4,000 lines, 40 of them with 1.5 MB), .NET Framework 4.8 | `BigLines` 198 to 262 MB/s, `File.ReadLines` alone about 105 MB/s, `JavaScriptSerializer` 13 to 15 MB/s. The same answers |
| Website: tags, anchors, structured data, 33 pages; 150 links to other sites | No fault. LinkedIn does not answer programs, so that one was not checked |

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
| 3,000 made-up sentences about sharing (seeds 1 to 6, 500 each) | 2,481 did what they say. The other 519 asked for something Twinstance does not know, such as a time limit or an exception, and were refused. None did more than it says |
| 3,000 of them with one or two random typing mistakes (the same seeds) | 1,790 did what was meant, 1,203 were refused. 7 were misread: each led to a question in a window that says what would be given. None changed a permission |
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
