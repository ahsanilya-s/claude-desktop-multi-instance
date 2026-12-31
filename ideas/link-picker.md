# The right window for a link, for every app

Links such as `slack:`, `vscode:` and `claude:` go to one program, even if you have two accounts, two profiles or two projects open. For web
links there are pickers. For the links of apps no such tool was found. Build the general one.

| | |
| --- | --- |
| What you build | A small program that sends each link to the right one of several windows or accounts |
| Kind | Tool for people |
| Level | Final-year project, own product |
| Size | 1 or 2 people, 3 months (a guess) |
| You need | C#, C++ or Rust, Windows |
| Field | Windows, desktop |
| Sources read | 3 reports, a search for tools |
| Updated | 31 December 2026 |

## The problem

You have a work profile and a private one of the same app. You click "Open in the app" in the browser. The link ends in the wrong one, with
the wrong account, and you copy things by hand.

## Is it real?

- [#30793](https://github.com/anthropics/claude-code/issues/30793) (March 2026): a link opens in the first VS Code window instead of the
  one where the work is.
- [microsoft/vscode #108257](https://github.com/microsoft/vscode/issues/108257): the same wish for the editor itself.
- Signing in to a second Claude Desktop [ended in the first one](../notes/links-to-the-right-window.md). It was the most annoying fault of
  the program in this repository.

## What exists

Pickers for web links, for example [Byway](https://github.com/6078HITHEDAY/Byway). They ask which browser. No tool was found that does this
for the link types of apps.

## First version

1. The person chooses link types the tool should take. It becomes the default for these in Windows Settings; the person does that, not the
   tool.
2. For each type a list of targets: a program and its arguments, for example the same app with another data folder.
3. Rules that a person can read: "from the browser profile Work → Slack Work", "contains `/team-a/` → window A".
4. No rule fits: a small window at the mouse with the targets, a key for each. "Remember for links like this."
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

## Start from here

- [LinkRouter.cs](../src/Twinstance/Core/LinkRouter.cs) registers as a candidate, checks a link and decides. It is about 150 lines
- [ProcessMonitor.cs](../src/Twinstance/Core/ProcessMonitor.cs) finds out which copy of an app has which data folder

## What could go wrong

Only few people have two of something. Find them before you build: ask in the forum of one app that has profiles.
