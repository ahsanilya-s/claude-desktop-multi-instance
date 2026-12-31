using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Samples;

/// <summary>
/// Builds a WPF window outside the screen, so that a test can look at it as a person would: it finds texts that are cut
/// off or too faint, and saves a picture. No mouse, no keyboard, and the window in front stays in front.
/// The note: notes/offscreen-window-tests.md
/// </summary>
public static class OffscreenWindow
{
    /// <summary>Shows the window where nobody sees it, waits until it is laid out, looks, and closes it.</summary>
    public static void Look(Window window, Action look)
    {
        void Away() => window.Left = window.Top = -9000;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Loaded += (_, _) => Away(); // some windows move when they are loaded
        Away();
        window.Show();
        try
        {
            // Everything that waits for a turn, such as bindings and Loaded handlers, comes before "idle".
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            look();
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Texts that do not fit into the room they got, or stand in a row that is wider than what is shown.</summary>
    public static List<string> CutOff(DependencyObject root) => All<TextBlock>(root)
        .ToList()
        .Where(t => t.IsVisible && Whole(t).Trim().Length > 0 && (IsCut(t) || IsOutside(t)))
        .Select(Whole)
        .ToList();

    /// <summary>
    /// Texts, or parts of a text, with less contrast than 4.5 to 1, the least that WCAG asks for at normal size. It knows
    /// plain colours, not pictures and gradients.
    /// </summary>
    /// <param name="paper">The colour of the window.</param>
    public static List<string> Faint(DependencyObject root, Color paper) => All<TextBlock>(root)
        .Where(t => t.IsVisible)
        .SelectMany(t => Parts(t.Inlines)
            .Where(part => part.Text.Trim().Length > 0
                && part.Foreground is SolidColorBrush ink
                && Behind(part, paper) is var below
                && Contrast(Over(ink.Color, Opacity(t), below), below) < 4.5))
        .Select(part => part.Text)
        .ToList();

    /// <summary>
    /// All that a text says. TextBlock.Text is empty for a text made of parts, such as one with a bold word, and for buttons
    /// and labels with an access key.
    /// </summary>
    public static string Whole(TextBlock t) => new TextRange(t.ContentStart, t.ContentEnd).Text;

    /// <summary>A picture of the window's content, two dots for each unit.</summary>
    public static void Save(Window window, string path)
    {
        var root = (FrameworkElement)window.Content;
        var area = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        var paint = new DrawingVisual();
        using (var g = paint.RenderOpen())
        {
            // A visual has no background of its own: the window paints it.
            g.DrawRectangle(window.Background, null, area);
            g.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area }, null, area);
        }
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(area.Width * 2),
            (int)Math.Ceiling(area.Height * 2),
            192,
            192,
            PixelFormats.Pbgra32);
        bitmap.Render(paint);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        png.Save(file);
    }

    public static double Contrast(Color a, Color b)
    {
        static double Part(byte c) => c / 255.0 is var v && v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        static double Light(Color c) => 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (var deeper in All<T>(child)) yield return deeper;
        }
    }

    /// <summary>Each part can have its own colour.</summary>
    private static IEnumerable<Run> Parts(IEnumerable<Inline> of) =>
        of.SelectMany(p => p is Span s ? Parts(s.Inlines) : new[] { p }.OfType<Run>());

    private static bool IsCut(TextBlock t)
    {
        // A text that may end in "…" says that it fits. Without the dots, for a moment, it says how much room it takes. Do
        // not measure a copy instead: one setting of the window forgotten, and the copy breaks its lines at other words.
        var dots = t.TextTrimming;
        t.SetCurrentValue(TextBlock.TextTrimmingProperty, TextTrimming.None);
        t.UpdateLayout();
        var needs = t.RenderSize;
        var room = LayoutInformation.GetLayoutClip(t)?.Bounds ?? new Rect(needs);
        t.SetCurrentValue(TextBlock.TextTrimmingProperty, dots);
        t.UpdateLayout();
        return room.Width + 1 < needs.Width || room.Height + 1 < needs.Height;
    }

    /// <summary>
    /// A text that has its room, but in a row or a column of which only a part is shown. Where people can scroll, that is fine.
    /// </summary>
    private static bool IsOutside(TextBlock t)
    {
        var letters = VisualTreeHelper.GetContentBounds(t);
        for (var up = VisualTreeHelper.GetParent(t); up is not (null or Window or ScrollContentPresenter); up = VisualTreeHelper.GetParent(up))
        {
            if (up is not FrameworkElement e) continue;
            var shown = VisualTreeHelper.GetParent(e) is Window
                ? new Rect(e.RenderSize)
                : LayoutInformation.GetLayoutClip(e)?.Bounds ?? Rect.Empty;
            if (shown.IsEmpty) continue;
            shown.Inflate(1, 1);
            if (!shown.Contains(t.TransformToAncestor(e).TransformBounds(letters))) return true;
        }
        return false;
    }

    /// <summary>What a text stands on: every layer below it, down to the first that lets nothing through.</summary>
    private static Color Behind(TextElement part, Color paper)
    {
        var layers = new List<Color>();
        for (DependencyObject? up = part; up != null; up = up is TextElement e ? e.Parent : VisualTreeHelper.GetParent(up))
        {
            // Not the background of a control: its template decides where that goes, in a check box only into the box.
            var brush = up switch
            {
                TextElement e => e.Background,
                TextBlock t => t.Background,
                Border b => b.Background,
                Panel p => p.Background,
                _ => null
            };
            if (brush is not SolidColorBrush solid || solid.Color.A == 0) continue;
            layers.Add(solid.Color);
            if (solid.Color.A == 255) break;
        }
        for (var i = layers.Count - 1; i >= 0; i--) paper = Over(layers[i], 1, paper);
        return paper;
    }

    /// <summary>Of a text and of everything it is in.</summary>
    private static double Opacity(DependencyObject at)
    {
        var all = 1.0;
        for (var up = at; up != null; up = VisualTreeHelper.GetParent(up)) if (up is UIElement e) all *= e.Opacity;
        return all;
    }

    private static Color Over(Color top, double opacity, Color below)
    {
        var a = top.A / 255.0 * opacity;
        byte Mix(byte x, byte y) => (byte)Math.Round(x * a + y * (1 - a));
        return Color.FromRgb(Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B));
    }

    public static void Check()
    {
        const string wide = "a row that is wider than the window, so that nobody sees its end";
        foreach (var dark in new[] { false, true })
        {
            var paper = dark ? Color.FromRgb(19, 26, 33) : Color.FromRgb(248, 250, 252);
            var ink = new SolidColorBrush(dark ? Colors.White : Colors.Black);
            var button = new Border { Background = Brushes.RoyalBlue };

            // The usual mistake: a colour that was chosen for the page stands on a button as well.
            button.Child = new TextBlock { Text = "on a button", Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)) };
            var window = new Window { Width = 300, Height = 320, Background = new SolidColorBrush(paper) };
            window.Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "fits", Foreground = ink },
                    new TextBlock { Text = "a text for a wide column", Foreground = ink, Width = 40 },
                    new TextBlock { Text = "shortened with dots", Foreground = ink, Width = 60, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = "goes on in the next line", Foreground = ink, Width = 60, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Children = { new TextBlock { Text = wide, Foreground = ink } }
                    },
                    new TextBlock { Width = 60, Foreground = ink, Inlines = { new Run("made "), new Bold(new Run("of two parts")) } },
                    new Button { Width = 40, Content = "_With a key" },
                    new TextBlock { Text = "almost gone", Foreground = ink, Opacity = 0.15 },
                    new TextBlock { Text = "on its own colour", Foreground = window.Background, Background = ink },
                    new TextBlock { Foreground = ink, Inlines = { new Run("clear, "), new Run("but not here") { Foreground = window.Background } } },
                    button
                }
            };
            var picture = Path.Combine(Program.Folder, dark ? "dark.png" : "light.png");
            Look(window, () =>
            {
                Expect(CutOff(window), "a text for a wide column", "shortened with dots", wide, "made of two parts", "_With a key");
                Expect(Faint(window, paper), "almost gone", "but not here", "on a button");
                Save(window, picture);
            });
            Program.Expect(new FileInfo(picture).Length > 500, "a picture");
        }
        Program.Expect(Math.Abs(Contrast(Colors.Black, Colors.White) - 21) < 0.001, "21 to 1 for black on white");

        // The same text in 300 widths, whole in each, with its letters on whole dots of the screen.
        var rows = new StackPanel();
        for (var width = 200; width < 500; width++)
        {
            rows.Children.Add(new TextBlock
            {
                Text = "What it reads becomes part of its conversation, so it goes to Anthropic under that account. "
                    + "You can stop this at any time; what was read stays there.",
                Width = width,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        var tall = new Window { Width = 600, Height = 300, Content = new ScrollViewer { Content = rows } };
        TextOptions.SetTextFormattingMode(tall, TextFormattingMode.Display);
        Look(tall, () => Expect(CutOff(tall)));

        static void Expect(List<string> found, params string[] right) =>
            Program.Expect(found.SequenceEqual(right), $"{string.Join(", ", right)}; found: {string.Join(", ", found)}");
    }
}
