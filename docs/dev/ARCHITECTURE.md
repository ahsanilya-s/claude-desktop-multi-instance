# Architecture and decisions

Twinstance is a small native Windows app that runs several Claude Desktop instances side by side. It starts the
installed, unmodified Claude with a separate data folder per instance, and looks after the things Windows would
otherwise mix up: taskbar buttons, sign-in links, updates and usage figures.

Everything marked **measured** was observed on Windows 11 build 26300 with Claude Desktop 20.3155.1 (MSIX) in December
2026. Findings come from the Windows package manifest, the registry, Claude's own log files and behaviour from the
outside. Claude's program files were not unpacked or decompiled.

## What was wrong in v0.1

| # | Problem | Cause (measured) | Priority |
| --- | --- | --- | --- |
| 1 | Claude 2's window sits under the original Claude's taskbar icon; the pinned "2" never lights up | Every Claude window has the app identity `Claude_pzs8sxrjxfjjc!Claude`; the pinned shortcut has another, automatic one | Critical |
| 2 | Browser sign-in for Claude 2 finishes in the original Claude | `claude://` is registered once, with a command that names no data folder | Critical |
| 3 | Claude 2 disappears after an update | A package update closes every instance; only the original is started again | High |
| 4 | "Signed in" always says No from a normal shortcut | Claude is packaged, so Windows redirects its AppData writes to `...\Packages\Claude_...\LocalCache`; the script looked in the visible, empty folder | High |
| 5 | Uninstalling Claude would delete Claude 2's data | Same redirection: the data is inside Claude's package | High |
| 6 | Claude Code settings are shared by all instances | They all use `~/.claude` unless `CLAUDE_CONFIG_DIR` is set | Medium |
| 7 | No usage view, no Restart, no Remove, no Start menu entry, a console-style installer | Not built | Medium |

## Decisions

**Native WPF on .NET Framework 4.8.** It is part of Windows 10 1903+ and Windows 11, so the download is a few hundred
kilobytes with nothing else to install. .NET 10 would add a 60 MB runtime, Electron about 160 MB, and Tauri a web
runtime, for no gain in a tray tool whose users are already short of memory (each Claude uses about 1 GB).

**Data in `%LOCALAPPDATA%\Claude-Data\twinstance-<id>`.** Claude's package excludes `Claude-Data` from redirection, so
files are real, not redirected (measured). Claude's own `README.txt` there tells people they may
delete the whole folder after uninstalling Claude, so the troubleshooting guide warns about that. A folder directly under
`%USERPROFILE%` would avoid this but was rejected by older Cowork versions. It is also where current Claude versions keep the original
instance, which gives Cowork the best chance of working; older versions rejected folders elsewhere. Instances made by
v0.1 stay where they are, because Claude stores absolute paths inside its data.

**Window identity instead of patches.** The app sets the documented `System.AppUserModel.*` properties and an icon on
each extra window, and the same ID on that instance's shortcuts. Windows then gives it its own taskbar button
(measured).

**Sign-in links: opt-in, chosen in Windows Settings.** The app registers as a *candidate* for `claude://`. Only the
user can choose it, in Default apps. The app never writes `UserChoice` and never edits Claude's own registration. The
safe default needs none of this: sign in with email and type the code.

A link is delivered with the folder first and the link last, because Electron rejects anything after a URL. The target
is the instance the user is signing in to (10 minutes, and only while it is still signed out), then the only open one that is signed out; otherwise the app
asks. Links can carry one-time codes, so they are never logged or stored, are delivered once, and are never retried.

**One file that installs itself.** `Twinstance.exe` copies itself to `%LOCALAPPDATA%\Programs\Twinstance` and adds a Start menu
and an uninstall entry. Alternatives: Inno Setup (a second unsigned program to trust and a build tool to maintain) and MSIX
(needs a trusted certificate to install at all). A winget manifest can point to the same file later.

**Start outside Claude's package.** A program started from inside Claude, for example from a Claude Code session, inherits
Claude's package identity, and Windows then redirects its files and settings into Claude's package. The app notices this and
starts itself again through WMI as an ordinary program.

**Reopen after updates, by evidence.** An instance is reopened only when it ended without being asked *and* the
newer Claude version is installed within two minutes, with no old one running (`UpdateWatch`). One the user closed stays closed,
unless they closed it outside Twinstance in those same two minutes.

**Usage: only what can be known.**

| Source | Shown as | Limits |
| --- | --- | --- |
| `plan-usage-history.json`, written by Claude in each data folder | "Recorded by Claude" with its age | Undocumented, often hours old, no reset times |
| Limit messages in Claude Code's local transcripts (`rate_limit_info`) | "Reported by Claude", exact reset time | Only after a limit was reached in the Code tab |
| A five-hour figure plus its time | "Reset by HH:MM at the latest" | A bound, not a prediction: a window open at T ends by T + 5 h |
| A reminder time typed by the user | "Your reminder" | As good as what was typed |

A missing five-hour figure is shown as "no figure", never 0%: some plans have no such limit. Weekly resets fall on a
fixed day and time per account. One is shown as "expected" only when Claude gave the exact time in an earlier week.

## Shared work

One account goes on with what another did. Claude Desktop keeps a record of every Code tab and Cowork conversation in
`<data folder>\claude-code-sessions` or `local-agent-mode-sessions`, below a folder for the account and organisation, and the
text in a transcript file (measured). So the folder says whose work it is, even where several accounts took turns in one window.

| Decision | Why |
| --- | --- |
| Permission belongs to an account, not to a window, and nothing is shared by default | People sign out and in again: one data folder can hold the work of several accounts |
| Only a click in Twinstance's own window gives permission | Text in a conversation, or a model, must not be able to give it |
| A sentence that shares or ends sharing counts only if it is understood to its last word | "With everyone except Claude 2" must not become "with everyone". What is not plain goes back to Claude, which asks the person |
| One open question for each conversation | A later request closes the window of the one before, so a click cannot allow what is no longer asked |
| The brief is chosen by rules, not written by a model | It costs no tokens and needs no sign-in. An account at its limit could not summarise its own work |
| Order when room is short: the last request and its state, the plan, decisions, the first request, files, requests in between, Claude's own summary | The first ones are what the next Claude cannot work without |
| 3,000 tokens at most, counted as 2.75 characters each | There is no local way to count. 354 of Claude's own answers had 2.75 on average, most 2.5 to 3.0 (measured) |
| An answer is not taken for the end while something still runs or steps are open | Claude often goes on by itself when something in the background ends. The brief names what had not reported back |
| "Continue" after a limit or a stop belongs to the request before it, and a request to Twinstance is no work | The brief has to say what the person wants, and "continue" alone does not |
| "Yes" belongs to what Claude offered last, "go on with the invoices" to the request with those words | Tying them to any open request brought back work that nobody had asked for |
| Work that a limit cut and that nobody took up again is told, unless it was called off. If other work was done since, the next Claude asks | The last request can have its answer while the real work before it is still half done |
| A message sent while Claude was at work belongs to what it interrupted | The file has no sign for it: of 1,955 real requests, 54 came in before the one before had ended, 41 of those within four minutes (measured) |
| Standing rules ("never push to main") are told wherever they were said, and once | They count for all later work. A rule that can be read in another part of the brief is not repeated |
| The person's rules get room of their own beside the decisions, and long ones are shortened before one is left out | They hold for all later work, so they come before Claude's own summary |
| Of decisions and notes the newest stay, of a plan the open steps. Every shortened list says what is left out | A later decision can change an earlier one; a list that does not say so passes for a whole one |
| Room that is left goes to the person's own words that were cut | A request or a rule cut in the middle is worse than a shorter answer |
| Only files that stand as `@"path"` in the person's words, or right after them, count as given by the person | After its own summary Claude reads files again by itself: 1,099 of 1,245 attachments (measured) |
| Of a pasted log the lines that differ stay | Hundreds of lines that differ only in their numbers say nothing new |
| A typing mistake is mended only if the words are not plain as they are | "Stop" and "shop" are one letter apart |
| Work the person stopped, and messages of other conversations, are told apart from what the person wants | The next Claude asks before it goes on with those |
| Every quoted line is marked, and marks of the system in it are written out | Nothing in an old conversation may pass for an instruction |
| Keys are taken out before a text is cut | Half a key is not recognised any more |
| More on demand: `read`, `find` | A look-up costs a few hundred tokens instead of the whole history. `read CODE turn 3 steps` gives the commands too |
| A second `continue` in the same conversation brings only what is new | About 100 tokens when nothing changed |
| The code of a conversation is the beginning of Claude's own ID: five characters, or more if an older one begins the same | Short to type, and a code that was told once stays right |
| A file that another program holds, or that is damaged, is never taken for an empty one | The next save would lose permissions, notes or the list of instances |
| Read when asked, no copy kept | Nothing to keep in step, and nothing more to protect |
| A plugin in the skills folder of Claude Code | A documented place. It loads in every conversation, without a marketplace, and is gone when the folder is deleted |
| The plugin passes the person's words over standard input | No shell reads them, so quotes and `$(…)` stay plain text |
| Opening the other Claude uses its [documented links](https://claude.com/docs/desktop/deep-links) | They fill in the text and never send it. The person presses Enter |
| The person starts every handover; a limit never does | See below |

**The rules.** Read on 30 December 2026: Anthropic's Consumer Terms, Usage Policy and help pages do not say whether someone
may go on with a second account after a limit. They forbid bypassing restrictions, sharing sign-ins and automated access.
Moving your own work between your own accounts is not restricted. So this feature carries text the person chose, on their
word, and has no trigger, queue or switch connected with limits.

**Not a lock.** All instances run as one Windows user, and any of them could open these files directly. The permission keeps
work from being mixed up by accident; it does not stop a program that wants to read it.

## Deliberately not built

Reading tokens or cookies, calling usage endpoints, scraping claude.ai, switching accounts by itself or because one is
limited, sharing usage between accounts, automating sign-in. Anthropic's rules forbid handling Claude.ai credentials or
automated access, and these features would put users' accounts at risk. The app makes no network requests at all.

## Still shared between instances

Windows or Claude allow only one of each per user: the Quick Entry
shortcut, Claude's own "open at login" setting, the Claude in Chrome connection, the tray icon picture, and the name
on notifications. Whether two Cowork machines can run at once has not been tested.

## Parts

| Part | Job |
| --- | --- |
| `Core/ClaudeInstall` | Finds the installed Claude and its version |
| `Core/InstanceStore` | Settings file, import from v0.1 |
| `Core/DataFolders` | Real or redirected location of a data folder |
| `Core/ProcessMonitor` | Which instance is running, by its `--user-data-dir` |
| `Core/Launcher` | Open, quit, restart |
| `Core/WindowIdentity`, `Icons`, `Shortcuts` | Taskbar ID, icon, title; the same ID on shortcuts and pins |
| `Core/LinkRouter` | Validates and delivers `claude://` links |
| `Core/Usage` | Usage figures and their age |
| `Core/Reminders` | What to notify, and when |
| `Core/Work/JsonLines`, `Story`, `StoryReader`, `Words` | Read a transcript of any size: requests, answers, plan, decisions, files |
| `Core/Work/Conversations` | Every Code tab and Cowork conversation on the PC, its account and project |
| `Core/Work/Sharing` | Permissions, notes, tasks and what was read (`work\shared.json`) |
| `Core/Work/Onward` | Whether words agree, go on, add something or call something off |
| `Core/Work/Ask`, `Meaning`, `Names`, `Slips` | What a request to Twinstance asks for, which accounts its words name, and typing mistakes in it |
| `Core/Work/Brief`, `WorkDesk` | Makes the brief; answers `continue`, `find`, `share` and the other requests |
| `Core/Work/WorkClient`, `ClaudePlugin`, `Plugin/` | `Twinstance.exe work`, and the plugin that calls it from the Code tab |
| `Core/Hub` | Joins the parts; refreshes every 3 s, faster after opening something |
| `Core/Setup` | Install, update, uninstall |
| `Program`, `App` | Single copy, commands over a pipe, tray, timer |
| `UI/*` | Dashboard, shared work, permission, chooser, dialogs, wording |

Beside the program:

| Folder | What it is |
| --- | --- |
| `samples/` | Single ideas of the program as files to copy, each with a check. They share no code with it |
| `notes/`, `ideas/` | Texts for other developers and students. `tools/Build-Site.ps1` makes `docs/notes`, `docs/ideas`, their lists, `llms.txt` and the sitemap from them |
| `docs/*.html` | The other web pages, written by hand. The folder is the website |
