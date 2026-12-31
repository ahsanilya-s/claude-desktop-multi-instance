# Claims in documents that check themselves

A README says "starts in one second", a thesis cites a web page, a website names a limit. Months later one of them is no longer true and
nobody notices. Give each claim a source and a check, and let a build fail when they no longer fit.

| | |
| --- | --- |
| What you build | A build step that warns when a sentence in a document is no longer true |
| Kind | Developer tool |
| Level | Final-year project, open source |
| Size | 1 or 2 people, 3 to 4 months (a guess) |
| You need | Any language, HTTP, some text comparison |
| Field | Documentation, research |
| Sources read | 2 studies, 4 existing tools |
| Updated | 31 December 2026 |

## The problem

A link checker says whether a page answers. It does not say whether the page still says what you cite it for. The same holds for your own
program: the text says "under 1 MB", and the file grew to 1.4.

## Is it real?

- Jones and others looked at about a million links in scientific articles: for
  [over 75% of those they could compare, the content had changed](https://doi.org/10.1371/journal.pone.0167475) since (2016).
- Pew Research found that [38% of the web pages from 2013](https://www.pewresearch.org/data-labs/2024/05/17/when-online-content-disappears/)
  could not be opened any more in October 2023.

## What exists

- About the web: [apysource](https://github.com/alganet/apysource) checks in CI whether a quote is still on its page.
  [Open Terms Archive](https://github.com/OpenTermsArchive/engine) records how the terms of services change. Link checkers are many.
- About your own program: [docclaims](https://github.com/jhaney0214-sys/docclaims) (September 2026, MIT) compares the numbers in a README with where they
  come from. [driftdoc](https://github.com/thesatellite-ai/driftdoc) (December 2026) compares sentences with the code.

**Missing:** both in one document, and the third kind: something a person has tried by hand, which can only grow old.

## First version

1. A file next to the document: each claim with its place in the text, its source and a kind.
2. **Web:** fetch the page, find the quote or the number again, allow small changes in wording.
3. **Program:** run a command and compare: size of a file, version, number of tests, a line of output.
4. **By hand:** "tried on Windows 11 build 26300 on 29 December". It cannot be checked, but it can grow old: warn after some months or
   when the version changes.
5. A report with three answers: holds, no longer holds, could not see it. The third is not a failure and not a success.

## Questions worth answering

- Of 100 documents with sources, how many claims no longer fit after one, three and five years? The Wayback Machine lets you go back.
- How do you tell a new wording from a new meaning? Compare a simple word distance, a rule for numbers and names, and a small language
  model, against the judgement of two people.
- How many warnings a month do people accept before they switch it off?

## Hard parts

- Pages differ for each visitor, load late or refuse programs. "Could not see it" will be common; do not hide it.
- One word can turn a sentence round. "Not" is short.
- Ask rarely, keep a copy of the sentence only, and respect the rules of the sites.

## Start from here

- [FACTS.md](../docs/dev/FACTS.md) is a page of claims with their sources, checked by hand until now. Make it the first document your tool
  understands
- These idea pages have links with dates. They will be out of date one day, too

## What could go wrong

People write claims so that they pass. "Fast" cannot fail. Count the sentences without a claim as well.
