using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>
/// One limit: its figure, how old it is or when it resets, and a thin bar. Words carry the meaning; colour
/// only repeats it.
/// </summary>
internal sealed class Meter : StackPanel
{
    private readonly TextBlock main = new() { FontWeight = FontWeights.SemiBold },
        side = new() { HorizontalAlignment = HorizontalAlignment.Right },
        below = new() { Margin = new Thickness(0, 1, 0, 0) };

    private readonly Border track = new()
    {
        Height = 6,
        CornerRadius = new CornerRadius(3),
        Margin = new Thickness(0, 2, 0, 0)
    };

    private readonly Border fill = new()
    {
        CornerRadius = new CornerRadius(3),
        HorizontalAlignment = HorizontalAlignment.Left
    };

    private double percent;

    public Meter()
    {
        Margin = new Thickness(0, 0, 20, 0);
        VerticalAlignment = VerticalAlignment.Center;
        Focusable = false;
        side.SetResourceReference(StyleProperty, "Small");
        below.SetResourceReference(StyleProperty, "Small");
        var line = new DockPanel();
        DockPanel.SetDock(main, Dock.Left);
        line.Children.Add(main);
        line.Children.Add(side);
        track.Child = fill;
        Children.Add(line);
        Children.Add(track);
        Children.Add(below);
        track.SizeChanged += (_, _) => Size();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    /// <summary>Read as one sentence instead of loose fragments.</summary>
    private sealed class Peer : FrameworkElementAutomationPeer
    {
        public Peer(Meter owner) : base(owner) { }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
        protected override string GetClassNameCore() => nameof(Meter);
        protected override System.Collections.Generic.List<AutomationPeer>? GetChildrenCore() => null;
        protected override bool IsControlElementCore() => true;
    }

    private void Size() => fill.Width = Math.Max(percent > 0 ? 6 : 0, track.ActualWidth * percent / 100);

    public void Show(LimitView view, bool signedIn, DateTime nowUtc)
    {
        var (text, age, reset, full) = Wording.Limit(view, nowUtc);
        Visibility = signedIn ? Visibility.Visible : Visibility.Hidden;
        main.Text = text;
        side.Text = age;
        below.Text = reset;
        ToolTip = full;
        AutomationProperties.SetName(this, full);
        var figure = view.State is LimitState.Known or LimitState.Reached;
        main.FontWeight = figure ? FontWeights.SemiBold : FontWeights.Normal;
        main.SetResourceReference(TextBlock.ForegroundProperty, figure ? "Text" : "Muted");
        percent = figure ? view.Percent : 0;
        var colour = view.State == LimitState.Reached ? "Critical" : percent >= Reminders.High ? "Warning" : "Meter";
        fill.SetResourceReference(Border.BackgroundProperty, colour);

        // An empty bar would read as "0% used", so without a figure there is no bar.
        track.Visibility = figure ? Visibility.Visible : Visibility.Hidden;
        track.SetResourceReference(Border.BackgroundProperty, colour + "Track");
        Size();
    }
}
