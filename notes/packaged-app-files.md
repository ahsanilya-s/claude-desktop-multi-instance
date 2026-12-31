# Where a packaged (MSIX) app really puts its AppData files

A packaged Windows app writes to AppData, and the folder you look at stays empty: Windows puts the files into the app's own
package folder. The same happens to every program that is started from inside such an app.

| | |
| --- | --- |
| What it solves | "The file is there for the app but not for me", and a tool that loses its settings when an app starts it |
| Works with | Windows 10 version 1903 and later, apps installed from the Store or as `.msix` |
| Code | [OutsidePackage.cs](../samples/OutsidePackage.cs) |
| Tested | Windows 11 build 26300 with Claude Desktop 20.3155.1 |
| Updated | 31 December 2026 |

## The problem

A script checked whether a second Claude was signed in by looking at `%APPDATA%\Claude-Claude2\config.json`. The answer was
always no, although the person was signed in. From inside the app the file existed. In Explorer the folder was empty.

## Why

For a packaged app Windows sends new files and folders below AppData
[to a private place for this user and this package](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes).
The app does not notice: when it reads, Windows looks in that place first and then in the real one.

| The app writes | The file is in |
| --- | --- |
| `%APPDATA%\App\a.json` | `%LOCALAPPDATA%\Packages\<family>\LocalCache\Roaming\App\a.json` |
| `%LOCALAPPDATA%\App\a.json` | `%LOCALAPPDATA%\Packages\<family>\LocalCache\Local\App\a.json` |

Three things follow:

- Look in both places, and take the one that has the files. An older version of the app may have written to the real one.
- **Uninstalling the app deletes the private place.** Data that people think is theirs goes with it.
- From Windows 11 on a package can
  [exclude single folders](https://learn.microsoft.com/en-us/windows/msix/desktop/flexible-virtualization) from this. Try it out
  instead of trusting the rule.

## It catches your tools too

A program that a packaged app starts runs inside the package as well. An assistant that runs commands for you is such an app: a
tool it builds and starts writes its settings into the assistant's package. Started from the desktop the next day, the same tool
finds nothing.

Ask Windows whether you are inside one:

```csharp
uint length = 0;
var inside = GetCurrentPackageFamilyName(ref length, null) == 122;  // 122: there is a name, and it needs room
```

Then start yourself again, as a child of a process that is in no package. `Win32_Process.Create` of Windows Management does
that, because its service makes the new process:

```csharp
using var type = new ManagementClass("Win32_Process");
using var input = type.GetMethodParameters("Create");
input["CommandLine"] = "\"C:\\Tools\\my.exe\" --outside";
type.InvokeMethod("Create", input, null);
```

Give the new process a sign such as `--outside`, so that it can never start itself for ever.

## How it was tested

The sample starts itself this way and lets the new process say which package it is in. In Twinstance the same code runs each time
somebody opens it from a conversation in Claude; without it, its settings would go into Claude's package.

## Limits

- The new process does not get your environment variables or your working folder. Pass what it needs.
- Registry keys are redirected in a similar way. A check that reads them back sees the private copy and is content.

## Take along

If two programs disagree about whether a file exists, ask who is looking. And test a tool from where people start it, not only from
where you do.

In Twinstance: [DataFolders.cs](../src/Twinstance/Core/DataFolders.cs), [Program.cs](../src/Twinstance/Program.cs).
