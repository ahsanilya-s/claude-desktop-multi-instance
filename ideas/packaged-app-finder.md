# "Where did this app put my files?" for packaged Windows apps

Many packaged apps, from the Store or not, keep their settings in a private folder with a name such as `Claude_pzs8sxrjxfjjc`. People look in
AppData, find nothing and lose data when they uninstall. A small tool could show the real place of everything one app has written.

| | |
| --- | --- |
| What you build | A window that shows where a packaged app keeps its files, and saves a copy of them |
| Kind | Tool for people |
| Level | Own product, final-year project |
| Size | 1 person, 4 to 8 weeks (a guess) |
| You need | C#, C++ or Rust, Windows |
| Field | Windows, storage |
| Sources read | 2 pages of Microsoft, 2 reports, 3 existing tools |
| Updated | 31 December 2026 |

## The problem

A guide says "delete the folder `%APPDATA%\App`". It is empty. Another one says "copy your settings before you uninstall". You copy an empty
folder. Windows has sent the files somewhere else, and only the app sees them where it wrote them.

## Is it real?

- Microsoft describes it: new files below AppData go to
  [a private place for this user and this package](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes),
  and they are removed with the app.
- In Claude Desktop, "Edit Config" [opens another file than the one the app reads](https://github.com/anthropics/claude-code/issues/26073), and
  settings are ignored without a word (February 2026, open).
- In Codex, tools were missing because a program that it starts [could not see the private folder](https://github.com/openai/codex/issues/63557)
  (November 2026, open).
- The first version of the program in this repository [had this very fault](../notes/packaged-app-files.md).

## What exists

- [MSIX Hero](https://github.com/marcinotorowski/MSIX-Hero) shows packages and what is in them, for people who build packages. It also names the
  private folder of an app.
- [msix](https://github.com/sanderdewit/msix) is a module for PowerShell that finds and repairs faults of packages, and
  [winapp](https://github.com/microsoft/winappCli) helps developers to make them.

**Missing:** the answer for a person with one app, a path from a guide and lost files.

## First version

1. A list of installed packaged apps with name and icon.
2. For one app: a tree with everything it has written, each folder with both names, "what the app sees" and "where it really is".
3. How large, how old, and **what is lost when you uninstall**.
4. One button: save a copy of it all. Another one: open the real folder.
5. A field for a path from a guide: paste `%APPDATA%\App\config.json`, get the real one.

## Questions worth answering

- Of the 50 most used packaged apps, how many keep things people would miss (documents, chats, saved games) in the private folder?
- Do makers tell people? Read the help pages of the same 50.
- Which exceptions do the packages declare, and do people get what they expect from them?

## Hard parts

- The same file can exist twice, in the real folder and in the private one, with different content. Show both.
- Registry keys are redirected too and are harder to read from outside.
- Do not change anything. A tool that looks and copies can be trusted; one that repairs cannot, at first.

## Start from here

- [OutsidePackage.cs](../samples/OutsidePackage.cs) turns a path into its private place and finds out in which package a program runs
- [Native.cs](../src/Twinstance/Core/Native.cs) lists the packages of a family and their folders without administrator rights
- [One .exe that installs itself](../notes/one-file-installer.md)

## What could go wrong

Microsoft may add this to Windows Settings. Until then you have learned how packages work, and people had their files back.
