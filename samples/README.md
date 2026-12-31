# Samples

One file for each thing, without packages, to copy into your own program. Each has a `Check` that shows it at work. Leave that out when you
copy: it needs `Program.cs`. The files need C# 10 or later, so a project for .NET Framework needs `<LangVersion>10</LangVersion>` and
`<Nullable>enable</Nullable>`.

| File | What it does | The note |
| --- | --- | --- |
| [TaskbarButton.cs](TaskbarButton.cs) | Gives a window its own taskbar button, name and icon, also a window of another program | [Read](../notes/taskbar-button.md) |
| [OutsidePackage.cs](OutsidePackage.cs) | Finds out whether a program runs inside a packaged app, starts it again outside, and finds redirected files | [Read](../notes/packaged-app-files.md) |
| [OffscreenWindow.cs](OffscreenWindow.cs) | Builds a WPF window outside the screen, finds cut-off and faint texts, saves a picture | [Read](../notes/offscreen-window-tests.md) |
| [BigLines.cs](BigLines.cs) | Reads JSON Lines files of gigabytes while they are written, and picks single fields | [Read](../notes/very-long-json-lines.md) |
| [SafeFile.cs](SafeFile.cs) | Keeps a settings file whole through a crash, a held file and a damaged version | [Read](../notes/settings-file.md) |
| [WholeSentence.cs](WholeSentence.cs) | Understands a sentence about permission to its last word, or asks | [Read](../notes/sentences-that-give-permission.md) |
| [SecondModel.cs](SecondModel.cs) | Random steps against a simple model, the shortest failing case, faults on purpose | [Read](../notes/second-simple-model.md) |
| [Test-SameProgram.ps1](Test-SameProgram.ps1) | Builds two commits and shows that the program is the same | [Read](../notes/reformat-without-changing.md) |

```powershell
dotnet run --project samples                   # all checks, about 10 seconds once it is built
dotnet run --project samples -- SafeFile       # one of them
```

You need Windows and the [.NET SDK](https://dotnet.microsoft.com/download). Nothing appears on the screen, and nothing stays behind. The code is for
.NET Framework 4.8, which is part of Windows. It runs on .NET 10 as well; only `OutsidePackage.cs` needs the package `System.Management`
there, and that one was not tried.
[MIT licence](../LICENSE).
