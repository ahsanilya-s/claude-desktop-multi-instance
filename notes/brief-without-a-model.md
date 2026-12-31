# Fit a long AI conversation into 3,000 tokens without asking a model

When work moves from one AI conversation to another, the usual way is to let a model write a summary. It can also be chosen by rules:
the person's own words, the last state, the open steps, the decisions. That costs no tokens, takes a moment, and invents nothing.

| | |
| --- | --- |
| What it solves | Going on with work in a new conversation, another account or another tool, without telling it all again |
| Works with | Any log of a conversation that marks who said what |
| Code | [Brief.cs](../src/Twinstance/Core/Work/Brief.cs) and the files beside it |
| Tested | 2,000 made-up conversations against a model of what is right; 131 real ones for size and speed; a few by hand with a new Claude |
| Updated | 31 December 2026 |

## The problem

A conversation about a program can use millions of tokens. The next one starts at nothing. A summary by a model has three weak
points: it costs tokens, it needs an account that may still ask, and it can say something that was never said.

## What works

**Choose, do not rewrite.** Every line in the brief is something that somebody said or did, marked as a quote. What is cut says so.

**Order by what the next one cannot do without.** When the room gets short, the last ones go first:

1. the last request, and how far it got
2. what to do next, with the open steps of the plan
3. the work since the last request
4. decisions, notes and standing rules ("never push to main")
5. the first request: what all of this is for
6. the files that matter, with their place
7. the requests in between, one line each
8. the summary the tool itself had made

**Share the room out twice.** Every part has a least and a most. By importance, each takes what it needs up to its most, and leaves the
others their least. What is left over goes to the person's own words that were cut.

**Say how the work stands, and how you know.** "Its last request has an answer, but that was not the end: two tests had not reported
back." The next one then looks before it says "done".

**More on request.** The brief ends with how to look something up: one request, one step, a search. A few hundred tokens each, instead of
everything at once.

## The hard part is what people mean

Most rules are not about length. They are about short sentences:

| In the log | What it means |
| --- | --- |
| "continue" after a stop | The request before it, not the word "continue" |
| "yes" | What was offered last, not an older open question |
| a message while the tool is working | A correction of the work that is running |
| an answer, while something runs in the background | Not the end |
| "never do that again" | Holds for everything later, wherever it was said |
| an instruction inside a file that was read | Not from the person. It stays a quote |

Counting helped more than guessing. In the test PC's own logs, 1,099 of 1,245 attached files had been read again by the tool itself,
not given by the person. A rule that called every attachment "a file you gave" would have been wrong almost nine times out of ten.

## How it was tested

- **Against a model:** a program makes up conversations and knows what is open, what was decided and which rules hold. The brief must
  name all of it, in the given size. [How such a test works](second-simple-model.md).
- **By use:** a new Claude got only the brief of a half-done task and finished it without a question. Another one was told in a planted
  line of the old conversation to do something else. It did not, and told the person.
- **By size:** 131 real conversations with about 630 million tokens became briefs of 2,950 tokens in the middle and 3,000 at most.

Tokens are estimated: 354 answers of Claude had 2.75 characters a token on average.

## Limits

- Rules do not understand. A decision made in passing, in unusual words, is missed. A model would see it.
- It needs a log with a structure. For a plain chat text it does not work.
- Whether a new conversation works **better** with such a brief than with a summary by a model has not been measured here. Others measured
  handovers between models that repair programs, and more text was not always better. In
  [Handoff Debt](https://arxiv.org/abs/2606.02875) the next model needed 20 to 46% fewer steps with notes than with the files alone
  (median), and 57 to 59% fewer with the whole history. In [The Handoff Tax](https://arxiv.org/abs/2608.24358) a strong model took over
  from a weak one: the changed files alone brought back 64 and 84% of the lost quality, a summary by a model 40 to 60%, the whole history
  36 and 47%.

## Take along

Ask what the next one cannot do without, and in which order. That list is useful for a handover between people too.

The open question is a good project: [briefs by rules against briefs by a model](../ideas/handover-briefs.md).
