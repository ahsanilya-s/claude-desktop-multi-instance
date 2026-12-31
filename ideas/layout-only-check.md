# A check that says "this change is layout only"

Large changes that only move or wrap code hide the one line that matters. A check in the pull request could say: these 40 files are the
same program as before, and here are the three places that are not.

| | |
| --- | --- |
| What you build | A pull request check that says what is only moved or wrapped, and shows the rest |
| Kind | Developer tool |
| Level | Final-year project |
| Size | 1 person, 3 months for one language (a guess) |
| You need | The parser of one language: Roslyn, TypeScript or tree-sitter |
| Field | Code review, compilers |
| Sources read | 1 study, 3 existing tools |
| Updated | 31 December 2026 |

## The problem

An assistant or a formatter changes 3,000 lines. The reviewer sees red and green everywhere, scrolls, and approves. Whether a condition
was turned round in line 2,117 is not found out.

## Is it real?

Kawrykow and Robillard looked at more than 24,000 change sets of seven long-lived open-source systems: up to
[15.5% of a system's method updates](https://2011.icse-conferences.org/content/non-essential-changes-version-histories.html) were only
non-essential differences. That was in 2011, before assistants could rewrite a file in seconds. A count from today is missing.

## What exists

- [Black](https://github.com/psf/black) compares the syntax tree of the files it formats itself. It does not judge other changes.
- [difftastic](https://github.com/Wilfred/difftastic) shows a diff by syntax. It leaves the judgement to you.
- [diffkemp](https://github.com/diffkemp/diffkemp) looks for differences in meaning between two versions of the Linux kernel.

In between there is room for something modest: no proof about behaviour, only "the same program text, differently written".

## First version

1. Take both versions of a file and read them with the language's own parser. Leave out spaces.
2. Take every member (function, method, class) as one item. Match them by name and content, also across files, so that moving is seen as
   moving.
3. Say for each: the same, moved, changed. Texts that were cut into pieces are joined before comparing.
4. Handle comments on their own: the same text at another member is worth a line, since people read them and compilers do not.
5. Write the result into the pull request: "1,208 of 1,211 members are the same. Look at these three."

## Questions worth answering

- In the last 1,000 merged pull requests of a well-known project, how many lines are layout only? How many mix layout with a real change?
- Do reviewers find a hidden change more often if the check has removed the rest? Hide one in ten large changes and measure with
  students.
- Which harmless differences come up most: order of imports, a new pair of brackets, a local name? Each is a decision: safe or not?

## Hard parts

- "The same" needs a definition for each language. In Python the space at the start of a line is part of the program.
- Order matters sometimes: the order of static fields in C# decides when they are set.
- A tool like this must never be wrong to the safe side. One "the same" that is not true, and nobody uses it again.

## Start from here

- [Test-SameProgram.ps1](../samples/Test-SameProgram.ps1) compares two builds byte for byte, [with the reasons](../notes/reformat-without-changing.md)
- The history of this repository is a test case with a known answer: `c808807` is layout only, `7b658d2` moves members and changes none

## What could go wrong

Large languages have large grammars. One language done well is a result; five done halfway are not.
