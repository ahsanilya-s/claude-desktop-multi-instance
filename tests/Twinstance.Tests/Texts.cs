using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace Twinstance.Tests;

/// <summary>
/// Looks at every text of a window as a person would: is it whole, and can it be read? The same idea as a file to copy:
/// samples/OffscreenWindow.cs.
/// </summary>
public static class Texts
{
    /// <summary>Texts that are cut off without a tooltip, and texts with less contrast than WCAG asks for.</summary>
    public static IEnumerable<string> Faults(Window window, FrameworkElement root)
    {
        foreach (var t in All<TextBlock>(root).Where(t => t.IsVisible && Whole(t).Trim().Length > 0).ToList())
        {
            if (IsCut(t) && !HasTip(t)) yield return $"\"{Whole(t)}\" is cut off, and no tooltip shows the whole text";
            if (IsOutside(t)) yield return $"\"{Whole(t)}\" is partly outside of what is shown";

            // WCAG asks nothing of what cannot be used at the moment.
            if (!t.IsEnabled) continue;
            foreach (var part in Parts(t.Inlines).Where(p => p.Text.Trim().Length > 0))
            {
                if (part.Foreground is not SolidColorBrush ink) continue;
                var behind = Behind(part, window);
                var contrast = Contrast(Over(ink.Color, Opacity(t), behind), behind);

                // Large text and signs may have less.
                var large = part.FontSize >= 24 || part.FontSize >= 18.5 && part.FontWeight >= FontWeights.Bold;
                if (contrast < (large || IsSign(part.Text) ? 3 : 4.5))
                {
                    yield return $"\"{part.Text}\" has a contrast of only {contrast:0.0} to 1: {ink.Color} on {behind}";
                }
            }
        }
    }

    /// <summary>
    /// All that a text says. TextBlock.Text is empty for a text made of parts, such as one with a bold word, and for buttons
    /// and labels with an access key.
    /// </summary>
    public static string Whole(TextBlock t) => new TextRange(t.ContentStart, t.ContentEnd).Text;

    /// <summary>Each part can have its own colour and size.</summary>
    private static IEnumerable<Run> Parts(IEnumerable<Inline> of) =>
        of.SelectMany(p => p is Span s ? Parts(s.Inlines) : new[] { p }.OfType<Run>());

    private static bool IsCut(TextBlock t)
    {
        // A text that may end in "…" says that it fits. Without the dots, for a moment, it says how much room it takes. A copy
        // to measure would need every setting that the window hands down.
        var dots = t.TextTrimming;
        t.SetCurrentValue(TextBlock.TextTrimmingProperty, TextTrimming.None);
        t.UpdateLayout();
        var needs = t.RenderSize;
        var room = LayoutInformation.GetLayoutClip(t)?.Bounds ?? new Rect(needs);
        t.SetCurrentValue(TextBlock.TextTrimmingProperty, dots);
        t.UpdateLayout();
        return room.Width + 1 < needs.Width || room.Height + 1 < needs.Height;
    }

    /// <summary>A text that has its room, but in a row or a column of which only a part is shown.</summary>
    private static bool IsOutside(TextBlock t)
    {
        var letters = VisualTreeHelper.GetContentBounds(t);
        for (var up = VisualTreeHelper.GetParent(t);
            up is not (null or Window or ScrollContentPresenter);
            up = VisualTreeHelper.GetParent(up))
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

    private static bool HasTip(DependencyObject at)
    {
        for (var up = at; up != null; up = VisualTreeHelper.GetParent(up))
        {
            if (up is FrameworkElement { ToolTip: not null }) return true;
        }
        return false;
    }

    /// <summary>Letters of a font of signs, such as a cross or a gear.</summary>
    private static bool IsSign(string text) => text.Trim().All(c => c is >= '\uE000' and <= '\uF8FF' or '●' or '○');

    private static double Opacity(DependencyObject at)
    {
        var all = 1.0;
        for (var up = at; up != null; up = VisualTreeHelper.GetParent(up))
        {
            if (up is UIElement e) all *= e.Opacity;
        }
        return all;
    }

    /// <summary>What a text stands on: every layer below it, down to the first that lets nothing through.</summary>
    private static Color Behind(TextElement part, Window window)
    {
        var layers = new List<Color>();
        for (DependencyObject? up = part; up != null; up = up is TextElement e ? e.Parent : VisualTreeHelper.GetParent(up))
        {
            // The background of a control says nothing: its template decides where it goes, in a check box only into the box.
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
        var color = ((SolidColorBrush)window.Background).Color;
        for (var i = layers.Count - 1; i >= 0; i--) color = Over(layers[i], 1, color);
        return color;
    }

    private static Color Over(Color top, double opacity, Color below)
    {
        var a = top.A / 255.0 * opacity;
        byte Mix(byte x, byte y) => (byte)Math.Round(x * a + y * (1 - a));
        return Color.FromRgb(Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B));
    }

    /// <summary>From 1 to 21, as WCAG defines it.</summary>
    public static double Contrast(Color a, Color b)
    {
        static double Part(byte c) => c / 255.0 is var v && v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        static double Light(Color c) => 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        double x = Light(a), y = Light(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static IEnumerable<T> All<T>(DependencyObject at) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
        {
            var child = VisualTreeHelper.GetChild(at, i);
            if (child is T found) yield return found;
            foreach (var deeper in All<T>(child)) yield return deeper;
        }
    }
}
