# Contributing

Thanks for helping. This is a small project with one maintainer, so clear reports and small pull requests help
most. By taking part you agree to follow the [code of conduct](.github/CODE_OF_CONDUCT.md).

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
- **Notes and ideas:** a correction, a better source, or [your own idea](ideas/README.md#add-one-or-say-what-became-of-it).
- **Code:** issues labelled
  [good first issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/labels/good%20first%20issue) or
  [help wanted](https://github.com/ahsanilya-s/claude-desktop-multi-instance/labels/help%20wanted).

## Your first hour

You need Windows 10 or 11, Git and the [.NET SDK 10](https://dotnet.microsoft.com/download). Nothing here starts Claude or touches your
settings.

1. Get the code and see small pieces of it at work, in about a minute:

   ```powershell
   git clone https://github.com/ahsanilya-s/claude-desktop-multi-instance.git
   cd claude-desktop-multi-instance
   dotnet run --project samples
   ```

2. Let the tests draw every window of the program with made-up data, and look at the pictures:

   ```powershell
   dotnet run --project tests\Twinstance.Tests -- ScreenTests --shots shots
   explorer shots
   ```

3. Change something small, for example the colour `Accent` in `src\Twinstance\UI\Theme.cs`, and do step 2 again.
4. Read [Launcher.cs](src/Twinstance/Core/Launcher.cs), then [LinkRouter.cs](src/Twinstance/Core/LinkRouter.cs). These two are what the
   program is about. The [architecture page](docs/dev/ARCHITECTURE.md) says why they are built this way.

## Where to find what

| You want to | Look in |
| --- | --- |
| change a window, a colour or a text | `src\Twinstance\UI` |
| change starting, links, usage figures, settings, installing | `src\Twinstance\Core` |
| change shared work: reading conversations, briefs, permission | `src\Twinstance\Core\Work` |
| change what Claude knows about `/twinstance` | `src\Twinstance\Plugin` |
| find the test for it | `tests\Twinstance.Tests`, for shared work in its folder `Work` |
| copy one piece into your own program | `samples` |
| correct a note or an idea | `notes`, `ideas`. Then `powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Site.ps1` makes the web pages |
| change the other web pages | `docs\*.html`, by hand |
| change what runs on GitHub | `.github\workflows`: the checks for each change, the release, and the message to search engines (its public key is the text file with the long name in `docs`) |
| know why something is as it is | [ARCHITECTURE.md](docs/dev/ARCHITECTURE.md), [DEVLOG.md](docs/dev/DEVLOG.md), `notes` |

## Development setup

Claude Desktop is only needed to try changes by hand. Before a pull request:

```powershell
dotnet run --project tests\Twinstance.Tests
powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run-Tests.ps1
```

The first command tests the program, the second the PowerShell version. The tests need no Claude Desktop and no network
once packages are restored, work in a temporary folder, and build every window off-screen. Add `--shots <folder>` after `--`
to save pictures of all windows, or `--part 1/4` to `--part 4/4` in four terminals to run them at the same time.

GitHub's servers show windows at 100% scaling. After a change to a window, try that here too, if your screen has another one:

```powershell
$env:__COMPAT_LAYER = 'DPIUNAWARE'    # for this terminal
dotnet run --project tests\Twinstance.Tests -- ScreenTests
```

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
- **Layout:** `dotnet format whitespace . --folder` puts spaces and lines in order, and CI checks it. Lines end at about 120 characters.
- **Notes and ideas:** say what was measured here, or link to a page that you opened. Otherwise write "not checked".
- **Tests and docs:** add or update a test when behaviour changes. When users will notice a change, update
  `README.md` and the `Unreleased` part of `CHANGELOG.md`.

## Pull requests

Keep each pull request to one topic, and say what you tested; the template has a checklist. By contributing, you agree
that your contribution is licensed under the project's [MIT licence](LICENSE).

## Releasing (maintainers)

1. Set the version in `src\Twinstance\Twinstance.csproj` and `$ToolVersion` in `Open-ClaudeInstance.ps1` to the same number.
   In `CHANGELOG.md`, move the `Unreleased` items into a new version section and add its link at the bottom. Put version and date into
   `CITATION.cff` too.
2. Commit, then tag and push the tag: `git tag -a v1.0.1 -m "v1.0.1"`, then `git push origin v1.0.1`.
3. The Release workflow tests, builds `Twinstance.exe`, the zip, `SHA256SUMS.txt` and the release notes, and publishes them.
