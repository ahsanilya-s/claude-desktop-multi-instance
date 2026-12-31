using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>
/// Every conversation on this PC, whose it is and who may read it. One slim bar on top and one below; the list has the
/// rest. The buttons act on the selected line.
/// </summary>
internal sealed class WorkWindow : Window
{
    private enum View { Work, Shared, Tasks }

    private static readonly GridLength[] WorkColumns = {
        new(2.4, GridUnitType.Star),
        new(1.15, GridUnitType.Star),
        new(1, GridUnitType.Star),
        new(96),
        new(1, GridUnitType.Star)
    };

    private static readonly GridLength[] SharedColumns = {
        new(1.2, GridUnitType.Star),
        new(1.2, GridUnitType.Star),
        new(2, GridUnitType.Star),
        new(130),
        new(120)
    };

    private static readonly GridLength[] TaskColumns = {
        new(76),
        new(3, GridUnitType.Star),
        new(1, GridUnitType.Star),
        new(1.2, GridUnitType.Star),
        new(1.2, GridUnitType.Star)
    };

    private readonly App app;
    private readonly Hub hub;
    private View view = View.Work;
    private List<Conversation> all = new();
    private string shown = "";
    private bool busy, loaded;
    private DateTime sayUntil;
    private object? removed;
    private readonly ListBox list = new();
    private readonly Grid heads = new() { Height = 24 };
    private readonly TextBox find = new() { Width = 210, MaxLength = 100 };
    private readonly TextBlock foot = new(), hint = new();
    private readonly StackPanel actions = new() { Orientation = Orientation.Horizontal };
    private readonly Button plugin = new();
    private readonly Dictionary<View, RadioButton> tabs = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(10) };

    /// <summary>A line in the list: its words, what it stands for, and what it reads as.</summary>
    private sealed class Row
    {
        public string Key = "";
        public string[] Cells = new string[0];
        public object? Of;
        public string Tip = "";
        public bool Head, Now, Dim;
    }

    public WorkWindow(App app, Hub hub, string search = "")
    {
        this.app = app;
        this.hub = hub;
        Title = "Shared work - Twinstance";
        Width = 1060;
        Height = 520;
        MinWidth = 780;
        MinHeight = 260;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Page");
        SetResourceReference(ForegroundProperty, "Text");
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Twinstance;component/Assets/app.ico"));
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        var bar = new DockPanel { Margin = new Thickness(12, 6, 8, 6), LastChildFill = false };
        foreach (var (v, text) in new[]
        {
            (View.Work, "Conversations"),
            (View.Shared, "Who may read"),
            (View.Tasks, "Notes and tasks")
        })
        {
            var t = new RadioButton { GroupName = "view", Content = text, IsChecked = v == View.Work };
            t.SetResourceReference(StyleProperty, "Tab");
            t.Checked += (_, _) =>
            {
                view = v;
                shown = "";
                Fill();
            };
            tabs[v] = t;
            bar.Children.Add(t);
        }
        var box = new Grid { Margin = new Thickness(10, 0, 0, 0) };
        box.Children.Add(find);
        hint.Text = "Find a title, folder or account";
        hint.IsHitTestVisible = false;
        hint.Margin = new Thickness(9, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.SetResourceReference(StyleProperty, "Small");
        box.Children.Add(hint);
        bar.Children.Add(box);
        AutomationProperties.SetName(find, "Find a title, folder or account");
        find.TextChanged += (_, _) =>
        {
            hint.Visibility = find.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            Fill();
        };
        plugin.Click += (_, _) =>
        {
            new PluginDialog(app, hub) { Owner = this }.ShowDialog();
            Buttons();
        };
        DockPanel.SetDock(plugin, Dock.Right);
        bar.Children.Add(plugin);

        var line = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 1),
            Child = heads,
            Padding = new Thickness(12, 0, 20, 0)
        };
        line.SetResourceReference(Border.BorderBrushProperty, "Line");
        var under = new DockPanel { Margin = new Thickness(12, 6, 8, 6) };
        DockPanel.SetDock(actions, Dock.Right);
        under.Children.Add(actions);
        foot.SetResourceReference(StyleProperty, "Small");
        foot.VerticalAlignment = VerticalAlignment.Center;
        foot.Margin = new Thickness(0, 0, 12, 0);
        under.Children.Add(foot);
        var edge = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = under };
        edge.SetResourceReference(Border.BorderBrushProperty, "Line");
        var root = new DockPanel();
        foreach (var (e, dock) in new (UIElement, Dock)[] { (bar, Dock.Top), (line, Dock.Top), (edge, Dock.Bottom) })
        {
            DockPanel.SetDock(e, dock);
            root.Children.Add(e);
        }
        AutomationProperties.SetName(list, "Conversations");
        root.Children.Add(list);
        Content = root;
        Theme.Fit(this, root);

        list.SelectionChanged += (_, _) => Buttons();

        // The mouse acts on the line below it, not on the one chosen before.
        bool On(RoutedEventArgs e)
        {
            if (e.OriginalSource is not DependencyObject o
                || ItemsControl.ContainerFromElement(list, o) is not ListBoxItem i)
            {
                return false;
            }
            i.IsSelected = true;
            return true;
        }

        list.MouseDoubleClick += (_, e) =>
        {
            if (On(e) && Chosen is Conversation c) Continue(c, list, PlacementMode.MousePoint);
        };
        list.PreviewMouseRightButtonUp += (_, e) =>
        {
            if (On(e) && Chosen is Conversation c) Continue(c, list, PlacementMode.MousePoint);
        };
        list.KeyDown += (_, e) =>
        {
            if (e.Key == (view == View.Work ? Key.Enter : Key.Delete)
                && actions.Children.OfType<Button>().LastOrDefault() is { IsEnabled: true } b)
            {
                b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) Load();
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) find.Focus();
            if (e.Key == Key.Escape && find.Text.Length > 0)
            {
                find.Text = "";
                e.Handled = true;
            }
        };
        SourceInitialized += (_, _) => Theme.TitleBar(this);
        Activated += (_, _) => { if (loaded) Load(); };
        Loaded += (_, _) =>
        {
            Load();
            timer.Start();
            list.Focus();
        };
        timer.Tick += (_, _) => { if (IsVisible && WindowState != WindowState.Minimized) Load(); };
        void Changed() => Dispatcher.BeginInvoke(new Action(Fill));
        hub.Work.Sharing.Changed += Changed;
        Closed += (_, _) =>
        {
            timer.Stop();
            hub.Work.Sharing.Changed -= Changed;
        };
        find.Text = search;
        Fill();
    }

    public void Search(string text)
    {
        tabs[View.Work].IsChecked = true;
        find.Text = text;
    }

    private object? Chosen => (list.SelectedItem as FrameworkElement)?.Tag is Row r ? r.Of : null;

    private void Say(string text)
    {
        Theme.Announce(foot, text);
        sayUntil = DateTime.UtcNow.AddSeconds(15);
    }

    /// <summary>The same after a change, which counts only when it is on the disk.</summary>
    private void Did(string text) => Say(
        hub.Work.Sharing.Unsaved is { Length: > 0 } why
            ? $"This could not be saved, so it is lost when Twinstance closes: {why}"
            : text);

    /// <summary>Reads the list again, away from the window's own thread: the first time it can take a second.</summary>
    private async void Load()
    {
        if (busy) return;
        busy = true;
        try
        {
            all = await Task.Run(hub.Work.All);
            loaded = true;
            Fill();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Say("The conversations could not be read: " + e.Message);
        }
        finally
        {
            busy = false;
        }
    }

    // ---- lines

    private IEnumerable<Row> Rows()
    {
        var work = hub.Work;
        var now = DateTime.UtcNow;

        string Project(string dir) =>
            dir.Length == 0 ? "All projects" : Path.GetFileName(dir) is { Length: > 0 } n ? n : dir;

        if (view == View.Work)
        {
            Row Make(Conversation c, bool open)
            {
                var active = work.List.Active(c);
                var readers = string.Join(", ", work.ReadersOf(c));
                return new Row
                {
                    Key = c.Id,
                    Of = c,
                    Now = active,
                    Dim = !open,
                    Cells = new[]
                    {
                        !open ? "(title not shown)" : c.Title.Length > 0 ? c.Title : "(no title)",
                        work.Name(c.Owner),
                        Project(c.Root) + (c.Cowork ? " (Cowork)" : ""),
                        active ? "active now" : Wording.Ago(c.LastUtc, now),
                        readers.Length > 0 ? readers : "-"
                    },
                    Tip = (open ? c.Title + "\n" : "")
                        + $"{work.Full(c.Owner)}\n{c.Folder}{(open && c.Detail.Length > 0 ? "\n" + c.Detail : "")}"
                };
            }

            var parts = all.Where(c => !c.Archived).ToLookup(work.Shown);
            foreach (var c in parts[true]) yield return Make(c, true);

            // Several people can take turns on one PC. What the others work on is theirs to show.
            if (parts[false].Any())
            {
                yield return new Row
                {
                    Key = "h",
                    Head = true,
                    Cells = new[] { $"Accounts that are not signed in here now ({parts[false].Count()})" }
                };
            }
            foreach (var c in parts[false]) yield return Make(c, false);
            yield break;
        }
        if (view == View.Shared)
        {
            // Turned round first, so that of two with the same time the newer one comes first.
            var reads = work.Sharing.Readings
                .Where(r => r.Owner != r.Reader)
                .Reverse()
                .OrderByDescending(r => r.AtUtc)
                .ToList();
            foreach (var g in work.Sharing.Grants.AsEnumerable().Reverse().OrderByDescending(g => g.AtUtc))
            {
                var last = reads.FirstOrDefault(r =>
                    r.Reader == g.Reader
                    && r.Owner == g.Owner
                    && (g.Conversation.Length == 0 || r.Conversation == g.Conversation));
                var open = work.SignedIn(g.Owner) || work.SignedIn(g.Reader);
                yield return new Row
                {
                    Key = $"g{g.Owner}{g.Reader}{g.Project}{g.Conversation}",
                    Of = g,
                    Dim = !open,
                    Cells = new[]
                    {
                        work.Name(g.Reader),
                        work.Name(g.Owner),
                        g.Conversation.Length > 0
                            ? open ? $"\"{g.Title}\"" : "(title not shown)"
                            : g.Project.Length > 0 ? $"All in {Project(g.Project)}"
                            : "Everything, in all projects",
                        "allowed " + Wording.Ago(g.AtUtc, now),
                        last == null ? "not used yet" : "read " + Wording.Ago(last.AtUtc, now)
                    },
                    Tip = $"{work.Full(g.Reader)} may read work of {work.Full(g.Owner)}"
                        + (g.Project.Length > 0 ? "\n" + g.Project : "")
                };
            }
            if (reads.Count > 0)
                yield return new Row { Key = "h", Head = true, Cells = new[] { "What was read" } };
            foreach (var r in reads)
            {
                var open = all.FirstOrDefault(c => c.Id == r.Conversation) is { } c
                    ? work.Shown(c)
                    : work.SignedIn(r.Owner);
                var title = open ? $"\"{r.Title}\"" : "(title not shown)";
                yield return new Row
                {
                    Key = $"r{r.AtUtc.Ticks}",
                    Of = r,
                    Dim = !open,
                    Cells = new[] { work.Name(r.Reader), work.Name(r.Owner), title, r.What, Wording.Ago(r.AtUtc, now) },
                    Tip = $"{r.What} of {title}, about {Words.About(r.Tokens)} tokens, {Wording.When(r.AtUtc, now)}"
                };
            }
            yield break;
        }

        // Without its text a line says only that there is something, and nothing can be done with it here.
        const string Closed = "(text not shown: that account is not signed in here now)";
        foreach (var j in work.Sharing.Jobs
                .OrderBy(j => j.Done)
                .ThenByDescending(j => j.AtUtc)
                .ThenByDescending(j => j.Number))
        {
            var open = work.Shown(j.Owner, j.Project);
            yield return new Row
            {
                Key = $"j{j.Owner}{j.Project}{j.Number}",
                Of = open ? j : null,
                Dim = !open,
                Cells = new[]
                {
                    $"Task {j.Number}",
                    open ? Words.OneLine(j.Text) : Closed,
                    Project(j.Project),
                    work.Name(j.Owner),
                    j.Done
                        ? "done " + Wording.Ago(j.DoneUtc, now)
                        : j.Taken ? "taken by " + work.Name(j.TakenBy)
                        : "free"
                },
                Tip = !open ? "" : j.Text + (j.Result.Length > 0 ? "\n\nResult: " + j.Result : "")
            };
        }
        foreach (var n in work.Sharing.Notes.OrderByDescending(n => n.AtUtc).ThenByDescending(n => n.Number))
        {
            var open = work.Shown(n.Owner, n.Project);
            yield return new Row
            {
                Key = $"n{n.Number}",
                Of = open ? n : null,
                Dim = !open,
                Cells = new[]
                {
                    $"Note {n.Number}",
                    open ? Words.OneLine(n.Text) : Closed,
                    Project(n.Project),
                    work.Name(n.Owner),
                    Wording.Ago(n.AtUtc, now)
                },
                Tip = open ? n.Text : ""
            };
        }
    }

    private void Fill()
    {
        var wanted = find.Text.Trim();
        var rows = Rows()
            .Where(r =>
                r.Head
                || wanted.Length == 0
                || wanted.Split(' ')
                    .All(w => (string.Join(" ", r.Cells) + " " + r.Tip).IndexOf(
                        w,
                        StringComparison.CurrentCultureIgnoreCase) >= 0))
            .ToList();

        // a heading with nothing below it
        for (var k = rows.Count - 1; k >= 0; k--)
            if (rows[k].Head && (k == rows.Count - 1 || rows[k + 1].Head)) rows.RemoveAt(k);
        var columns = view == View.Work ? WorkColumns : view == View.Shared ? SharedColumns : TaskColumns;
        var sign = view + string.Join("\n", rows.Select(r => r.Key + string.Join("|", r.Cells)));
        if (sign != shown)
        {
            var before = (list.SelectedItem as FrameworkElement)?.Tag as Row;
            shown = sign;
            Heads(columns);

            // Lines are light and only drawn when they come into view, so the whole list can be filled at once.
            list.Items.Clear();
            foreach (var r in rows) list.Items.Add(Make(r, columns));
            var again = list.Items.OfType<FrameworkElement>().FirstOrDefault(e => ((Row)e.Tag).Key == before?.Key)
                ?? list.Items.OfType<FrameworkElement>().FirstOrDefault(e => !((Row)e.Tag).Head);
            list.SelectedItem = again;
        }
        tabs[View.Shared].Content = hub.Work.Sharing.Grants.Count is > 0 and var n
            ? $"Who may read ({n})"
            : "Who may read";
        Buttons();
    }

    private void Heads(GridLength[] columns)
    {
        heads.Children.Clear();
        heads.ColumnDefinitions.Clear();
        var names =
            view == View.Work ? new[] { "Conversation", "Account", "Project", "Last used", "May be read by" }
            : view == View.Shared ? new[] { "Who may read", "Whose work", "What", "", "" }
            : new[] { "", "Text", "Project", "From", "State" };
        for (var n = 0; n < columns.Length; n++)
        {
            heads.ColumnDefinitions.Add(new ColumnDefinition { Width = columns[n] });
            var t = new TextBlock { Text = names[n], VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(StyleProperty, "Small");
            Grid.SetColumn(t, n);
            heads.Children.Add(t);
        }
    }

    private static FrameworkElement Make(Row r, GridLength[] columns)
    {
        var line = new Grid { Height = 27, Tag = r, ToolTip = r.Tip.Length > 0 ? r.Tip : null };
        if (r.Head)
        {
            var t = new TextBlock
            {
                Text = r.Cells[0],
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 3)
            };
            t.SetResourceReference(StyleProperty, "Small");
            line.Children.Add(t);
            line.IsEnabled = false;
            return line;
        }
        for (var n = 0; n < columns.Length; n++)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = columns[n] });
            var t = new TextBlock
            {
                Text = r.Cells[n],
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            if (r.Now && n == 3) t.FontWeight = FontWeights.SemiBold;
            if (r.Dim && r.Cells[n].StartsWith("(", StringComparison.Ordinal))
                t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            Grid.SetColumn(t, n);
            line.Children.Add(t);
        }
        AutomationProperties.SetName(line, string.Join(", ", r.Cells.Where(c => c.Length > 1)));
        return line;
    }

    // ---- what can be done with the selected line

    private void Buttons()
    {
        actions.Children.Clear();
        var on = hub.Plugin.IsOn;
        plugin.Content = on ? "In Claude: on" : "Add to Claude";
        plugin.SetResourceReference(StyleProperty, on ? "Quiet" : "Primary");
        plugin.ToolTip = on
            ? "The request /twinstance works in the Code tab."
            : "Teaches the Code tab the request /twinstance, so a conversation can ask for shared work itself.";

        Button Act(string text, Action run, bool enabled = true, bool primary = false)
        {
            var b = new Button { Content = text, Margin = new Thickness(6, 0, 0, 0), IsEnabled = enabled };
            if (primary) b.SetResourceReference(StyleProperty, "Primary");
            b.Click += (_, _) => app.Try(run);
            actions.Children.Add(b);
            return b;
        }

        var chosen = Chosen;
        var rest = "";
        if (view == View.Work)
        {
            var c = chosen as Conversation;
            Act("Share...", () => Share(c!), c != null);
            Button go = null!;
            go = Act("Continue in...", () => Continue(c!, go, PlacementMode.Top), c != null, on);
            rest =
                !loaded ? "Reading the conversations..."
                : list.Items.Count == 0
                    ? find.Text.Length > 0
                        ? "Nothing fits."
                        : "No conversations of the Code tab or Cowork on this PC yet. "
                            + "Chats in the Chat tab are stored at Anthropic, not here."
                : "Nothing is shared until you allow it. Twinstance reads Claude's files on this PC and sends nothing.";
        }
        else if (view == View.Shared)
        {
            Act(
                "Stop sharing",
                () =>
                {
                    var g = (Grant)Chosen!;
                    var who = hub.Work.Name(g.Reader);
                    hub.Work.Sharing.Stop(x =>
                        x.Owner == g.Owner
                        && x.Reader == g.Reader
                        && x.Project == g.Project
                        && x.Conversation == g.Conversation);
                    Did($"Stopped. {who} gets nothing more of it. What it read before stays in its conversations.");
                },
                chosen is Grant);
            rest = list.Items.Count == 0
                ? "Nothing is shared. Choose a conversation and press Share, or say \"/twinstance share\" in Claude."
                : "Stopping counts from the next read on.";
        }
        else
        {
            if (removed != null)
            {
                Act("Put it back", () =>
                {
                    var back = removed;
                    removed = null;
                    hub.Work.Sharing.Restore(back);
                });
            }
            if (chosen is Job { Done: false } j)
            {
                if (j.Taken) Act("Make it free again", () => hub.Work.Sharing.Free(j));
                Act("Mark as done", () => hub.Work.Sharing.Finish(j, "", "", ""));
            }
            Act(
                "Remove",
                () =>
                {
                    removed = chosen;
                    if (chosen is Job x)
                        hub.Work.Sharing.Remove(x);
                    else if (chosen is Note n)
                        hub.Work.Sharing.Remove(n);
                },
                chosen != null);
            rest = list.Items.Count == 0
                ? "None yet. In Claude: \"/twinstance add TEXT\" makes a task, \"/twinstance note TEXT\" a note."
                : "Every account that may read a project gets its notes and open tasks.";
        }
        if (DateTime.UtcNow > sayUntil)
        {
            foot.Text = hub.Work.Sharing.Unread.Length > 0
                ? "Twinstance cannot read its permissions, notes and tasks right now, because another program "
                    + "holds their file. Until it can, nothing counts as shared."
                : rest;
        }
    }

    private void Share(Conversation c)
    {
        var others = hub.Work.Accounts(all).Where(k => k != c.Owner).ToList();
        if (others.Count == 0)
        {
            app.Message("There is no other account on this PC yet. Add a Claude and sign in there first.");
            return;
        }
        var q = new Consent
        {
            Owner = c.Owner,
            Readers = others,
            Reader = others.Count == 1 ? others[0] : "",
            Item = c,
            Project = c.Root,
            Offered = true,
            Reach = Reach.Conversation
        };
        var d = new ConsentDialog(hub.Work, q) { Owner = this };
        d.ShowDialog();
        if (!d.Allowed) return;
        hub.Work.Allow(q);
        Did($"{hub.Work.Name(q.Reader)} may read it now. There: /twinstance continue {c.Code}");
    }

    /// <summary>
    /// Offers the Claudes it can go on in. Claude then opens a new conversation with the request filled in;
    /// the person sends it.
    /// </summary>
    private void Continue(Conversation c, UIElement at, PlacementMode place)
    {
        var menu = new ContextMenu { PlacementTarget = at, Placement = place };
        foreach (var s in hub.States)
        {
            var m = new MenuItem
            {
                Header = s.Instance.Title.Replace("_", "__")
                    + (s.Email.Length > 0 ? $" ({s.Email.Replace("_", "__")})" : "")
                    + (!s.SignedIn ? ", signed out" : s.Account!.Key == c.Owner ? ", the same account" : ""),
                IsEnabled = s.SignedIn
            };
            m.Click += (_, _) => Hand(c, s);
            menu.Items.Add(m);
        }
        var copy = new MenuItem { Header = "_Copy the request instead" };
        copy.Click += (_, _) =>
        {
            if (app.Try(() => Clipboard.SetText($"/twinstance continue {c.Code}")))
                Say("Copied. Paste it into a conversation of the Code tab.");
        };
        menu.Items.Add(new Separator());
        menu.Items.Add(copy);
        menu.IsOpen = true;
    }

    private async void Hand(Conversation c, InstanceState to)
    {
        if (!c.Cowork && !hub.Plugin.IsOn && new PluginDialog(app, hub, true) { Owner = this }.ShowDialog() != true)
            return;
        var reader = to.Account!.Key;
        if (!hub.Work.Sharing.May(reader, c))
        {
            var q = new Consent
            {
                Owner = c.Owner,
                Reader = reader,
                Item = c,
                Project = c.Root,
                Reach = Reach.Conversation
            };
            var d = new ConsentDialog(hub.Work, q) { Owner = this };
            d.ShowDialog();
            if (!d.Allowed || !app.Try(() => hub.Work.Allow(q))) return;
        }
        var link = await Task.Run(() => hub.Work.Handover(c, reader));
        if (link == null)
        {
            app.Message("The text of this conversation is no longer on this PC, or it does not fit into a link.");
            return;
        }
        if (app.Try(() => hub.Hand(to.Instance, link)))
        {
            Say(
                $"{to.Instance.Title} opens a new conversation with the request filled in. "
                    + "Confirm the folder if it asks, then press Enter there.");
        }
    }
}
