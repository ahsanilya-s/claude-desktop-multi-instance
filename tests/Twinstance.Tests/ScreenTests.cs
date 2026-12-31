using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Twinstance.Core;
using Twinstance.UI;

namespace Twinstance.Tests;

/// <summary>Builds every window off-screen with made-up data, checks it, and saves pictures if asked to.</summary>
public static class ScreenTests
{
    private static App? app;
    private static Hub? hub;

    private static (App, Hub) Make(int extra, bool claude = true)
    {
        hub = new Hub(AppEnv.Sandbox(Runner.Root));
        hub.Store.Settings.DesktopShortcuts = false;

        // A stand-in for Claude, so the windows look the same on a PC without it. It is never started.
        if (claude)
        {
            var exe = Path.Combine(hub.Env.Local, @"AnthropicClaude\app-20.3155.1\claude.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
            File.Copy(typeof(App).Assembly.Location, exe, true);
        }
        foreach (var label in new[] { "Work", "Client", "Research" }.Take(extra)) hub.Add(label, true);
        if (Runner.PlainIcons)
        {
            foreach (var i in hub.Store.Instances)
            {
                using var plain = Icons.Plain();
                Directory.CreateDirectory(hub.Env.IconDir);
                File.WriteAllBytes(
                    Path.Combine(
                        hub.Env.IconDir,
                        $"claude-{i.Number}{i.Color.Replace("#", "-").ToLowerInvariant()}.ico"),
                    Icons.Build(plain, i.IsMain ? "" : i.Number.ToString(), i.Color));
            }
        }
        if (app == null) app = new App(hub, "test", App.ForTests);
        Theme.Apply(app, "light");
        return (app, hub);
    }

    private static void Fill(Hub h)
    {
        var now = DateTime.UtcNow;
        var states = new List<InstanceState>();
        var n = 0;
        foreach (var i in h.Store.Instances)
        {
            var s = new InstanceState
            {
                Instance = i,
                Folder = @"C:\Users\you\AppData\Local\Claude-Data\twinstance-" + i.Number
            };
            n++;
            if (n != 4)
            {
                s.Account = new Account { Id = "a" + n, Org = "o", SignedIn = true };
                s.Email = new[] { "you@example.com", "you@work.example", "projects@client.example" }[n - 1];
                s.Pid = n < 3 ? n : null;
            }
            if (n == 1)
            {
                for (var k = 0; k < 9; k++)
                {
                    s.Usage.History.Add(new UsageSample
                    {
                        TakenUtc = now.AddHours(-150 + k * 18.7),
                        FiveHour = 12 + k * 7 % 60,
                        Weekly = k < 4 ? 40 + k * 9 : 6 + (k - 4) * 8
                    });
                }
            }
            if (n == 2)
            {
                s.Usage.History.Add(new UsageSample { TakenUtc = now.AddMinutes(-25), FiveHour = 86, Weekly = 61 });
            }
            if (n == 3)
            {
                s.Usage.History.Add(new UsageSample { TakenUtc = now.AddHours(-30), FiveHour = 44, Weekly = 72 });
                s.Usage.Hits.Add(new LimitHit
                {
                    Kind = LimitKind.Weekly,
                    HitUtc = now.AddHours(-2),
                    ResetUtc = now.AddHours(31)
                });
            }
            states.Add(s);
        }
        typeof(Hub).GetProperty("States")!.SetValue(h, states);
    }

    /// <summary>Shows the window where nobody sees it.</summary>
    private static void Open(Window w)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.ShowActivated = false;
        w.ShowInTaskbar = false;
        w.Left = w.Top = -9000;
        w.Loaded += (_, _) => { w.Left = w.Top = -9000; };
        w.Show();
    }

    private static void Look(Window w, string name, Action<Window>? then = null, double? width = null)
    {
        if (width != null) w.Width = width.Value;
        Open(w);
        try
        {
            Settle();
            then?.Invoke(w);
            Settle();
            var root = (FrameworkElement)w.Content;
            foreach (var b in All<Button>(root).Where(b => b.IsVisible))
                Check.True(Name(b).Length > 0, $"{name}: every button has a name for screen readers");
            foreach (var t in All<TextBlock>(root).Where(t => t.IsVisible && t.TextWrapping == TextWrapping.Wrap))
                Check.True(t.ActualHeight > 0 || Texts.Whole(t).Length == 0, $"{name}: text is laid out");
            foreach (var fault in Texts.Faults(w, root)) Check.True(false, $"{name}: {fault}");
            if (Runner.Shots == null) return;
            var bitmap = new RenderTargetBitmap(
                (int)Math.Ceiling(root.ActualWidth * 1.5),
                (int)Math.Ceiling(root.ActualHeight * 1.5),
                144,
                144,
                PixelFormats.Pbgra32);
            var paint = new DrawingVisual();
            using (var g = paint.RenderOpen())
            {
                g.DrawRectangle(w.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                g.DrawRectangle(
                    new VisualBrush(root)
                    {
                        ViewboxUnits = BrushMappingMode.Absolute,
                        Viewbox = new Rect(0, 0, root.ActualWidth, root.ActualHeight)
                    },
                    null,
                    new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            }
            bitmap.Render(paint);
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(bitmap));
            using var f = File.Create(Path.Combine(Runner.Shots, name + ".png"));
            e.Save(f);
        }
        finally
        {
            w.Close();
            Settle();
        }
    }

    private static void Settle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static string Name(Button b) => AutomationProperties.GetName(b) is { Length: > 0 } n
        ? n
        : b.Content as string ?? (b.Content is TextBlock t && t.Inlines.Count > 1 ? "text" : "");

    private static bool Says(Window w, string what) =>
        All<TextBlock>((DependencyObject)w.Content).Any(t => t.IsVisible && Texts.Whole(t).Contains(what));

    private static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            if (c is T t) yield return t;
            foreach (var x in All<T>(c)) yield return x;
        }
    }

    public static void Dashboard_light_and_dark()
    {
        var (a, h) = Make(3);
        Fill(h);
        Look(new MainWindow(a, h), "dashboard-light", w =>
        {
            Check.Equal(4, All<RowView>((DependencyObject)w.Content).Count());
            var rows = All<RowView>((DependencyObject)w.Content).Sum(r => r.ActualHeight);
            Check.True(rows / 4 < 66, $"rows stay compact, now {rows / 4}");
            var m = All<Meter>((DependencyObject)w.Content).First();
            Check.True(
                System.Windows.Automation.Peers.UIElementAutomationPeer
                    .CreatePeerForElement(m)
                    .GetName()
                    .Contains("five-hour limit"),
                "limits are named for screen readers");
            var top = All<RowView>((DependencyObject)w.Content)
                .First()
                .TransformToAncestor((Visual)w.Content)
                .Transform(new Point()).Y;
            Check.True(top < 75, $"the list starts near the top, at {top}");
        });
        Look(new MainWindow(a, h), "dashboard-history", w => All<Button>((DependencyObject)w.Content)
            .First(b => AutomationProperties.GetName(b).Contains("usage history"))
            .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
        Theme.Apply(a, "dark");
        Look(new MainWindow(a, h), "dashboard-dark");
        Look(
            new MainWindow(a, h),
            "dashboard-history-dark",
            w => All<Button>((DependencyObject)w.Content)
                .First(b => AutomationProperties.GetName(b).Contains("usage history"))
                .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)),
            820);
    }

    public static void Without_Claude_the_dashboard_says_so()
    {
        var (a, h) = Make(1, false);
        Fill(h);
        var missing = ClaudeInstall.Find(h.Env) == null; // depends on the PC
        Look(new MainWindow(a, h), "no-claude", w => Check.Equal(
            missing,
            All<Button>((DependencyObject)w.Content).Any(b => b.Content as string == "Get Claude Desktop"),
            "offers Claude Desktop only when it is missing"));
    }

    public static void First_start_offers_one_click_set_up()
    {
        var (a, h) = Make(0);
        Fill(h);
        Look(new MainWindow(a, h), "first-start", w => Check.True(
            All<Button>((DependencyObject)w.Content).Any(b => b.Content as string == "Set up Claude 2"),
            "one button sets up Claude 2"));
    }

    // ---- shared work

    /// <summary>Made-up conversations for the Claudes of the app, with a few permissions, notes and tasks.</summary>
    private static (App, Hub, WorkTests.Pc) Talks()
    {
        var (a, h) = Make(2);
        Fill(h);
        var pc = new WorkTests.Pc(h);
        string Key(int claude) => h.States[claude - 1].Account!.Key;

        void Talk(int claude, string project, string title, double hours, bool done = true)
        {
            var t = new WorkTests.Talk(pc.Folder(project), DateTime.UtcNow.AddHours(-hours)).Person(title);
            pc.Add(
                claude,
                Key(claude),
                title,
                done
                    ? t.Claude("Done.")
                    : t.Claude("Working on it.", "tool_use").Tool("Edit", new { file_path = @"C:\code\a.ts" }));
        }

        Talk(1, "shop-website", "Checkout page with refunds", 0.04, false);
        Talk(2, "shop-website", "Product search answers slowly", 0.9);
        Talk(1, "invoice-app", "Invoice as a PDF, two languages", 3);
        Talk(3, "field-survey", "Clean the survey answers", 5);
        Talk(1, "shop-website", "Order mails arrive twice", 21);
        Talk(2, "invoice-app", "Move the tax table to its own file", 26);
        Talk(1, "shop-website", "Pictures load too late on phones", 30);
        Talk(3, "field-survey", "Map of all villages", 49);
        Talk(1, "invoice-app", "Reminder three days before the due date", 52);
        Talk(2, "shop-website", "Write tests for the basket", 75);
        Talk(1, "shop-website", "Upgrade to the new payment library", 80);
        Talk(3, "field-survey", "Form in Urdu, right to left", 98);
        Talk(1, "notes", "Plan for the spring release", 120);
        Talk(2, "invoice-app", "Why is the total one rupee off?", 141);
        Talk(1, "shop-website", "Move the site to the new server", 190);
        Talk(2, "shop-website", "First look at the code", 260);
        h.Work.Sharing.Allow(new Grant
        {
            Owner = Key(1),
            Reader = Key(2),
            Project = pc.Folder("shop-website"),
            AtUtc = DateTime.UtcNow.AddDays(-2)
        });
        h.Work.Sharing.Allow(new Grant
        {
            Owner = Key(2),
            Reader = Key(1),
            Project = pc.Folder("shop-website"),
            AtUtc = DateTime.UtcNow.AddDays(-2)
        });
        var one = h.Work.All().First(c => c.Title.StartsWith("Invoice as"));
        h.Work.Sharing.Allow(new Grant
        {
            Owner = Key(1),
            Reader = Key(3),
            Conversation = one.Id,
            Title = one.Title,
            AtUtc = DateTime.UtcNow.AddHours(-1)
        });
        foreach (var (title, reader, what, tokens, hours) in new[]
        {
            ("Order mails arrive twice", 2, "brief", 1900, 20.0),
            ("Product search answers slowly", 1, "brief", 1400, 0.6),
            ("Order mails arrive twice", 2, "request 4", 420, 19.5)
        })
        {
            var c = h.Work.All().First(x => x.Title == title);
            h.Work.Sharing.Read(new Reading
            {
                Reader = Key(reader),
                Owner = c.Owner,
                Conversation = c.Id,
                Title = c.Title,
                What = what,
                Tokens = tokens,
                AtUtc = DateTime.UtcNow.AddHours(-hours)
            });
        }
        h.Work.Sharing.AddNote(
            Key(1),
            pc.Folder("shop-website"),
            "Prices are always whole rupees; the tax has its own line.");
        h.Work.Sharing.AddNote(Key(2), pc.Folder("shop-website"), "The test server is restarted every night at two.");
        h.Work.Sharing.AddJob(Key(1), pc.Folder("shop-website"), "Write the page about returns");
        var job = h.Work.Sharing.AddJob(Key(1), pc.Folder("shop-website"), "Check the basket on a small phone");
        h.Work.Sharing.Take(job, Key(2), "local_x");

        // As on a machine with a coarse clock: written at the same time, the newest still comes first.
        var at = DateTime.UtcNow;
        foreach (var j in h.Work.Sharing.Jobs) j.AtUtc = at;
        foreach (var n in h.Work.Sharing.Notes) n.AtUtc = at;
        return (a, h, pc);
    }

    private static void Until(Func<bool> done, string what)
    {
        var end = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            if (DateTime.UtcNow > end) throw new Exception("Waited too long for: " + what);
            Settle();
            System.Threading.Thread.Sleep(15);
        }
        Settle();
    }

    private static ListBox Lines(Window w) => All<ListBox>((DependencyObject)w.Content).Single();

    private static Button Press(Window w, string text)
    {
        // The window follows a change a moment later; on a slow machine the button may not be there yet.
        Button? Find() =>
            All<Button>((DependencyObject)w.Content).FirstOrDefault(x => x.IsVisible && x.Content as string == text);

        Until(() => Find() != null, $"the button \"{text}\"");
        var b = Find()!;
        Check.True(b.IsEnabled, text + " can be pressed");
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Settle();
        return b;
    }

    private static void Tab(Window w, string starts)
    {
        All<RadioButton>((DependencyObject)w.Content)
            .First(r => ((string)r.Content).StartsWith(starts)).IsChecked = true;
        Settle();
    }

    public static void Shared_work_shows_the_list_first()
    {
        var (a, h, _) = Talks();
        h.Plugin.Place();
        foreach (var (name, look, width, height) in new[]
        {
            ("work-light", "light", 1060.0, 520.0),
            ("work-dark", "dark", 1060.0, 520.0),
            ("work-wide", "dark", 1280.0, 585.0)
        })
        {
            Theme.Apply(a, look);
            Look(
                new WorkWindow(a, h) { Height = height },
                name,
                w =>
                {
                    Until(() => Lines(w).Items.Count == 16, "the conversations");
                    var list = Lines(w);
                    var root = (FrameworkElement)w.Content;
                    var share = list.ActualHeight / root.ActualHeight;
                    Check.True(share > 0.74, $"the list has most of the window, now {share:0.00}");
                    var top = list.TransformToAncestor(root).Transform(new Point()).Y;
                    Check.True(top < 72, $"the list starts near the top, at {top}");
                    var rows = list.Items
                        .OfType<FrameworkElement>()
                        .Where(r => r.IsVisible && r.ActualHeight > 0)
                        .ToList();
                    Check.True(
                        rows[1].TranslatePoint(new Point(), root).Y - rows[0].TranslatePoint(new Point(), root).Y <= 30,
                        "one compact line for each");
                    var words = rows.Select(AutomationProperties.GetName).ToList();
                    Check.True(
                        words[0].Contains("Checkout page with refunds")
                            && words[0].Contains("active now")
                            && words[0].Contains("Claude 2 - Work"),
                        "whose, when and who may read: " + words[0]);
                    Check.True(!words[3].Contains("Claude 1"), "not shared says so: " + words[3]);
                },
                width);
        }
        Look(new WorkWindow(a, h, "invoice pdf"), "work-search", w =>
        {
            Until(() => Lines(w).Items.Count == 1, "what fits");
        });
    }

    public static void What_others_work_on_is_theirs_to_show()
    {
        var (a, h, pc) = Talks();
        Theme.Apply(a, "light");
        pc.Add(
            1,
            "a9/o",
            "A very private plan",
            new WorkTests.Talk(pc.Folder("shop-website"), DateTime.UtcNow.AddHours(-1))
                .Person("Secret")
                .Claude("Done."));
        Look(
            new WorkWindow(a, h) { Height = 640 },
            "work-others",
            w =>
            {
                Until(() => Lines(w).Items.Count == 18, "the conversations");
                var lines = Lines(w).Items.OfType<FrameworkElement>().ToList();
                Check.True(
                    AutomationProperties.GetName(lines[17]).StartsWith("(title not shown)"),
                    "the last one, below a line of its own");
                Check.True(
                    lines.All(l =>
                        !AutomationProperties.GetName(l).Contains("private")
                        && l.ToolTip?.ToString().Contains("private") != true),
                    "the title is nowhere");
            });
        Look(new WorkWindow(a, h, "private"), "work-others-search", w =>
        {
            Until(
                () => Says(w, "Nothing fits."),
                "a search does not give it away");
            Check.Equal(0, Lines(w).Items.Count);
        });
        h.Work.Sharing.Allow(new Grant { Owner = "a9/o", Reader = "a2/o", Project = pc.Folder("shop-website") });
        Look(new WorkWindow(a, h, "private"), "work-others-shared", w =>
        {
            Until(
                () => Lines(w).Items
                    .OfType<FrameworkElement>()
                    .Any(l => AutomationProperties.GetName(l).Contains("A very private plan")),
                "shown once it is shared with an account here");
        });
    }

    public static void Stopping_and_tasks_work_from_the_window()
    {
        var (a, h, _) = Talks();
        Theme.Apply(a, "light");
        Look(new WorkWindow(a, h), "work-shared", w =>
        {
            Until(() => Lines(w).Items.Count == 16, "the conversations");
            Tab(w, "Who may read (3)");
            var words = Lines(w).Items.OfType<FrameworkElement>().Select(AutomationProperties.GetName).ToList();
            Check.True(
                words.Count == 7
                    && words[0].Contains("\"Invoice as a PDF, two languages\"")
                    && words[0].Contains("not used yet"),
                "who may read what: " + string.Join(" / ", words));
        });
        Look(new WorkWindow(a, h), "work-stopped", w =>
        {
            Until(() => Lines(w).Items.Count == 16, "the conversations");
            Tab(w, "Who may read");
            Press(w, "Stop sharing");
            Until(() => h.Work.Sharing.Grants.Count == 2, "one permission less");
            Check.True(h.Work.Sharing.Grants.All(g => g.Conversation.Length == 0), "the chosen one");
            Check.True(Says(w, "Stopped."), "says what happened");
        });
        Look(new WorkWindow(a, h), "work-tasks", w =>
        {
            Until(() => Lines(w).Items.Count == 16, "the conversations");
            Tab(w, "Notes");
            Check.Equal(4, Lines(w).Items.Count);
            Check.True(
                AutomationProperties.GetName((FrameworkElement)Lines(w).Items[2]).Contains("restarted every night"),
                "of two notes the newest first");
            Press(w, "Make it free again");
            Until(() => h.Work.Sharing.Jobs.All(j => !j.Taken), "the task is free");
            Press(w, "Mark as done");
            Until(() => h.Work.Sharing.Jobs.Count(j => j.Done) == 1, "one is done");
            Press(w, "Remove");
            Until(() => h.Work.Sharing.Jobs.Count == 1, "it is gone");
            Press(w, "Put it back");
            Until(() => h.Work.Sharing.Jobs.Count == 2, "and back");
        });

        // Of an account that signed out, only that there is something.
        h.Work.Sharing.Stop(_ => true);
        h.Work.Sharing.Allow(new Grant
        {
            Owner = "a1/o",
            Reader = "a9/o",
            Conversation = "local_x",
            Title = "Very private title"
        });
        h.States[0].Account = new Account { Id = "a1", Org = "o" };
        foreach (var (tab, hidden) in new[] { ("Who may read", "Very private title"), ("Notes", "whole rupees") })
        {
            Look(new WorkWindow(a, h), "work-hidden-" + tab[0], w =>
            {
                Until(() => Lines(w).Items.Count > 10, "the conversations");
                Tab(w, tab);
                var lines = Lines(w).Items.OfType<FrameworkElement>().ToList();
                Check.True(
                    lines.Any(l => AutomationProperties.GetName(l).Contains("not shown")),
                    tab + ": says that there is something");
                Check.True(
                    !lines.Any(l => (AutomationProperties.GetName(l) + l.ToolTip).Contains(hidden)),
                    tab + ": but not what");
                if (tab == "Notes")
                {
                    Lines(w).SelectedItem = lines.First(l => AutomationProperties.GetName(l).Contains("not shown"));
                    Settle();
                    Check.True(
                        All<Button>((DependencyObject)w.Content)
                            .First(b => b.Content as string == "Remove").IsEnabled == false,
                        "and nothing can be done with it");
                }
            });
        }
    }

    public static void Permission_is_never_given_by_accident()
    {
        var (a, h, _) = Talks();
        Theme.Apply(a, "light");
        var all = h.Work.All();
        var item = all.First(c => c.Title.StartsWith("Clean the survey"));
        var keys = h.States.Select(s => s.Account!.Key).ToList();
        List<Button> Buttons(Window w) => All<Button>((DependencyObject)w.Content).Where(b => b.IsVisible).ToList();
        var q = new Consent { Owner = item.Owner, Reader = keys[1], Item = item, Project = item.Root };
        var asked = new ConsentDialog(h.Work, q);
        bool? first = null;
        asked.Loaded += (_, _) => first = Buttons(asked).Single(b => b.Content as string == "Allow").IsEnabled;
        Look(asked, "allow", w =>
        {
            var allow = Buttons(w).Single(b => b.Content as string == "Allow");
            Check.True(first == false, "Allow waits a moment, so a click meant for something else cannot hit it");
            Check.True(Buttons(w).All(b => !b.IsDefault), "Enter does not allow");
            Check.True(
                All<CheckBox>((DependencyObject)w.Content).Single(c => c.IsVisible).IsChecked == false,
                "the other way round is not ticked");
            Check.True(
                Says(
                    w,
                    "Claude 2 - Work (you@work.example) wants to read work of Claude 3 - Client (projects@client.example)."),
                "names both accounts in full");
            Until(() => allow.IsEnabled, "Allow");
        });
        Check.True(!asked.Allowed, "closing the window is a no");
        var offered = new Consent
        {
            Owner = keys[0],
            Readers = keys.Skip(1).ToList(),
            Item = all.First(c => c.Owner == keys[0]),
            Project = all.First(c => c.Owner == keys[0]).Root,
            Offered = true,
            Reach = Reach.Conversation
        };
        var give = new ConsentDialog(h.Work, offered);
        Look(give, "share", w =>
        {
            var allow = Buttons(w).Single(b => b.Content as string == "Allow");
            var wait = DateTime.UtcNow.AddSeconds(1);
            Until(() => DateTime.UtcNow > wait, "a second");
            Check.True(!allow.IsEnabled, "nobody chosen, nothing to allow");
            All<RadioButton>((DependencyObject)w.Content)
                .First(r => (r.Content as string)?.Contains("projects@") == true).IsChecked = true;
            Settle();
            Check.True(
                allow.IsEnabled && offered.Reader == keys[2] && offered.Reach == Reach.Conversation,
                "the smallest share is chosen");
            All<RadioButton>((DependencyObject)w.Content)
                .First(r => AutomationProperties.GetName(r)
                    .StartsWith("All its conversations in shop-website")).IsChecked = true;
            Check.Equal(Reach.Project, offered.Reach);
        });

        // The account of someone who is not signed in: no title, and the person has to say that they may.
        h.States[2].Account = null;
        var absent = new ConsentDialog(h.Work, new Consent
        {
            Owner = item.Owner,
            Reader = keys[1],
            Item = item,
            Project = item.Root,
            Reach = Reach.Conversation
        });
        Look(absent, "allow-absent", w =>
        {
            var allow = Buttons(w).Single(b => b.Content as string == "Allow");
            var wait = DateTime.UtcNow.AddSeconds(1);
            Until(() => DateTime.UtcNow > wait, "a second");
            Check.True(!allow.IsEnabled, "not without saying whose account it is");
            Check.True(
                !All<TextBlock>((DependencyObject)w.Content).Any(t => Texts.Whole(t).Contains("survey answers")),
                "the title stays with its owner");
            All<CheckBox>((DependencyObject)w.Content)
                .Single(c => AutomationProperties.GetName(c).Contains("not signed in here now")).IsChecked = true;
            Settle();
            Check.True(allow.IsEnabled, "then it can be allowed");
        });

        // The same when Claude's settings still name an account that signed out, and for its work the other way round.
        h.States[2].Account = new Account { Id = "a3", Org = "o" };
        Check.True(!h.Work.SignedIn("a3/o"), "signed out");
        var back = new Consent
        {
            Owner = keys[0],
            Reader = "a3/o",
            Item = all.First(c => c.Owner == keys[0]),
            Project = all.First(c => c.Owner == keys[0]).Root,
            Offered = true,
            Reach = Reach.Conversation
        };
        Look(new ConsentDialog(h.Work, back), "share-both", w =>
        {
            var allow = Buttons(w).Single(b => b.Content as string == "Allow");

            CheckBox Tick(string part) =>
                All<CheckBox>((DependencyObject)w.Content).Single(c => AutomationProperties.GetName(c).Contains(part));

            void Reach_(string starts)
            {
                All<RadioButton>((DependencyObject)w.Content)
                    .First(r => AutomationProperties.GetName(r).StartsWith(starts)).IsChecked = true;
                Settle();
            }

            Until(() => allow.IsEnabled, "Allow");
            Check.True(!Tick("the other way round").IsEnabled, "one conversation has no other way round");
            Reach_("All its conversations in");
            Tick("the other way round").IsChecked = true;
            Settle();
            Check.True(
                AutomationProperties.GetName(Tick("the other way round"))
                    .EndsWith("may read the work in " + Path.GetFileName(back.Project) + " of Claude 3 - Client"),
                "says what it covers: " + AutomationProperties.GetName(Tick("the other way round")));
            Check.True(back.BothWays && !allow.IsEnabled, "not without the word of its owner");
            Tick("not signed in here now").IsChecked = true;
            Settle();
            Check.True(allow.IsEnabled, "then it can be allowed");
            Reach_("Only this conversation");
            Check.True(!back.BothWays && allow.IsEnabled, "back to one conversation");
            Reach_("All its conversations on");
            Tick("the other way round").IsChecked = true;
            Settle();
            Check.True(!allow.IsEnabled, "a tick counts only for what it was set for");
        });

        // A conversation without a folder: "All in this project" is no choice there, and must not turn into everything.
        var loose = new Consent
        {
            Owner = keys[0],
            Reader = keys[1],
            Item = new Conversation
            {
                Id = "local_loose",
                Owner = keys[0],
                Title = "Loose",
                LastUtc = DateTime.UtcNow,
                Instance = h.States[0].Instance
            },
            Project = "",
            Reach = Reach.Project
        };
        Look(new ConsentDialog(h.Work, loose), "allow-loose", w =>
        {
            var allow = Buttons(w).Single(b => b.Content as string == "Allow");
            var wait = DateTime.UtcNow.AddSeconds(1);
            Until(() => DateTime.UtcNow > wait, "a second");
            Check.Equal(2, All<RadioButton>((DependencyObject)w.Content).Count());
            Check.True(!allow.IsEnabled, "nothing is chosen, so nothing can be allowed");
        });
        h.States[2].Account = new Account { Id = "a3", Org = "o", SignedIn = true };
        Theme.Apply(a, "dark");
        Look(
            new ConsentDialog(h.Work, new Consent
            {
                Owner = item.Owner,
                Reader = keys[1],
                Item = item,
                Project = item.Root
            }),
            "allow-dark");
    }

    public static void The_window_adds_the_plugin_and_takes_it_out()
    {
        var (a, h, _) = Talks();
        Theme.Apply(a, "light");
        Check.True(!h.Plugin.IsOn, "not there unless asked for");
        Look(new PluginDialog(a, h), "plugin", w =>
        {
            Check.True(Says(w, @"\.claude\skills\twinstance"), "says where it goes");
            Press(w, "Add to Claude");
        });
        Check.True(h.Plugin.IsOn, "added");
        Look(new PluginDialog(a, h), "plugin-on", w => Press(w, "Remove from Claude"));
        Check.True(!h.Plugin.IsOn && h.Plugin.Folders.All(f => !Directory.Exists(f)), "gone without a trace");
    }

    /// <summary>A check that sees nothing passes everything, so it has to find these.</summary>
    public static void Texts_that_nobody_can_read_are_found()
    {
        Theme.Apply(Make(0).Item1, "light");
        const string wide = "a row that is wider than the window, so that nobody sees its end";
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = wide } } };
        var white = Brushes.White;
        var black = Brushes.Black;
        var w = new Window
        {
            Width = 300,
            Height = 400,
            Background = white,
            Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "fits" },
                    new TextBlock { Text = "goes on in the next line", Width = 60, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = "shows all of it when asked", Width = 60, ToolTip = "all of it" },
                    new TextBlock { Text = "cannot be used now", Foreground = white, IsEnabled = false },
                    new TextBlock { Text = "on its own colour", Foreground = white, Background = black },
                    new TextBlock { Inlines = { new Run("a part on its own colour") { Foreground = white, Background = black } } },
                    new TextBlock { Text = "too long for its room", Width = 60 },
                    new TextBlock { Text = "too many lines for its room", Width = 60, Height = 20, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Width = 60, Inlines = { new Run("made "), new Bold(new Run("of two parts")) } },
                    new Button { Width = 50, Content = "_With a key" },
                    row,
                    new TextBlock { Text = "almost gone", Opacity = 0.15 },
                    new TextBlock { Inlines = { new Run("clear, "), new Italic(new Run("but not here") { Foreground = white }) } }
                }
            }
        };
        Open(w);
        try
        {
            Settle();
            var found = Texts.Faults(w, (FrameworkElement)w.Content).ToList();
            var right = new[]
            {
                "\"too long for its room\" is cut off",
                "\"too many lines for its room\" is cut off",
                "\"made of two parts\" is cut off",
                "\"_With a key\" is cut off",
                $"\"{wide}\" is partly outside",
                "\"almost gone\" has a contrast of only 1.4",
                "\"but not here\" has a contrast of only 1.0"
            };
            Check.True(
                found.Count == right.Length && found.Zip(right, (f, r) => f.StartsWith(r)).All(same => same),
                "found: " + string.Join("; ", found));
        }
        finally
        {
            w.Close();
        }
    }

    public static void Every_dialog_opens()
    {
        var (a, h) = Make(2);
        Fill(h);
        var two = h.Store.Instances[1];
        Look(new EditDialog(h, null), "add");
        Look(new EditDialog(h, two), "rename");
        Look(new RemoveDialog(a, h, h.States[1]), "remove");
        Look(new SignInDialog(a, h, two), "sign-in");
        Look(new ChooseDialog(h, LinkKind.SignIn, two), "choose");
        Look(new LinksDialog(a, h), "links");
        Look(new LinksDialog(a, h, true), "links-guide");
        Look(new ReminderDialog(h, two), "reminder");
        Look(new SettingsDialog(a, h), "settings");
        Look(new HelpDialog(), "help");
        Look(new SetupDialog(false), "setup");
        Theme.Apply(a, "dark");
        Look(new SettingsDialog(a, h), "settings-dark");
        Look(new ReminderDialog(h, two), "reminder-dark");
        Look(new EditDialog(h, null), "add-dark");
        Look(new MessageDialog("Example message."), "message");
        var menu = RowMenu.For(a, h, h.States[0], new MainWindow(a, h));
        var words = string.Join("|", menu.Items.OfType<MenuItem>().Select(m => m.Header));
        Check.True(
            !words.Contains("uit") && !words.Contains("Remo"),
            "the normal Claude has no Quit or Remove: " + words);
    }
}
