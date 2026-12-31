# How long until an AI assistant answers a new fact correctly?

You publish something new. When does an assistant know it, and does it say it right? Companies measure when a page is first cited. No study
was found that also says whether the answer is true. Put small, new facts on the web, ask every day, and make the data public.

| | |
| --- | --- |
| What you build | Public data on when new facts are answered, and whether they are answered right |
| Kind | Research, data |
| Level | Final-year project, master's thesis |
| Size | Starts small, needs 3 months of waiting (a guess) |
| You need | Any language, a website, access to 3 to 5 assistants |
| Field | Search, AI assistants |
| Sources read | 3 studies by companies |
| Updated | 31 December 2026 |

## The problem

People ask an assistant instead of a search engine. If it does not know a new version, a new rule or a new address, they get the old one, said
with the same confidence. For a small project, a clinic or a university that matters more than its place in a list.

## Is it real?

Three companies published numbers for the time until a new page is cited:

- [Searchable](https://www.searchable.com/data/how-long-do-ai-engines-take-to-cite-a-new-page), December 2026, more than 140,000 pages: in the
  middle 8 days for Gemini, 15 for ChatGPT, 17 for Perplexity. Only pages that were cited at all are in it.
- [LoudFace](https://www.loudface.co/research/how-long-until-ai-engines-cite-a-new-page): 493 pages on 8 sites, half of them cited within an
  estimated 42 days.
- [Brandlight](https://brandlight.ai/research/citation-clock), November 2026: 10 days for sites that were cited before, 33 for others.

All three sell services around this subject. None checks whether the answer was right, and none can be repeated in full by others.

## First version

1. Make 30 small facts that are true, new and harmless, and that nobody could guess: "version 2.3 of this tool uses port 48113".
   They have to be true, so make small things that they are about.
2. Publish them in different ways: on a new site, on an old one, in a repository, with and without a link from elsewhere.
3. Ask each assistant every day, in three wordings. Keep the whole answer.
4. Judge: right, wrong, "I do not know", and is the page named? Write down the rule for judging before you start.
5. Publish questions, answers and program. That is what the others lack.

## Questions worth answering

- How long until half of the facts are answered right? How does that differ from "the page is cited"?
- How often is the page cited and the answer wrong?
- What happens when you **change** a fact? How long does the old answer live on?
- Does a file such as `llms.txt` make a difference? For now nobody has shown that it does.

## Hard parts

- Answers differ from one minute to the next. Ask several times, and count shares instead of yes or no.
- The assistants change during the study. Keep the date with everything.
- Read the terms: use the official interfaces, ask rarely, do not flood anything.
- **Never publish false facts** to see who falls for them.

## Start from here

- The pages of this repository were published in the last days of December 2026. They are a first test case with a known date
- [Claims that check themselves](claim-checker.md) has the same core: compare what a text says with what is true

## What could go wrong

You wait, and nothing is cited. Start with the site that was cited before, and with ten facts in the first week.
