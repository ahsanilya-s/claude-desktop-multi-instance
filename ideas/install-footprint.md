# What does this installer leave behind? A public list for each release

You install a program, try it and remove it. Services, tasks, keys and folders can stay behind, and no public list was found that
says which programs clean up. Install and remove popular programs on a fresh Windows, compare, and publish what each version leaves.

| | |
| --- | --- |
| What you build | A public list of what popular programs leave on a PC after removal |
| Kind | Data, developer tool |
| Level | Final-year project |
| Size | 1 person, 2 to 3 months (a guess) |
| You need | PowerShell or C#, a virtual machine or GitHub Actions |
| Field | Windows, software quality |
| Sources read | 2 existing tools |
| Updated | 31 December 2026 |

## The problem

A program that does not install brings complaints on the first day. One that does not go away completely brings none, so its maker may never
know. After five years and 80 programs a PC is full of things nobody can name.

## Is it real?

No numbers were found, only stories. That is the reason to do it, and also the risk. Before you build anything, take three programs you
know, install and remove each in a virtual machine, and compare. If nothing is left, this is not your project.

## What exists

[Attack Surface Analyzer](https://github.com/microsoft/AttackSurfaceAnalyzer) by Microsoft compares a PC before and after an installation. The
engine is there. Missing is the public list over many programs and versions, and one number people understand. Uninstall tools for private
use guess what belongs to a program; here it is measured.

## First version

1. A list of 20 programs from the winget catalogue. Each is installed and removed without questions, on a fresh machine.
2. Four pictures of the PC: before, after the installation, after the first start, after removal.
3. Compare files, registry, services, scheduled tasks, firewall rules, programs that start with Windows.
4. Take out the noise: what changes on a PC where nothing is installed. Run that ten times first.
5. A page for each program: added, left behind, version, date. And how to repeat it.

## Questions worth answering

- How many of 100 popular programs leave something that runs: a service, a task, an entry at start?
- Which kind of installer cleans up best?
- Does it get better or worse from version to version?

## Hard parts

- Windows itself changes all the time. Most of the work is in the noise.
- Some things stay on purpose: your documents, a shared library. Give the maker a place to explain.
- Be fair. Publish the method, let makers check it, correct mistakes with a date. Read the licence of each program before you automate it.

## Start from here

- [Setup.cs](../src/Twinstance/Core/Setup.cs) installs and removes itself in about 100 lines. Use it as the first test, since you can see
  everything it does. [The note](../notes/one-file-installer.md)
- [ci.yml](../.github/workflows/ci.yml) runs on a fresh Windows for each change

## What could go wrong

It becomes a list of shame. Write to the makers first, and let "repaired in version 3.2" be the best line on the page.
