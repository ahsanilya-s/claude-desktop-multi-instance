# The right window for a link, for every app

Links such as `slack:`, `vscode:` and `claude:` go to one program, even if you have two accounts, two profiles or two projects open. Some
tools pick a browser, and one sends a link type to another app. None was found that picks between two windows of the **same** app.

| | |
| --- | --- |
| What you build | A small program that sends each link to the right one of several windows or accounts |
| Kind | Tool for people |
| Level | Final-year project, own product |
| Size | 1 or 2 people, 3 months (a guess) |
| You need | C#, C++ or Rust, Windows |
| Field | Windows, desktop |
| Sources read | 4 reports, 2 existing tools |
| Updated | 31 December 2026 |

## The problem

You have a work profile and a private one of the same app. You click "Open in the app" in the browser. The link ends in the wrong one, with
the wrong account, and you copy things by hand.

## Is it real?

- Cursor, an editor: after an update, links to files in WSL [opened a new window](https://forum.cursor.com/t/158160) instead of the one with
  the project (April 2026, reported as solved in August). The same came up for [links over SSH](https://forum.cursor.com/t/166093) in July.
- VS Code [had this in 2020](https://github.com/microsoft/vscode/issues/108257); it was closed in 2021.
- Signing in to a second Claude Desktop [ended in the first one](../notes/links-to-the-right-window.md). It was the most annoying fault of
  the program in this repository.

## What exists

- Pickers for web links, for example [Byway](https://github.com/6078HITHEDAY/Byway). They ask which **browser**.
- [win-link-router](https://github.com/karmaniverous/win-link-router) (since 2025, BSD licence) takes any link type and sends it to another app
  or web address, by rules and with a second choice. Its description says nothing about two windows or accounts of one app.

**Missing:** the choice between two copies of the same app, by a rule or a short question.

## First version

1. One link type and two targets, for example the same app with two data folders. The person makes the tool the default in Windows Settings,
   not the tool itself.
2. Rules that a person can read: "contains `/team-a/` → window A", "otherwise the window used last".
3. No rule fits: a small window at the mouse with the targets, a key for each. "Remember for links like this."
4. More link types. Look at win-link-router now: perhaps this is a change to it and not a new program.
5. Take the tool away and everything is as before.

## Questions worth answering

- How often do people have more than one target at all? Count the link types on ten PCs; the registry has them.
- Which signs decide in practice: the program the link comes from, the address, the window used last? How often is each one wrong?
- Is one question at the first link better than a settings page?

## Hard parts

- A link comes from a stranger. It ends on a command line, so
  [check it as you would check a form on the web](../notes/links-to-the-right-window.md).
- Links can hold sign-in codes. Do not store them, not even for a "last links" list.
- Some apps hand the link to their first window by themselves. Then the right start is not enough, and every app is a case of its own.
- Not checked: whether you can see from which browser **profile** a link came. Find out in the first week, before you promise it.

## Start from here

- [LinkRouter.cs](../src/Twinstance/Core/LinkRouter.cs) registers as a candidate, checks a link and decides. It is about 150 lines
- [ProcessMonitor.cs](../src/Twinstance/Core/ProcessMonitor.cs) finds out which copy of an app has which data folder

## What could go wrong

Only few people have two of something. Find them before you build: ask in the forum of one app that has profiles.
