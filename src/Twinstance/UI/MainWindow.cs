using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>The dashboard: one slim bar of actions, then the list, which has the rest of the window.</summary>
internal sealed class MainWindow : Window
{
    private readonly App app;
    private readonly Hub hub;
    private readonly Dictionary<string, RowView> rows = new();
    private readonly StackPanel list = new();
    private readonly TextBlock foot = new();

    private readonly Button links = new(),
        add = new() { Content = "_Add a Claude" },
        work = new()
        {
            Content = "_Shared work",
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Go on with one account's work in another, and decide who may read what."
        };

    private DateTime sayUntil;
    private const string Source = "Figures are what Claude last saved on this PC, not live.";

    public MainWindow(App app, Hub hub)
    {
        this.app = app;
        this.hub = hub;
        Title = "Twinstance";
        Width = 1000;
        Height = 470;
        MinWidth = 820;
        MinHeight = 260;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Page");
        SetResourceReference(ForegroundProperty, "Text");
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Twinstance;component/Assets/app.ico"));
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        add.SetResourceReference(StyleProperty, "Primary");
        add.Click += (_, _) => AddOne();
        foreach (var b in new[] { links }) b.SetResourceReference(StyleProperty, "Quiet");
        links.Click += (_, _) => app.ShowLinks();
        work.Click += (_, _) => app.ShowWork();
        var settings = RowView.Glyph("\uE713");
        settings.ToolTip = "Settings";
        AutomationProperties.SetName(settings, "Settings");
        settings.Click += (_, _) =>
        {
            new SettingsDialog(app, hub) { Owner = this }.ShowDialog();
            Rebuild();
        };
        var help = RowView.Glyph("\uE946");
        help.ToolTip = "Help and about";
        AutomationProperties.SetName(help, "Help and about");
        help.Click += (_, _) => new HelpDialog { Owner = this }.ShowDialog();
        var bar = new DockPanel { Margin = new Thickness(12, 7, 8, 7), LastChildFill = false };
        DockPanel.SetDock(add, Dock.Left);
        bar.Children.Add(add);
        bar.Children.Add(work);
        links.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(links);
        foreach (var b in new[] { help, settings })
        {
            DockPanel.SetDock(b, Dock.Right);
            bar.Children.Add(b);
        }

        var heads = new Grid { Margin = new Thickness(12, 0, 8, 0), Height = 24 };
        foreach (var width in RowView.Columns)
            heads.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        foreach (var (text, column) in new[]
        {
            ("Claude", 1),
            ("Five-hour limit used", 2),
            ("Weekly limit used", 3),
            ("Status", 4)
        })
        {
            var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(StyleProperty, "Small");
            Grid.SetColumn(t, column);
            heads.Children.Add(t);
        }

        foot.SetResourceReference(StyleProperty, "Small");
        foot.Margin = new Thickness(12, 4, 12, 5);
        foot.Text = Source;
        foot.ToolTip =
            "Claude writes these figures to its own files now and then, mostly while its usage page or tray menu "
                + "is open. Twinstance reads them; it never contacts Anthropic. "
                + "For the live figure, open Settings > Usage in Claude.";
        var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = heads };
        line.SetResourceReference(Border.BorderBrushProperty, "Line");
        var scroll = new ScrollViewer
        {
            Content = list,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false
        };

        // Keep the headings above their columns when the scroll bar takes some width.
        scroll.ScrollChanged += (_, _) =>
            heads.Margin = new Thickness(12, 0, 8 + scroll.ActualWidth - scroll.ViewportWidth, 0);
        var root = new DockPanel();
        foreach (var (e, dock) in new (UIElement, Dock)[] { (bar, Dock.Top), (line, Dock.Top), (foot, Dock.Bottom) })
        {
            DockPanel.SetDock(e, dock);
            root.Children.Add(e);
        }
        root.Children.Add(scroll);
        Content = root;
        Theme.Fit(this, root);

        SourceInitialized += (_, _) => Theme.TitleBar(this);
        hub.Changed += Refresh;
        Closed += (_, _) => hub.Changed -= Refresh;
        KeyDown += (_, e) =>
        {
            // 1 to 9 open an instance, as in the earlier picker.
            var n =
                e.Key is >= Key.D1 and <= Key.D9 ? e.Key - Key.D0
                : e.Key is >= Key.NumPad1 and <= Key.NumPad9 ? e.Key - Key.NumPad0
                : 0;
            if (n > 0 && Keyboard.Modifiers == ModifierKeys.None && hub.Store.Find(n.ToString()) is { } i)
                app.Open(i);
            if (e.Key == Key.F5) _ = hub.RefreshAsync(true);
        };
        Rebuild();
    }

    public void Say(string text)
    {
        Theme.Announce(foot, text);
        sayUntil = DateTime.UtcNow.AddSeconds(12);
    }

    private void AddOne()
    {
        var dialog = new EditDialog(hub, null) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result != null) Begin(dialog.Result);
    }

    private async void Begin(Instance instance)
    {
        await hub.RefreshAsync();
        Rebuild();
        app.Open(instance);
    }

    /// <summary>Fills the list again, after instances were added, renamed or removed.</summary>
    public void Rebuild()
    {
        list.Children.Clear();
        rows.Clear();
        if (ClaudeInstall.Find(hub.Env) is not { } claude)
        {
            list.Children.Add(
                Note("Claude Desktop is not installed for this Windows account.", "Get Claude Desktop", () =>
                    Process.Start(new ProcessStartInfo("https://claude.com/download") { UseShellExecute = true })
                        ?.Dispose()));
        }
        else if (claude.IgnoresDataFolder)
        {
            list.Children.Add(
                Note(
                    $"Claude {claude.Version} has a fault that opens your normal account in every window. "
                        + "Update Claude before opening another one.",
                    null,
                    null));
        }
        foreach (var instance in hub.Store.Instances)
        {
            var row = new RowView(
                app,
                hub,
                hub.States.FirstOrDefault(s => s.Instance == instance) ?? new InstanceState { Instance = instance });
            rows[instance.Id] = row;
            list.Children.Add(row);
        }
        if (hub.Store.Instances.Count == 1)
        {
            list.Children.Add(
                Note(
                    "Use a second Claude account at the same time, in its own window. "
                        + "Your normal Claude stays as it is.",
                    "Set up Claude 2",
                    () => app.Try(() => Begin(hub.Add("", true)))));
        }
        Refresh();
    }

    private Border Note(string text, string? action, Action? run)
    {
        var words = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(44, 0, 16, 0)
        };
        var panel = new DockPanel();
        if (action != null)
        {
            var b = new Button
            {
                Content = action,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            b.SetResourceReference(StyleProperty, "Primary");
            b.Click += (_, _) => run!();
            DockPanel.SetDock(b, Dock.Right);
            panel.Children.Add(b);
        }
        panel.Children.Add(words);
        var box = new Border
        {
            Padding = new Thickness(12, 14, 8, 14),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = panel
        };
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        box.SetResourceReference(Border.BackgroundProperty, "Surface");
        return box;
    }

    private void Refresh()
    {
        if (hub.States.Count > 0 && !hub.States.Select(s => s.Instance.Id).SequenceEqual(rows.Keys))
        {
            if (hub.Store.Instances.Count != rows.Count)
            {
                Rebuild();
                return;
            }
        }
        foreach (var state in hub.States)
            if (rows.TryGetValue(state.Instance.Id, out var row)) row.Refresh(state);
        links.Content = LinkRouter.IsDefault ? "Sign-in links: on" : "Set up sign-in links";
        links.ToolTip = LinkRouter.IsDefault
            ? "Claude links open in the window you choose."
            : "Without this, links in your browser always open your normal Claude.";
        if (foot.Text != Source && DateTime.UtcNow > sayUntil) foot.Text = Source;
    }
}
