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
- Rename, colours, quit, restart, remove with or without its data. Never quits the normal Claude and changes nothing in it, except that the person can add the plugin below.
- Shared work (from 1.1.0): `/twinstance continue` in the Code tab goes on with work another account did on the same PC. The answer is a brief of about 3,000 tokens at most (an estimate, 2.75 characters a token), chosen by rules from Claude's own files, no model; more only on request. Files the person attached are named with their place on the PC (not copied), so the next Claude can open them there. Also `list`, `status`, `read`, `find`, `share`, `stop`, `note`, `add`, `take`, `done`. A window lists all conversations, permissions, what was read, notes and tasks.
- Permission: per account, for one conversation, one project or everything; nothing without a click on Allow in Twinstance; a sentence about sharing counts only if every word is understood (a small typing mistake is mended, and the window shows what would be given), and there are no exceptions or time limits; can be taken back, but what was read stays in the other conversation. Consent, not a lock: the same Windows user can open the files anyway. Titles, notes and tasks of accounts not signed in now are hidden unless shared. What looks like a key or password is left out (the common forms, not every one).
- Works for the Code tab and Cowork. Cowork cannot run the plugin; the window opens it with the brief filled in. Chats of the Chat tab are not on the PC, so not included.
- The plugin is one folder, `skills\twinstance`, in each Claude Code settings folder, added and removed with a button; uninstalling removes it.
- The person starts every handover. Never say or suggest that it gets round a limit. Anthropic's terms do not say whether going on with a second account after a limit is allowed (read 30 Dec 2026).
- Optional separate Claude Code settings folder per instance (`CLAUDE_CONFIG_DIR`), on by default for new ones.
- Kept in Twinstance's own settings on the PC: instance names and folders, account e-mail addresses, known weekly reset times, reminders; for shared work permissions, notes, tasks and a list of what was read (titles, no text).
- Shared by all Claudes on the PC: the Quick Entry shortcut, Claude in Chrome, and Claude's own start-with-Windows setting.
- Light, dark and high-contrast colours, keyboard use, names for screen readers.

**Does not:** bypass or raise usage limits, share accounts, read passwords or cookies, use, copy or send a stored sign-in (it only checks whether one is there), change Claude's files (the plugin folder is an addition), contact any server, switch accounts by itself, work on macOS or Linux.
**Two windows on the same account share one limit.** People must follow Anthropic's terms; one account per person's own legitimate use such as work and personal.

**Tested** (29 Dec 2026, Windows 11 Pro build 26300, Claude Desktop 20.3155.1): automated tests; live with a throwaway signed-out Claude: own taskbar button, link delivery to the right window, second open brings the window forward, clean quit, normal Claude unaffected; install, "Run without installing", update and uninstall in a test folder with the debug build; the 1.0.0 release installed over a 0.1 setup, where a window with Claude 2's identity joined the pinned icon. In everyday use with 1.0.0 (29 and 30 Dec, from its log): one complete sign-in of Claude 2 through a link, and Claude 2 opened again after three Claude updates (up to 20.10192.1). Shared work (30 and 31 Dec 2026): automated tests; the plugin in Claude Code 2.1.358 with a stand-in for the model. Details: TEST-RESULTS.md.
**Not tested yet:** shared work from start to finish between two signed-in Claude windows; that Claude Desktop honours CLAUDE_CONFIG_DIR once signed in; Windows 10; Arm; Cowork in an extra instance; two Cowork machines at once.
**Known limits:** each open Claude uses its own memory (hundreds of MB); files may change in any Claude update because they are undocumented; if no figure was saved there is none to show.

**Notes and ideas** (from 31 Dec 2026): every statement in `notes/` was measured here (then `TEST-RESULTS.md` or `DEVLOG.md` has it) or links to the page it is from. In `ideas/` the links were opened in December 2026 and read a second time on 31 December; "none was found" means that two searches with different words did not find one; sizes in months are guesses and say so. No numbers of ideas or notes in texts written by hand, they go stale. No visitor numbers in the repository. No promise about search results or recommendations by assistants.
