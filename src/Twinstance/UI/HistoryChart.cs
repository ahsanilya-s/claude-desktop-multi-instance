using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>
/// The readings of the last seven days. Readings are joined only within one limit period, because nothing is
/// known about
/// the time between two periods. The table view beside it lists the same numbers.
/// </summary>
internal sealed class HistoryChart : FrameworkElement
{
    private const double Left = 38, Bottom = 20, Top = 8, Right = 10;
    private List<UsageSample> samples = new();
    private DateTime from, to;
    private Point? mouse;

    public HistoryChart()
    {
        Height = 132;
        Focusable = false;
    }

    public void Show(IEnumerable<UsageSample> all, DateTime nowUtc)
    {
        to = nowUtc;
        from = nowUtc.AddDays(-7);
        samples = all.Where(s => s.TakenUtc >= from).ToList();
        AutomationProperties.SetName(
            this,
            $"Usage in the last seven days, {samples.Count} readings. The Table button lists them.");
        InvalidateVisual();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer : FrameworkElementAutomationPeer
    {
        public Peer(HistoryChart owner) : base(owner) { }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override string GetClassNameCore() => nameof(HistoryChart);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        mouse = e.GetPosition(this);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        mouse = null;
        InvalidateVisual();
    }

    private double X(DateTime t) =>
        Left + (t - from).TotalSeconds / (to - from).TotalSeconds * Math.Max(1, ActualWidth - Left - Right);

    private double Y(double percent) => Top + (1 - percent / 100) * (Height - Top - Bottom);
    private Brush Colour(string key) => (Brush)FindResource(key);

    protected override void OnRender(DrawingContext g)
    {
        // so the mouse is seen everywhere
        g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, Height));
        var grid = new Pen(Colour("Line"), 1);
        foreach (var p in new[] { 0, 50, 100 })
        {
            var y = Math.Round(Y(p)) + 0.5;
            g.DrawLine(grid, new Point(Left, y), new Point(ActualWidth - Right, y));
            var label = Text(p + "%", "Muted");
            g.DrawText(label, new Point(Left - 6 - label.Width, y - label.Height / 2));
        }
        for (var day = from.ToLocalTime().Date.AddDays(1); day <= to.ToLocalTime().Date; day = day.AddDays(1))
        {
            var label = Text(day.ToString("ddd d", CultureInfo.CurrentCulture), "Muted");
            var x = X(day.ToUniversalTime());
            g.DrawLine(grid, new Point(x, Y(0)), new Point(x, Y(0) + 4));
            if (x + label.Width / 2 < ActualWidth)
                g.DrawText(label, new Point(x - label.Width / 2, Height - Bottom + 4));
        }
        Series(g, s => s.Weekly, "Weekly", TimeSpan.FromDays(7));
        Series(g, s => s.FiveHour, "Meter", TimeSpan.FromHours(5));
        if (mouse is { } m
            && samples.Count > 0
            && samples.OrderBy(s => Math.Abs(X(s.TakenUtc) - m.X)).First() is { } near
            && Math.Abs(X(near.TakenUtc) - m.X) < 40)
        {
            Tip(g, near);
        }
    }

    private void Series(DrawingContext g, Func<UsageSample, double?> value, string colour, TimeSpan period)
    {
        var line = new Pen(Colour(colour), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var ring = new Pen(Colour("Surface"), 2);
        UsageSample? last = null;
        var points = samples.Where(s => value(s) != null).ToList();
        foreach (var s in points)
        {
            if (last != null && s.TakenUtc - last.TakenUtc < period && value(s) >= value(last))
            {
                g.DrawLine(
                    line,
                    new Point(X(last.TakenUtc), Y(value(last)!.Value)),
                    new Point(X(s.TakenUtc), Y(value(s)!.Value)));
            }
            last = s;
        }
        foreach (var s in points)
        {
            // Round and square, so the two can be told apart without colour.
            var at = new Point(X(s.TakenUtc), Y(value(s)!.Value));
            if (colour == "Weekly")
                g.DrawRectangle(Colour(colour), ring, new Rect(at.X - 5, at.Y - 5, 10, 10));
            else
                g.DrawEllipse(Colour(colour), ring, at, 5, 5);
        }
    }

    private void Tip(DrawingContext g, UsageSample s)
    {
        var x = X(s.TakenUtc);
        g.DrawLine(new Pen(Colour("Edge"), 1), new Point(x, Top), new Point(x, Y(0)));
        var words = s.TakenUtc.ToLocalTime().ToString("ddd d MMM, HH:mm")
            + (s.FiveHour is { } f ? $"\nFive-hour {f:0}%" : "")
            + (s.Weekly is { } w ? $"\nWeekly {w:0}%" : "");
        var text = Text(words, "Text");
        var width = text.Width + 16;
        var left = x + 10 + width > ActualWidth ? x - 10 - width : x + 10;
        g.DrawRoundedRectangle(
            Colour("Surface"),
            new Pen(Colour("Edge"), 1),
            new Rect(left, Top, width, text.Height + 10),
            4,
            4);
        g.DrawText(text, new Point(left + 8, Top + 5));
    }

    private FormattedText Text(string text, string colour) => new(
        text,
        CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface("Segoe UI"),
        11,
        Colour(colour),
        VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
