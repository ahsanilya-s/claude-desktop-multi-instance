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
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Left = window.Top = -9000;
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

    /// <summary>Texts that do not fit into the room they got.</summary>
    public static List<string> CutOff(DependencyObject root) =>
        All<TextBlock>(root).Where(t => t.IsVisible && t.Text.Length > 0 && IsCut(t)).Select(t => t.Text).ToList();

    /// <summary>Texts with less contrast than 4.5 to 1, the least that WCAG asks for at normal size.</summary>
    public static List<string> Faint(DependencyObject root, Color behind) => All<TextBlock>(root)
        .Where(t => t.IsVisible && t.Text.Length > 0)
        .Where(t => t.Foreground is SolidColorBrush ink && Contrast(ink.Color, Behind(t) ?? behind) < 4.5)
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
        return free.DesiredSize.Width > t.ActualWidth + 1 || free.DesiredSize.Height > t.ActualHeight + 1;
    }

    private static Color? Behind(DependencyObject at)
    {
        for (var up = VisualTreeHelper.GetParent(at); up != null; up = VisualTreeHelper.GetParent(up))
        {
            var brush = up switch { Border b => b.Background, Panel p => p.Background, _ => null };
            if (brush is SolidColorBrush { Color.A: 255 } solid) return solid.Color;
        }
        return null;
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
                    button
                }
            };
            var picture = Path.Combine(Program.Folder, dark ? "dark.png" : "light.png");
            Look(window, () =>
            {
                var cut = CutOff(window);
                Program.Expect(
                    cut.SequenceEqual(new[] { "a text for a wide column", "shortened with dots" }),
                    "two texts to be cut off, not: " + string.Join(", ", cut));
                var faint = Faint(window, paper);
                Program.Expect(faint.SequenceEqual(new[] { "on a button" }), "one faint text, not: " + string.Join(", ", faint));
                Save(window, picture);
            });
            Program.Expect(new FileInfo(picture).Length > 500, "a picture");
        }
        Program.Expect(Math.Abs(Contrast(Colors.Black, Colors.White) - 21) < 0.001, "21 to 1 for black on white");
    }
}
