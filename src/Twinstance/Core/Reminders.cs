using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Twinstance.Core;

public sealed class Notice
{
    public string Key = "", Title = "", Text = "";
    public Instance Instance = null!;
}

/// <summary>Decides which notifications are due. Pure: the same input always gives the same answer.</summary>
public static class Reminders
{
    public const double High = 80;

    /// <param name="shown">Keys already shown; new ones are added.</param>
    public static List<Notice> Due(
        IEnumerable<InstanceState> states,
        Settings settings,
        ISet<string> shown,
        DateTime nowUtc)
    {
        var due = new List<Notice>();
        var lead = TimeSpan.FromMinutes(settings.ResetLeadMinutes);
        var accounts = new HashSet<string>();
        foreach (var state in states)
        {
            var instance = state.Instance;
            if (instance.ReminderUtc is { } typed && typed <= nowUtc)
            {
                Add(
                    $"typed|{instance.Id}|{Stamp(typed)}",
                    "Your reminder",
                    nowUtc - typed < TimeSpan.FromHours(12),
                    $"{instance.Title}: the reset time you set has come.");
            }

            // Two instances on one account share its limits, so one notice is enough.
            if (state.Account is not { SignedIn: true } account || !accounts.Add(account.Key)) continue;
            foreach (var hit in state.Usage.Hits.GroupBy(h => (h.Kind, h.ResetUtc)).Select(g => g.First()))
            {
                if (!settings.NotifyResets || hit.ResetUtc - lead > nowUtc) continue;
                var early = hit.ResetUtc > nowUtc;
                var week = hit.Kind == LimitKind.FiveHour
                    ? UsageReader.View(state.Usage, LimitKind.Weekly, nowUtc)
                    : null;
                var still = week is { State: LimitState.Reached }
                    ? $" The weekly limit still applies until {week.ResetUtc!.Value.ToLocalTime():ddd t}."
                    : "";
                Add(
                    $"reset|{account.Key}|{hit.Kind}|{Stamp(hit.ResetUtc)}",
                    early ? "Limit resets soon" : "Limit has reset",
                    nowUtc - hit.ResetUtc < TimeSpan.FromHours(2),
                    $"{instance.Title}: the {Name(hit.Kind)} limit "
                        + (early ? "resets" : "reset")
                        + $" at {hit.ResetUtc.ToLocalTime():t}.{still}");
            }
            foreach (var kind in new[] { LimitKind.FiveHour, LimitKind.Weekly })
            {
                var view = UsageReader.View(state.Usage, kind, nowUtc);
                if (settings.NotifyHighUsage
                    && view.State == LimitState.Known
                    && view.Percent >= High
                    && nowUtc - view.TakenUtc < TimeSpan.FromHours(1)
                    && !RecentlyShown(
                        shown,
                        $"high|{account.Key}|{kind}|",
                        nowUtc - (kind == LimitKind.FiveHour ? TimeSpan.FromHours(5) : TimeSpan.FromDays(7))))
                {
                    Add(
                        $"high|{account.Key}|{kind}|{Stamp(nowUtc)}",
                        view.Percent >= 100 ? "Limit reached" : "Close to a limit",
                        true,
                        $"{instance.Title}: {view.Percent:0}% of the {Name(kind)} limit was used at "
                            + $"{view.TakenUtc.ToLocalTime():t}.");
                }
            }

            // The five-hour window is over for certain five hours after a reading. Worth saying only if it
            // was nearly full.
            var last = state.Usage.History.LastOrDefault(s => s.FiveHour != null);
            if (settings.NotifyResets
                && last?.FiveHour >= High
                && last.TakenUtc.AddHours(5) <= nowUtc
                && !state.Usage.Hits.Any(h => h.Kind == LimitKind.FiveHour && h.ResetUtc > last.TakenUtc))
            {
                Add(
                    $"bound|{account.Key}|{Stamp(last.TakenUtc)}",
                    "A five-hour window has ended",
                    nowUtc - last.TakenUtc.AddHours(5) < TimeSpan.FromHours(1),
                    $"{instance.Title}: the window that was {last.FiveHour:0}% used is over. "
                        + "Settings > Usage in Claude shows where you are now.");
            }

            void Add(string key, string title, bool fresh, string text)
            {
                if (shown.Add(key) && fresh)
                    due.Add(new Notice { Key = key, Title = title, Text = text, Instance = instance });
            }
        }
        return due;
    }

    public static string Name(LimitKind kind) => kind == LimitKind.FiveHour ? "five-hour" : "weekly";
    private static string Stamp(DateTime utc) => Json.ToUnix(utc).ToString("0", CultureInfo.InvariantCulture);

    private static bool RecentlyShown(IEnumerable<string> shown, string prefix, DateTime since) => shown.Any(k =>
        k.StartsWith(prefix, StringComparison.Ordinal)
        && double.TryParse(k.Substring(prefix.Length), NumberStyles.Any, CultureInfo.InvariantCulture, out var t)
        && t >= Json.ToUnix(since));
}
