# `try` for Windows: see what a command would change before it does

On Linux, `try` runs a command, shows every file it would change and asks whether to keep that. For Windows there is a first tool that does
it for one folder. Still missing is the warning that matters most: this command also wrote somewhere else.

| | |
| --- | --- |
| What you build | A command that runs another one in a copy, shows what it would change, and warns about changes elsewhere |
| Kind | Developer tool, systems |
| Level | Master's thesis, final-year project |
| Size | 4 to 6 months (a guess). The hardest one here |
| You need | C#, C++, Rust or Go, and interest in how Windows opens files |
| Field | Operating systems, security |
| Sources read | 6 existing tools, 3 documents |
| Updated | 31 December 2026 |

## The problem

"This script cleans the build." It also deletes your notes. You find out afterwards. An assistant that works for you runs one command after
the other, and few people read them all.

## Is it real?

- [try](https://github.com/binpash/try) has more than 5,500 stars. It works on Linux only.
- Claude Code can take its own changes to files back, but a file that
  [only a command has changed](https://code.claude.com/docs/en/checkpointing) stays as it is.

## What exists

- [FolderSandbox](https://github.com/artemkill0/FolderSandbox) (December 2026, GPL-3.0) runs a command in a copy of a folder, shows what is
  new, changed and deleted, and takes over what you choose. Its description says nothing about changes outside the folder.
- [Holt](https://github.com/0xBitrot/holt) (December 2026) redirects files and registry keys with a driver and can list them afterwards. On a
  PC with Secure Boot, Microsoft has to sign that driver first.
- [Sandboxie](https://github.com/sandboxie-plus/Sandboxie) keeps programs in a box, also with a driver, for people who know what they do.
- [Windows Sandbox](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/) is a whole
  second Windows that forgets everything. You can share a folder with it, and then changes there are real. Windows Home does not have it.
- [Attack Surface Analyzer](https://github.com/microsoft/AttackSurfaceAnalyzer) compares a PC before and after an installation. The change has
  happened by then.

**Missing:** one command, in one folder, without a driver, that says what it could **not** keep in the copy.

## First version

1. Run the command in a copy of the folder. List what is new, changed and deleted, deleted first. FolderSandbox does this: build on it (mind
   its licence), or write a small one to learn how. Work that is not committed yet belongs into the copy too.
2. **Watch the rest.** Put all child processes into one job object, follow the events of file access, and warn: "this one also wrote to
   `C:\Users\you\.ssh`".
3. Keep, throw away, or keep only some.
4. **Say what it cannot see:** what went to a server, and in the first version the registry.
5. Run it over many real commands and publish the table.

## Questions worth answering

- Of 200 commands from real build and clean-up scripts, how many change something outside their folder? This number says whether a copy of
  the folder is enough.
- How long does the copy take for projects of 100 MB, 1 GB and 10 GB? ReFS can
  [share blocks between copies](https://learn.microsoft.com/en-us/windows-server/storage/refs/block-cloning); try with and without.
- Do people decide differently when they see the list first? Let them judge ten commands with and without it.

## Hard parts

- A command that asks a server cannot be undone. Say so before it runs.
- Programs that know their full path go round the copy. They are the reason for the watch.
- Calling something "safe" makes people careless. Choose the words with care: this shows changes, it does not keep out an attacker.

## Start from here

- [OutsidePackage.cs](../samples/OutsidePackage.cs) and [the note](../notes/packaged-app-files.md): Windows itself redirects files for
  packaged apps. Learn from how it does that
- [Lines.Read](../src/Twinstance/Core/Work/JsonLines.cs) if you want to try your tool with the commands an assistant really ran

## What could go wrong

You spend five months on redirecting every file. A copy and a good warning are dull, and they help much sooner.
