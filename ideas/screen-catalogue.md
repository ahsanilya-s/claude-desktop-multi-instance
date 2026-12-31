# Every screen of a desktop program, in a picture, for each change

Web teams can see pictures of every page in a pull request. For a desktop program somebody has to start it and click around. Build a tool
that draws all windows off-screen, in light and dark and in each language, and shows only what looks different from before.

| | |
| --- | --- |
| What you build | One page with pictures of all windows, old beside new, for each pull request |
| Kind | Developer tool |
| Level | Final-year project, open source |
| Size | 1 or 2 people, 3 to 4 months (a guess) |
| You need | C# with WPF, WinForms, WinUI or Avalonia, GitHub Actions |
| Field | Testing, user interfaces |
| Sources read | 2 existing tools, own use |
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

[Verify.Xaml](https://github.com/VerifyTests/Verify.Xaml) compares pictures of WPF windows in tests. The many services for web pages do
not take desktop windows. The step for people is missing: one page with all windows, where you see at a glance what a change did.

## First version

1. A small library: give it a window and a name, it draws it off-screen and saves a picture, in light and dark, small and large.
2. A second run on the main branch. Compare: same, different, new, gone.
3. One HTML page with the different ones first, old beside new, with the difference marked.
4. The page as a file of the CI run, and one line in the pull request: "3 of 48 screens look different".
5. Checks that need no eye: cut-off text, too little contrast, buttons without a name.

## Questions worth answering

- How do you compare pictures if fonts differ a little between two Windows versions? Dots, blocks, or the tree of elements behind it?
- Which faults do the automatic checks find, and which need a person? Put 30 faults in and count.
- How many pictures does somebody really look at? After what number do they press "approve all"?

## Hard parts

- Windows with live data: clocks, progress bars, "3 minutes ago". The time has to be a value that tests can set.
- Controls that draw only when they are visible, and controls from other makers.
- WinUI windows are not as easy to draw off-screen as WPF ones. Find out in the first week.

## Start from here

- [OffscreenWindow.cs](../samples/OffscreenWindow.cs) does steps 1 and 5 for WPF
- [ScreenTests.cs](../tests/Twinstance.Tests/ScreenTests.cs) fills real windows with made-up data
- [ci.yml](../.github/workflows/ci.yml) keeps the pictures of every run

## What could go wrong

Too many false alarms, and people stop looking. One wrong "different" for every ten right ones is already too much; measure it.
