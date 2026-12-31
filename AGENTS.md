# Notes for coding agents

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
- **No binaries or Anthropic logos in the repository;** instance icons are generated at run time from the installed app.
- **Keep the windows compact.** The list gets most of the space.
- **For user-visible changes,** update `README.md`, `docs\` and the `Unreleased` part of `CHANGELOG.md`.
