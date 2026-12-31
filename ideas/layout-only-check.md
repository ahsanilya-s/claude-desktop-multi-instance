# A check that says "this change is layout only"

Large changes that only move or wrap code hide the one line that matters. Tools can show such changes apart from the others. None was found
that gives a reviewer one sentence to rely on: 1,208 of 1,211 members are the same as before, look at these three.

| | |
| --- | --- |
| What you build | A pull request check that says what is only moved or wrapped, and shows the rest |
| Kind | Developer tool |
| Level | Final-year project |
| Size | 1 person, 3 months for one language (a guess) |
| You need | One language and its parser, for example C# and Roslyn |
| Field | Code review, compilers |
| Sources read | 1 study, 6 existing tools |
| Updated | 31 December 2026 |

## The problem

An assistant or a formatter changes 3,000 lines. The reviewer sees red and green everywhere, scrolls, and approves. Whether a condition
was turned round in line 2,117 is not found out.

## Is it real?

Kawrykow and Robillard looked at more than 24,000 change sets of seven long-lived Java systems. Up to
[15.5% of a system's method updates](https://www.cs.mcgill.ca/~martin/papers/icse2011.pdf) only followed a rename or something similar. They left
layout out of the count, and it was 2011, before assistants could rewrite a file in seconds. A count with layout, from today, was not found.

Here it happened twice in one day: [the layout of all files](../notes/reformat-without-changing.md) changed, and then members moved to new
files.

## What exists

- [RefactoringMiner](https://github.com/tsantalis/RefactoringMiner) comes from research and exists since 2015. It finds what was renamed, moved and
  extracted, also across files, in Java, C#, Python, TypeScript and others, and has an action for pull requests.
- [difftastic](https://github.com/Wilfred/difftastic) shows a diff by syntax. With `--check-only --exit-code` it answers for each file whether its
  syntax has changed.
- [roslyn-diff](https://github.com/randlee/roslyn-diff) (2026, MIT) compares two versions of a C# file, marks what is formatting only, and sees
  what was moved inside the file.
- [SemanticDiff](https://semanticdiff.com) hides changes of layout in pull requests, for more than ten languages. It belongs to a company.
- [Black](https://github.com/psf/black) compares the syntax tree of the files it formats itself.
- [diffkemp](https://github.com/diffkemp/diffkemp) looks for differences in meaning between two versions of the Linux kernel.

**Missing:** a promise. These tools show what they found; a reviewer needs to know that there is **nothing else**. And how often such a
promise would be wrong.

## First version

1. Let two of the tools above judge commits with a known answer, such as the two under "Start from here". What do they miss? Then decide
   whether you build on one of them or read both versions with the language's own parser.
2. Take every member (function, method, class) as one item. Match them by name and content, also across files, so that moving is seen as
   moving.
3. Say for each: the same, moved, changed. Texts that were cut into pieces are joined before comparing.
4. Handle comments on their own: the same text at another member is worth a line, since people read them and compilers do not.
5. Write one line: "1,208 of 1,211 members are the same. Look at these three." What the tool did not understand counts as changed.

## Questions worth answering

- In the last 1,000 merged pull requests of a well-known project, how many lines are layout only? How many mix layout with a real change?
- Do reviewers find a hidden change more often if the check has removed the rest? Hide one in ten large changes and measure with
  students. Read first what was measured about "refactoring-aware code review".
- Which harmless differences come up most: order of imports, a new pair of brackets, a local name? Each is a decision: safe or not?

## Hard parts

- "The same" needs a definition for each language. In Python the space at the start of a line is part of the program.
- Order matters sometimes: the order of static fields in C# decides when they are set.
- The same text in another file can call something else, because that file has other `using` lines. Say "moved" there, not "the same".
- A tool like this must never be wrong to the safe side. One "the same" that is not true, and nobody uses it again.
- A pull request from a fork gets [a token that can only read](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows).
  Write the result into the summary of the run.

## Start from here

- [Test-SameProgram.ps1](../samples/Test-SameProgram.ps1) compares two builds byte for byte, [with the reasons](../notes/reformat-without-changing.md)
- The history of this repository is a test case with a known answer: `c808807` is layout only, `7b658d2` moves members and changes none

## What could go wrong

Large languages have large grammars. One language done well is a result; five done halfway are not.
