# A project logbook that writes its own first draft

Some universities want a weekly log of a final-year project, and it is easy to write it only at the end. The commits, the opened files and the
notes of the week already say what happened; a program can put them in order and ask the two questions it cannot answer.

| | |
| --- | --- |
| What you build | A weekly page from commits and files, with the two questions only you can answer |
| Kind | Tool for people |
| Level | Final-year project |
| Size | 1 person, 2 to 3 months (a guess) |
| You need | Git and any language |
| Field | Education, developer tools |
| Sources read | 1 university guide, 2 existing tools |
| Updated | 31 December 2026 |

## The problem

A log is meant to show how the work went: what was tried, what failed, what was decided and why. Written at the end from memory, it
shows only what is left.

## Is it real?

Sussex asks for [a weekly record of the work](https://www.sussex.ac.uk/ei/internal/forstudents/informatics/undergraduate/finalyearprojects/informationforstudents)
in its final-year projects, as an appendix to the report, with a meeting with the supervisor at least every two weeks. Your own
university has its own rule: read it first, the format differs.

Not checked: how many universities ask for it, and whether anybody reads it. Ask your supervisor what they look for in one.

## What exists

- [weekly-report](https://github.com/Apurba94/weekly-report) (October 2026, MIT) writes a weekly page from the commits and notes of several
  repositories, with room for plans and for what is in the way.
- [GitTrace](https://github.com/ekyaaa/git_trace) (2026, MIT) makes the logbook of an internship from commits, with a calendar and files for Word
  and Excel. A model writes the text.

**Missing:** what did **not** work, what was decided, and why.

## First version

1. Take a week. Collect commits, changed files and notes; weekly-report does this already.
2. Group them by part of the project, and leave out what is only layout or generated.
3. Find what was given up: a branch without a merge, a file that came and went, a commit that was taken back.
4. Ask two questions: "Why did you drop this?" and "What will you do next week?"
5. Write one page: done, tried and dropped, decided, next. The student changes it before it is saved.

## Questions worth answering

- Which failed attempts can be found in a repository, and which leave no trace? Take five finished projects whose authors you can ask.
- Does a page with two questions every week lead to more recorded decisions than an empty page? Compare two groups over a month.
- How much of the draft do people change? The part they rewrite is the part the tool does not understand.

## Hard parts

- Commit messages such as "fix" say nothing. The changed files say more.
- A log that looks perfect and that nobody thought about is worth nothing. The questions matter more than the text.
- Some universities want it handwritten or signed each week.

## Start from here

- [DEVLOG.md](../docs/dev/DEVLOG.md) is a log of this project, with what went wrong in it
- [Brief.State.cs](../src/Twinstance/Core/Work/Brief.State.cs) tells finished from cut-off work, [with the rules explained](../notes/brief-without-a-model.md)
- [A statement on AI use](ai-use-statement.md) needs the same weekly data. Both together make one good project

## What could go wrong

It becomes a tool that produces text to please somebody. Measure it by the decisions people can still explain after three months.
