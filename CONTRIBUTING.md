# Contributing

Thanks for helping. This is a small project with one maintainer, so clear reports and small pull requests help
most. By taking part you agree to follow the [code of conduct](CODE_OF_CONDUCT.md).

## Good ways to help

- **Test reports** from setups the maintainer cannot test:
  - Windows 10
  - Windows on Arm
  - the older Claude installer (`%LOCALAPPDATA%\AnthropicClaude`)
  - non-English Windows

  Open an issue and say what worked and what did not.
- **Bug reports** with the tool version, Claude Desktop version, Windows version and `-List` output. The issue form
  asks for these.
- **Documentation:** unclear steps, mistakes, or a translation of the Quick start.
- **Code:** issues labelled
  [good first issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/labels/good%20first%20issue) or
  [help wanted](https://github.com/ahsanilya-s/claude-desktop-multi-instance/labels/help%20wanted).

## Development setup

You need Windows 10 or 11, Git and the [.NET SDK 10](https://dotnet.microsoft.com/download). Claude Desktop is only needed
to try changes by hand.

```powershell
git clone https://github.com/ahsanilya-s/claude-desktop-multi-instance.git
cd claude-desktop-multi-instance
dotnet run --project tests\Twinstance.Tests
powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run-Tests.ps1
```

The first command tests the program, the second the PowerShell version. The tests need no Claude Desktop and no network
once packages are restored, work in a temporary folder, and build every window off-screen. Add `--shots <folder>` after `--`
to save pictures of all windows, or `--part 1/4` to `--part 4/4` in four terminals to run them at the same time.

Some of the tests make up conversations, permissions and sentences, and compare what Twinstance does with a simple model of
what is right. A few cases of each run every time. After a change to the brief, the permissions or the reading of sentences,
run many of them. `7` is a seed, so take another number for other cases; the last number says how many:

```powershell
dotnet run --project tests\Twinstance.Tests -- --random briefs 7 1000
dotnet run --project tests\Twinstance.Tests -- --random news 7 500 --long
dotnet run --project tests\Twinstance.Tests -- --random sharing 7 25
dotnet run --project tests\Twinstance.Tests -- --random sentences 7 1000 --slips
```

`news` is a second look in the same conversation, `--long` makes the texts very long and `--slips` adds typing mistakes. A
fault is printed as `#7/12`; `--random briefs 7 1000 --only 12` shows that conversation and its brief.

The plugin that teaches Claude `/twinstance` is in `src\Twinstance\Plugin` and is built into the program. With
[Claude Code](https://code.claude.com/docs) installed you can check it on its own:

```powershell
claude plugin validate src\Twinstance\Plugin
claude plugin test src\Twinstance\Plugin
```

To build the release files: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Release.ps1`. The result is in
`dist\`. [ARCHITECTURE.md](docs/dev/ARCHITECTURE.md) explains the parts and why they are built this way.

CI also runs PSScriptAnalyzer on the scripts:

```powershell
Install-Module PSScriptAnalyzer -Scope CurrentUser    # once
Invoke-ScriptAnalyzer -Path . -Recurse -Settings .\PSScriptAnalyzerSettings.psd1
```

## Trying changes with Claude Desktop

- Debug builds use the folder in the environment variable `TWINSTANCE_TEST_ROOT` instead of your real settings. Set it to an
  empty folder outside `AppData`, and your own instances and shortcuts stay as they are.
- Never test by closing your normal Claude. The program only quits extra instances; keep it that way.

## Guidelines

- **The program:** C# for .NET Framework 4.8, which Windows already has, and no packages. No network code.
- **The script:** Windows PowerShell 5.1, one file, ASCII only, no modules.
- **Shared work:** no account gets anything of another, titles included, before the person allows it. The person starts every
  handover; nothing is tied to a limit.
- **Usage figures:** show only what Claude saved or said, with its age. Never an estimate that looks like a fact.
- **No Anthropic artwork** in the repository. The icons come from the user's installed app at run time.
- **The windows are work tools.** Keep them compact, with the list taking most of the space. No banners or large headings.
- **Comments** stay short and explain why.
- **Tests and docs:** add or update a test when behaviour changes. When users will notice a change, update
  `README.md` and the `Unreleased` part of `CHANGELOG.md`.

## Pull requests

Keep each pull request to one topic, and say what you tested; the template has a checklist. By contributing, you agree
that your contribution is licensed under the project's [MIT licence](LICENSE).

## Releasing (maintainers)

1. Set the version in `src\Twinstance\Twinstance.csproj` and `$ToolVersion` in `Open-ClaudeInstance.ps1` to the same number.
   In `CHANGELOG.md`, move the `Unreleased` items into a new version section and add its link at the bottom.
2. Commit, then tag and push the tag: `git tag -a v1.0.1 -m "v1.0.1"`, then `git push origin v1.0.1`.
3. The Release workflow tests, builds `Twinstance.exe`, the zip, `SHA256SUMS.txt` and the release notes, and publishes them.
