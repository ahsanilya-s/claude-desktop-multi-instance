# Understand a sentence that gives permission to its last word, or not at all

People want to write "let the work account read this project". Looking for known words in such a sentence is not safe: "with everyone
except Ben" holds the words "with everyone". Take the sentence apart to the end, and ask if one word is left.

| | |
| --- | --- |
| What it solves | Commands in plain language that change who may see, pay, delete or send something |
| Works with | Any language, no model needed; also as a check behind a model |
| Code | [WholeSentence.cs](../samples/WholeSentence.cs) |
| Tested | 3,000 made-up sentences whose meaning is known, 3,000 more with typing mistakes, 7,500 everyday sentences |
| Updated | 31 December 2026 |

## The problem

The first version here looked for words, as most small assistants do: a verb such as "share", a name, a thing. It worked in every
example. Then it was tried with sentences nobody had thought of:

| The person says | What it did |
| --- | --- |
| share with everyone except Claude 2 | shared with everyone |
| revoke the salaries for the second Claude | ended the sharing of everything |
| a sentence with the everyday word "work" | took it for the account named "Work" |

Each word was known. What went wrong was in the words that were not.

## What works

**Every word has to be used up.** Take away what is understood, part by part: the verb, the thing, the name. If something is left, do
nothing, and say which word it was.

```csharp
var wish = new Wish { Share = Take("share") };
wish.What = One(projects);
Take("with");
wish.Who = One(people);
if (wish.What == null || wish.Who == null) return Ask("What, and with whom?");
if (words.Count > 0) return Ask($"I did not understand \"{string.Join(" ", words)}\"");
```

"Except", "until Friday", "only the first half" are words like any other. They are left over, so nothing happens and the person is
asked. You do not have to know them to be safe from them. A question mark counts too: "share it with Ada?" is not an order.

**Show before you do.** The window says in plain words what would be given to whom, and nothing happens without a click. This catches
the rest.

**Taking away may be easier than giving.** If a sentence sounds like "stop", a mistake ends a permission that can be given again. The
other way round, somebody has read what they should not.

**Mend typing mistakes only where the words mean nothing.** "Stop" and "shop" are one letter apart. A word is changed only if it is
unknown as it stands and only one known word is near. A mistyped name becomes only one that exists here, and the window shows it before
anything happens.

## How it was tested

A list of examples shows what you thought of. So a program makes the sentences: first it picks what is meant, then it puts it into words
at random. The meaning is known, and the reader has two right answers: exactly that, or a question.

| 3,000 sentences each | Did what was meant | Asked | Did something else |
| --- | --- | --- | --- |
| Without mistakes | 2,481 | 519 | 0 |
| With one or two typing mistakes | 1,790 | 1,203 | 7 |

The 519 wanted something that does not exist here, such as a time limit. Of the seven, six asked about another account than was meant, and
one about a whole project instead of one conversation. None of them changed a permission, because the window came first. You can repeat
this with the numbers 1 to 6, 500 sentences each:
`dotnet run --project tests\Twinstance.Tests -- --random sentences 1 500 --slips`.

7,500 everyday sentences made of similar words gave nothing to anybody. 42 of them ended a permission, such as "don't show the team
again", and the answer said so.

## With a language model

A model understands more, and is sometimes sure of something wrong. Let it do what it is good at: it turns free words into one of the
exact sentences. The rule then reads that sentence to its last word, and the person sees the result. The model never holds the key.

## Limits

- It asks more often than people like. That is the price; count it, as in the table above.
- Every language needs its own words. Order and endings differ.
- It needs a small world. For "book me a flight" this is not the way.

## Take along

In a sentence about permission, the word you do not know is the most important one.

A larger version is an open question: [permission in plain words, with a read-back](../ideas/permission-sentences.md).

In Twinstance: [Meaning.cs](../src/Twinstance/Core/Work/Meaning.cs), [Names.cs](../src/Twinstance/Core/Work/Names.cs),
[Slips.cs](../src/Twinstance/Core/Work/Slips.cs).
