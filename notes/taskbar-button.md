# Give another program's window its own taskbar button

Windows groups taskbar buttons by an ID, and a program can set that ID on the windows of another program. A second copy of
an app then has its own button, icon and pin, without any change to the app.

| | |
| --- | --- |
| What it solves | Two copies of an app share one taskbar button, and the pin of the second never lights up |
| Works with | Windows 7 and later, any language that can call COM |
| Code | [TaskbarButton.cs](../samples/TaskbarButton.cs) |
| Tested | Windows 11 build 26300: between two processes of the same user, and with Claude Desktop (Electron, packaged) |
| Updated | 31 December 2026 |

## The problem

You start an app twice, each time with its own data. Both windows sit under one taskbar button. You pin a shortcut for the
second one, but its window opens under the first icon again and the pin stays dark.

Windows does not look at the shortcut, the icon or the title. It looks at the **application ID** (AppUserModelID) of the
window. A packaged app has one ID for all its windows. If an app sets none, Windows makes one up, and
[programs cannot read it](https://learn.microsoft.com/en-us/windows/win32/shell/appids).

## What does not work

- **Another name or icon for the shortcut.** That changes the pin, not the window.
- **`SetCurrentProcessExplicitAppUserModelID`.** It sets the ID of the process that calls it, not of another one.
- **Changing the app's files.** The next update undoes it, and the app is no longer the one its maker signed.

## What works

An ID on a window [counts more than the ID of its process](https://learn.microsoft.com/en-us/windows/win32/shell/appids).
`SHGetPropertyStoreForWindow` gives access to it, also for windows of other processes of the same user. The documentation does
not say so; it was measured.

```csharp
var iid = typeof(IPropertyStore).GUID;
SHGetPropertyStoreForWindow(window, ref iid, out var store);
Set(store, 2, "\"C:\\Tools\\my.exe\" open second");  // RelaunchCommand: what a pin starts
Set(store, 4, "App - Work");                          // RelaunchDisplayNameResource
Set(store, 3, @"C:\Tools\second.ico,0");              // RelaunchIconResource
Set(store, 5, "Company.App.Second");                  // ID
```

The numbers are property IDs of the format `9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3`. The sample has the whole code, about 100
lines.

**The shortcut needs the same ID.** Set property 5 on the `.lnk` file too, through the same `IPropertyStore`, then `Commit` and
save. Now the pin and the window belong together.

## Details that cost time

- **Command and name count only together.** If one of them is missing,
  [neither is used](https://learn.microsoft.com/en-us/windows/win32/properties/props-system-appusermodel-relaunchcommand), and
  a pin starts the first copy.
- **Set the ID last.** Then everything else is there when the button changes.
- **Windows come late.** An app may open its window seconds after it starts, and more later. Listen with `SetWinEventHook` for
  `EVENT_OBJECT_SHOW` and `EVENT_OBJECT_NAMECHANGE` of that process. The hook needs a thread with a message loop, and its
  delegate has to be kept in a field, or it is collected while Windows still calls it.
- **Not every window is one.** Electron makes hidden helper windows. Take the visible ones with a title and the class
  `Chrome_WidgetWin_1`.
- **The picture on the button is the window's own icon.** Send it `WM_SETICON`. The icon belongs to your process and is gone
  when that ends, so send an empty one before you leave: the app's own icon comes back.
- **Use `SendMessageTimeout`.** A plain `SendMessage` waits for ever if the other app hangs.

## Limits

- Something has to set the ID on every new window, so a small program must keep running.
- The documentation wants the properties removed before a window closes, or their memory is not given back. For a window of
  another program you do not know when that is.
- Not tested: windows of a program that runs as administrator.

## Take along

Find out what the system looks at before you change what the person sees. A shortcut with its own name and icon did not help,
because neither is what Windows compares.

In Twinstance: [WindowIdentity.cs](../src/Twinstance/Core/WindowIdentity.cs), [Shortcuts.cs](../src/Twinstance/Core/Shortcuts.cs).
