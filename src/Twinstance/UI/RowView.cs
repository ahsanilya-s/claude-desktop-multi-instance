using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>One instance in the list, with a history panel that folds out below it.</summary>
internal sealed class RowView : Border
{
    public static readonly GridLength[] Columns = {
        new(44),
        new(1.35, GridUnitType.Star),
        new(1, GridUnitType.Star),
        new(1, GridUnitType.Star),
        new(178),
        new(78),
        new(34),
        new(34)
    };

    public Instance Instance { get; }
    private readonly Hub hub;
    private InstanceState state;
    private readonly Image icon = new() { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Left };
    private string iconPath = "";

    private readonly TextBlock title = new() { FontWeight = FontWeights.SemiBold, FontSize = 14 },
        account = new(),
        running = new(),
        available = new();

    private readonly Ellipse dot = new()
    {
        Width = 8,
        Height = 8,
        Margin = new Thickness(0, 1, 6, 0),
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock sign = new()
    {
        FontFamily = new FontFamily("Segoe MDL2 Assets"),
        FontSize = 12,
        Width = 14,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly Meter five = new(), week = new();
    private readonly Button open = new() { Padding = new Thickness(4) }, fold = Glyph("\uE70D"), more = Glyph("\uE712");

    private readonly StackPanel details = new()
    {
        Visibility = Visibility.Collapsed,
        Margin = new Thickness(44, 8, 8, 4)
    };

    private readonly HistoryChart chart = new();

    private readonly TextBlock history = new(),
        facts = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };

    private readonly ScrollViewer tableBox = new()
    {
        MaxHeight = 132,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Visibility = Visibility.Collapsed
    };

    private readonly Button tableButton = new() { Content = "Table" };
    private readonly StackPanel legend = new() { Orientation = Orientation.Horizontal };

    public RowView(App app, Hub hub, InstanceState state)
    {
        this.hub = hub;
        this.state = state;
        Instance = state.Instance;
        BorderThickness = new Thickness(0, 0, 0, 1);
        Padding = new Thickness(12, 7, 8, 7);
        SetResourceReference(BorderBrushProperty, "Line");
        SetResourceReference(BackgroundProperty, "Surface");
        foreach (var t in new[] { account, running, available, history, facts })
            t.SetResourceReference(StyleProperty, "Small");
        running.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        available.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);

        var line = new Grid();
        foreach (var width in Columns) line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });

        void Put(UIElement e, int column)
        {
            Grid.SetColumn(e, column);
            line.Children.Add(e);
        }

        var names = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 16, 0)
        };
        names.Children.Add(title);
        names.Children.Add(account);
        var status = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        status.Children.Add(Line(dot, running));
        status.Children.Add(Line(sign, available));
        dot.Margin = new Thickness(3, 1, 9, 0);
        sign.Margin = new Thickness(0, 1, 6, 0);
        Put(icon, 0);
        Put(names, 1);
        Put(five, 2);
        Put(week, 3);
        Put(status, 4);
        Put(open, 5);
        Put(fold, 6);
        Put(more, 7);
        open.VerticalAlignment = VerticalAlignment.Center;

        open.Click += (_, _) => app.Open(Instance);
        fold.Click += (_, _) =>
        {
            details.Visibility = details.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            Refresh(this.state);
        };
        more.Click += (_, _) =>
        {
            var menu = RowMenu.For(app, hub, this.state, (MainWindow)Window.GetWindow(this));
            menu.PlacementTarget = more;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        };
        MouseRightButtonUp += (_, _) =>
        {
            var menu = RowMenu.For(app, hub, this.state, (MainWindow)Window.GetWindow(this));
            menu.IsOpen = true;
        };
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2 && details.Visibility != Visibility.Visible) app.Open(Instance);
        };

        legend.Children.Add(Key("Meter", "Five-hour"));
        legend.Children.Add(Key("Weekly", "Weekly"));
        tableButton.SetResourceReference(StyleProperty, "Quiet");
        tableButton.Click += (_, _) =>
        {
            var table = tableBox.Visibility != Visibility.Visible;
            tableBox.Visibility = table ? Visibility.Visible : Visibility.Collapsed;
            chart.Visibility = table ? Visibility.Collapsed : Visibility.Visible;
            tableButton.Content = table ? "Chart" : "Table";
        };
        var head = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(tableButton, Dock.Right);
        DockPanel.SetDock(legend, Dock.Right);
        head.Children.Add(tableButton);
        head.Children.Add(legend);
        head.Children.Add(history);
        history.VerticalAlignment = VerticalAlignment.Center;
        foreach (var e in new UIElement[] { head, chart, tableBox, facts }) details.Children.Add(e);
        var whole = new StackPanel();
        whole.Children.Add(line);
        whole.Children.Add(details);
        Child = whole;
        Refresh(state);
    }

    private static StackPanel Line(UIElement a, UIElement b)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(a);
        p.Children.Add(b);
        return p;
    }

    private static StackPanel Key(string colour, string name)
    {
        Shape mark = colour == "Weekly" ? new Rectangle() : new Ellipse();
        mark.Width = mark.Height = 9;
        mark.Margin = new Thickness(0, 1, 5, 0);
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.SetResourceReference(Shape.FillProperty, colour);
        var text = new TextBlock
        {
            Text = name,
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        text.SetResourceReference(StyleProperty, "Small");
        return Line(mark, text);
    }

    internal static Button Glyph(string glyph)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14 },
            Width = 30,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        b.SetResourceReference(StyleProperty, "Quiet");
        b.Padding = new Thickness(0);
        return b;
    }

    public void Refresh(InstanceState next)
    {
        state = next;
        var now = DateTime.UtcNow;
        var i = Instance;
        title.Text = i.IsMain && i.Label.Length == 0 ? "Claude 1 (normal)" : i.Title;
        title.ToolTip = title.Text;
        account.Text = next.Email.Length > 0 ? next.Email : next.SignedIn ? "Signed in" : "Not signed in";
        account.ToolTip = account.Text;
        if (next.SignedIn && next.Email.Length == 0)
        {
            account.ToolTip =
                "Claude has not saved this account's e-mail address on this PC. Give it a name with the ... "
                    + "button to tell accounts apart.";
        }
        if (next.SameAs != null)
        {
            account.Text += ", same account as Claude " + next.SameAs.Number;
            account.ToolTip = "Both windows use one account, so they share its limits.";
        }
        running.Text = next.Open ? "Open" : "Closed";
        dot.SetResourceReference(Shape.StrokeProperty, next.Open ? "Good" : "Edge");
        dot.StrokeThickness = 1.5;
        if (next.Open)
            dot.SetResourceReference(Shape.FillProperty, "Good");
        else
            dot.Fill = Brushes.Transparent;
        var (words, mood) = Wording.Availability(next, now);
        available.Text = words;
        available.ToolTip = words;
        sign.Text = mood switch
        {
            Wording.Mood.Good => "\uE73E",
            Wording.Mood.Warning => "\uE7BA",
            Wording.Mood.Critical => "\uE711",
            _ => "\uE738"
        };
        sign.SetResourceReference(
            TextBlock.ForegroundProperty,
            mood switch
            {
                Wording.Mood.Good => "Good",
                Wording.Mood.Warning => "WarningSign",
                Wording.Mood.Critical => "Critical",
                _ => "Edge"
            });
        five.Show(UsageReader.View(next.Usage, LimitKind.FiveHour, now), next.SignedIn, now);
        week.Show(UsageReader.View(next.Usage, LimitKind.Weekly, now), next.SignedIn, now);
        open.Content = !next.SignedIn && !i.IsMain ? "Sign in" : next.Open ? "Show" : "Open";
        AutomationProperties.SetName(open, $"{open.Content} {i.Title}");
        AutomationProperties.SetName(more, $"More for {i.Title}");
        var unfolded = details.Visibility == Visibility.Visible;
        ((TextBlock)fold.Content).Text = unfolded ? "\uE70E" : "\uE70D";
        AutomationProperties.SetName(fold, (unfolded ? "Hide" : "Show") + $" usage history of {i.Title}");
        fold.ToolTip = unfolded ? "Hide history" : "Usage history";
        more.ToolTip = "Rename, quit, remove and more";
        var path = hub.Icons.PathFor(i);
        if (path != iconPath)
        {
            iconPath = path;
            icon.Source = Picture(path);
        }
        if (unfolded) Details(now);
    }

    private static ImageSource Picture(string path)
    {
        using var stream = System.IO.File.OpenRead(path);
        return BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames
            .OrderBy(f => Math.Abs(f.PixelWidth - 64))
            .First();
    }

    private void Details(DateTime now)
    {
        chart.Show(state.Usage.History, now);
        var recent = state.Usage.History.Where(s => s.TakenUtc >= now.AddDays(-7)).ToList();
        history.Text = recent.Count == 0
            ? "Claude saved no readings in the last seven days."
            : $"{recent.Count} reading{(recent.Count == 1 ? "" : "s")} in the last seven days";
        if (recent.Count == 0)
        {
            chart.Visibility = tableBox.Visibility = Visibility.Collapsed;
            tableButton.Visibility = legend.Visibility = Visibility.Collapsed;
        }
        else
        {
            if (tableBox.Visibility != Visibility.Visible) chart.Visibility = Visibility.Visible;
            tableButton.Visibility = legend.Visibility = Visibility.Visible;
            var text = string.Join(
                "\n",
                recent.AsEnumerable()
                    .Reverse()
                    .Select(s =>
                        $"{s.TakenUtc.ToLocalTime():ddd d MMM, HH:mm}\t"
                        + (s.FiveHour is { } f ? $"five-hour {f:0}%" : "five-hour -")
                        + "\t"
                        + (s.Weekly is { } w ? $"weekly {w:0}%" : "weekly -")));
            if (tableBox.Content is not TextBlock t || t.Text != text)
                tableBox.Content = new TextBlock { Text = text, LineHeight = 19 };
        }
        var next = Instance.ReminderUtc is { } r ? $"Reminder set for {Wording.When(r, now)}. " : "";
        var limits = state.SignedIn
            ? Wording.Limit(UsageReader.View(state.Usage, LimitKind.FiveHour, now), now).Full
                + " "
                + Wording.Limit(UsageReader.View(state.Usage, LimitKind.Weekly, now), now).Full
                + "\n"
            : "";
        facts.Text = limits
            + next
            + (Instance.IsMain || Instance.CodeDir.Length == 0
                ? "Claude Code settings: shared with your normal Claude."
                : "Claude Code settings: own folder.")
            + $" Data: {state.Folder}";
        facts.ToolTip = state.Folder;
    }
}
