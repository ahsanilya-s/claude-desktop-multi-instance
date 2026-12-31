# Reformat a whole code base and show that the program did not change

A large reformatting is hard to review: thousands of lines, and one of them could be a real change. If a build gives the same file for
the same program, compare the program before and after, byte for byte. Then nobody has to read the diff.

| | |
| --- | --- |
| What it solves | "Can we clean up the layout without risk?", also for changes by a tool or an AI assistant |
| Works with | Languages with repeatable builds, such as C# and Go |
| Code | [Test-SameProgram.ps1](../samples/Test-SameProgram.ps1) |
| Tested | Here: 55 files, 10,305 lines became 24,620, and both programs stayed the same to the last byte |
| Updated | 31 December 2026 |

## The problem

Code that was written fast had several steps on one line. It worked, all tests passed, and it was hard to read. Changing the layout of
everything makes one commit that nobody can check by eye. Even without layout much of what a reviewer reads is not a real change: in seven
long-lived Java systems up to [15.5% of a system's method updates](https://www.cs.mcgill.ca/~martin/papers/icse2011.pdf) only followed a
rename or something similar.

## What works

**1. A commit of its own.** Nothing else goes in: no better name, no small repair. Only then can the proof be simple.

**2. Build both sides so that they can be the same.** A build must not say when, where or from which commit it was made:

```powershell
dotnet build App.csproj -c Release `
    -p:Deterministic=true `
    "-p:PathMap=$source=/source" `
    -p:DebugType=none `
    -p:IncludeSourceRevisionInInformationalVersion=false
```

**3. Compare the files.** The script does all of this for two commits:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File samples\Test-SameProgram.ps1 `
    -Project src\Twinstance\Twinstance.csproj -Before 7164aab -After c808807
```

```text
The same: 2 files, byte for byte
```

**4. Try it with a commit that does change something.** It has to say "different", or it proves nothing.

**5. Keep it that way.** An `.editorconfig` holds the rules, and CI runs `dotnet format whitespace --verify-no-changes`. The commit's
number goes into `.git-blame-ignore-revs`, so that "who wrote this line?" still finds the real author.

## When parts are moved

Splitting a file or a class changes the order inside the program, so the bytes differ. Go one level down: read both versions with the
compiler's own parser, take every member with its text without spaces, sort, and compare the two lists. Here that was 1,208 members of
the program and 295 of the tests, all the same.

Long texts that are cut into pieces (`"one " + "two"`) are put together again before comparing. What is then still different was changed
by hand, and that short list is what a person reads.

## What it found

The first run of the layout tool put a few comments one field too far down. The program was the same to the last byte, because a
compiler does not read comments. **The proof is about the program, not about what people read.** So look at the comments separately,
for example at every one whose neighbour changed.

## Limits

- Line numbers in the program make a difference: `[CallerLineNumber]`, debug information, some logs. Compare a build without them.
- Both sides need the same compiler. Another version can give other bytes for the same text.
- In languages without a compile step, compare the syntax tree. [Black](https://github.com/psf/black) does this for Python with each
  file it formats.

## Take along

Do not ask people to trust that a big change is harmless. Find something that is equal on both sides, and compare that.

The tool this needs does not exist yet in one piece: [a check that says "layout only"](../ideas/layout-only-check.md).
