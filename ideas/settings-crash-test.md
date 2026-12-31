# A crash test for settings files

Cars are driven into walls before they are sold. Programs keep your settings in a file, and what happens if the power goes while it is
written? Build a bench that breaks the file on purpose, at every point, and says which programs lose data.

| | |
| --- | --- |
| What you build | A bench that breaks settings files at every point, and a table of who loses data |
| Kind | Developer tool, measurement |
| Level | Final-year project |
| Size | 1 or 2 people, 3 to 4 months (a guess) |
| You need | C#, C++, Rust or Python, Windows |
| Field | Software quality, file systems |
| Sources read | 1 study, 3 reports |
| Updated | 31 December 2026 |

## The problem

A settings file is written with one line of code. In between, there is a moment in which the old text is gone and the new one is not there. It
is short, but with enough users somebody meets it.

## Is it real?

- [calibre](https://bugs.launchpad.net/calibre/+bug/1964123) lost its settings when the power went (2022, repaired the next day).
- [Notepad++](https://community.notepad-plus-plus.org/topic/25011) lost settings and shortcuts in the same way (2023).
- A [home server](https://mustafa.net/2026/12/01/unexpected-end-of-json-input-empty-file-power-cut/) found an empty file and restarted 43,522
  times (2026).
- Researchers tested [11 well-known programs](https://www.usenix.org/conference/osdi14/technical-sessions/presentation/pillai) on Linux in
  2014 and found 60 such faults.

## What exists

The researchers' tools, ALICE and BOB, are for Linux and for people who know file systems. No tool was found for Windows desktop programs that a
maintainer can run in an hour.

## First version

1. Watch a program save its settings, and write down the steps: open, empty, write, rename. Process Monitor shows them; the first version may
   use its export.
2. Make every state in which a crash could leave the folder: after each step, with half of the text, with the right length but zeros.
3. For each state: start the program and look. Does it start? Are the settings there, or the ones before, or none? Does it say anything?
4. Two more states that are not crashes: the file is **held** by another program for three seconds, and it is **read-only**.
5. A table for each program: state, what happened, how bad.

## Questions worth answering

- Of 20 well-known open-source desktop programs, how many lose settings in at least one state? How many say so?
- Which of the three habits is missing most: write beside and swap, onto the disk first, "cannot read" is not "empty"?
- Do the makers repair it when they get a report with a way to repeat it? Send them, and count.

## Hard parts

- Not every state that you can imagine can happen on NTFS. Read what Windows promises and mark what is only your guess.
- Programs that start with a window need a sign that they are ready.
- Tell the makers first, publish later. A list of names without a report to them helps nobody.

## Start from here

- [SafeFile.cs](../samples/SafeFile.cs) does it right and has checks for half-written, damaged and held files.
  [The reasons](../notes/settings-file.md)
- This repository had two of these faults itself: a held file counted as empty, and the text was not on the disk before the swap. Both are in
  its history, with the repair

## What could go wrong

You only test programs you can start by script. That is fine: say how you chose them.
