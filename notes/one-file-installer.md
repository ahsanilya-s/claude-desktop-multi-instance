# One .exe that installs and removes itself, without administrator rights

A small Windows program can be its own installer: it copies itself into the person's programs folder and adds a Start menu entry
and an entry in Settings. There is one file to download, to check and to trust.

| | |
| --- | --- |
| What it solves | A tool of a few hundred KB that needs a second program, or administrator rights, to be installed |
| Works with | Windows 10 version 1903 and later, .NET Framework 4.8 |
| Code | [Setup.cs](../src/Twinstance/Core/Setup.cs), [Program.cs](../src/Twinstance/Program.cs) |
| Tested | Windows 11 build 26300: install, install over a running copy, "run without installing", uninstall |
| Updated | 31 December 2026 |

## What to choose

| Way | Good | Not so good |
| --- | --- | --- |
| The program installs itself | One file. No build tool, no rights | You write install, update and removal yourself, about 100 lines |
| Inno Setup, NSIS, WiX | Everything is there | A second program without a signature that people have to trust |
| MSIX | Clean removal, updates | A double click installs it only with a certificate that Windows trusts |
| A zip file | Nothing to build | No Start menu entry, no removal, ten copies in ten folders |

The runtime decides the size. .NET Framework 4.8 is part of Windows 10 version 1903 and later, so the program is below 1 MB. With a
runtime of its own it would be 60 MB and more.

## What works

**Install.** Copy the running file to `%LOCALAPPDATA%\Programs\<name>\<name>.exe`, write the shortcut, and add this key:

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\<name>
    DisplayName, DisplayVersion, Publisher, DisplayIcon, InstallLocation, EstimatedSize
    UninstallString       "C:\...\<name>.exe" uninstall
    QuietUninstallString  "C:\...\<name>.exe" uninstall --quiet
    NoModify = 1, NoRepair = 1
```

Now it stands in Settings > Apps like every other program.

**Update.** The new file is opened, asks, tells the running copy to end, and takes its place. The old one may hold its file for a
moment longer, so try again for a few seconds.

**Remove.** A running program cannot delete its own file. Copy it to a new temporary folder and let that copy delete the rest.

## Details that cost time

- **Everything the person switched on has to move along.** Somebody opens the program in Downloads, turns on "start with Windows",
  and installs it later. The switch still points to Downloads.
- **Ask before you install,** and offer to run without it. The answer needs a window, and WPF allows only one `Application` in a
  process: start yourself again after the question. This crashed in the release build and not in the debug build, because debug
  builds did not ask.
- **Test with a folder of your own.** In debug builds one variable moves settings, Start menu and data into a test folder. Only so
  can you try "uninstall" on the PC you work on.
- **Never start the finished file as a check** on the PC where you use the program: it does what it was made for and offers to
  install itself.
- **Unsigned files get a warning.** Windows says "Windows protected your PC". Publish the SHA-256, say what people will see, and
  build the file in public. See [a release that one person can stand behind](release-by-one-person.md).

## Limits

- Installed for one user only. For a whole company use a tool that is made for it.
- Some companies allow no programs from the user's folder.

## Take along

Count what a person has to trust: each file, each question, each right. One less is worth more than a nicer installer.
