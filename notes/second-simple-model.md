# Test against a second, simpler model with random steps

Write the thing twice: once as it has to be, and once so simply that it is plainly right. Give both the same random steps. Where they
differ, one is wrong. It takes about 100 lines and no package, and finds what lists of examples do not.

| | |
| --- | --- |
| What it solves | Rules with many cases that depend on each other: permissions, prices, calendars, undo, sync |
| Works with | Any language |
| Code | [SecondModel.cs](../samples/SecondModel.cs) |
| Tested | Used here for permissions, sentences and briefs; the sample finds all three faults that were put into it |
| Updated | 31 December 2026 |

## The problem

84 tests passed. An independent review then found 12 faults, and the next review 12 more. The tests were not bad. They held the cases
somebody had thought of, and the faults were in the others: a conversation without a folder was shared as "everything", an everyday
word was taken for a name, an answer counted as the end while something still ran in the background.

## What works

**1. A model that is too simple to be wrong.** The real code keeps a compact state and is fast. The model writes down every step and
reads all of them again for each answer:

```csharp
static bool Model(IEnumerable<Step> steps, string who, string project)
{
    var may = false;
    foreach (var s in steps)
        if (s.Project == project && (s.Who == who || s.Who == "everyone")) may = s.Share;
    return may;
}
```

It is slow and nobody would ship it. You can read it once and believe it.

**2. Random steps with a seed.** The same number gives the same steps, so every fault can be shown again. Print the number.

**3. Make it short.** A list of 12 steps that fails tells you little. Leave out one step after the other as long as it still fails. What is
left explains the fault by itself:

```text
share plans/2026 with Ben; share plans with everyone      (Ben lost "plans/2026")
```

**4. Break the code on purpose.** A test that has never failed has not shown that it can. Put in one fault at a time and see whether
something notices. Here about 50 were tried: 13 were noticed by no test. Each of those was a missing test, and one led to a real fault.

## What it found here

| Checked against a model | Found |
| --- | --- |
| 3,000 sentences about sharing | "Revoke the salaries for the second Claude" ended the sharing of everything |
| 2,000 conversations, with limits, stops and closed apps | "Continue" typed twice counted as one line that was written twice. The last rule of a list was always left out |
| Three accounts that share, stop and read, 1,875 steps | Nothing. That is a result too |

## Details that cost time

- **Random is not hard enough by itself.** The first made-up conversations were short and had no standing rules. With long texts and
  rules they found three more faults. The sample of this note had two projects, "plans" and "bills". A reviewer tried "plans/2026" as well and
  found a fault that no random step could show. With that name in the list the test finds it at once. Ask what your cases never have.
- **The model must not share code with the real thing,** or both are wrong in the same way.
- **A difference can be a fault of the model.** Decide which one is right before you change something. Sometimes the answer is that
  nobody had decided it yet.
- **Run a few with every change and thousands before a release.** The few are part of the tests here and take seconds.
- **Two things at the same time:** clocks on small machines tick every 16 ms. Equal times belong to the cases.

## Limits

- It needs an answer that can be computed simply. For "is this text good?" there is none.
- Libraries do more of this for you: [FsCheck](https://github.com/fscheck/FsCheck), [Hypothesis](https://github.com/HypothesisWorks/hypothesis),
  [fast-check](https://github.com/dubzzz/fast-check). The idea is worth knowing before the library.

## Take along

If you can say what is right in ten slow lines, you have a judge for a thousand fast ones.

In Twinstance: [RandomSharing.cs](../tests/Twinstance.Tests/Random/RandomSharing.cs),
[RandomSentences.cs](../tests/Twinstance.Tests/Random/RandomSentences.cs),
[RandomBriefs.cs](../tests/Twinstance.Tests/Random/RandomBriefs.cs).
