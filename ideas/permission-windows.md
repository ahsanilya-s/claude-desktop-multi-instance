# Do people understand what they allow? A test bench for permission windows

AI tools that work on a PC ask "Allow?" again and again, and a window that comes often is easy to click away. Build a page that shows such
windows in the middle of a task, changes one thing at a time and measures what people understood, so that makers can choose with numbers.

| | |
| --- | --- |
| What you build | A page that shows permission windows during a task and measures what was understood |
| Kind | Research with a prototype |
| Level | Final-year project |
| Size | 2 people, 4 months (a guess) |
| You need | A web page, simple statistics, 30 or more people |
| Field | Security, human-computer interaction |
| Sources read | 4 papers |
| Updated | 31 December 2026 |

## The problem

A window says: "Run `curl … | sh`? Allow once, always, no." One person knows what it means, another one clicks because the work has to go
on. The maker of the tool does not know which of the two is in front of it.

## Is it real?

- 2012: [17% looked at permissions](https://www2.eecs.berkeley.edu/Pubs/TechRpts/2012/EECS-2012-26.html), 3% understood all of them, with 308
  people asked and 25 watched.
- 2026: a study with 14,682 decisions found that following what people prefer
  [can lead to less safe results](https://arxiv.org/abs/2511.20284).

Between the two, phones learned to ask at the moment of use. For AI tools that ask many times during one task, little was found.

## What exists

Studies of single products, mostly phones and browsers. No open test bench was found where you put in your own window and get an answer.

## First version

1. A task that keeps people busy: sort a list, repair a small program with a pretended assistant.
2. In between, permission windows. Most are harmless. A few ask for something that does not belong to the task.
3. Change one thing at a time: length, the order of the buttons, "what happens if I say no", a picture of what is affected.
4. Afterwards ask: what did you allow? What can the tool do now?
5. Measure understanding, not only clicks: a quick "no" to everything is not understanding either.

## Questions worth answering

- After how many windows does understanding fall, and does it come back after a break?
- Does one window that says what will be possible **afterwards** do better than five that ask for each step?
- Is a window that shows an example from the person's own files understood better?

## Hard parts

- People trust a study. The strange request has to be strange, and must not do anything.
- 30 people give a first direction, not a proof. Plan the numbers before you start and say so in the report.
- An ethics board has to agree before you show people something misleading.

## Start from here

- The permission window of Twinstance says who gets what and what is already given:
  [WorkDialogs.cs](../src/Twinstance/UI/WorkDialogs.cs). Take it as one of the candidates
- [OffscreenWindow.cs](../samples/OffscreenWindow.cs) makes pictures of windows for a web page, in light and dark
- [Permission in plain words](permission-sentences.md) is the other half of the question

## What could go wrong

You find that nothing helps. That is a result: then the window is the wrong place, and the tool has to need fewer permissions.
