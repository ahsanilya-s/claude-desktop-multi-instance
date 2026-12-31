using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

public enum LimitKind { FiveHour, Weekly }

/// <summary>One figure Claude itself saved: share of a limit used, at a moment.</summary>
public sealed class UsageSample
{
    public DateTime TakenUtc;
    public double? FiveHour;
    public double? Weekly;
}

/// <summary>Claude refused a message because a limit was reached, and said when it resets.</summary>
public sealed class LimitHit
{
    public LimitKind Kind;
    public DateTime HitUtc;
    public DateTime ResetUtc;
}

public sealed class Account
{
    public string Id = "";
    public string Org = "";
    public string Email = "";
    public bool SignedIn;
    public string Key => Id + "/" + Org;
}

public enum LimitState { NoFigure, Expired, Known, Reached }

/// <summary>What can truthfully be said about one limit right now, and how it is known.</summary>
public sealed class LimitView
{
    public LimitKind Kind;
    public LimitState State;
    public double Percent;
    public DateTime TakenUtc;

    /// <summary>Exact, from Claude's own refusal message.</summary>
    public DateTime? ResetUtc;

    /// <summary>
    /// The latest possible reset: five hours after a reading that showed use. The real one may be earlier.
    /// </summary>
    public DateTime? ResetByUtc;

    /// <summary>
    /// Expected weekly reset: whole weeks after an exact one. Anthropic says the weekly day and time are
    /// fixed per account.
    /// </summary>
    public DateTime? ResetExpectedUtc;
}

public sealed class UsageReport
{
    public List<UsageSample> History = new();
    public List<LimitHit> Hits = new();

    /// <summary>The last exact weekly reset known for this account, also from earlier days.</summary>
    public DateTime? WeeklyResetUtc;
}

/// <summary>
/// Reads the usage figures Claude Desktop and Claude Code already saved on this PC. No network, no tokens, nothing
/// written. The files are Claude's own and undocumented, so anything unexpected becomes "no figure".
/// </summary>
public sealed class UsageReader
{
    private readonly AppEnv env;
    private readonly Dictionary<string, (long Size, DateTime Time, List<LimitHit> Hits)> scanned = new();
    private readonly Dictionary<string, (DateTime Time, string? CliId)> sessions = new();
    private readonly Dictionary<string, (DateTime Time, Account Account)> accounts = new();

    public UsageReader(AppEnv env)
    {
        this.env = env;
    }

    public Account? ReadAccount(string dir)
    {
        var file = Path.Combine(dir, "config.json");
        var time = File.GetLastWriteTimeUtc(file);
        lock (accounts)
            if (accounts.TryGetValue(file, out var known) && known.Time == time) return known.Account;
        var config = Json.ParseObject(Json.ReadShared(file) ?? "");
        if (config == null) return null;

        // Only whether a sign-in is stored is looked at, never its content (it is encrypted anyway).
        var signedIn = config.Text("oauth:tokenCacheV2").Length > 0 || config.Text("oauth:tokenCache").Length > 0;
        var account = new Account
        {
            Id = config.Text("lastKnownAccountUuid"),
            Org = config.Text("lastActiveOrgUuid"),
            SignedIn = signedIn
        };
        lock (accounts) accounts[file] = (time, account);
        return account;
    }

    /// <summary>
    /// The account's e-mail address, if Claude stored it in plain text. Looks at a few small files at most.
    /// </summary>
    public string? FindEmail(string dir, Account account)
    {
        if (account.Id.Length == 0) return null;
        var root = Path.Combine(dir, "local-agent-mode-sessions", account.Id);
        try
        {
            if (!Directory.Exists(root)) return null;
            var checkedFiles = 0;
            foreach (var org in Directory.GetDirectories(root))
            {
                foreach (var session in new DirectoryInfo(org)
                        .GetDirectories()
                        .OrderByDescending(d => d.LastWriteTimeUtc)
                        .Take(20))
                {
                    var file = Path.Combine(session.FullName, @".claude\.claude.json");
                    if (!File.Exists(file)) continue;
                    var login = Json.ParseObject(Json.ReadShared(file, 4 << 20) ?? "").Map("oauthAccount");
                    if (login.Text("accountUuid") == account.Id && login.Text("emailAddress").Contains("@"))
                        return login.Text("emailAddress");
                    if (++checkedFiles >= 10) return null;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    public UsageReport Read(string dir, string codeDir, Account account, DateTime nowUtc)
    {
        var report = new UsageReport();
        var history = Json.ParseObject(Json.ReadShared(Path.Combine(dir, "plan-usage-history.json"), 8 << 20) ?? "");
        foreach (var item in history.Items("samples"))
        {
            // One file can hold several organisations; only the signed-in one is this account's.
            if (account.Org.Length == 0
                || item.Text("org") != account.Org
                || Json.FromUnix(item.Number("t"), true) is not { } taken
                || taken > nowUtc.AddMinutes(5))
            {
                continue;
            }
            var u = item.Map("u");
            var sample = new UsageSample
            {
                TakenUtc = taken,
                FiveHour = Percent(u.Number("fh")),
                Weekly = Percent(u.Number("sd"))
            };
            if (sample.FiveHour != null || sample.Weekly != null) report.History.Add(sample);
        }
        report.History.Sort((a, b) => a.TakenUtc.CompareTo(b.TakenUtc));
        report.Hits.AddRange(ReadHits(dir, codeDir, account, nowUtc));
        return report;
    }

    private static double? Percent(double? value) => value is >= 0 and <= 1000 ? Math.Min(100, value.Value) : null;

    private IEnumerable<LimitHit> ReadHits(string dir, string codeDir, Account account, DateTime nowUtc)
    {
        var hits = new List<LimitHit>();
        if (account.Id.Length == 0 || account.Org.Length == 0) return hits;

        // This list ties a Claude Code session to the account that ran it.
        var list = new DirectoryInfo(Path.Combine(dir, "claude-code-sessions", account.Id, account.Org));

        // Both places are searched: sessions are matched by ID, so the shared folder cannot mix up accounts.
        var projects = new[] { codeDir, env.SharedCodeDir }
            .Where(d => d.Length > 0)
            .Select(d => Path.Combine(d, "projects"))
            .Where(Directory.Exists)
            .ToList();
        try
        {
            if (!list.Exists || projects.Count == 0) return hits;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in list.GetFiles("local_*.json")
                    .Where(f => f.LastWriteTimeUtc > nowUtc.AddDays(-8))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Take(60))
            {
                if (!sessions.TryGetValue(file.FullName, out var known) || known.Time != file.LastWriteTimeUtc)
                {
                    var id = Regex.Match(
                        Json.ReadShared(file.FullName, 32 << 20) ?? "",
                        @"""cliSessionId""\s*:\s*""([0-9A-Fa-f-]{36})""");
                    sessions[file.FullName] = known = (file.LastWriteTimeUtc, id.Success ? id.Groups[1].Value : null);
                }
                if (known.CliId != null) ids.Add(known.CliId);
            }
            if (ids.Count == 0) return hits;
            foreach (var project in projects.SelectMany(Directory.GetDirectories))
            {
                foreach (var id in ids)
                {
                    var file = new FileInfo(Path.Combine(project, id + ".jsonl"));
                    if (file.Exists && file.LastWriteTimeUtc > nowUtc.AddDays(-8)) hits.AddRange(Scan(file));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return hits;
    }

    /// <summary>
    /// Reads only what was added since last time, and at most the last megabyte: these files can be
    /// gigabytes.
    /// </summary>
    private List<LimitHit> Scan(FileInfo file)
    {
        const int most = 1 << 20;
        scanned.TryGetValue(file.FullName, out var known);
        if (known.Hits != null && known.Size == file.Length && known.Time == file.LastWriteTimeUtc)
            return known.Hits;
        var hits = known.Hits != null && known.Size <= file.Length ? known.Hits : new List<LimitHit>();

        // Step back a little so a line that was half-written last time is read whole.
        var from = Math.Max(
            file.Length - most,
            known.Hits != null && known.Size <= file.Length ? Math.Max(0, known.Size - 65536) : 0);
        using (var stream = new FileStream(
            file.FullName,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete))
        {
            stream.Seek(Math.Max(0, from), SeekOrigin.Begin);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (ParseHit(line) is { } hit && !hits.Any(h => h.Kind == hit.Kind && h.HitUtc == hit.HitUtc))
                    hits.Add(hit);
            }
        }
        scanned[file.FullName] = (file.Length, file.LastWriteTimeUtc, hits);
        return hits;
    }

    internal static LimitHit? ParseHit(string line)
    {
        // The quick test first; a line can be megabytes and very few are refusals. The structure is then
        // checked, so text
        // in a conversation that merely mentions these words does not count.
        if (line.Length > 1 << 20 || line.IndexOf("\"rate_limit_info\"", StringComparison.Ordinal) < 0)
            return null;
        var entry = Json.ParseObject(line);
        var info = entry.Map("apiErrorParams").Map("rate_limit_info");
        if (info.Text("status") != "rejected" || Json.FromUnix(info.Number("resetsAt"), false) is not { } reset)
            return null;
        LimitKind kind;
        var type = info.Text("rateLimitType");
        if (type == "five_hour")
            kind = LimitKind.FiveHour;
        else if (type == "seven_day")
            kind = LimitKind.Weekly;
        else
            return null;
        if (!DateTime.TryParse(
            entry.Text("timestamp"),
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out var at))
        {
            return null;
        }

        // A reset cannot be further away than its own window.
        var window = kind == LimitKind.FiveHour ? TimeSpan.FromHours(5.1) : TimeSpan.FromDays(7.1);
        return reset > at && reset - at <= window ? new LimitHit { Kind = kind, HitUtc = at, ResetUtc = reset } : null;
    }

    /// <summary>Joins readings of the same account from several instances: they share one limit.</summary>
    public static UsageReport Merge(IEnumerable<UsageReport> reports)
    {
        var all = reports.ToList();
        var merged = new UsageReport();
        merged.History.AddRange(
            all.SelectMany(r => r.History).GroupBy(s => s.TakenUtc).Select(g => g.First()).OrderBy(s => s.TakenUtc));
        merged.Hits.AddRange(all.SelectMany(r => r.Hits).OrderBy(h => h.HitUtc));
        merged.WeeklyResetUtc = all.Max(r => r.WeeklyResetUtc);
        return merged;
    }

    public static LimitView View(UsageReport report, LimitKind kind, DateTime nowUtc)
    {
        var length = kind == LimitKind.FiveHour ? TimeSpan.FromHours(5) : TimeSpan.FromDays(7);
        var view = new LimitView { Kind = kind };
        var hit = report.Hits.Where(h => h.Kind == kind).OrderByDescending(h => h.HitUtc).FirstOrDefault();
        var sample = report.History.LastOrDefault(s => (kind == LimitKind.FiveHour ? s.FiveHour : s.Weekly) != null);
        var percent = sample == null ? 0 : (kind == LimitKind.FiveHour ? sample.FiveHour : sample.Weekly)!.Value;

        // Newer proof of room beats an older refusal: limits can be raised or reset early.
        if (hit != null && hit.ResetUtc > nowUtc && !(sample != null && sample.TakenUtc > hit.HitUtc && percent < 100))
        {
            return new LimitView
            {
                Kind = kind,
                State = LimitState.Reached,
                Percent = 100,
                TakenUtc = hit.HitUtc,
                ResetUtc = hit.ResetUtc
            };
        }
        if (sample == null) return view;
        view.TakenUtc = sample.TakenUtc;
        view.Percent = percent;
        var resetSince = hit != null && hit.ResetUtc <= nowUtc && hit.ResetUtc > sample.TakenUtc;
        if (kind == LimitKind.Weekly && report.WeeklyResetUtc is { } known)
        {
            // The first whole week after the reading.
            var next = known;
            while (next <= sample.TakenUtc) next += length;
            while (next - length > sample.TakenUtc) next -= length;
            if (next <= nowUtc)
                resetSince = true;
            else
                view.ResetExpectedUtc = next;
        }
        view.State = resetSince || nowUtc - sample.TakenUtc >= length ? LimitState.Expired : LimitState.Known;
        if (view.State == LimitState.Known)
        {
            if (kind == LimitKind.FiveHour && percent > 0) view.ResetByUtc = sample.TakenUtc + length;
        }
        return view;
    }

    /// <summary>Whether a figure is new enough to call an account available or close to its limit.</summary>
    public static bool Recent(LimitView view, DateTime nowUtc) =>
        view.State == LimitState.Known
        && nowUtc - view.TakenUtc < (view.Kind == LimitKind.FiveHour ? TimeSpan.FromHours(5) : TimeSpan.FromDays(1));
}
