# Run a second copy of an Electron app with its own sign-in

An Electron or Chromium app keeps its sign-in, settings and cache in one data folder. Start it with another folder and you have
a second, separate copy of the installed app. What stays shared is the part that takes the work.

| | |
| --- | --- |
| What it solves | One app, two accounts at the same time, without a second Windows user or a copied program |
| Works with | Apps made with Electron or Chromium that accept `--user-data-dir` |
| Code | [Launcher.cs](../src/Twinstance/Core/Launcher.cs), [ProcessMonitor.cs](../src/Twinstance/Core/ProcessMonitor.cs) |
| Tested | Windows 11 build 26300 with Claude Desktop 20.3155.1 to 20.10192.1 |
| Updated | 31 December 2026 |

## The problem

You have a work account and a personal one, and the app knows only one sign-in. Signing out and in again costs minutes and
loses your place. A second start of the app only brings the first window forward: it finds that it is already running, hands
over and ends.

## What works

```powershell
& 'C:\path\to\app.exe' --user-data-dir="D:\AppData\second"
```

The switch belongs to [Chromium](https://chromium.googlesource.com/chromium/src/+/HEAD/docs/user_data_dir.md), and Electron apps
have it from there. Sign-in, settings, cache and extensions are in that folder. So is the mark that says "I am already running":
with its own folder the second copy does not see the first.

It is the installed app, unchanged. It gets its updates as before.

## What is still shared

This list is the real work. A copy with its own folder is not a copy with its own everything:

| Shared by all copies | What happens | What helps |
| --- | --- | --- |
| Taskbar button | Both windows sit under one icon | [An ID for each window](taskbar-button.md) |
| Links such as `app://` | A sign-in in the browser ends in the first copy | [A program that sends them on](links-to-the-right-window.md) |
| Updates | All copies are closed, only the first is started again | Start it again when a newer version is there, below |
| Global shortcuts, "start with Windows", tray icon | One of each | Tell people |
| Folders outside the data folder, such as `~/.app` | Both copies write there | An environment variable, if the app has one |

## Details that cost time

- **Try the switch with every version.** Some versions of Claude Desktop ignored it
  ([#103068](https://github.com/anthropics/claude-code/issues/103068)). The second copy then opened the first account, which looks
  as if two accounts had been mixed up. Twinstance knows these versions and does not start them.
- **Which copy is which?** The title is the same. Read the command line of each process and look for its folder. The helper
  processes have `--type=` in theirs and are no copy of their own.
- **Clean the environment.** If a tool made with Electron starts the app, variables such as `ELECTRON_RUN_AS_NODE` come along and
  the app behaves strangely.
- **Quit it as Windows does.** An app that lives in the notification area only hides its window on `WM_CLOSE`. `WM_QUERYENDSESSION` and `WM_ENDSESSION` are what an app
  gets when the person signs out: it saves and ends, here within about two seconds. Never end the process by force.
- **A copy that was closed by an update** is told from one the person closed by evidence: it ended without being asked, and
  within two minutes a newer version is installed and no old one runs.
  [UpdateWatch.cs](../src/Twinstance/Core/UpdateWatch.cs) is about 50 lines.
- **A packaged app may put the folder somewhere else.** See [where such files are](packaged-app-files.md).

## Limits

- Every copy takes its own memory, for an app of this kind often several hundred MB.
- The switch is not a promise of the app's maker. It can go with any version.
- Follow the terms of the service: two accounts of your own are not the same as one account for two people.

## Take along

Starting the second copy took a minute. Making it feel like an app of its own took the rest: taskbar, links, updates, quitting.
When you judge an idea, look for that rest first. It is the product.
