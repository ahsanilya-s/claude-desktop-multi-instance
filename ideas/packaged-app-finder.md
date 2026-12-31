# "Where did this app put my files?" for packaged Windows apps

Apps from the Store write their settings and data to a private folder with a name such as `Claude_pzs8sxrjxfjjc`. People look in AppData,
find nothing and lose data when they uninstall. A small tool could show the real place of everything one app has written.

| | |
| --- | --- |
| What you build | A window that shows where a Store app keeps its files, and saves a copy of them |
| Kind | Tool for people |
| Level | Own product, final-year project |
| Size | 1 person, 4 to 8 weeks (a guess) |
| You need | C#, C++ or Rust, Windows |
| Field | Windows, storage |
| Sources read | 2 pages of Microsoft, 1 report, 2 existing tools |
| Updated | 31 December 2026 |

## The problem

A guide says "delete the folder `%APPDATA%\App`". It is empty. Another one says "copy your settings before you uninstall". You copy an empty
folder. Windows has sent the files somewhere else, and only the app sees them where it wrote them.

## Is it real?

- Microsoft describes it: new files below AppData go to
  [a private place for this user and this package](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes),
  and they are removed with the app.
- People stumble over it: [#47977](https://github.com/anthropics/claude-code/issues/47977) (April 2026) is a report about a setting that is
  read from another place than the documents say.
- The first version of the program in this repository [had this very fault](../notes/packaged-app-files.md).

## What exists

[MSIX Hero](https://github.com/marcinotorowski/MSIX-Hero) shows packages and what is in them, for people who build packages.
[winapp](https://github.com/microsoft/winappCli) is for developers. Neither answers the simple question of a person with one app and lost
files.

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
