using System;
using Twinstance.Core;

namespace Twinstance.UI;

/// <summary>Turns usage facts into plain words. Everything shown says how old it is, and nothing is guessed.</summary>
internal static class Wording
{
    public static string Ago(DateTime utc, DateTime nowUtc)
    {
        var span = nowUtc - utc;
        if (span.TotalMinutes < 1.5) return "just now";
        if (span.TotalMinutes < 60) return $"{span.TotalMinutes:0} min ago";
        if (span.TotalHours < 24) return $"{Math.Floor(span.TotalHours):0} h ago";
        return span.TotalDays < 2 ? "yesterday" : $"{Math.Floor(span.TotalDays):0} days ago";
    }

    public static string When(DateTime utc, DateTime nowUtc)
    {
        var at = utc.ToLocalTime();
        var today = nowUtc.ToLocalTime().Date;

        // Within a day or a week, the shorter form is still clear.
        return at.Date == today || (utc > nowUtc && utc - nowUtc < TimeSpan.FromHours(12))
            ? $"{at:t}"
            : at > today && at.Date < today.AddDays(7) ? $"{at:ddd} {at:t}"
            : $"{at:ddd d MMM} {at:t}";
    }

    /// <summary>
    /// Main figure, its age, its reset, and one full sentence for the tooltip, the details panel and screen
    /// readers.
    /// </summary>
    public static (string Main, string Age, string Reset, string Full) Limit(LimitView view, DateTime nowUtc)
    {
        var name = view.Kind == LimitKind.FiveHour ? "five-hour" : "weekly";
        var ago = Ago(view.TakenUtc, nowUtc);
        var used = $"{view.Percent:0}% of the {name} limit was used {ago}.";
        switch (view.State)
        {
            case LimitState.Reached:
                var at = When(view.ResetUtc!.Value, nowUtc);
                return (
                    "Reached",
                    ago,
                    $"resets {at}",
                    $"Claude said {ago} that the {name} limit was reached and resets {at}. "
                        + "A plan change or an early reset can end it sooner.");
            case LimitState.Known when view.ResetByUtc is { } by:
                return (
                    $"{view.Percent:0}%",
                    ago,
                    $"resets by {When(by, nowUtc)}",
                    $"{used} It resets by {When(by, nowUtc)} at the latest; the real time can be earlier.");
            case LimitState.Known when view.ResetExpectedUtc is { } expected:
                return (
                    $"{view.Percent:0}%",
                    ago,
                    $"expected {When(expected, nowUtc)}",
                    $"{used} Expected reset: {When(expected, nowUtc)}, because Claude gave the exact time "
                        + "once before and the weekly reset falls on the same day and time each week.");
            case LimitState.Known:
                return (
                    $"{view.Percent:0}%",
                    ago,
                    "",
                    $"{used} Claude has not saved a reset time; it is under Settings > Usage in Claude.");
            case LimitState.Expired:
                return (
                    "Reset since",
                    "",
                    $"was {view.Percent:0}%, {ago}",
                    $"The last {name} reading, {view.Percent:0}% {ago}, is from a period that has ended. "
                        + "There is no newer one.");
            default:
                return (
                    "No figure",
                    "",
                    "",
                    $"Claude has not saved a {name} figure for this account on this PC. "
                        + "Some plans have no such limit. Settings > Usage in Claude shows it.");
        }
    }

    public enum Mood { None, Good, Warning, Critical }

    public static (string Text, Mood Mood) Availability(InstanceState state, DateTime nowUtc)
    {
        if (!state.SignedIn) return (state.Open ? "Waiting for sign-in" : "Signed out", Mood.None);
        var five = UsageReader.View(state.Usage, LimitKind.FiveHour, nowUtc);
        var week = UsageReader.View(state.Usage, LimitKind.Weekly, nowUtc);
        if (week.State == LimitState.Reached || five.State == LimitState.Reached)
        {
            var until =
                week.State == LimitState.Reached && (five.State != LimitState.Reached || week.ResetUtc > five.ResetUtc)
                    ? week.ResetUtc
                    : five.ResetUtc;
            return ($"Limited until {When(until!.Value, nowUtc)}", Mood.Critical);
        }
        bool fiveNow = UsageReader.Recent(five, nowUtc), weekNow = UsageReader.Recent(week, nowUtc);
        if ((fiveNow && five.Percent >= 100) || (week.State == LimitState.Known && week.Percent >= 100))
            return ("Limit was reached", Mood.Critical);
        if ((fiveNow && five.Percent >= Reminders.High)
            || (week.State == LimitState.Known && week.Percent >= Reminders.High))
        {
            return ("Close to a limit", Mood.Warning);
        }
        return fiveNow || weekNow ? ("Available", Mood.Good) : ("No recent figure", Mood.None);
    }
}
