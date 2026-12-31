# Test WPF windows off-screen, in light and dark, without touching the desktop

A test can build the real window far outside the screen, fill it with made-up data, check what people would see and save a
picture. It takes no focus, moves no mouse, and runs on GitHub's servers.

| | |
| --- | --- |
| What it solves | Cut-off texts, unreadable colours and shifted columns that no ordinary test sees |
| Works with | WPF on .NET Framework or .NET, on a PC and in CI |
| Code | [OffscreenWindow.cs](../samples/OffscreenWindow.cs) |
| Tested | Windows 11 build 26300 at 150% and as if at 100% scaling, .NET Framework 4.8 and .NET 10; on every change on Windows Server 2022 and 2025 |
| Updated | 31 December 2026 |

## The problem

Tests that click through a program need the screen. They take the mouse away from the person at the PC, fail when a message pops
up, and are the first ones to be switched off. So most desktop programs have tests for everything except the part people look at.

## What works

```csharp
window.WindowStartupLocation = WindowStartupLocation.Manual;
window.ShowActivated = false;   // the window in front stays in front
window.ShowInTaskbar = false;
window.Left = window.Top = -9000;
window.Loaded += (_, _) => window.Left = window.Top = -9000;  // some windows move when they are loaded
window.Show();
window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);  // until everything is laid out
```

It is the real window with real sizes. Everything can be asked now:

- **Is a text cut off?** Take the "…" away for a moment (`TextTrimming` to `None`, then `UpdateLayout`). Now
  `LayoutInformation.GetLayoutClip` says whether the text got less room than it takes. In a row that is wider than the window every text has
  its room, and the last one is still not seen: compare the place of its letters, `VisualTreeHelper.GetContentBounds`, with the part of the
  row that is shown.
- **Can it be read?** Compare the text colour with the next solid background behind it. WCAG asks for 4.5 to 1. Count what lets light
  through, such as `Opacity`. Ask only what really paints there, the text itself, `Border` and `Panel`: a check box has a white background
  too, but only in its box.
- **Can a screen reader name it?** Every visible button needs a text or an `AutomationProperties.Name`.
- **Does the work area get the room?** "The list starts within the first 75 units" and "a row is lower than 66 units" are tests here.
  A design rule that is not a test gets lost with the next changes.
- **What does a click do?** Raise the button's `ClickEvent`. No mouse is needed.

And save a picture, with `VisualBrush` and `RenderTargetBitmap`. Do it for light and dark, for a narrow window, for no data and for
too much data. In CI the pictures are kept with each run.

## What it found

The first pictures of this program showed dark text on blue buttons, a light scroll bar in dark mode, column headings beside their
columns and reset times that were cut off. No test had noticed. Later ones showed white round buttons in dark mode, and titles of
other people's conversations in plain sight.

Looking is part of the test, and some things only the checks find. When the two for cut-off and faint texts were added here, the
41 pictures had all been looked at before. They still found a warning sign in light amber on white: 1.8 to 1, almost invisible.

Then the checks were wrong themselves. They passed here, at 150% scaling, and failed on GitHub's servers, at 100%. That was a false alarm.
Looking into it showed a real gap as well: texts with a bold word had never been looked at. With both mended, one fault was left: at 100% the
last letter of a setting was cut off.

## Details that cost time

- **`TextBlock.Text` is empty** when a text is made of parts, such as one with a bold word, and for buttons and labels with an access key
  (`_Save`). If the first part was added as a plain string, it holds only that. A check that skips empty texts leaves all these out
  without a word: 24 of 1,051 here. `new TextRange(t.ContentStart, t.ContentEnd).Text` gives the whole text.
- **Ask the text itself, not a copy.** The first version here measured a second `TextBlock` with the same font. It lacked a setting that
  comes from the window, `TextOptions.TextFormattingMode`, so it broke some lines at other words. At 150% nothing was noticed. At 100% it
  called 26 of 1,051 texts cut off that were whole.
- **Test at 100% as well.** Set the environment variable `__COMPAT_LAYER` to `DPIUNAWARE`, and a test program whose manifest says nothing
  about scaling runs as if at 100%.
- **Test the check.** One that sees nothing passes everything. Give it a window full of known faults, and it has to find each.
- WPF allows one `Application` for each process. Make it once and give every test its own window.
- The test needs an STA thread: put `[STAThread]` on `Main`. A small runner of your own is easier than teaching this to a test
  framework.
- Make the data up, and make it hard: a long name, an empty list, four rows, four hundred rows, a language with long words.
- Do not depend on the PC. The first run on GitHub failed because Claude Desktop was not installed there. Now the test brings a
  stand-in.

## Limits

- It does not replace a person with a keyboard, a real screen reader or a second monitor.
- Comparing pictures dot by dot is another matter: fonts differ between Windows versions. Here people look at them.
- The check for contrast knows plain colours. A text on a picture or a gradient needs eyes.
- Both checks look at `TextBlock`, which buttons and labels use too. They do not see what a text box holds, or what a control draws itself,
  such as the words in a chart.

## Take along

Do not test the clicks, test what is on the screen after them. That part needs no mouse.

The larger version of this is still open: [a catalogue of all screens for each change](../ideas/screen-catalogue.md).

In Twinstance: [ScreenTests.cs](../tests/Twinstance.Tests/ScreenTests.cs).
