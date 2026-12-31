# Permission in plain words, with a read-back that people check

"Let my accountant see the invoices until April." People can say what they want to allow, but settings pages ask for switches.
Turn the sentence into a rule, say the rule back in plain words, and measure whether people notice when it is wrong.

| | |
| --- | --- |
| What you build | A reader for sentences about access, and a test of which read-back people check |
| Kind | Research with a prototype |
| Level | Master's thesis, final-year project |
| Size | 4 to 6 months (a guess) |
| You need | Any language, 20 to 30 people for a study; a language model is optional |
| Field | Security, human-computer interaction, language |
| Sources read | 6 papers, 1 standard |
| Updated | 31 December 2026 |

## The problem

A settings page for sharing can have ten switches, and you have to know what each one means. A chat window that takes free words is easy,
and it can be sure of something you did not say. Both can end with the wrong person reading something.

## Is it real?

- In a well-known study [17% of people looked at the permissions](https://www2.eecs.berkeley.edu/Pubs/TechRpts/2012/EECS-2012-26.html) when
  they installed an Android app, and 3% could answer all three questions about them (2012).
- Large models still make mistakes with rules about access: in [OrgAccess](https://aclanthology.org/2026.emnlp-main.1700/) the best of 16
  models reached an F1 of 0.27 on the hardest cases (2026).
- For AI agents, [one study](https://arxiv.org/abs/2511.17959) predicted people's decisions about access with 85% accuracy, and with 94%
  where the model was sure. The rest is still somebody's data.

## What exists

Policy languages for experts, assistants that guess, and research on predicting what people would say. That a summary in plain words helps is
measured for people who know software: of [41 people](https://arxiv.org/abs/2510.20692), 93% saw with a summary what a change of rules had taken
away, and 39% without (2026).

**Missing:** the other direction. The program says back what it understood, and it is wrong. Do people notice? Which wording makes the
mistake visible?

## First version

1. A small world: three people, five folders, read or change, a time limit.
2. A reader that understands a sentence to its last word, or asks. Rules are enough for the start.
3. Three ways to say it back: a sentence, a list of who can see what now, and the difference to before.
4. A test page: people type a sentence, and in one of five cases the read-back is wrong on purpose. Do they press "Allow"?

## Questions worth answering

- Which read-back lets people catch most of the wrong ones, and how long does each take?
- Is a wrong rule found more often if the page also says what will **not** be possible?
- A model or rules: which one makes fewer wrong rules, and which one asks more often? Count both, since one can be bought with the other.

## Hard parts

- "Until April", "only the first half", "everyone except Ben": exceptions and times are where meaning breaks.
- People who take part in a study are more careful than at home. Give them something else to do at the same time.
- A study with people needs the consent of your university's ethics board. Start early.

## Start from here

- [WholeSentence.cs](../samples/WholeSentence.cs), a small reader with this rule, and [the note about it](../notes/sentences-that-give-permission.md)
- [RandomSentences.cs](../tests/Twinstance.Tests/Random/RandomSentences.cs) makes sentences whose meaning is known: test data for any reader,
  also for a model
- [How to write down a consent](https://arxiv.org/abs/2405.04528): what was agreed, when, to whom, after the standard ISO/IEC TS 27560 (2023)

## What could go wrong

It turns into another chat window. The result of this project is a number: how many wrong permissions people let through.
