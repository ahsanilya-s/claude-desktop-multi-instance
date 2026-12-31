# A checker for Urdu and other right-to-left text in user interfaces

Urdu in its usual script, Nastaliq, hangs below the line and needs more height than Latin letters. A field that was made for Latin text can
be too small for it. Build a checker that puts real Urdu text into a page, looks at the drawn letters and reports what is cut off.

| | |
| --- | --- |
| What you build | A tool that puts real Urdu text into a page and reports what is cut off |
| Kind | Developer tool |
| Level | Final-year project |
| Size | 1 or 2 people, 3 months (a guess) |
| You need | JavaScript or C#, and somebody who reads Urdu |
| Field | Languages, user interfaces, accessibility |
| Sources read | 1 W3C document, 2 reports, 3 existing tools |
| Updated | 31 December 2026 |

## The problem

A form works in English. In Urdu the lower half of the letters is missing, the numbers stand in the wrong order, the arrow points the wrong
way, and "Save" is still at the left. The developer does not read Urdu and does not see it.

## Is it real?

- The W3C lists what is [missing for the Arabic script on the web](https://www.w3.org/TR/alreq-gap/) (September 2026). One gap has a high
  priority for Urdu and Kashmiri: a page cannot ask for "any Nastaliq font", and no browser supports the new way to do it.
- In Anki, a program for learning, the input fields were
  [too small for a Nastaliq font](https://forums.ankiweb.net/t/height-of-input-fields-when-creating-cards-is-too-small-for-nastaliq-fonts/32581)
  and got a scroll bar (2023).
- [Five faults of Arabic pages](https://dev.to/abdobostawe97/dirrtl-is-not-enough-five-bugs-in-arabic-uis-2oj), shown on a page of examples
  (December 2026): gaps on the wrong side, letters pulled apart, numbers in the wrong order, a full stop at the wrong end, arrows that
  point the wrong way.

Not checked: how often letters are cut off in finished pages. Look at ten pages with an Urdu version before you build anything.

## What exists

- [rtl-audit](https://github.com/ijeffreyboyi-dot/rtl-audit) and [rtl-ready](https://github.com/essaadarbeh/rtl-ready) (both December 2026, MIT) open a
  page in a browser and report faults of direction, numbers and fields. rtl-ready also warns about lines lower than 1.2.
- [NakshGate](https://github.com/techaurah/nakshgate) (31 December 2026, MIT) checks a list of texts and asks for a line height of 1.8 for Nastaliq.
  It does not look at the page.

**Missing:** a look at the drawn letters, and a measured answer to how much height each font needs.

## First version

1. Take a page that is open in the browser. Replace its texts with Urdu ones of the same meaning or length.
2. Measure: is a letter cut off at the top or bottom? Does a text run out of its box? Has the box grown over the next one?
3. Leave direction, numbers and icons to the tools above, and run one of them with yours.
4. A report with pictures: here, this element, this much.
5. A set of hard texts: long words, Urdu with English names, prices, dates, a phone number.

## Questions worth answering

- What line height does Nastaliq really need, with three free fonts and at five sizes? That table alone would help many people.
- Of the 100 most visited pages with an Urdu version, how many have at least one of these faults?
- Which faults can a machine find, and which only a reader?

## Hard parts

- The browser says how high the line is, not how high the letters are. You have to draw the text and look at the dots.
- "Wrong" is sometimes a matter of taste. Let three readers judge, and use what they agree on.
- Fonts have licences. Use free ones, such as Noto Nastaliq Urdu.

## Start from here

- [OffscreenWindow.cs](../samples/OffscreenWindow.cs) finds cut-off texts in WPF windows; the same idea works with `Range.getClientRects` and
  a canvas in a browser
- [The note on tests that look at windows](../notes/offscreen-window-tests.md)

## What could go wrong

Developers do not run it because nobody asks them to. Send the first ten reports to open-source projects, with the repair.
