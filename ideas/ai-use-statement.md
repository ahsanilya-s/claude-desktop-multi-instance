# A statement on AI use, made from your own logs

Universities such as Warwick and Limerick ask students to say how they used AI tools. A statement from memory leaves things out. A small
program could make a first draft from the logs that these tools already keep on the PC, with the dates, the prompts and the files, for the
student to correct.

| | |
| --- | --- |
| What you build | A first draft of the statement, made from the logs on the PC, for the student to correct |
| Kind | Tool for people |
| Level | Final-year project |
| Size | 1 or 2 people, about 3 months (a guess) |
| You need | Any language that reads JSON and text files |
| Field | Education, AI tools |
| Sources read | 3 universities, 4 existing tools |
| Updated | 31 December 2026 |

## The problem

A student works for six months with one or several AI tools. At the end a form asks: which tool, which version, what for, which prompts?
After six months few people remember.

## Is it real?

- Warwick, revised on 29 November 2026: "Every submission carries a declaration." It also tells students to
  [keep records of their use](https://warwick.ac.uk/fac/cross_fac/education-academy/teaching-practice/assessment/declarations/).
- A Cambridge school's form asks for the tool with name and version, and for
  [the prompts](https://www.cshss.cam.ac.uk/education/generative-artificial-intelligence-ai-and-scholarship/template-declaration-use-generative).
- Limerick's form has a line that says the student
  [has kept records](https://www.ul.ie/provost/functions-processes/academic-integrity-unit/toolkit/self-declaration-template).

Not checked: how many universities ask for this, and how teachers use the statements. Ask three teachers and three students first.

## What exists

Tools that mark which lines of code came from an AI, such as [git-ai](https://github.com/git-ai-project/git-ai). They answer "which
line", for a team. No tool was found that answers the form of a university: what was asked, for which part of the work, and what the
student did with the answer.

## First version

1. Read the logs of **one** tool. Claude Code, for example, keeps one text file for each conversation under `~/.claude/projects`.
2. Let the student choose which folders and dates belong to the project. Nothing else is opened.
3. Make a table: date, tool and version, what was asked in one line, files that changed.
4. The student marks each line: idea, code, text, explanation, not used.
5. Write the statement in the words of one real form, with the table as an appendix.

Everything stays on the PC. That is a feature people will ask about first.

## Questions worth answering

- How far is a statement from memory from one made from logs? Let ten people write both for the same week, and count what is missing.
- Can rules find out "what for" from the first sentence of a request? Compare with what the student says.
- Do students want to hand in such a table? What do they take out, and why?

## Hard parts

- The logs are not documented and change. See [a watcher for that](format-watcher.md).
- Chats in a browser are not on the PC. The program has to say what it could not see.
- Private things are in the same logs. Show them to the student only, and let them take out every line.
- **It must not become a tool to spy on students.** It works for the one who signs, on their PC, on their word.

## Start from here

- [JsonLines.cs](../src/Twinstance/Core/Work/JsonLines.cs) reads such logs at any size, [StoryReader.cs](../src/Twinstance/Core/Work/StoryReader.cs)
  tells what the person said from what the tool added. [Both explained](../notes/very-long-json-lines.md)
- [Slips.cs](../src/Twinstance/Core/Work/Slips.cs) and the key filter in [Words.cs](../src/Twinstance/Core/Work/Words.cs) for texts that
  should not leave the PC

## What could go wrong

The rules of universities change every year. Keep the forms outside the program, as text files that a teacher can write.
