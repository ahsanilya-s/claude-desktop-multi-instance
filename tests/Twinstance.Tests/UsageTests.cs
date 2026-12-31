using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Twinstance.Core;
using Twinstance.UI;

namespace Twinstance.Tests;

public static class UsageTests
{
    private static readonly DateTime Now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
    private static string Ms(DateTime t) => (Json.ToUnix(t) * 1000).ToString("0");

    private static UsageSample S(double hoursAgo, double? five, double? week = null) => new()
    {
        TakenUtc = Now.AddHours(-hoursAgo),
        FiveHour = five,
        Weekly = week
    };

    private static LimitHit H(LimitKind k, double hoursAgo, double resetIn) => new()
    {
        Kind = k,
        HitUtc = Now.AddHours(-hoursAgo),
        ResetUtc = Now.AddHours(resetIn)
    };

    private static UsageReport R(params object[] parts)
    {
        var r = new UsageReport();
        r.History.AddRange(parts.OfType<UsageSample>());
        r.Hits.AddRange(parts.OfType<LimitHit>());
        return r;
    }

    private static string Hit(DateTime at, DateTime reset, string type = "five_hour", string status = "rejected") =>
        $"{{\"type\":\"assistant\",\"timestamp\":\"{at:yyyy-MM-ddTHH:mm:ss.fffZ}"
        + $"\",\"apiErrorParams\":{{\"rate_limit_info\":{{\"status\":\"{status}\",\"resetsAt\":"
        + $"{Json.ToUnix(reset):0},\"rateLimitType\":\"{type}\"}}}}}}";

    public static void Reads_only_the_signed_in_accounts_figures()
    {
        var dir = Path.Combine(Runner.Root, "d");
        Check.Write(
            Path.Combine(dir, "config.json"),
            "{\"lastKnownAccountUuid\":\"acc\",\"lastActiveOrgUuid\":\"org\",\"oauth:tokenCacheV2\":\"x\"}");
        Check.Write(
            Path.Combine(dir, "plan-usage-history.json"),
            "{\"version\":2,\"samples\":["
                + $"{{\"t\":{Ms(Now.AddHours(-1))},\"org\":\"org\",\"u\":{{\"fh\":12,\"sd\":40}}}},"
                + $"{{\"t\":{Ms(Now.AddMinutes(-5))},\"org\":\"other\",\"u\":{{\"fh\":99}}}},"
                + $"{{\"t\":{Ms(Now.AddDays(3))},\"org\":\"org\",\"u\":{{\"fh\":1}}}},"
                + "{\"t\":\"bad\",\"org\":\"org\"},"
                + "{\"t\":5,\"org\":\"org\",\"u\":{\"fh\":3}},"
                + "null]}");
        var reader = new UsageReader(AppEnv.Sandbox(Runner.Root));
        var a = reader.ReadAccount(dir)!;
        Check.True(a.SignedIn && a.Id == "acc", "account");
        var r = reader.Read(dir, "", a, Now);
        Check.Equal(1, r.History.Count);
        Check.Equal(12.0, r.History[0].FiveHour!.Value);
        Check.Equal(40.0, r.History[0].Weekly!.Value);
    }

    public static void Missing_or_broken_files_give_no_figure()
    {
        var reader = new UsageReader(AppEnv.Sandbox(Runner.Root));
        Check.True(reader.ReadAccount(Path.Combine(Runner.Root, "none")) == null, "no config");
        var dir = Path.Combine(Runner.Root, "b");
        Check.Write(Path.Combine(dir, "plan-usage-history.json"), "[1,2");
        var r = reader.Read(dir, "", new Account { Id = "a", Org = "o", SignedIn = true }, Now);
        Check.Equal(LimitState.NoFigure, UsageReader.View(r, LimitKind.FiveHour, Now).State);
        Check.Equal("No figure", Wording.Limit(UsageReader.View(r, LimitKind.Weekly, Now), Now).Main);
    }

    public static void Exact_resets_come_from_Claudes_refusals_only()
    {
        Check.True(
            UsageReader.ParseHit(Hit(Now, Now.AddHours(2))) is { Kind: LimitKind.FiveHour } h
                && h.ResetUtc == Now.AddHours(2),
            "real refusal");
        Check.True(UsageReader.ParseHit(Hit(Now, Now.AddHours(9))) == null, "impossible: later than its window");
        Check.True(UsageReader.ParseHit(Hit(Now, Now.AddHours(1), "five_hour", "allowed")) == null, "not refused");
        Check.True(UsageReader.ParseHit(Hit(Now, Now.AddHours(1), "one_minute")) == null, "unknown kind");
        Check.True(
            UsageReader.ParseHit(
                "{\"type\":\"user\",\"timestamp\":\"2026-12-29T12:00:00Z\",\"message\":\""
                    + Hit(Now, Now.AddHours(2)).Replace("\"", "\\\"")
                    + "\"}") == null,
            "text in a chat does not count");
    }

    public static void Refusals_belong_to_the_account_that_ran_the_session()
    {
        var env = AppEnv.Sandbox(Runner.Root);
        var dir = Path.Combine(Runner.Root, "d");
        var now = DateTime.UtcNow;
        string mine = Guid.NewGuid().ToString(), other = Guid.NewGuid().ToString();
        Check.Write(
            Path.Combine(dir, @"claude-code-sessions\acc\org\local_1.json"),
            $"{{\"cliSessionId\":\"{mine}\"}}");
        var file = Check.Write(
            Path.Combine(env.SharedCodeDir, $@"projects\p\{mine}.jsonl"),
            new string('x', 2 << 20) + "\n" + Hit(now, now.AddHours(1)) + "\n");
        Check.Write(Path.Combine(env.SharedCodeDir, $@"projects\p\{other}.jsonl"), Hit(now, now.AddHours(3)) + "\n");
        var reader = new UsageReader(env);
        var a = new Account { Id = "acc", Org = "org", SignedIn = true };
        Check.Equal(1, reader.Read(dir, "", a, now).Hits.Count);
        File.AppendAllText(file, Hit(now.AddSeconds(5), now.AddDays(2), "seven_day") + "\n");
        var hits = reader.Read(dir, "", a, now).Hits;
        Check.Equal(2, hits.Count, "added line is picked up once");
        Check.Equal(2, reader.Read(dir, "", a, now).Hits.Count, "not doubled");
        Check.Write(
            Path.Combine(Runner.Root, $@"separate\projects\q\{mine}.jsonl"),
            Hit(now.AddSeconds(9), now.AddHours(1)) + "\n");
        Check.Equal(
            3,
            reader.Read(dir, Path.Combine(Runner.Root, "separate"), a, now).Hits.Count,
            "own and shared Claude Code folders are both searched");
    }

    public static void Old_figures_are_never_shown_as_current()
    {
        var v = UsageReader.View(R(S(2, 60, 30)), LimitKind.FiveHour, Now);
        Check.Equal(LimitState.Known, v.State);
        Check.Equal(Now.AddHours(3), v.ResetByUtc!.Value, "latest possible reset");
        Check.True(v.ResetUtc == null, "not called exact");
        Check.True(Wording.Limit(v, Now).Full.Contains("at the latest"), "said so");
        Check.Equal(LimitState.Expired, UsageReader.View(R(S(5.1, 60)), LimitKind.FiveHour, Now).State);
        Check.Equal(LimitState.Known, UsageReader.View(R(S(100, null, 30)), LimitKind.Weekly, Now).State);
        Check.Equal(LimitState.Expired, UsageReader.View(R(S(169, null, 30)), LimitKind.Weekly, Now).State);
        Check.True(
            UsageReader.View(R(S(1, 0)), LimitKind.FiveHour, Now).ResetByUtc == null,
            "nothing used: no window, no reset time");
        Check.True(
            UsageReader.View(R(S(1, null, 30)), LimitKind.Weekly, Now).ResetByUtc == null,
            "weekly reset is not guessed");
    }

    public static void Reached_limits_show_the_exact_reset()
    {
        var r = R(S(2, 60), H(LimitKind.FiveHour, 1, 1.5));
        var v = UsageReader.View(r, LimitKind.FiveHour, Now);
        Check.Equal(LimitState.Reached, v.State);
        Check.Equal(Now.AddHours(1.5), v.ResetUtc!.Value);
        Check.Equal(
            LimitState.Expired,
            UsageReader.View(R(S(3, 60), H(LimitKind.FiveHour, 2, -0.5)), LimitKind.FiveHour, Now).State,
            "after the reset");
        Check.Equal(
            LimitState.Known,
            UsageReader.View(R(H(LimitKind.Weekly, 5, 20), S(1, null, 10)), LimitKind.Weekly, Now).State,
            "newer figure shows room");
    }

    public static void A_known_weekly_reset_marks_older_figures_as_over()
    {
        var r = R(S(72, null, 48));
        r.WeeklyResetUtc = Now.AddDays(-9); // so the last one was two days ago
        Check.Equal(LimitState.Expired, UsageReader.View(r, LimitKind.Weekly, Now).State, "reset two days ago");
        r = R(S(24, null, 48));
        r.WeeklyResetUtc = Now.AddDays(-9);
        var v = UsageReader.View(r, LimitKind.Weekly, Now);
        Check.Equal(LimitState.Known, v.State);
        Check.Equal(Now.AddDays(5), v.ResetExpectedUtc!.Value);
        Check.True(v.ResetUtc == null && Wording.Limit(v, Now).Full.Contains("Expected"), "called expected, not exact");
        r.WeeklyResetUtc = Now.AddDays(5);
        Check.Equal(
            Now.AddDays(5),
            UsageReader.View(r, LimitKind.Weekly, Now).ResetExpectedUtc!.Value,
            "a later known time");
        Check.Equal(
            "No recent figure",
            Wording.Availability(State(R(S(72, null, 48))), Now).Text,
            "three days old is not called available");
    }

    private static InstanceState State(UsageReport r, string id = "a", int n = 2) => new()
    {
        Instance = new Instance { Id = id, Number = n },
        Usage = r,
        Account = new Account { Id = "acc", Org = "o", SignedIn = true }
    };

    public static void Reminders_come_once_and_never_late()
    {
        var shown = new HashSet<string>();
        var s = new Settings();
        var states = new[]
        {
            State(R(H(LimitKind.FiveHour, 3, -0.1))),
            State(R(H(LimitKind.FiveHour, 3, -0.1)), "b", 3)
        };
        Check.Equal(1, Reminders.Due(states, s, shown, Now).Count, "one account, one notice");
        Check.Equal(0, Reminders.Due(states, s, shown, Now.AddMinutes(1)).Count, "not repeated");
        Check.Equal(
            0,
            Reminders.Due(new[] { State(R(H(LimitKind.FiveHour, 8, -4))) }, s, new HashSet<string>(), Now).Count,
            "too old to be news");
        Check.Equal(
            0,
            Reminders.Due(new[] { State(R(H(LimitKind.FiveHour, 1, 0.2))) }, s, new HashSet<string>(), Now).Count,
            "not yet");
        Check.Equal(
            1,
            Reminders.Due(
                new[] { State(R(H(LimitKind.FiveHour, 1, 0.2))) },
                new Settings { ResetLeadMinutes = 15 },
                new HashSet<string>(),
                Now).Count,
            "early warning");
        Check.Equal(
            0,
            Reminders.Due(
                new[] { State(R(H(LimitKind.FiveHour, 3, -0.1))) },
                new Settings { NotifyResets = false },
                new HashSet<string>(),
                Now).Count,
            "switched off");
    }

    public static void High_use_is_told_once_per_period()
    {
        var shown = new HashSet<string>();
        Check.Equal(1, Reminders.Due(new[] { State(R(S(0.1, 85))) }, new Settings(), shown, Now).Count);
        Check.Equal(
            0,
            Reminders.Due(new[] { State(R(S(0.1, 85), S(0, 91))) }, new Settings(), shown, Now.AddMinutes(9)).Count,
            "same period");
        Check.Equal(
            0,
            Reminders.Due(new[] { State(R(S(0.1, 50))) }, new Settings(), new HashSet<string>(), Now).Count,
            "low");
        Check.Equal(
            0,
            Reminders.Due(new[] { State(R(S(3, 85))) }, new Settings(), new HashSet<string>(), Now).Count,
            "old reading");
    }

    public static void Notices_do_not_promise_more_than_is_known()
    {
        var both = Reminders.Due(
            new[] { State(R(H(LimitKind.FiveHour, 3, -0.1), H(LimitKind.Weekly, 2, 40))) },
            new Settings(),
            new HashSet<string>(),
            Now);
        Check.Equal(1, both.Count);
        Check.True(both[0].Text.Contains("weekly limit still applies"), both[0].Text);
        var bound = Reminders.Due(new[] { State(R(S(5.2, 90))) }, new Settings(), new HashSet<string>(), Now);
        Check.Equal(1, bound.Count);
        Check.True(
            bound[0].Title.StartsWith("A five-hour window") && bound[0].Text.Contains("Settings > Usage"),
            bound[0].Text);
        Check.Equal(
            "Limit reached",
            Reminders.Due(new[] { State(R(S(0.1, 100))) }, new Settings(), new HashSet<string>(), Now)[0].Title);
        Check.True(
            UsageReader.View(R(H(LimitKind.Weekly, 5, 20), S(1, null, 5)), LimitKind.Weekly, Now).ResetUtc == null,
            "a reset time from before a newer figure is dropped");
    }

    public static void The_same_account_in_two_windows_is_joined()
    {
        var m = UsageReader.Merge(new[] { R(S(3, 10), S(1, 30)), R(S(2, 20), S(1, 30), H(LimitKind.Weekly, 1, 9)) });
        Check.Equal(3, m.History.Count);
        Check.Equal(30.0, m.History.Last().FiveHour!.Value);
        Check.Equal(1, m.Hits.Count);
    }

    public static void The_address_is_taken_only_from_the_same_account()
    {
        var dir = Path.Combine(Runner.Root, "d");

        void W(string s, string acc, string mail) => Check.Write(
            Path.Combine(dir, $@"local-agent-mode-sessions\acc\org\{s}\.claude\.claude.json"),
            $"{{\"oauthAccount\":{{\"accountUuid\":\"{acc}\",\"emailAddress\":\"{mail}\"}}}}");

        var r = new UsageReader(AppEnv.Sandbox(Runner.Root));
        var a = new Account { Id = "acc", Org = "org", SignedIn = true };
        W("1", "other", "other@example.com");
        Check.Equal(null, r.FindEmail(dir, a));
        W("2", "acc", "me@example.com");
        Check.Equal("me@example.com", r.FindEmail(dir, a));
    }

    public static void Typed_reminders_work_when_signed_out()
    {
        var st = new InstanceState
        {
            Instance = new Instance { Id = "a", Number = 2, ReminderUtc = Now.AddMinutes(-1) }
        };
        Check.Equal(
            1,
            Reminders.Due(new[] { st }, new Settings { NotifyResets = false }, new HashSet<string>(), Now).Count);
        var noon = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Local);
        Check.Equal(noon.AddHours(2.5), ReminderDialog.Parse(noon, "14:30", noon)!.Value);
        foreach (var bad in new[] { "11:00", "x", "", "25:00" })
            Check.True(ReminderDialog.Parse(noon, bad, noon) == null, "refuse " + bad);
    }

    public static void Availability_is_said_plainly()
    {
        Check.True(
            Wording.Availability(
                State(R(H(LimitKind.FiveHour, 1, 1), H(LimitKind.Weekly, 1, 30))),
                Now) is { Mood: Wording.Mood.Critical } a
                && a.Text.Contains(Now.AddHours(30).ToLocalTime().ToString("ddd")),
            "the later limit decides");
        Check.Equal("Available", Wording.Availability(State(R(S(1, 20))), Now).Text);
        Check.Equal("No recent figure", Wording.Availability(State(R(S(30, 20))), Now).Text);
        Check.Equal("Close to a limit", Wording.Availability(State(R(S(1, 20, 95))), Now).Text);
        Check.Equal("Limit was reached", Wording.Availability(State(R(S(1, 100))), Now).Text);
        Check.Equal("No recent figure", Wording.Availability(State(R(S(130, 60, 30))), Now).Text, "old weekly figure");
        Check.Equal("Signed out", Wording.Availability(new InstanceState { Instance = new Instance() }, Now).Text);
    }
}
