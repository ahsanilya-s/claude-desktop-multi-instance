# How long until an AI assistant answers a new fact correctly?

You publish something new. When does an assistant know it, and does it say it right? Companies measure when a page is first cited, and
researchers how fast invented facts get in. No study was found that follows **true** facts for months and says whether the answer is right.

| | |
| --- | --- |
| What you build | Public data on when new facts are answered, and whether they are answered right |
| Kind | Research, data |
| Level | Final-year project, master's thesis |
| Size | Starts small, needs 3 months of waiting (a guess) |
| You need | Any language, a website, access to 3 to 5 assistants |
| Field | Search, AI assistants |
| Sources read | 4 studies by companies, 1 paper |
| Updated | 31 December 2026 |

## The problem

People ask an assistant instead of a search engine. If it does not know a new version, a new rule or a new address, they get the old one, said
with the same confidence. For a small project, a clinic or a university that matters more than its place in a list.

## Is it real?

Three companies published numbers for the time until a new page is cited:

- [Searchable](https://www.searchable.com/data/how-long-do-ai-engines-take-to-cite-a-new-page), December 2026: more than 140,000 pages, each watched
  for 60 days. Of those that were cited in this time, half were cited within 8 days by Gemini, 15 by ChatGPT, 17 by Perplexity.
- [LoudFace](https://www.loudface.co/research/how-long-until-ai-engines-cite-a-new-page): 493 pages on 8 sites, half of them cited within an
  estimated 42 days. It publishes its table.
- [Brandlight](https://brandlight.ai/research/citation-clock), November 2026: 10 days for sites that were cited before, 33 for others.

All three sell services around this subject, and none checks whether the answer was right.

Researchers put things that they had [made up](https://arxiv.org/abs/2610.11932) on large public sites (October 2026). 8 of 10 assistants cited one
within seven days. A blog of their own was not cited in a week, not even with 40 posts.

## First version

1. Make 30 small facts that are true, new and harmless, and that nobody could guess: "version 2.3 of this tool uses port 48113".
   They have to be true, so make small things that they are about.
2. Publish them in different ways: on a new site, on an old one, in a repository, with and without a link from elsewhere.
3. Ask each assistant in three wordings and keep the whole answer. Count first what it costs: 30 facts, three wordings, five assistants and
   90 days are 40,500 questions. Every third day may be enough.
4. Judge: right, wrong, "I do not know", and is the page named? Write down the rule for judging before you start.
5. Publish questions, answers and program. That is what the others lack.

## Questions worth answering

- How long until half of the facts are answered right? How does that differ from "the page is cited"?
- How often is the page cited and the answer wrong?
- What happens when you **change** a fact? How long does the old answer live on?
- Does a file such as `llms.txt` make a difference? [A count over almost 300,000 domains](https://seranking.com/blog/llms-txt/)
  saw no effect (October 2026).

## Hard parts

- Answers differ from one minute to the next. Ask several times, and count shares instead of yes or no.
- The assistants change during the study. Keep the date with everything.
- Asking can itself lead an assistant to a page. Keep some facts back and ask for them only once, at the end.
- Read the terms: use the official interfaces, ask rarely, do not flood anything.
- **Never publish false facts** to see who falls for them. In the paper above, one assistant went on citing them for days
  after they were deleted.

## Start from here

- The pages of this repository were published in the last days of December 2026. They are a first test case with a known date
- [Claims that check themselves](claim-checker.md) has the same core: compare what a text says with what is true

## What could go wrong

You wait, and nothing is cited. Start with the site that was cited before, and with ten facts in the first week.
