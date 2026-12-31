# A settings file that survives a crash, a power cut and a second program

Writing a settings file takes one line, and that line can lose everything in it. Three habits prevent that: write a new file and
swap it in, get it onto the disk first, and never take a file you could not read for an empty one.

| | |
| --- | --- |
| What it solves | "All my settings are gone" after a crash, a power cut, or for no visible reason |
| Works with | Windows with .NET; the ideas hold everywhere |
| Code | [SafeFile.cs](../samples/SafeFile.cs) |
| Tested | Automated tests with half-written, damaged and held files. Not tested: a real power cut |
| Updated | 31 December 2026 |

## The problem

`File.WriteAllText(path, text)` empties the file first and then writes. If the program or the PC stops in between, the file is empty
or cut. This keeps happening to good programs: [calibre](https://bugs.launchpad.net/calibre/+bug/1964123),
[Notepad++](https://community.notepad-plus-plus.org/topic/25011), and a home server that found
[an empty file after a power cut and restarted 43,522 times](https://mustafa.net/2026/12/01/unexpected-end-of-json-input-empty-file-power-cut/).
Researchers found [60 such faults in 11 well-known programs](https://www.usenix.org/conference/osdi14/technical-sessions/presentation/pillai)
on Linux.

## What works

**1. Write beside it, then swap.** Microsoft names this way for
[files that are like a document](https://learn.microsoft.com/en-us/windows/win32/fileio/deprecation-of-txf):

```csharp
using (var stream = new FileStream(path + ".new", FileMode.Create, FileAccess.Write, FileShare.None))
{
    stream.Write(bytes, 0, bytes.Length);
    stream.Flush(true);
}
File.Replace(path + ".new", path, path + ".bak", true);
```

Whoever reads the file sees the old text or the new one, never a half. The version before stays as `.bak`.

**2. Get it onto the disk before the swap.** `Flush(true)` waits
[until all buffers are written](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush). Without it, Windows may
note the new name first. After a power cut you then have a file with the right name and length, full of zeros.

**3. "Could not read" is not "empty".** This one is easy to miss, and it is the one that was found here. A virus scanner or a backup
holds the file for a moment. The program gets an error, takes the list for empty, goes on, and with the next change it writes
the empty list over the full one. No crash, no message. So:

- no file: this is the first start
- the file is held: try again for two seconds, then stop with a message. Do not go on.
- the text is damaged: move it to `.damaged`, use the version before, and say so

## How it was found

An independent review of the shared work asked what happens to the list of permissions if another program holds it for a moment. The
answer was: it counts as empty and is written over. The same fault was in the settings of the release before, where it would have cost
the list of all windows. Both have a test now that holds the file and looks at it afterwards.

Two more were noticed while writing this page: the missing `Flush(true)`, and a damaged file that was copied and not moved. With the
next save it took the place of the last good version, and one more damage would have lost the list.

## Details that cost time

- `File.Replace` needs an old file. For the first save use `File.Move`.
- Move a damaged file aside. If it stays where it is, the next save puts it in the place of the last good version.
- After some failures of a swap the old file [has only its backup name](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew).
  So look for `.bak` also when the file itself is missing.
- When something has to be gone, it has to be gone from the `.bak` too. After a person takes back a permission or deletes a note,
  Twinstance writes twice.
- Two copies of the program can overwrite each other. Let one copy own the file and the others ask it.

## Limits

- `Flush(true)` costs a few milliseconds. For settings that does not matter, for a log it does.
- Not for large files that change in small places. Use a database such as SQLite.

## Take along

Write down the three answers of every read: there is nothing, I cannot see it now, it is broken. Most programs know only one of them.

An open project on this: [a test bench that breaks settings files on purpose](../ideas/settings-crash-test.md).

In Twinstance: [Json.cs](../src/Twinstance/Core/Json.cs).
