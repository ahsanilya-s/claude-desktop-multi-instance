using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>
/// Shared look of the small windows: content, then buttons at the lower right. Esc closes, Enter confirms.
/// </summary>
internal abstract class Dialog : Window
{
    protected readonly StackPanel Body = new() { Margin = new Thickness(18, 14, 18, 6) };

    private readonly StackPanel buttons = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Right,
        Margin = new Thickness(18, 8, 18, 14)
    };

    protected Dialog(string title, double width = 440)
    {
        Title = title;
        Width = width;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        MaxHeight = SystemParameters.WorkArea.Height;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Page");
        SetResourceReference(ForegroundProperty, "Text");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer
        {
            Content = Body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false
        });
        Content = root;
        Theme.Fit(this, root);
        SourceInitialized += (_, _) => Theme.TitleBar(this);
        Loaded += (_, _) =>
        {
            if (Owner != null)
            {
                Left = Owner.Left + (Owner.ActualWidth - ActualWidth) / 2;
                Top = Math.Max(0, Owner.Top + (Owner.ActualHeight - ActualHeight) / 3);
            }
        };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
    }

    protected TextBlock Say(string text, bool small = false, double above = 0)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, above, 0, 6) };
        if (small) t.SetResourceReference(StyleProperty, "Small");
        Body.Children.Add(t);
        return t;
    }

    protected TextBlock Head(string text)
    {
        var t = Say(text, false, 8);
        t.FontWeight = FontWeights.SemiBold;
        return t;
    }

    protected Button Button(string text, Action action, bool primary = false, bool cancel = false)
    {
        var b = new Button
        {
            Content = text,
            Margin = new Thickness(8, 0, 0, 0),
            MinWidth = 76,
            IsDefault = primary,
            IsCancel = cancel
        };
        if (primary) b.SetResourceReference(StyleProperty, "Primary");
        b.Click += (_, _) => action();
        buttons.Children.Add(b);
        return b;
    }

    protected CheckBox Check(string text, bool on, Action<bool>? changed = null)
    {
        var c = new CheckBox
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            IsChecked = on,
            VerticalContentAlignment = VerticalAlignment.Top
        };
        AutomationProperties.SetName(c, text);
        if (changed != null)
        {
            c.Checked += (_, _) => changed(true);
            c.Unchecked += (_, _) => changed(false);
        }
        Body.Children.Add(c);
        return c;
    }

    protected void Clear()
    {
        Body.Children.Clear();
        buttons.Children.Clear();
    }

    /// <summary>Places the window at the lower right and keeps it above, beside the window it explains.</summary>
    protected void Corner()
    {
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeChanged += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 12;
            Top = area.Bottom - ActualHeight - 12;
        };
    }

    protected void Done()
    {
        try { DialogResult = true; } catch (InvalidOperationException) { Close(); }
    }
}

/// <summary>
/// Shown when the downloaded file is opened. True: install, false: run without installing, null: cancelled.
/// </summary>
internal sealed class SetupDialog : Dialog
{
    private bool? answer;

    public SetupDialog(bool update) : base("Twinstance", 440)
    {
        ShowInTaskbar = true;
        Say("Run several Claude accounts side by side, each in its own window with its own taskbar icon.");
        Say(
            "Installs for you only, without administrator rights. "
                + "Remove it any time under Windows Settings > Apps. Unofficial; not made by Anthropic.",
            true);
        Button("Run without installing", () =>
        {
            answer = false;
            Close();
        });
        Button(
            update ? "Update" : "Install",
            () =>
            {
                answer = true;
                Close();
            },
            true);
    }

    public static bool? Ask(bool update)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Apply(app, "system");
        var d = new SetupDialog(update);
        d.ShowDialog();
        return d.answer;
    }
}

internal sealed class MessageDialog : Dialog
{
    public MessageDialog(string text) : base("Twinstance", 420)
    {
        Say(text);
        var ok = Button("OK", Close, true, true);
        AutomationProperties.SetHelpText(ok, text);
        Loaded += (_, _) => ok.Focus();
    }
}

/// <summary>Adds an instance, or renames one.</summary>
internal sealed class EditDialog : Dialog
{
    public Instance? Result { get; private set; }

    public EditDialog(Hub hub, Instance? instance)
        : base(instance == null ? "Add a Claude" : $"Rename {instance.Title}", 430)
    {
        var number = instance?.Number ?? hub.Store.Instances.Max(i => i.Number) + 1;
        var colour = instance?.Color ?? InstanceStore.DefaultColor(number);
        var label = new Label { Content = "_Name (optional), such as Work", Padding = new Thickness(0, 0, 0, 4) };
        label.SetResourceReference(ForegroundProperty, "Text");
        var name = new TextBox { Text = instance?.Label ?? "", MaxLength = 40 };
        label.Target = name;
        Body.Children.Add(label);
        Body.Children.Add(name);
        if (instance is not { IsMain: true })
        {
            Head("Icon colour");
            var colours = new WrapPanel();
            var names = new[] { "Blue", "Green", "Purple", "Brown", "Pink", "Teal", "Grey", "Red" };
            for (var n = 0; n < InstanceStore.Palette.Length; n++)
            {
                var hex = InstanceStore.Palette[n];
                var b = new RadioButton
                {
                    GroupName = "colour",
                    IsChecked = hex.Equals(colour, StringComparison.OrdinalIgnoreCase),
                    Content = new Border
                    {
                        Width = 16,
                        Height = 16,
                        CornerRadius = new CornerRadius(8),
                        Background = Theme.Brush(hex)
                    },
                    ToolTip = names[n],
                    Margin = new Thickness(0, 2, 7, 2)
                };
                AutomationProperties.SetName(b, names[n]);
                b.Checked += (_, _) => colour = hex;
                colours.Children.Add(b);
            }
            Body.Children.Add(colours);
        }
        CheckBox? separate = null;
        if (instance == null)
        {
            separate = Check("Keep its Claude Code settings separate too (recommended)", true);
            separate.Margin = new Thickness(0, 12, 0, 0);
            Say(
                "Off: Claude Code skills, settings and session history are shared with your normal Claude.",
                true).Margin = new Thickness(22, 0, 0, 0);
        }
        Button("Cancel", Close, false, true);
        Button(
            instance == null ? "Add and open" : "Save",
            () =>
            {
                try
                {
                    if (instance == null)
                    {
                        Result = hub.Add(name.Text, separate!.IsChecked == true);
                        if (Result.Color != colour) hub.Rename(Result, name.Text, colour);
                    }
                    else
                    {
                        hub.Rename(instance, name.Text, colour);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    new MessageDialog("Could not save: " + e.Message) { Owner = this }.ShowDialog();
                    return;
                }
                Done();
            },
            true);
        Loaded += (_, _) =>
        {
            name.Focus();
            name.SelectAll();
        };
    }
}

internal sealed class RemoveDialog : Dialog
{
    public RemoveDialog(App app, Hub hub, InstanceState state) : base($"Remove {state.Instance.Title}", 460)
    {
        var i = state.Instance;
        Say(
            $"This takes {i.Title} out of the list and removes its shortcuts. "
                + "Your Claude account and the chats in it are not affected.");
        var delete = Check("Also delete its data from this PC", false);
        var folders = DataFolders.All(hub.Env, i);
        Say(
            "Its sign-in, settings, MCP set-up and local sessions"
                + (i.CodeDir.Length > 0 ? ", and its own Claude Code settings, skills and session history" : "")
                + ". This cannot be undone.\n"
                + string.Join("\n", folders.Length > 0 ? folders : new[] { state.Folder }),
            true).Margin = new Thickness(22, 0, 0, 0);
        if (state.Open) Say("It is open now and will be closed first.", false, 8);
        var progress = Say("", true);
        var closed = false;
        Closed += (_, _) => closed = true;
        var cancel = Button("Cancel", Close, false, true);
        var remove = Button("Remove", () => { });
        var busy = false;
        delete.Checked += (_, _) => remove.Content = "Remove and delete data";
        delete.Unchecked += (_, _) => remove.Content = "Remove";
        remove.Click += async (_, _) =>
        {
            if (busy) return;
            busy = true;
            remove.IsEnabled = false;
            if (state.Open) Theme.Announce(progress, $"Closing {i.Title}. Cancel keeps it in the list.");
            var quit = !state.Open || await app.QuitAsync(i);
            if (closed) return; // cancelled while waiting
            Theme.Announce(progress, "");
            if (quit && app.Try(() => hub.Remove(i, delete.IsChecked == true)))
            {
                Done();
            }
            else
            {
                busy = false;
                remove.IsEnabled = true;
            }
        };
        Loaded += (_, _) => cancel.Focus();
    }
}

/// <summary>
/// Shown when an instance opens signed out. Stays out of the way: it does not block the Claude window.
/// </summary>
internal sealed class SignInDialog : Dialog
{
    public SignInDialog(App app, Hub hub, Instance instance) : base($"Sign in to {instance.Title}", 430)
    {
        var linksOn = LinkRouter.IsDefault;
        Fill();
        Corner();
        ShowActivated = false;

        void Check()
        {
            if (!hub.Store.Instances.Contains(instance)
                || hub.States.FirstOrDefault(s => s.Instance == instance) is { SignedIn: true })
            {
                Close();
            }
            else if (LinkRouter.IsDefault != linksOn)
            {
                linksOn = !linksOn;
                Fill();
            }
        }

        hub.Changed += Check;
        Closed += (_, _) => hub.Changed -= Check;

        void Fill()
        {
            Clear();
            Say($"In the {instance.Title} window:");
            if (linksOn)
            {
                Say(
                    "1.  Sign in with the other account.\n"
                        + "2.  If your browser asks to open Claude or Twinstance, allow it. "
                        + "Twinstance passes the sign-in to this window.");
                Say(
                    "If that does not work, continue with your e-mail address and type the code from the "
                        + "e-mail. Links go to this window for 10 minutes; "
                        + "to start again, choose Sign in in the list.",
                    true);
            }
            else
            {
                Say(
                    "1.  Choose to continue with your e-mail address, and enter the other account's address.\n"
                        + "2.  Open the e-mail and type its code into that window. Do not click the link on this PC: "
                        + "Windows would open it in your normal Claude.");
                Say("To use Google sign-in or e-mail links as well, set up sign-in links once.", true, 4);
                Button("Set up sign-in links", () =>
                {
                    hub.Arm(instance);
                    app.ShowLinks();
                });
            }
            Say("Your browser may still be signed in to your first account. Check which account it offers.", true);
            Button("Close", Close, true, true);
        }
    }
}

internal sealed class ChooseDialog : Dialog
{
    public Instance? Chosen { get; private set; }

    public ChooseDialog(Hub hub, LinkKind kind, Instance? suggested) : base("Open this link in which Claude?", 420)
    {
        Topmost = true;
        ShowInTaskbar = true;
        Say(
            kind == LinkKind.SignIn
                ? "This is a sign-in link. Choose the window you are signing in to."
                : kind == LinkKind.Connector ? "This finishes connecting a service. Choose the window you started from."
                : "A page asked to open Claude.");
        foreach (var instance in hub.Store.Instances)
        {
            var state = hub.States.FirstOrDefault(s => s.Instance == instance);
            var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            text.Inlines.Add(new Run(instance.Title) { FontWeight = FontWeights.SemiBold });
            text.Inlines.Add(
                new Run(
                    "   "
                        + (state == null
                            ? ""
                            : state.Email.Length > 0 ? state.Email
                            : state.SignedIn ? "signed in"
                            : "signed out")
                        + (state?.Open == true ? ", open" : "")));
            var b = new Button
            {
                Content = text,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 3, 0, 3),
                MinHeight = 34
            };
            AutomationProperties.SetName(b, text.Text.Length > 0 ? text.Text : instance.Title);
            b.Click += (_, _) =>
            {
                Chosen = instance;
                Done();
            };
            Body.Children.Add(b);
            if (instance == suggested) Loaded += (_, _) => b.Focus();
        }
        Button("Cancel", Close, false, true);
        Loaded += (_, _) => Activate();
    }
}

/// <summary>Explains the choice in Windows Settings, and stays visible beside it.</summary>
internal sealed class LinksDialog : Dialog
{
    public LinksDialog(App app, Hub hub, bool guide = false) : base("Sign-in links", 430)
    {
        var on = LinkRouter.IsDefault;
        var opened = guide;
        Fill();
        Corner();

        void Check()
        {
            if (LinkRouter.IsDefault != on)
            {
                on = !on;
                Fill();
            }
        }

        hub.Changed += Check;
        Closed += (_, _) => hub.Changed -= Check;

        void Fill()
        {
            Clear();
            if (on)
            {
                Say(
                    "On. Links that open Claude, such as those from sign-in e-mails, go to the window you are "
                        + "signing in to. If that is not clear, you are asked.");
                Say("To turn it off, choose Claude for the link type CLAUDE in Windows Settings.", true);
                Button("Open Windows Settings", app.SetUpLinks);
            }
            else if (opened)
            {
                Say("In Windows Settings, for Twinstance:");
                Say(
                    "1.  Choose the entry for the link type CLAUDE. It shows Claude now.\n"
                        + "2.  Choose Twinstance, then Set default.");
                Say(
                    "This window changes to On when it worked. If the page shows no such entry, search for "
                        + "CLAUDE under Default apps.",
                    true);
                Button("Open Windows Settings again", app.SetUpLinks);
            }
            else
            {
                Say(
                    "Windows sends every Claude link to one program: your normal Claude. "
                        + "That is why a sign-in started in Claude 2 lands in the wrong window.");
                Say(
                    "You can choose Twinstance for these links in Windows Settings. The steps stay on screen. "
                        + "Only you can make this choice.");
                Say("Links are passed to Claude on this PC and never stored or sent anywhere.", true);
                Button(
                    "Open Windows Settings",
                    () =>
                    {
                        opened = true;
                        Fill();
                        app.SetUpLinks();
                    },
                    true);
            }
            Button("Close", Close, false, true);
        }
    }
}

internal sealed class ReminderDialog : Dialog
{
    public ReminderDialog(Hub hub, Instance instance) : base($"Reset reminder for {instance.Title}", 420)
    {
        Say(
            "Enter the reset time Claude shows under Settings > Usage. "
                + "You get a notification then, while Twinstance is running.");
        var days = new WrapPanel();
        var start = (instance.ReminderUtc ?? DateTime.UtcNow.AddHours(5)).ToLocalTime();
        DateTime? day = start.Date;
        for (var n = 0; n < 8; n++)
        {
            var d = DateTime.Today.AddDays(n);
            var b = new RadioButton
            {
                GroupName = "day",
                Content = n == 0 ? "Today" : n == 1 ? "Tomorrow" : d.ToString("ddd d"),
                IsChecked = d == day
            };
            b.Checked += (_, _) => day = d;
            days.Children.Add(b);
        }
        Body.Children.Add(days);
        var time = new TextBox
        {
            Text = start.ToString("t"),
            Width = 90,
            Margin = new Thickness(0, 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(time, "Time");
        Body.Children.Add(time);
        var error = Say("", true, 4);
        if (instance.ReminderUtc != null)
        {
            Button("Clear", () =>
            {
                instance.ReminderUtc = null;
                hub.Store.Save();
                Done();
            });
        }
        Button("Cancel", Close, false, true);
        Button(
            "Set reminder",
            () =>
            {
                if (Parse(day, time.Text, DateTime.Now) is not { } at)
                {
                    time.Focus();
                    Theme.Announce(error, "Enter a time in the next eight days, such as 14:30.");
                    return;
                }
                instance.ReminderUtc = at.ToUniversalTime();
                hub.Store.Save();
                Done();
            },
            true);
    }

    internal static DateTime? Parse(DateTime? day, string time, DateTime now)
    {
        if (day == null
            || !DateTime.TryParse(time, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out var t)
            || t.Date != DateTime.MinValue.Date)
        {
            return null;
        }
        var at = DateTime.SpecifyKind(day.Value.Date + t.TimeOfDay, DateTimeKind.Local);
        return at > now && at < now.AddDays(8) ? at : null;
    }
}

internal sealed class SettingsDialog : Dialog
{
    public SettingsDialog(App app, Hub hub) : base("Settings", 460)
    {
        var s = hub.Store.Settings;
        void Save() => app.Try(hub.Store.Save);
        Head("Notifications");
        Check("When a limit has reset", s.NotifyResets, on =>
        {
            s.NotifyResets = on;
            Save();
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 0, 0, 4) };
        var words = new TextBlock
        {
            Text = "Tell me early, if the time is known:",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        row.Children.Add(words);
        foreach (var minutes in new[] { 0, 5, 15 })
        {
            var r = new RadioButton
            {
                GroupName = "lead",
                Content = minutes == 0 ? "no" : $"{minutes} min",
                IsChecked = s.ResetLeadMinutes == minutes
            };
            r.Checked += (_, _) =>
            {
                s.ResetLeadMinutes = minutes;
                Save();
            };
            row.Children.Add(r);
        }
        Body.Children.Add(row);
        Check($"When a new figure shows {Reminders.High:0}% or more used", s.NotifyHighUsage, on =>
        {
            s.NotifyHighUsage = on;
            Save();
        });
        Head("Behaviour");
        Check("Open extra Claudes again when an update closed them", s.ReopenAfterUpdate, on =>
        {
            s.ReopenAfterUpdate = on;
            Save();
        });
        Check("Start Twinstance with Windows, in the notification area", App.StartsWithWindows, on =>
            app.Try(() => app.StartWithWindows(on)));
        Say(
            "Separate taskbar icons, reminders and reopening work while Twinstance is running.",
            true).Margin = new Thickness(22, 0, 0, 0);
        Check("Put a shortcut on the desktop for each new Claude", s.DesktopShortcuts, on =>
        {
            s.DesktopShortcuts = on;
            Save();
        });
        Head("Colours");
        var themes = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, name) in new[] { ("system", "Same as Windows"), ("light", "Light"), ("dark", "Dark") })
        {
            var r = new RadioButton { GroupName = "theme", Content = name, IsChecked = s.Theme == key };
            r.Checked += (_, _) =>
            {
                s.Theme = key;
                Save();
                Theme.Apply(app, key);
                Theme.TitleBar(this);
                if (Owner != null) Theme.TitleBar(Owner);
            };
            themes.Children.Add(r);
        }
        Body.Children.Add(themes);
        Button("Close", Close, true, true);
    }
}

internal sealed class HelpDialog : Dialog
{
    private const string Site = "https://github.com/ahsanilya-s/claude-desktop-multi-instance";

    public HelpDialog() : base("Help and about", 460)
    {
        Say($"Twinstance {Program.Version}. Unofficial; not made or endorsed by Anthropic.");
        Head("Good to know");
        Say(
            "•  Press 1 to 9 to open a Claude from the list.\n"
                + "•  Each Claude has its own sign-in, settings and connectors. "
                + "Chats belong to the account, not to the window.\n"
                + "•  Two windows on the same account share one usage limit.\n"
                + "•  Shared by all: the Quick Entry shortcut, Claude in Chrome, and Claude's own start-with-Windows "
                + "setting.\n•  Every open Claude needs its own memory. Quit the ones you do not use.\n"
                + "•  Your normal Claude is never closed or changed by Twinstance. "
                + "Only you can add the request /twinstance to it, under Shared work.");
        Head("Privacy");
        Say(
            "Twinstance makes no network connections. It reads usage figures Claude saved on this PC, and "
                + "searches recent Claude Code session files for Claude's limit messages. "
                + "Shared work lists the conversations on this PC and reads one when it is continued, read or "
                + "searched. It keeps your permissions, notes and tasks and a list of what was read, not the "
                + "conversations. Twinstance checks whether a sign-in is stored but never uses, copies or sends it. "
                + "Your accounts' e-mail addresses are kept in its own settings on this PC.");
        Button("Troubleshooting guide", () => Open(Site + "/blob/main/docs/TROUBLESHOOTING.md"));
        Button("Open log", () => { if (Log.File != null && File.Exists(Log.File)) Open(Log.File); });
        Button("Close", Close, true, true);
    }

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
