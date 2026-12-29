# Security policy

## Supported versions

Only the [latest release](https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest) gets fixes.

## Reporting a vulnerability

Please report security problems privately. Do not open a public issue.

- Use **[Report a vulnerability](https://github.com/ahsanilya-s/claude-desktop-multi-instance/security/advisories/new)**.
  Only the maintainer can see the report.
- Include what you found, how to reproduce it, and which version you used.

This is a small volunteer project, so replies are best effort. Once a fix is released, you will be credited in the
release notes unless you would rather not be.

Problems in Claude Desktop itself go to Anthropic, under its
[responsible disclosure policy](https://www.anthropic.com/responsible-disclosure-policy).

## What Twinstance does on your PC

It runs as you, without administrator rights, and makes no network connections. It does not patch, inject code into or
copy Claude Desktop.

**It starts** the Claude Desktop you installed, with `--user-data-dir` and, if chosen, `CLAUDE_CONFIG_DIR` for that process.

**It writes**

- `%LOCALAPPDATA%\Programs\Twinstance` (the program) and `%LOCALAPPDATA%\Twinstance` (settings, icons, log, copies of
  replaced shortcuts). The settings hold the e-mail address of each account, as found on this PC.
- Shortcuts for the extra Claudes: Start menu, desktop, and existing taskbar pins that open them.
- Folders for new instances: `%LOCALAPPDATA%\Claude-Data\twinstance-<number>` and `%USERPROFILE%\.claude-twinstance-<number>`.
- Registry, current user only: its entry under Uninstall; if chosen, start with Windows; if chosen, an entry that offers
  Twinstance for `claude:` links. Windows, not Twinstance, stores your choice.
- On the windows of extra Claudes: taskbar identity, icon and title, through documented Windows functions.

**It reads**

- `config.json` of each instance: account and organization ID, and whether a sign-in entry exists. The sign-in entry
  itself is encrypted by Claude and is not used.
- `plan-usage-history.json`: saved usage percentages.
- One local session settings file, for the account's e-mail address.
- Claude Code session files of the last eight days, at most the last megabyte of each, only to find Claude's own "limit
  reached" records.
- The list of running `claude.exe` processes and their command lines.

**Links.** A `claude:` link can hold a sign-in code. Only plain links are accepted (no spaces, quotes or backslashes, so
none can add a switch), they go once to the chosen Claude over its command line, and they are never stored or logged.
Commands between Twinstance processes use a pipe that only your Windows user can open.

**Quit** sends the windows of that instance the standard end-of-session messages. Nothing is ever force-closed, and the
normal Claude is never closed.

**Removing data** deletes only folders that belong to that one instance, and does not follow folder links.

## What the PowerShell version does

This list is for anyone reviewing the script, `Open-ClaudeInstance.ps1`.

**How it runs**

- It runs as you, without admin rights, and makes no network requests.
- It starts the Claude Desktop you installed with `--user-data-dir="%APPDATA%\Claude-<Name>"`. It does not patch,
  inject into or copy the app.

**What it writes**

- Its own folder, the one you installed it to: `instances.json`, `icons\`, `titles\`, `bin\`, `claude-256.png`.
- Desktop shortcuts it names `Claude N….lnk` and `Claude - choose instance.lnk`.
- New folders named `%APPDATA%\Claude-<Name>`.

**What it reads**

- It reads an instance's `config.json` only to check whether the token cache key is present, for the "Signed in"
  column. It never reads out, copies or sends the token.
- It lists running `claude.exe` processes and their command lines, to find which instance is open.

**What it runs**

- It compiles a small title helper from the C# source inside the script, using the .NET Framework compiler
  (`Add-Type`). The helper renames that instance's window and exits with it. No prebuilt programs are shipped.
- The shortcuts start Windows PowerShell with `-ExecutionPolicy Bypass` for that one process. Your system's execution
  policy is not changed.
- Quit sends the instance's windows the standard Windows end-session messages: `WM_QUERYENDSESSION`, then
  `WM_ENDSESSION`, with `ENDSESSION_CLOSEAPP`. Claude then closes itself. The tool never force-kills a process, and
  it never quits your normal Claude.
