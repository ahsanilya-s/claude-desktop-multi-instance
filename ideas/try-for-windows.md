# `try` for Windows: see what a command would change before it does

On Linux, `try` runs a command, shows every file it would change and asks whether to keep that. For Windows no such tool was found. With AI
tools that run commands for people, "show me first" is worth more than before.

| | |
| --- | --- |
| What you build | A command that runs another one, shows what it would change, and asks |
| Kind | Developer tool, systems |
| Level | Master's thesis, final-year project |
| Size | 4 to 6 months (a guess). The hardest one here |
| You need | C, C++, Rust or Go, and interest in how Windows opens files |
| Field | Operating systems, security |
| Sources read | 4 existing tools, 2 documents |
| Updated | 31 December 2026 |

## The problem

"This script cleans the build." It also deletes your notes. You find out afterwards. An assistant that works for you runs one command after
the other, and few people read them all.

## Is it real?

- [try](https://github.com/binpash/try) has more than 5,500 stars. It works on Linux only.
- Claude Code can take its own changes to files back, but a file that
  [only a command has changed](https://code.claude.com/docs/en/checkpointing) stays as it is.

## What exists

- [Sandboxie](https://github.com/sandboxie-plus/Sandboxie) keeps programs in a box, with a driver, for people who know what they do.
- [Windows Sandbox](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/) is a whole
  second Windows that forgets everything. Your project is not in it, and Windows Home does not have it.
- [Attack Surface Analyzer](https://github.com/microsoft/AttackSurfaceAnalyzer) compares a PC before and after an installation. The change has
  happened by then.

Between "everything is separate" and "look afterwards" there is room for one command in one folder.

## First version

Do not begin with a driver. Begin with a promise that you can keep:

1. `try <command>` in a project folder. Make a quick copy of the folder; on ReFS and Dev Drive blocks can be shared, elsewhere copy what Git
   does not know and let Git do the rest.
2. Run the command in the copy.
3. Show the difference: new, changed, deleted, with sizes. Deleted first.
4. Keep, throw away, or keep only some.
5. **Say what it cannot see:** files outside the folder, the registry, the network.

The next step watches the rest: a job object for all child processes, and events of file access to warn "this one wrote to
`C:\Users\you\.ssh`".

## Questions worth answering

- Of 200 commands from real build and clean-up scripts, how many change something outside their folder?
- How long does the copy take for projects of 100 MB, 1 GB and 10 GB, with shared blocks and without?
- Do people decide differently when they see the list first? Let them judge ten commands with and without it.

## Hard parts

- A command that asks a server cannot be undone. Say so before it runs.
- Programs that know their full path go round the copy.
- Calling something "safe" makes people careless. Choose the words with care: this shows changes, it does not keep out an attacker.

## Start from here

- [OutsidePackage.cs](../samples/OutsidePackage.cs) and [the note](../notes/packaged-app-files.md): Windows itself redirects files for
  packaged apps. Learn from how it does that
- [Lines.Read](../src/Twinstance/Core/Work/JsonLines.cs) if you want to try your tool with the commands an assistant really ran

## What could go wrong

You spend five months on redirecting every file. The version with a copy of the folder is dull, and helps in the second week.
