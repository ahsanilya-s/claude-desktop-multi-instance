# Notes for coding agents

- **Where things are:** the table in `CONTRIBUTING.md`. What a term means and why something is built as it is: `docs\dev\ARCHITECTURE.md`.
- **Two tools share this repository.**
  - `src\Twinstance`: the program (C#, WPF, .NET Framework 4.8, no packages). Tests: `dotnet run --project tests\Twinstance.Tests`.
    After a change to the brief, the permissions or the reading of sentences, run many made-up cases too (`CONTRIBUTING.md`).
  - `Open-ClaudeInstance.ps1`: the older single script (Windows PowerShell 5.1). Tests:
    `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run-Tests.ps1`.
  - `src\Twinstance\Plugin`: the plugin for Claude Code, built into the program. Check it with `claude plugin validate` and
    `claude plugin test` on that folder.
  - Neither test suite needs Claude Desktop. Both work in a temporary folder and build windows off-screen.
- **Read `docs\dev\ARCHITECTURE.md` before changing how instances start, links are routed or usage is read.** Public claims
  must match `docs\dev\FACTS.md`.
- **Never quit, kill or restart the user's normal Claude Desktop.** You may be running inside it. Quit only targets extra
  instances (processes started with `--user-data-dir`); keep it that way.
- **Do not drive the user's screen** (SendKeys, clicks) to test. Use the off-screen tests.
- **Running inside Claude, Windows redirects what you write to AppData** into Claude's package folder. Test by hand with
  `TWINSTANCE_TEST_ROOT` (debug builds) set to a folder outside AppData, started from outside Claude.
- **Never** add network calls, read tokens or cookies, write Claude's own files or registry keys, or show an estimate as a fact.
  The one exception is the plugin's own folder, `skills\twinstance`, placed and removed by the person's click.
- **Shared work:** no account gets anything of another, titles included, without the person's permission. The person starts
  every handover; never tie one to a usage limit. Other people's conversations may be on the PC: test with made-up ones.
- **Scripts:** ASCII only and PowerShell 5.1 syntax, no external modules.
- **Layout:** after a change to C#, run `dotnet format whitespace . --folder`. CI fails if it would change something.
- **`docs\notes` and `docs\ideas` are made.** Edit `notes\*.md` and `ideas\*.md`, then run `tools\Build-Site.ps1`. In these texts every
  statement was measured here or has a link to a page that was opened. If neither is so, write "not checked". No invented numbers,
  quotes or tools.
- **`samples\`** stays without packages, one file for each idea, each with a `Check()`: `dotnet run --project samples`.
- **No binaries or Anthropic logos in the repository;** instance icons are generated at run time from the installed app.
- **Keep the windows compact.** The list gets most of the space. After a change to a window, run its tests at 100% scaling too
  (`CONTRIBUTING.md`).
- **For user-visible changes,** update `README.md`, `docs\` and the `Unreleased` part of `CHANGELOG.md`.
