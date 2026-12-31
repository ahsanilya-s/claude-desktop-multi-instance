using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Twinstance.Core;
using Twinstance.UI;
using Forms = System.Windows.Forms;

namespace Twinstance;

/// <summary>The running app: tray icon, refresh timer, and commands from shortcuts and links.</summary>
public sealed class App : Application
{
    internal const string ForTests = "test";
    private readonly Hub hub;
    private readonly string pipeName, firstMessage;
    private readonly CancellationTokenSource stop = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private DateTime quickUntil;
    private Forms.NotifyIcon? tray;
    private MainWindow? window;
    private List<Notice> lastNotices = new();

    public App(Hub hub, string pipeName, string firstMessage)
    {
        this.hub = hub;
        this.pipeName = pipeName;
        this.firstMessage = firstMessage;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Write("Unexpected error: " + e.Exception);
            e.Handled = true;
            Message($"Something went wrong: {e.Exception.Message}\n\nThe log is in {Log.File}.");
        };
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (firstMessage == ForTests) return;
        Log.Write(
            $"Twinstance {Program.Version} started; Claude "
                + (ClaudeInstall.Find(hub.Env)?.Version.ToString() ?? "not found"));
        Theme.Apply(this, hub.Store.Settings.Theme);
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        _ = Pipe.ListenAsync(
            pipeName,
            m => Dispatcher.BeginInvoke(new Action(() => Handle(m))),
            stop.Token,
            m => WorkRequest.Read(m) is { } r
                ? Task.Run(() => hub.Work.AnswerAsync(r))
                : Task.FromResult("Twinstance did not understand the request."));
        hub.Work.Ask = q => Dispatcher.InvokeAsync(() => AskAsync(q)).Task.Unwrap();
        _ = Task.Run(() =>
        {
            hub.Plugin.Refresh();
            hub.Work.CleanUp(TimeSpan.Zero);
        });
        MakeTray();
        hub.Notify += due =>
        {
            lastNotices = due;
            tray?.ShowBalloonTip(
                10000,
                due.Count == 1 ? due[0].Title : $"{due.Count} notices from Twinstance",
                string.Join("\n", due.Select(n => n.Text)),
                Forms.ToolTipIcon.Info);
        };
        foreach (var instance in hub.Store.Instances.ToList()) hub.Shortcuts.Repair(instance);

        // Show the window at once; figures follow.
        if (firstMessage == "show") ShowWindow();
        await hub.RefreshAsync(true);
        if (firstMessage != "show") Handle(firstMessage);
        timer.Tick += async (_, _) =>
        {
            timer.Interval = DateTime.UtcNow < quickUntil ? TimeSpan.FromMilliseconds(400) : TimeSpan.FromSeconds(3);
            await hub.RefreshAsync();
        };
        timer.Start();
        var daily = new DispatcherTimer { Interval = TimeSpan.FromHours(12) };
        daily.Tick += (_, _) => Task.Run(() => hub.Work.CleanUp(TimeSpan.FromDays(7)));
        daily.Start();
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) => Dispatcher.BeginInvoke(
        new Action(() =>
        {
            Theme.Apply(this, hub.Store.Settings.Theme);
            if (window != null) Theme.TitleBar(window);
            if (work != null) Theme.TitleBar(work);
        }));

    /// <summary>Looks more often for a while, so a new window gets its own taskbar button straight away.</summary>
    private void Quick()
    {
        quickUntil = DateTime.UtcNow.AddSeconds(25);
        timer.Interval = TimeSpan.FromMilliseconds(200);
    }

    private void Handle(string message)
    {
        var tab = message.IndexOf('\t');
        var command = tab < 0 ? message : message.Substring(0, tab);
        var value = tab < 0 ? "" : message.Substring(tab + 1);
        switch (command)
        {
            case "show":
                ShowWindow();
                break;
            case "exit":
                Exit();
                break;
            case "open" when hub.Store.Find(value) is { } instance:
                Open(instance);
                break;
            case "open":
                ShowWindow();
                Message("That Claude is no longer in the list. You can remove its shortcut.");
                break;
            case "quit" when hub.Store.Find(value) is { IsMain: false } instance:
                _ = QuitAsync(instance);
                break;
            case "link" when LinkRouter.IsSafe(value):
                Route(value);
                break;
        }
    }

    // ---- actions shared by the window, the tray and shortcuts

    public bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception)
        {
            Log.Write("Action failed: " + e.Message);
            Message(e.Message);
            return false;
        }
    }

    public void Message(string text) =>
        new MessageDialog(text) { Owner = window is { IsVisible: true } ? window : null }.ShowDialog();

    public void Open(Instance instance)
    {
        var state = hub.States.FirstOrDefault(s => s.Instance == instance);
        if (Try(() => hub.Open(instance)) && state is not { SignedIn: true } && !instance.IsMain)
            SignInHelp(instance);
        Quick();
    }

    private void SignInHelp(Instance instance)
    {
        signIn?.Close();
        signIn = new SignInDialog(this, hub, instance);
        signIn.Show();
    }

    private SignInDialog? signIn;

    /// <summary>
    /// A conversation asked for work of another account. The window stands above Claude but does not take the keyboard,
    /// so what the person is typing does not end up in it. It closes by itself if the conversation asks something else.
    /// </summary>
    private Task<bool> AskAsync(Consent q)
    {
        var answer = new TaskCompletionSource<bool>();
        var d = new ConsentDialog(hub.Work, q) { Topmost = true, ShowActivated = false };
        d.Closed += (_, _) => answer.TrySetResult(d.Allowed);
        d.Show();
        q.Gone.Token.Register(() => Dispatcher.BeginInvoke(new Action(d.Close)));
        return answer.Task;
    }

    public void ShowWork(string search = "")
    {
        if (work == null)
        {
            work = new WorkWindow(this, hub, search);
            work.Closed += (_, _) => work = null;
        }
        else if (search.Length > 0)
        {
            work.Search(search);
        }
        work.Show();
        if (work.WindowState == WindowState.Minimized) work.WindowState = WindowState.Normal;
        work.Activate();
    }

    private WorkWindow? work;

    public void ShowLinks(bool guide = false)
    {
        links?.Close();
        links = new LinksDialog(this, hub, guide);
        links.Show();
    }

    private LinksDialog? links;

    public async Task<bool> QuitAsync(Instance instance)
    {
        var result = await hub.QuitAsync(instance);
        await hub.RefreshAsync();
        if (result == QuitResult.StillOpen)
            Message($"{instance.Title} did not close. It may be asking you something; look at its window.");
        return result != QuitResult.StillOpen;
    }

    public async Task RestartAsync(Instance instance)
    {
        if (await QuitAsync(instance)) Open(instance);
    }

    private void Route(string link)
    {
        var decision = hub.Route(link);
        var target = decision.Target;
        if (target == null)
        {
            var chooser = new ChooseDialog(hub, LinkRouter.Kind(link), decision.Suggested);
            if (chooser.ShowDialog() != true || chooser.Chosen == null) return;
            target = chooser.Chosen;
        }
        Try(() => hub.Deliver(target, link));
        Quick();
    }

    public void SetUpLinks()
    {
        Try(() =>
        {
            hub.Links.Register(hub.Env.ExePath);
            Process.Start(new ProcessStartInfo(LinkRouter.SettingsPage) { UseShellExecute = true })?.Dispose();
        });
        Quick(); // so the open help window notices the choice at once
    }

    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Program.RunKey);
            return key?.GetValue("Twinstance") != null;
        }
    }

    public void StartWithWindows(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Program.RunKey);
        if (on)
            key.SetValue("Twinstance", $"\"{hub.Env.ExePath}\" --tray");
        else
            key.DeleteValue("Twinstance", false);
    }

    // ---- window and tray

    private void ShowWindow()
    {
        if (window == null)
        {
            window = new MainWindow(this, hub);
            window.Closed += (_, _) => window = null;
        }
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void MakeTray()
    {
        tray = new Forms.NotifyIcon
        {
            Text = "Twinstance",
            Icon = Icon.ExtractAssociatedIcon(
                hub.Env.ExePath is var p && File.Exists(p) ? p : Forms.Application.ExecutablePath),
            Visible = true
        };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) ShowWindow(); };
        tray.BalloonTipClicked += (_, _) =>
        {
            if (lastNotices.Count == 1)
                Open(lastNotices[0].Instance);
            else
                ShowWindow();
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Opening += (_, e) =>
        {
            menu.Items.Clear();
            foreach (var instance in hub.Store.Instances)
            {
                var open = hub.States.Any(s => s.Instance == instance && s.Open);
                menu.Items.Add((open ? "Show " : "Open ") + instance.Title.Replace("&", "&&"), null, (_, _) =>
                    Open(instance));
            }
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Dashboard", null, (_, _) => ShowWindow());
            menu.Items.Add("Shared work", null, (_, _) => ShowWork());
            menu.Items.Add("Exit Twinstance", null, (_, _) => Exit());
            e.Cancel = false;
        };
        tray.ContextMenuStrip = menu;
    }

    public new void Exit()
    {
        timer.Stop();
        stop.Cancel();
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        if (tray != null)
        {
            tray.Visible = false;
            tray.Dispose();
            tray = null;
        }
        hub.Dispose();
        Log.Write("Twinstance closed");
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        Exit();
    }
}
