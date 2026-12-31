# From one wrong sign-in window to a product: what happened, step by step

A script opened a second Claude Desktop window for a second account. It had 30 passing tests and three faults that every user would
meet. This page tells how it became an installed program, what was tried first, what went wrong, and what a student can take from it.

| | |
| --- | --- |
| What it solves | How to get from an annoyance to a finished small product, with real dates and numbers |
| Works with | Any project of one person |
| Code | [The whole repository](../README.md), [decisions](../docs/dev/ARCHITECTURE.md), [log](../docs/dev/DEVLOG.md) |
| Tested | Everything here can be looked up in the commits, the log and the test results |
| Updated | 31 December 2026 |

## The annoyance

Claude Desktop knows one account at a time. With one for work and one for yourself you sign out and in all day. A PowerShell script
started the app a second time, with its own data folder. Version 0.1 was published on 7 November 2026.

## What was really wrong

Then it was used every day. Three things went wrong, and no test had looked at any of them:

| What people saw | Why |
| --- | --- |
| The second window sat under the first one's taskbar button | [Windows looks at an ID, not at the shortcut](taskbar-button.md) |
| Signing in to the second Claude signed in the first | [One program gets all links of a type](links-to-the-right-window.md) |
| "Signed in: No", always | [The files were in another folder than shown](packaged-app-files.md) |

30 of 30 tests passed. They tested the script, not what a person goes through with it.

## Order of work

1. **Watch it run,** and write down every difference between what you expect and what you see.
2. **Read the rules.** What does the app's maker allow? Here: nothing that reads sign-ins, calls hidden addresses or gets round a limit.
   That ruled out several features before anybody had built them.
3. **Try the riskiest part alone.** Can a window of another program get its own taskbar button at all? A test with a throwaway copy
   answered it. If not, there would have been no product.
4. **Then choose the technique.** A hidden script cannot stay in the notification area, answer links and label windows. So it became a
   program in C#, below 1 MB, because .NET Framework is already on every PC.
5. **Look at pictures of every window** before anybody else does.
6. **Let others attack it.** Four reviews with different questions found more than 20 faults that 42 passing tests had missed.
7. **Release, use it yourself, write down what happens.**

Version 1.0.0 came out on 29 December 2026.

## The second feature was harder than the first

"Go on in one account with the work of another" sounds like copying text. It was a question of permission: who may read what, who says
so, and what if the sentence is unclear? Three answers that look obvious are wrong:

- *Permission is between two windows.* But people sign out and in again, so it belongs to the account.
- *Look for known words in the sentence.* This was built, and "with everyone except Claude 2" meant everyone. Now
  [every word has to be understood](sentences-that-give-permission.md).
- *Let a model write the summary.* But an account at its limit cannot ask one. So
  [rules choose the text](brief-without-a-model.md).

Three independent reviews found 12 faults each. Random cases found more. About 50 faults were then put in on purpose: 13 of them were
noticed by no test. Version 1.1.0 came out on 31 December.

## About the help of an AI assistant

Much of the code, the tests and these pages was written together with Claude Code; the commits say so. What that changed:

- Writing became fast, so **deciding and checking became the work.**
- The same assistant that wrote a part is a poor judge of it. A fresh one that gets only the code and the task "prove a fault" is a good
  one.
- It writes confident sentences about things nobody has tried. A page with [checked facts](../docs/dev/FACTS.md) and the rule "not
  tested is written as not tested" keeps that out.

If you use one for a university project, find out what your university wants to know about it, and keep a record from the first day. Two
ideas here are about exactly that: [a statement on AI use from your own logs](../ideas/ai-use-statement.md) and
[a logbook that writes itself](../ideas/project-logbook.md).

## What is not known

Few people use it yet. Whether two signed-in accounts work together from start to finish has not been tried by hand. Windows 10 is
untested. A case study that leaves this out would be an advertisement.

## Take along

- A good project starts with something that annoys you every day, not with a list of technologies.
- The distance between "it works" and "people can use it" is most of the work. It is also what you can show later.
- Write down decisions with their reasons on the day you make them. This page could be written because that log exists.

Looking for something to build? [Project ideas that came out of this work](../ideas/README.md).
