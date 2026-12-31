using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    public static List<string> CutOff(DependencyObject root) =>
        All<TextBlock>(root).Where(t => t.IsVisible && t.Text.Length > 0 && IsCut(t)).Select(t => t.Text).ToList();

    /// <summary>
    /// Texts with less contrast than 4.5 to 1, the least that WCAG asks for at normal size. It knows plain colours, not
    /// pictures and gradients.
    /// </summary>
    /// <param name="paper">The colour of the window.</param>
    public static List<string> Faint(DependencyObject root, Color paper) => All<TextBlock>(root)
        .Where(t => t.IsVisible && t.Text.Length > 0)
        .Where(t => t.Foreground is SolidColorBrush ink
            && Behind(t, paper) is var below
            && Contrast(Over(ink.Color, Opacity(t), below), below) < 4.5)
        .Select(t => t.Text)
        .ToList();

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

    private static bool IsCut(TextBlock t)
    {
        // The parent gave it less room than it takes.
        if (LayoutInformation.GetLayoutClip(t) != null) return true;

        // It made itself fit, with "…" for instance: ask the same text without a limit.
        var free = new TextBlock
        {
            Text = t.Text,
            FontFamily = t.FontFamily,
            FontSize = t.FontSize,
            FontStyle = t.FontStyle,
            FontWeight = t.FontWeight,
            FontStretch = t.FontStretch,
            Padding = t.Padding,
            TextWrapping = t.TextWrapping
        };
        var wraps = t.TextWrapping != TextWrapping.NoWrap;
        free.Measure(new Size(wraps ? t.ActualWidth : double.PositiveInfinity, double.PositiveInfinity));
        var needs = free.DesiredSize;
        if (needs.Width > t.ActualWidth + 1 || needs.Height > t.ActualHeight + 1) return true;

        // It has its room, but in a row or a column of which only a part is shown. Where people can scroll, that is fine.
        if (t.TextAlignment != TextAlignment.Left) needs = t.RenderSize;
        for (var up = VisualTreeHelper.GetParent(t); up is not (null or Window or ScrollContentPresenter); up = VisualTreeHelper.GetParent(up))
        {
            if (up is not FrameworkElement e) continue;
            var shown = VisualTreeHelper.GetParent(e) is Window
                ? new Rect(e.RenderSize)
                : LayoutInformation.GetLayoutClip(e)?.Bounds ?? Rect.Empty;
            if (shown.IsEmpty) continue;
            shown.Inflate(1, 1);
            if (!shown.Contains(t.TransformToAncestor(e).TransformBounds(new Rect(needs)))) return true;
        }
        return false;
    }

    /// <summary>What a text stands on: every layer below it, down to the first that lets nothing through.</summary>
    private static Color Behind(TextBlock t, Color paper)
    {
        var layers = new List<Color>();
        for (DependencyObject up = t; up != null; up = VisualTreeHelper.GetParent(up))
        {
            // Not the background of a control: its template decides where that goes, in a check box only into the box.
            var brush = up switch { TextBlock own => own.Background, Border b => b.Background, Panel p => p.Background, _ => null };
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
        foreach (var dark in new[] { false, true })
        {
            var paper = dark ? Color.FromRgb(19, 26, 33) : Color.FromRgb(248, 250, 252);
            var ink = new SolidColorBrush(dark ? Colors.White : Colors.Black);
            var button = new Border { Background = Brushes.RoyalBlue };

            // The usual mistake: a colour that was chosen for the page stands on a button as well.
            button.Child = new TextBlock { Text = "on a button", Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)) };
            var window = new Window { Width = 300, Height = 200, Background = new SolidColorBrush(paper) };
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
                        Children = { new TextBlock { Text = "a row that is wider than the window, so nobody sees its end", Foreground = ink } }
                    },
                    new TextBlock { Text = "almost gone", Foreground = ink, Opacity = 0.15 },
                    new TextBlock { Text = "on its own colour", Foreground = window.Background, Background = ink },
                    button
                }
            };
            var picture = Path.Combine(Program.Folder, dark ? "dark.png" : "light.png");
            Look(window, () =>
            {
                var cut = CutOff(window);
                Program.Expect(
                    cut.Count == 3 && cut[0] == "a text for a wide column" && cut[1] == "shortened with dots" && cut[2].StartsWith("a row"),
                    "three texts to be cut off, not: " + string.Join(", ", cut));
                var faint = Faint(window, paper);
                Program.Expect(
                    faint.SequenceEqual(new[] { "almost gone", "on a button" }),
                    "two faint texts, not: " + string.Join(", ", faint));
                Save(window, picture);
            });
            Program.Expect(new FileInfo(picture).Length > 500, "a picture");
        }
        Program.Expect(Math.Abs(Contrast(Colors.Black, Colors.White) - 21) < 0.001, "21 to 1 for black on white");
    }
}
