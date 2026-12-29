# Facts for docs and website

One source for every public claim. If it is not here or in the code, do not claim it.

**Name:** Twinstance (working name). Unofficial, free, MIT, by Ahsan Ilyas. Not made or endorsed by Anthropic. Windows only.
**Repository:** https://github.com/ahsanilya-s/claude-desktop-multi-instance (name unchanged). **Site:** https://ahsanilya-s.github.io/claude-desktop-multi-instance/
**Download (from the 1.0.0 release):** `Twinstance.exe`, one file of well under 1 MB; it installs itself for the current user, no admin rights. Not code-signed, so SmartScreen may show "Windows protected your PC". SHA256SUMS.txt is published. The PowerShell script of v0.1 stays available as `claude-desktop-multi-instance.zip`.
**Needs:** Windows 10 or 11 with .NET Framework 4.8 (part of Windows 10 1903 and later and of Windows 11), and Claude Desktop.

**Does**
- Opens the installed, unmodified Claude Desktop several times, each with its own data folder (`--user-data-dir`), so sign-in, settings, connectors (MCP) and cache are separate.
- Gives each extra Claude its own taskbar button, numbered coloured icon and window title. It works while Twinstance runs (it stays in the notification area).
- Sign-in links: Windows sends every `claude:` link to one program, normally the first Claude. If the user picks Twinstance for the link type CLAUDE in Windows Settings, links go to the window being signed in to (the one opened signed out in the last 10 minutes, else the only open one that is signed out); if unclear it asks. Without this, use the e-mail code. Links are never stored, logged or sent.
- Dashboard: open/closed, signed in/out, e-mail address, five-hour and weekly use, Available / Close to a limit / Limited until / No recent figure.
- Usage figures are read from files Claude saved on the PC: `plan-usage-history.json` (percentages, with their age) and the limit messages in Claude Code session files (exact reset times). NOT live, sometimes hours or days old, and missing when Claude saved none. No network requests, no use of tokens, no scraping. The live figure is in Claude under Settings > Usage.
- A five-hour reset is shown as "resets by" = five hours after the reading (latest possible), or exact when Claude itself reported the time. A weekly reset is shown as exact only when Claude reported it, and as "expected" when Claude gave an exact time in an earlier week (it falls on the same day and time each week). Otherwise none is shown. Reset times differ per account.
- Notifications: limit has reset (0, 5 or 15 minutes early), 80% or more used, and a reset time the user types in. Only while Twinstance runs.
- Reopens the extra Claudes after a Claude update closed them (Windows closes all, Claude restarts only the first).
- Rename, colours, quit, restart, remove with or without its data. Never quits or changes the normal Claude.
- Optional separate Claude Code settings folder per instance (`CLAUDE_CONFIG_DIR`), on by default for new ones.
- Kept in Twinstance's own settings on the PC: instance names and folders, account e-mail addresses, known weekly reset times, reminders.
- Shared by all Claudes on the PC: the Quick Entry shortcut, Claude in Chrome, and Claude's own start-with-Windows setting.
- Light, dark and high-contrast colours, keyboard use, names for screen readers.

**Does not:** bypass or raise usage limits, share accounts, read passwords or cookies, use, copy or send a stored sign-in (it only checks whether one is there), change Claude's files, contact any server, work on macOS or Linux.
**Two windows on the same account share one limit.** People must follow Anthropic's terms; one account per person's own legitimate use such as work and personal.

**Tested** (29 Dec 2026, Windows 11 Pro build 26300, Claude Desktop 20.3155.1): automated tests; live with a throwaway signed-out Claude: own taskbar button, link delivery to the right window, second open brings the window forward, clean quit, normal Claude unaffected; install, "Run without installing", update and uninstall in a test folder with the debug build. Details: TEST-RESULTS.md.
**Not tested yet:** the release file installed on a PC with 0.1 instances; whether a pinned taskbar icon and the running window join into one button; a full browser or e-mail-link sign-in through the link routing; that Claude Desktop honours CLAUDE_CONFIG_DIR once signed in; reopening after a real update; Windows 10; Arm; Cowork in an extra instance; two Cowork machines at once.
**Known limits:** each open Claude uses its own memory (hundreds of MB); files may change in any Claude update because they are undocumented; if no figure was saved there is none to show.
