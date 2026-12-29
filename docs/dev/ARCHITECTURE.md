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

## Deliberately not built

Reading tokens or cookies, calling usage endpoints, scraping claude.ai, switching accounts when one is limited,
sharing usage between accounts, automating sign-in. Anthropic's rules forbid handling Claude.ai credentials or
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
| `Core/Hub` | Joins the parts; refreshes every 3 s, faster after opening something |
| `Core/Setup` | Install, update, uninstall |
| `Program`, `App` | Single copy, commands over a pipe, tray, timer |
| `UI/*` | Dashboard, chooser, dialogs, wording |
