using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>
/// Asks whether one account may read another account's work. Only a click on Allow gives permission: no key is set for
/// it, and it works only after a moment, so nothing typed or clicked in Claude can hit it by chance. What it gives is
/// always one of the lines that are ticked here.
/// </summary>
internal sealed class ConsentDialog : Dialog
{
    public bool Allowed { get; private set; }

    public ConsentDialog(WorkDesk work, Consent q)
        : base(q.Offered ? "Share this work" : "May this account read it?", 480)
    {
        ShowInTaskbar = true;
        bool ready = false, chosen = false;
        Button allow = null!;
        CheckBox both = null!, own = null!;
        var agreed = "";
        var words = Say("");
        var rest = new List<Action>();
        var owner = work.Name(q.Owner);
        string Reader() => q.Reader.Length > 0 ? work.Name(q.Reader) : "that account";

        void Bold(TextBlock t, params string[] parts)
        {
            t.Inlines.Clear();
            for (var n = 0; n < parts.Length; n++)
            {
                t.Inlines.Add(new Run(parts[n])
                {
                    FontWeight = n % 2 == 1 ? FontWeights.SemiBold : FontWeights.Normal
                });
            }
        }

        if (q.Reader.Length == 0)
        {
            Bold(words, "Who may read work of ", work.Full(q.Owner), "?");
            foreach (var key in q.Readers)
            {
                var r = new RadioButton
                {
                    GroupName = "reader",
                    Content = work.Full(key),
                    Margin = new Thickness(0, 2, 0, 2)
                };
                r.Checked += (_, _) =>
                {
                    q.Reader = key;
                    foreach (var a in rest) a();
                };
                Body.Children.Add(r);
            }
        }
        else if (q.Offered)
        {
            Bold(words, "Let ", work.Full(q.Reader), " read work of ", work.Full(q.Owner), "?");
        }
        else
        {
            Bold(words, "", work.Full(q.Reader), " wants to read work of ", work.Full(q.Owner), ".");
        }

        Head("What it may read");
        var name = Path.GetFileName(q.Project) is { Length: > 0 } last ? last : q.Project;

        void Choice(Reach reach, string text, string? tip = null)
        {
            var r = new RadioButton
            {
                GroupName = "reach",
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                IsChecked = q.Reach == reach,
                Margin = new Thickness(0, 2, 0, 2),
                ToolTip = tip
            };
            chosen |= q.Reach == reach;
            AutomationProperties.SetName(r, text);
            r.Checked += (_, _) =>
            {
                q.Reach = reach;
                chosen = true;
                foreach (var a in rest) a();
            };
            Body.Children.Add(r);
        }

        if (q.Item != null)
        {
            Choice(
                Reach.Conversation,
                work.Shown(q.Item)
                    ? $"Only this conversation: \"{Words.Cut(q.Item.Title, 90)}\""
                    : $"Only this conversation, last used {Wording.Ago(q.Item.LastUtc, DateTime.UtcNow)}");
        }
        if (q.Project.Length > 0)
        {
            Choice(
                Reach.Project,
                $"All its conversations in {name}, also later ones, with its notes and tasks. "
                    + "You are not asked again there.",
                q.Project);
        }
        Choice(Reach.Everything, "All its conversations on this PC, in every project");

        void Write(CheckBox box, string text)
        {
            ((TextBlock)box.Content).Text = text;
            AutomationProperties.SetName(box, text);
        }

        both = Check("", false, on =>
        {
            q.BothWays = on;
            foreach (var a in rest) a();
        });
        both.Margin = new Thickness(0, 10, 0, 6);

        // One conversation has no other way round, so this goes only with a project or with everything.
        rest.Add(() =>
        {
            both.IsEnabled = chosen && q.Reach != Reach.Conversation;
            if (!both.IsEnabled) both.IsChecked = false;
            Write(
                both,
                $"Also the other way round: {owner} may read "
                    + (!both.IsEnabled ? "work" : q.Reach == Reach.Everything ? "all work" : $"the work in {name}")
                    + $" of {Reader()}");
        });

        // Several people can take turns on one PC. Being signed in shows whose work it is; if someone is not,
        // the person has to say it. A tick counts only for the words it was set for.
        own = Check("", false, _ => Enable());
        rest.Add(() =>
        {
            var absent = new[] { q.Owner, q.BothWays ? q.Reader : "" }
                .Where(k => k.Length > 0 && !work.SignedIn(k))
                .Select(work.Name)
                .ToList();
            var text = absent.Count == 0
                ? ""
                : $"{string.Join(" and ", absent)} "
                    + (absent.Count == 1 ? "is" : "are")
                    + " not signed in here now. The work is mine, or its owner"
                    + (absent.Count == 1 ? "" : "s")
                    + " agreed to this.";
            if (text != agreed)
            {
                own.IsChecked = false;
                agreed = text;
            }
            Write(own, text);
            own.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        void Enable()
        {
            if (allow != null)
            {
                allow.IsEnabled =
                    ready && chosen && q.Reader.Length > 0 && (agreed.Length == 0 || own.IsChecked == true);
            }
        }

        rest.Add(Enable);
        foreach (var a in rest) a();
        Say(
            "What it reads becomes part of its conversation, so it goes to Anthropic under that account. "
                + "You can stop this at any time; what was read stays there.",
            true,
            2);

        Button(q.Offered ? "Cancel" : "Don't allow", Close, false, true);
        allow = Button("Allow", () =>
        {
            Allowed = true;
            Close();
        });
        allow.SetResourceReference(StyleProperty, "Primary");
        allow.IsEnabled = false;
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        wait.Tick += (_, _) =>
        {
            wait.Stop();
            ready = true;
            Enable();
        };
        Loaded += (_, _) => wait.Start();
        Closed += (_, _) => wait.Stop();
    }
}

/// <summary>Adds the plugin to Claude, or takes it out. It says exactly what is placed where.</summary>
internal sealed class PluginDialog : Dialog
{
    public PluginDialog(App app, Hub hub, bool needed = false) : base("Shared work inside Claude", 470)
    {
        var on = hub.Plugin.IsOn;
        if (on)
        {
            Say("Claude knows the request /twinstance in the Code tab. In any conversation, for example:");
            Examples();
            Say("A conversation that was already open learns it when you open it again.", true, 4);
            Button("Remove from Claude", () => { if (app.Try(hub.Plugin.Remove)) Done(); });
        }
        else
        {
            Say(
                needed
                    ? "Claude needs one small addition to continue work from here. "
                        + "It teaches the Code tab the request /twinstance. In any conversation, for example:"
                    : "This teaches the Code tab of Claude the request /twinstance. In any conversation, for example:");
            Examples();
            Say(
                "It adds one folder of its own, and nothing else in Claude is changed. "
                    + "You can take it out here at any time.\n"
                    + string.Join("\n", hub.Plugin.Folders),
                true,
                4);
            Button("Add to Claude", () => { if (app.Try(hub.Plugin.Place)) Done(); }, true);
        }
        Button(on ? "Close" : "Not now", Close, false, true);

        void Examples()
        {
            foreach (var (say, means) in new[]
            {
                ("/twinstance continue", "go on with the latest work of another account here"),
                ("/twinstance share with Claude 2", "let it read this project's work"),
                ("/twinstance stop", "end that"),
                ("/twinstance help", "everything else: find, notes, tasks, who is working")
            })
            {
                var t = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
                t.Inlines.Add(new Run(say) { FontFamily = new System.Windows.Media.FontFamily("Consolas") });
                t.Inlines.Add(new Run("   " + means));
                Body.Children.Add(t);
            }
        }
    }
}
