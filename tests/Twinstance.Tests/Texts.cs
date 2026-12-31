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
        foreach (var t in All<TextBlock>(root).Where(t => t.IsVisible && t.Text.Trim().Length > 0))
        {
            if (IsCut(t) && !HasTip(t)) yield return $"\"{t.Text}\" is cut off, and no tooltip shows the whole text";
            if (IsOutside(t)) yield return $"\"{t.Text}\" is partly outside of what is shown";

            // WCAG asks nothing of what cannot be used at the moment.
            if (!t.IsEnabled) continue;
            var behind = Behind(t, window);
            foreach (var ink in Inks(t).Distinct())
            {
                var contrast = Contrast(Over(ink, Opacity(t), behind), behind);

                // Large text and signs may have less.
                var least = t.FontSize >= 24 || t.FontSize >= 18.5 && t.FontWeight >= FontWeights.Bold || IsSign(t) ? 3 : 4.5;
                if (contrast < least) yield return $"\"{t.Text}\" has a contrast of only {contrast:0.0} to 1: {ink} on {behind}";
            }
        }
    }

    private static bool IsCut(TextBlock t)
    {
        if (LayoutInformation.GetLayoutClip(t) != null) return true;
        if (t.TextTrimming == TextTrimming.None) return false;

        // It made itself fit with "…": ask the same text without a limit.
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

    /// <summary>A text that has its room, but in a row or a column of which only a part is shown.</summary>
    private static bool IsOutside(TextBlock t)
    {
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
            var text = new Size(Math.Min(t.RenderSize.Width, t.DesiredSize.Width), t.RenderSize.Height);
            if (t.TextAlignment != TextAlignment.Left) text = t.RenderSize;
            if (!shown.Contains(t.TransformToAncestor(e).TransformBounds(new Rect(text)))) return true;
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
    private static bool IsSign(TextBlock t) => t.Text.Trim().All(c => c is >= '\uE000' and <= '\uF8FF' or '●' or '○');

    /// <summary>The colours of a text and of its parts.</summary>
    private static IEnumerable<Color> Inks(TextBlock t)
    {
        IEnumerable<Color> Of(IEnumerable<Inline> parts)
        {
            foreach (var part in parts)
            {
                if (part is Run { Foreground: SolidColorBrush ink } run && run.Text.Trim().Length > 0) yield return ink.Color;
                if (part is Span span) foreach (var c in Of(span.Inlines)) yield return c;
            }
        }
        if (t.Inlines.Count > 0) return Of(t.Inlines);
        return t.Foreground is SolidColorBrush own ? new[] { own.Color } : Enumerable.Empty<Color>();
    }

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
    private static Color Behind(DependencyObject at, Window window)
    {
        var layers = new List<Color>();
        for (var up = at; up != null; up = VisualTreeHelper.GetParent(up))
        {
            // The background of a control says nothing: its template decides where it goes, in a check box only into the box.
            var brush = up switch { TextBlock t => t.Background, Border b => b.Background, Panel p => p.Background, _ => null };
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
