# Every screen of a desktop program, in a picture, for each change

Tools that compare pictures and write the result into a pull request exist, and they take any folder of pictures. For a desktop program the
pictures are missing: somebody has to start it and click around. Build what draws every window, empty and full, in light and dark.

| | |
| --- | --- |
| What you build | A library that draws all windows in every state off-screen, and says which ones have no picture |
| Kind | Developer tool |
| Level | Final-year project, open source |
| Size | 1 or 2 people, 3 to 4 months (a guess) |
| You need | C# with WPF, WinForms, WinUI or Avalonia, GitHub Actions |
| Field | Testing, user interfaces |
| Sources read | 5 existing tools, own use |
| Updated | 31 December 2026 |

## The problem

A colour changes in one file. It is right in eleven windows and unreadable in the twelfth, in dark mode, when the list is empty. Nobody
opens that one before the release.

## Is it real?

In this repository the first pictures showed four faults that no test had noticed, such as dark text on blue buttons. After that, pictures
of all windows became part of every test run. [How it is done](../notes/offscreen-window-tests.md).

Not checked: how other desktop projects do this. Ask five maintainers of open-source desktop programs how they noticed their last visual
fault.

## What exists

- [reg-actions](https://github.com/reg-viz/reg-actions) compares a folder of pictures with the main branch and writes the result into the pull
  request. [Argos](https://argos-ci.com/docs/argos-cli) and [Percy](https://github.com/percy/cli) take a folder of pictures as well.
- [Verify.Xaml](https://github.com/VerifyTests/Verify.Xaml) compares pictures of WPF windows in tests.
- [wtf-desktop-ui-audit](https://github.com/wtfsoftware/wtf-desktop-ui-audit) (November 2026, MIT) opens WinForms windows without a screen and
  finds overlaps, cut-off texts and weak contrast. Support for WPF and Avalonia is marked as a preview.

**Missing:** all windows of a program in all their states, with useful data, without a person who clicks. And numbers on what people do with
such pictures.

## First version

1. A small library: give it a window, a name and made-up data. It draws the window off-screen and saves a picture, in light and dark, small
   and large.
2. States for each window: empty, one entry, far too many, a very long name, an error. And two scalings: here a letter was cut off at 100%
   and not at 150%.
3. **Say what is not covered:** "2 of 14 windows have no picture". The program itself knows which windows it has.
4. Hand the folder to one of the tools above, or show old beside new on one page, the different ones first.
5. Checks that need no eye: cut-off text, too little contrast, buttons without a name. Give each a window full of known faults first. Ours
   passed everything with a bold word in it, because it did not see it.

## Questions worth answering

- How do you compare pictures if fonts differ a little between two Windows versions? Dots, blocks, or the tree of elements behind it?
- Which faults do the automatic checks find, and which need a person? Put 30 faults in and count.
- How many pictures does somebody really look at? After what number do they press "approve all"?

## Hard parts

- Windows with live data: clocks, progress bars, "3 minutes ago". The time has to be a value that tests can set.
- Controls that draw only when they are visible, and controls from other makers.
- WinUI windows are not as easy to draw off-screen as WPF ones. Find out in the first week.
- A pull request from a fork gets [a token that can only read](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows),
  so your tool cannot comment there. Leave the page as a file of the run.

## Start from here

- [OffscreenWindow.cs](../samples/OffscreenWindow.cs) does steps 1 and 5 for WPF
- [ScreenTests.cs](../tests/Twinstance.Tests/ScreenTests.cs) fills real windows with made-up data
- [ci.yml](../.github/workflows/ci.yml) keeps the pictures of every run

## What could go wrong

Too many false alarms, and people stop looking. One wrong "different" for every ten right ones is already too much; measure it.
