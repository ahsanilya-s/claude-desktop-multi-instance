using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Twinstance.Core;
using Twinstance.UI;

namespace Twinstance.Tests;

/// <summary>Builds every window off-screen with made-up data, checks it, and saves pictures if asked to.</summary>
public static class ScreenTests
{
    private static App? app; private static Hub? hub;

    private static (App, Hub) Make(int extra, bool claude = true)
    {
        hub = new Hub(AppEnv.Sandbox(Runner.Root)); hub.Store.Settings.DesktopShortcuts = false;
        // A stand-in for Claude, so the windows look the same on a PC without it. It is never started.
        if (claude) { var exe = Path.Combine(hub.Env.Local, @"AnthropicClaude\app-20.3155.1\claude.exe"); Directory.CreateDirectory(Path.GetDirectoryName(exe)!); File.Copy(typeof(App).Assembly.Location, exe, true); }
        foreach (var label in new[] { "Work", "Client", "Research" }.Take(extra)) hub.Add(label, true);
        if (Runner.PlainIcons)
            foreach (var i in hub.Store.Instances)
            {
                using var plain = Icons.Plain(); Directory.CreateDirectory(hub.Env.IconDir);
                File.WriteAllBytes(Path.Combine(hub.Env.IconDir, $"claude-{i.Number}{i.Color.Replace("#", "-").ToLowerInvariant()}.ico"), Icons.Build(plain, i.IsMain ? "" : i.Number.ToString(), i.Color));
            }
        if (app == null) app = new App(hub, "test", App.ForTests); Theme.Apply(app, "light"); return (app, hub);
    }
    private static void Fill(Hub h)
    {
        var now = DateTime.UtcNow; var states = new List<InstanceState>(); var n = 0;
        foreach (var i in h.Store.Instances)
        {
            var s = new InstanceState { Instance = i, Folder = @"C:\Users\you\AppData\Local\Claude-Data\twinstance-" + i.Number }; n++;
            if (n != 4) { s.Account = new Account { Id = "a" + n, Org = "o", SignedIn = true }; s.Email = new[] { "you@example.com", "you@work.example", "projects@client.example" }[n - 1]; s.Pid = n < 3 ? n : null; }
            if (n == 1) for (var k = 0; k < 9; k++) s.Usage.History.Add(new UsageSample { TakenUtc = now.AddHours(-150 + k * 18.7), FiveHour = 12 + k * 7 % 60, Weekly = k < 4 ? 40 + k * 9 : 6 + (k - 4) * 8 });
            if (n == 2) { s.Usage.History.Add(new UsageSample { TakenUtc = now.AddMinutes(-25), FiveHour = 86, Weekly = 61 }); }
            if (n == 3) { s.Usage.History.Add(new UsageSample { TakenUtc = now.AddHours(-30), FiveHour = 44, Weekly = 72 }); s.Usage.Hits.Add(new LimitHit { Kind = LimitKind.Weekly, HitUtc = now.AddHours(-2), ResetUtc = now.AddHours(31) }); }
            states.Add(s);
        }
        typeof(Hub).GetProperty("States")!.SetValue(h, states);
    }

    private static void Look(Window w, string name, Action<Window>? then = null, double? width = null)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual; w.ShowActivated = false; w.ShowInTaskbar = false; w.Left = w.Top = -9000; w.Loaded += (_, _) => { w.Left = w.Top = -9000; };
        if (width != null) w.Width = width.Value;
        w.Show();
        try
        {
            Settle(); then?.Invoke(w); Settle(); var root = (FrameworkElement)w.Content;
            foreach (var b in All<Button>(root).Where(b => b.IsVisible)) Check.True(Name(b).Length > 0, $"{name}: every button has a name for screen readers");
            foreach (var t in All<TextBlock>(root).Where(t => t.IsVisible && t.TextWrapping == TextWrapping.Wrap)) Check.True(t.ActualHeight > 0 || t.Text.Length == 0, $"{name}: text is laid out");
            if (Runner.Shots == null) return;
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * 1.5), (int)Math.Ceiling(root.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32); var paint = new DrawingVisual();
            using (var g = paint.RenderOpen()) { g.DrawRectangle(w.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); g.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, root.ActualWidth, root.ActualHeight) }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
            bitmap.Render(paint); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(bitmap)); using var f = File.Create(Path.Combine(Runner.Shots, name + ".png")); e.Save(f);
        }
        finally { w.Close(); Settle(); }
    }
    private static void Settle() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static string Name(Button b) => AutomationProperties.GetName(b) is { Length: > 0 } n ? n : b.Content as string ?? (b.Content is TextBlock t && t.Inlines.Count > 1 ? "text" : "");
    private static IEnumerable<T> All<T>(DependencyObject o) where T : DependencyObject { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T t) yield return t; foreach (var x in All<T>(c)) yield return x; } }

    public static void Dashboard_light_and_dark()
    {
        var (a, h) = Make(3); Fill(h); Look(new MainWindow(a, h), "dashboard-light", w =>
        {
            Check.Equal(4, All<RowView>((DependencyObject)w.Content).Count()); var rows = All<RowView>((DependencyObject)w.Content).Sum(r => r.ActualHeight); Check.True(rows / 4 < 66, $"rows stay compact, now {rows / 4}"); var m = All<Meter>((DependencyObject)w.Content).First(); Check.True(System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(m).GetName().Contains("five-hour limit"), "limits are named for screen readers");
            var top = All<RowView>((DependencyObject)w.Content).First().TransformToAncestor((Visual)w.Content).Transform(new Point()).Y; Check.True(top < 75, $"the list starts near the top, at {top}");
        });
        Look(new MainWindow(a, h), "dashboard-history", w => All<Button>((DependencyObject)w.Content).First(b => AutomationProperties.GetName(b).Contains("usage history")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
        Theme.Apply(a, "dark"); Look(new MainWindow(a, h), "dashboard-dark"); Look(new MainWindow(a, h), "dashboard-history-dark", w => All<Button>((DependencyObject)w.Content).First(b => AutomationProperties.GetName(b).Contains("usage history")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)), 820);
    }
    public static void Without_Claude_the_dashboard_says_so()
    {
        var (a, h) = Make(1, false); Fill(h); var missing = ClaudeInstall.Find(h.Env) == null; // depends on the PC
        Look(new MainWindow(a, h), "no-claude", w => Check.Equal(missing, All<Button>((DependencyObject)w.Content).Any(b => b.Content as string == "Get Claude Desktop"), "offers Claude Desktop only when it is missing"));
    }
    public static void First_start_offers_one_click_set_up()
    {
        var (a, h) = Make(0); Fill(h); Look(new MainWindow(a, h), "first-start", w => Check.True(All<Button>((DependencyObject)w.Content).Any(b => b.Content as string == "Set up Claude 2"), "one button sets up Claude 2"));
    }
    public static void Every_dialog_opens()
    {
        var (a, h) = Make(2); Fill(h); var two = h.Store.Instances[1];
        Look(new EditDialog(h, null), "add"); Look(new EditDialog(h, two), "rename"); Look(new RemoveDialog(a, h, h.States[1]), "remove"); Look(new SignInDialog(a, h, two), "sign-in"); Look(new ChooseDialog(h, LinkKind.SignIn, two), "choose"); Look(new LinksDialog(a, h), "links"); Look(new LinksDialog(a, h, true), "links-guide");
        Look(new ReminderDialog(h, two), "reminder"); Look(new SettingsDialog(a, h), "settings"); Look(new HelpDialog(), "help"); Look(new SetupDialog(false), "setup"); Theme.Apply(a, "dark"); Look(new SettingsDialog(a, h), "settings-dark"); Look(new ReminderDialog(h, two), "reminder-dark"); Look(new EditDialog(h, null), "add-dark"); Look(new MessageDialog("Example message."), "message");
        var menu = RowMenu.For(a, h, h.States[0], new MainWindow(a, h)); var words = string.Join("|", menu.Items.OfType<MenuItem>().Select(m => m.Header)); Check.True(!words.Contains("uit") && !words.Contains("Remo"), "the normal Claude has no Quit or Remove: " + words);
    }
}
