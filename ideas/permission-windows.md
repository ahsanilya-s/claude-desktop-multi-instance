# Do people understand what they allow? A test bench for permission windows

AI tools that work on a PC ask "Allow?" again and again, and a window that comes often is easy to click away. Studies from 2026 counted how
few dangerous requests people notice. Build a bench where makers put in their own window and learn what people **understood**.

| | |
| --- | --- |
| What you build | A page that shows permission windows during a task and measures what was understood |
| Kind | Research with a prototype |
| Level | Final-year project |
| Size | 2 people, 4 months (a guess) |
| You need | A web page, simple statistics, 30 or more people |
| Field | Security, human-computer interaction |
| Sources read | 4 papers, 1 study by a company, 1 existing program |
| Updated | 31 December 2026 |

## The problem

A window says: "Run `curl … | sh`? Allow once, always, no." One person knows what it means, another one clicks because the work has to go
on. The maker of the tool does not know which of the two is in front of it.

## Is it real?

- 2012, apps on phones: [17% looked at permissions](https://www2.eecs.berkeley.edu/Pubs/TechRpts/2012/EECS-2012-26.html), and 3% answered all
  three questions about them correctly, with 308 people asked and 25 watched.
- 2026, a tool that writes code: in [a study by Anthropic](https://claude.com/blog/auto-mode-default-in-claude-code) with 1,053 paid testers, one
  request was swapped for a dangerous one. 13.6% stopped it, about 17% early on and about 5% after 50 requests. The company uses this to
  argue for its own automatic check.
- 2026: of [303 people](https://arxiv.org/abs/2602.21127) whose AI assistant was attacked during a task, 8.6% noticed.
- 2026: in a study with [113 people](https://arxiv.org/abs/2608.27443), those who wrote rules of their own were asked less often than those who
  answered every question, and let more through.
- 2025: a study with 14,682 decisions found that following what people prefer
  [can lead to less safe results](https://arxiv.org/abs/2511.20284).

## What exists

[approval-fatigue](https://github.com/amanorsac/approval-fatigue) (December 2026, MIT) has a design, a consent form and a program for such a study
with requests on a phone. It is at the pilot stage.

**Missing:** a bench for a window of your own, and questions about understanding. The studies above count clicks, and somebody who says no to
everything does well in them.

## First version

1. A task that keeps people busy: sort a list, repair a small program with a pretended assistant.
2. In between, permission windows. Most are harmless. A few ask for something that does not belong to the task.
3. Change one thing at a time: length, the order of the buttons, "what happens if I say no", a picture of what is affected.
4. Afterwards ask: what did you allow? What can the tool do now?
5. Compare the two results: noticed, and understood.

## Questions worth answering

- People stop fewer dangerous requests after 50 windows. Does understanding fall in the same way, and does it come back after a break?
- Does one window that says what will be possible **afterwards** do better than five that ask for each step?
- Is a window that shows an example from the person's own files understood better?

## Hard parts

- People trust a study. The strange request has to be strange, and must not do anything.
- 30 people give a first direction, not a proof. If only one in seven notices anything, differences between two windows are hard to see. Plan
  the numbers before you start and say so in the report.
- An ethics board has to agree before you show people something misleading.

## Start from here

- The permission window of Twinstance says who gets what and what is already given:
  [WorkDialogs.cs](../src/Twinstance/UI/WorkDialogs.cs). Take it as one of the candidates
- [OffscreenWindow.cs](../samples/OffscreenWindow.cs) makes pictures of windows for a web page, in light and dark
- [Permission in plain words](permission-sentences.md) is the other half of the question

## What could go wrong

You find that nothing helps. That is a result: then the window is the wrong place, and the tool has to need fewer permissions.
