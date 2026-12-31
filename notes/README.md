# Engineering notes: Windows, testing and AI tools

What was learned while building Twinstance, written for people who have the same problem in their own program. Each note says what does
not work, what does, how it was tested and where the limits are, with code you may copy.

| | |
| --- | --- |
| Updated | 31 December 2026 |

<!-- list -->
| Note | What it solves | Works with | Code |
| --- | --- | --- | --- |
| [From one wrong sign-in window to a product: what happened, step by step](case-study.md) | How to get from an annoyance to a finished small product, with real dates and numbers | Any project of one person | [The whole repository](../README.md), [decisions](../docs/dev/ARCHITECTURE.md), [log](../docs/dev/DEVLOG.md) |
| [Run a second copy of an Electron app with its own sign-in](second-copy-of-an-app.md) | One app, two accounts at the same time, without a second Windows user or a copied program | Apps made with Electron or Chromium that accept `--user-data-dir` | [Launcher.cs](../src/Twinstance/Core/Launcher.cs), [ProcessMonitor.cs](../src/Twinstance/Core/ProcessMonitor.cs) |
| [Give another program's window its own taskbar button](taskbar-button.md) | Two copies of an app share one taskbar button, and the pin of the second never lights up | Windows 7 and later, any language that can call COM | [TaskbarButton.cs](../samples/TaskbarButton.cs) |
| [Where a packaged (MSIX) app really puts its AppData files](packaged-app-files.md) | "The file is there for the app but not for me", and a tool that loses its settings when an app starts it | Windows 10 version 1903 and later, apps installed from the Store or as `.msix` | [OutsidePackage.cs](../samples/OutsidePackage.cs) |
| [Send a sign-in link to the right window when an app runs twice](links-to-the-right-window.md) | You sign in to the second copy, and the first one gets the account | Windows 10 and 11, every link type that an app registers | [LinkRouter.cs](../src/Twinstance/Core/LinkRouter.cs) |
| [One .exe that installs and removes itself, without administrator rights](one-file-installer.md) | A tool of a few hundred KB that needs a second program, or administrator rights, to be installed | Windows 10 version 1903 and later, .NET Framework 4.8 | [Setup.cs](../src/Twinstance/Core/Setup.cs), [Program.cs](../src/Twinstance/Program.cs) |
| [A settings file that survives a crash, a power cut and a second program](settings-file.md) | "All my settings are gone" after a crash, a power cut, or for no visible reason | Windows with .NET; the ideas hold everywhere | [SafeFile.cs](../samples/SafeFile.cs) |
| [Read JSON Lines files of gigabytes while they are still being written](very-long-json-lines.md) | A log viewer or tool that needs minutes and gigabytes of memory for one file | Any language with a fast search in bytes; the sample is C# without packages | [BigLines.cs](../samples/BigLines.cs) |
| [Test WPF windows off-screen, in light and dark, without touching the desktop](offscreen-window-tests.md) | Cut-off texts, unreadable colours and shifted columns that no ordinary test sees | WPF on .NET Framework or .NET, on a PC and in CI | [OffscreenWindow.cs](../samples/OffscreenWindow.cs) |
| [Test against a second, simpler model with random steps](second-simple-model.md) | Rules with many cases that depend on each other: permissions, prices, calendars, undo, sync | Any language | [SecondModel.cs](../samples/SecondModel.cs) |
| [Understand a sentence that gives permission to its last word, or not at all](sentences-that-give-permission.md) | Commands in plain language that change who may see, pay, delete or send something | Any language, no model needed; also as a check behind a model | [WholeSentence.cs](../samples/WholeSentence.cs) |
| [Fit a long AI conversation into 3,000 tokens without asking a model](brief-without-a-model.md) | Going on with work in a new conversation, another account or another tool, without telling it all again | Any log of a conversation that marks who said what | [Brief.cs](../src/Twinstance/Core/Work/Brief.cs) and the files beside it |
| [Reformat a whole code base and show that the program did not change](reformat-without-changing.md) | "Can we clean up the layout without risk?", also for changes by a tool or an AI assistant | Languages with repeatable builds, such as C# and Go | [Test-SameProgram.ps1](../samples/Test-SameProgram.ps1) |
| [A release that one person can stand behind](release-by-one-person.md) | "It works on my machine" as the only test before a download | Any project on GitHub with a program to download | [release.yml](../.github/workflows/release.yml), [Build-Release.ps1](../tools/Build-Release.ps1), [ci.yml](../.github/workflows/ci.yml) |
<!-- end -->

## The code

The files in [samples](../samples/) work on their own: one file each and no packages. The `Check` at the end shows it at work; leave it out
when you copy the file.

```powershell
git clone https://github.com/ahsanilya-s/claude-desktop-multi-instance.git
cd claude-desktop-multi-instance
dotnet run --project samples
dotnet run --project samples -- TaskbarButton
```

You need Windows and the [.NET SDK](https://dotnet.microsoft.com/download). Take what you need; the licence is
[MIT](../LICENSE). A link back is nice and not required.

## A mistake, or a better way?

[Open an issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues) or change the file and send a pull request. "It does
not work on my PC" with the Windows version is a good report. A note is corrected with a date, not quietly.
