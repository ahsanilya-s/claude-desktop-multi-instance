using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Looking something up: list, status, read and find.
internal sealed partial class WorkDesk
{
    private string Contents(Asker me, List<Conversation> all)
    {
        var now = DateTime.UtcNow;
        var here = Here(me, all).Where(c => !c.Archived).ToList();
        if (here.Count == 0) return $"No other conversation was found on this PC for {me.Folder}.";
        return Brief.Clean(
            $"Other work in {me.Project}, newest first:\n"
                + string.Join("\n", here.Take(12).Select(c => Line(me, c, now)))
                + (here.Count > 12 ? $"\n(and {here.Count - 12} older: ask for one by words of its title)" : "")
                + $"\n{Grants(me)}\n`continue CODE` goes on with one here; `read CODE` only looks.");
    }

    private string Grants(Asker me)
    {
        var lines = Sharing.Grants
            .Where(g =>
                (g.Owner == me.Key || g.Reader == me.Key)
                && (g.Project.Length == 0 || List.Projects.Same(g.Project, me.Project)))
            .Select(g =>
                (g.Reader == me.Key ? "This account" : Name(g.Reader))
                + " may read "
                + (g.Conversation.Length > 0
                    ? $"the conversation \"{g.Title}\""
                    : g.Project.Length > 0 ? "this project's work"
                    : "all work")
                + " of "
                + (g.Owner == me.Key ? "this account" : Name(g.Owner))
                + $", since {Brief.At(g.AtUtc)}.")
            .ToList();
        return lines.Count > 0
            ? "Sharing: " + string.Join(" ", lines)
            : "Nothing is shared between accounts for this project yet.";
    }

    private string Status(Asker me, List<Conversation> all)
    {
        var now = DateTime.UtcNow;
        var b = new StringBuilder($"In {me.Project} now:\n");
        var lately = Here(me, all).Where(c => now - c.LastUtc < TimeSpan.FromHours(3)).ToList();
        foreach (var c in lately.Take(6))
        {
            b.Append(Line(me, c, now));
            if (!Sharing.May(me.Key, c))
            {
                b.Append('\n');
                continue;
            }
            if (List.Read(c) is { } s)
            {
                var files = s.Files
                    .Where(f => now - f.Value.LastUtc < TimeSpan.FromHours(3))
                    .OrderByDescending(f => f.Value.LastUtc)
                    .Select(f => Brief.Short(f.Key, new BriefInput { Item = c }))
                    .ToList();
                if (s.At is { Finished: false, Stopped.Length: 0 }
                    && IsOpen(c)
                    && now - s.LastUtc < TimeSpan.FromMinutes(4))
                {
                    b.Append(". WORKING NOW");
                }
                else if (IsOpen(c) && s.Running is { Count: > 0 } running)
                {
                    b.Append(". Waits for something in the background: ")
                        .Append(Words.Cut(Words.OneLine(running[running.Count - 1].Text), 100));
                }
                if (files.Count > 0) b.Append(". Changed lately: ").Append(Brief.Folded(files, 400));
            }
            b.Append('\n');
        }
        if (lately.Count == 0) b.Append("No other conversation was active in the last three hours.\n");
        if (lately.Count > 6) b.Append($"- {lately.Count - 6} more in the last three hours: `list`\n");
        var jobs = Sharing.JobsFor(me.Key, me.Project)
            .Where(j => !j.Done || now - j.DoneUtc < TimeSpan.FromDays(2))
            .ToList();
        if (jobs.Count > 0) b.Append(string.Join("\n", jobs.Select(j => Line(me, j)))).Append('\n');
        return Brief.Clean(b.Append(Grants(me)).ToString());
    }

    private string? Read(
        Asker me,
        List<Conversation> all,
        Names names,
        string words,
        Conversation? allowed,
        bool sure,
        out Consent? question)
    {
        const string Parts = @"\b(summary|requests?|decisions|turn|files?|pictures?|images?|plan|"
            + @"last(?! (?:conversation|chat|session|work|one)\b))\b\s*#?(\d{1,6}\b)?";
        question = null;
        var picked = new Picked { Item = allowed ?? Coded(words, all)?.Item };
        if (picked.Item == null
            && Regex.IsMatch(words, @"\bthis (?:conversation|chat|session)\b", RegexOptions.IgnoreCase))
        {
            return "That is this conversation itself; Twinstance only looks into other ones. "
                + "`list` shows them with their codes.";
        }
        if (picked.Item == null || sure)
        {
            picked = allowed != null
                ? new Picked { Item = allowed, Sure = true }
                : Pick(
                    me,
                    all,
                    names,
                    Regex.Replace(words, Parts + @"|\bpage\s*#?\d+|\bsteps?\b", " ", RegexOptions.IgnoreCase),
                    false);
        }
        if (sure && !picked.Sure) return null;
        if (picked.Item is not { } c || picked.Missed)
            return "Which conversation? `list` shows them with their codes.";
        if (!Permitted(me, c, allowed != null, out question, out var no)) return no;
        if (List.Read(c) is not { } s) return $"The text of \"{c.Title}\" is no longer on this PC.";
        var part = Regex.Match(words, Parts, RegexOptions.IgnoreCase);
        var at = Regex.Match(words, @"\bpage\s*#?(\d{1,4})\b", RegexOptions.IgnoreCase);
        int? given = at.Success ? int.Parse(at.Groups[1].Value) : null;
        var what = part.Groups[1].Value.ToLowerInvariant();
        var list = what == "requests";
        what = what.TrimEnd('s');
        int? number = part.Groups[2].Success ? int.Parse(part.Groups[2].Value) : null;
        var steps = Regex.IsMatch(words, @"\bsteps?\b", RegexOptions.IgnoreCase);
        if (steps && what.Length == 0) what = "last";
        if (what.Length == 0)
        {
            var brief = Brief.Make(Input(me, c, s, all));
            Record(me, c, "brief", brief, s.LastUtc.AddSeconds(1));
            return brief;
        }
        string text, name = what;
        var page = given ?? number ?? 1;
        switch (what)
        {
            case "summary":
                text = s.Summary.Length > 0
                    ? $"Claude's own summary of \"{c.Title}\", written {Brief.At(s.SummaryUtc)}, without its "
                        + $"lists of requests (`read {c.Code} requests`):\n\n"
                        + Brief.Quote(Brief.ForReading(s.Summary))
                    : "Claude has not written a summary in this conversation: it was never too long. Use `requests`.";
                break;
            case "decision":
                name = "decisions";
                var rules = Brief.Rules(s, Brief.MostRules).Select(r => Brief.Law(r.Ask, r.Said, 2000)).ToList();
                text = (s.Choices.Count > 0
                    ? $"What the person chose in \"{c.Title}\" when Claude asked:\n"
                        + string.Join(
                            "\n",
                            s.Choices.Select(x =>
                                $"- {Brief.At(x.AtUtc)}: \"{Words.OneLine(x.Question)}\" -> \""
                                + $"{Words.OneLine(x.Answer)}\""))
                    : $"Claude asked the person no question with choices in \"{c.Title}\".")
                    + (rules.Count > 0
                        ? "\n\nRules in their own words, newest first:\n" + string.Join("\n", rules)
                        : "")
                    + (s.AgreedPlan.Length > 0 ? $"\n\nThey also agreed to a plan: `read {c.Code} plan`." : "");
                break;
            case "file":
                name = "files";
                var gave = s.Asks
                    .Where(a => !a.Dropped)
                    .SelectMany(a => a.Files.Select(f => $"{f} (request {a.Number})"))
                    .ToList();
                text = (gave.Count > 0 ? $"Given by the person in \"{c.Title}\":\n{string.Join("\n", gave)}\n\n" : "")
                    + (s.Files.Count == 0
                        ? "No file was changed there, as far as is known."
                        : $"Files changed in \"{c.Title}\", newest first:\n")
                    + string.Join(
                        "\n",
                        s.Files
                            .OrderByDescending(f => f.Value.LastUtc)
                            .Select(f =>
                                $"{Brief.Short(f.Key, new BriefInput { Item = c })} ({f.Value.Edits}x, "
                                + $"{Brief.At(f.Value.LastUtc)})"));
                break;
            case "plan":
                text = s.AgreedPlan.Length > 0
                    ? "The plan the person agreed to:\n" + Brief.Quote(s.AgreedPlan)
                    : "The person did not agree to a written plan in this conversation.";
                break;
            case "picture":
            case "image":
                name = "pictures";
                text = Pictures(c, s, number);
                page = 1;
                break;
            case "turn":
            case "last":
            case "request" when number != null && !list:
                var ask = what == "last" ? s.Asks.LastOrDefault() : s.Asks.FirstOrDefault(a => a.Number == number);
                if (ask == null) return $"There is no request {number}; it has {s.Asks.Count}.";
                name = $"turn {ask.Number}";
                page = given ?? 1;
                var how = steps || !ask.Finished ? Steps(c, ask) : new List<string>();
                var everything = $"`read {c.Code} {name} steps`";
                if (steps)
                {
                    name += " steps";
                    text = how.Count > 0
                        ? $"What Claude did for request {ask.Number} of \"{c.Title}\", newest first:\n"
                            + string.Join("\n", how)
                        : $"No steps are known for request {ask.Number}.";
                    break;
                }
                text = $"Request {ask.Number} of \"{c.Title}\" ({Brief.At(ask.AtUtc)}"
                    + (ask.Other ? ", from another conversation, not from the person" : "")
                    + $"):\n{Brief.Quote(ask.Text)}\n\n"
                    + (ask.Answers.Count > 1
                        ? $"Claude's {ask.Answers.Count} answers, the last one after what had run in the background"
                        : "Claude's answer")
                    + ":\n"
                    + (ask.Answers.Count > 0
                        ? string.Join("\n\n", ask.Answers.Select(a => Brief.Quote(a)))
                        : "(none: "
                            + (ask.Stopped.Length > 0 ? ask.Stopped : "the next request came first, or it was cut off")
                            + ")")
                    + (how.Count > 0
                        ? $"\n\nHow far it got, newest first (everything: {everything}):\n{Brief.Join(how, 4000, "\n")}"
                        : "")
                    + (ask.Edits.Count > 0
                        ? "\n\nChanged: "
                            + Brief.Folded(
                                ask.Edits.Select(f => Brief.Short(f, new BriefInput { Item = c })).ToList(),
                                2000)
                        : "")
                    + (ask.Stopped.Length > 0 && ask.Answers.Count > 0
                        ? $"\n\nIt was {ask.Stopped} at {Brief.At(ask.StoppedUtc)}."
                        : "")
                    + (ask.Finished && ask.StepCount > 0
                        ? $"\n\n(How it was done, with the commands: {everything}.)"
                        : "");
                break;
            default:
                name = "requests";
                text = $"What the person asked in \"{c.Title}\":\n"
                    + string.Join(
                        "\n",
                        s.Asks.Select(a =>
                            $"\n{a.Number}. ({Brief.At(a.AtUtc)}"
                            + (a.Other ? ", from another conversation" : "")
                            + $")\n{Brief.Quote(a.Text, 1500)}"
                            + (Brief.Came(a, 300) is { Length: > 0 } came ? "\n  " + came : "")));
                break;
        }
        text = Paged(Brief.Clean(text), page, $"read {c.Code} {name}");
        Record(me, c, name, text);
        return text;
    }

    /// <summary>
    /// What Claude said and did for one request, newest first, with the commands: for those who need to know
    /// how, and not only what.
    /// </summary>
    private List<string> Steps(Conversation c, Ask ask)
    {
        if (List.FileOf(c) is not { } path || StoryReader.Detail(path, ask) is not { } whole)
            return new List<string>();
        var root = DataFolders.Normal(c.Root) + "\\";
        string Inside(string text) => root.Length > 1 ? text.Replace(root, "") : text;
        var lines = whole.Steps
            .Select(s => (
                s.AtUtc,
                Text: Brief.Line(
                    new Step
                    {
                        Text = Inside(s.Text),
                        Output = s.Output,
                        State = s.State,
                        Failed = s.Failed,
                        Times = s.Times
                    },
                    200,
                    160)
                    + (s.Command.Length > 0 ? $"\n    \"{Words.Cut(Words.OneLine(Inside(s.Command)), 400)}\"" : "")))
            .Concat(whole.Remarks.Select(r => (r.AtUtc, Text: $"said: \"{Words.Cut(Words.OneLine(r.Text), 500)}\"")))
            .Reverse()
            .OrderByDescending(x => x.AtUtc)
            .ToList();
        var oneDay = lines.Select(x => x.AtUtc.ToLocalTime().Date).Distinct().Count() == 1;
        return lines.Select(x => $"- {(oneDay ? x.AtUtc.ToLocalTime().ToString("HH:mm") : Brief.At(x.AtUtc))} {x.Text}")
            .ToList();
    }

    /// <summary>
    /// Long texts come in pages, so one question never costs more than it has to. A page ends with a line
    /// where it can.
    /// </summary>
    internal static string Paged(string text, int page, string again)
    {
        var ends = new List<int>();
        var from = 0;
        while (text.Length - from > Page)
        {
            var line = text.LastIndexOf('\n', from + Page - 1, Page / 2);
            from = line > from ? line + 1 : from + Page - (char.IsHighSurrogate(text[from + Page - 1]) ? 1 : 0);
            ends.Add(from);
        }
        if (ends.Count == 0) return text;
        ends.Add(text.Length);
        page = Math.Max(1, Math.Min(page, ends.Count));
        var start = page == 1 ? 0 : ends[page - 2];
        return (start > 0 && text[start - 1] != '\n' ? "> … " : "")
            + $"{text.Substring(start, ends[page - 1] - start).TrimEnd('\n')}\n\n"
            + $"(Page {page} of {ends.Count}"
            + (page < ends.Count ? $". The next: `{again} page {page + 1}`" : ", the last")
            + ".)";
    }

    /// <summary>
    /// Pictures the person pasted are inside the conversation file. They are written out so that Claude can
    /// open them.
    /// </summary>
    private string Pictures(Conversation c, Story s, int? number)
    {
        if (List.FileOf(c) is not { } path) return "The conversation file is gone.";
        var dir = Path.Combine(Env.OwnDir, "work", "pictures", c.Code);
        var lines = new List<string>();
        var with = s.Asks.Where(a => a.Pictures > 0 && (number == null || a.Number == number)).ToList();
        var older = with.Take(Math.Max(0, with.Count - 6)).ToList();
        foreach (var ask in with.Skip(older.Count))
        {
            var n = 0;
            Lines.Read(path, ask.Place, long.MaxValue, false, (d, start, end, _) =>
            {
                var line = new JsonSlice(d, start, end);
                var content = line["message"]["content"];
                if (!content.IsList) content = line["attachment"]["prompt"];
                foreach (var source in content.Items().Where(i => i["type"].Is("image")).Select(i => i["source"]))
                {
                    var kind = Regex.Match(source["media_type"].Text(40), "^image/(png|jpeg|gif|webp)$");
                    if (!kind.Success) continue;
                    try
                    {
                        Directory.CreateDirectory(dir);
                        var file = Path.Combine(dir, $"request-{ask.Number}-{++n}.{kind.Groups[1].Value}");
                        var data = Convert.FromBase64String(source["data"].Text());

                        // still there, and open in another program
                        lock (owed)
                        {
                            try
                            {
                                File.WriteAllBytes(file, data);
                                owed.Remove(file);
                            }
                            catch (IOException) when (File.Exists(file) && new FileInfo(file).Length == data.Length) { }
                        }
                        lines.Add($"- with request {ask.Number} ({Words.First(ask.Text, 80)}): {file}");
                    }
                    catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) { }
                }
                return false;
            });
        }
        return lines.Count > 0
            ? "Pictures from the conversation, as files. Open only the ones you need; "
                + "Twinstance deletes them after a week, or when it starts again.\n"
                + string.Join("\n", lines)
                + (older.Count > 0
                    ? $"\nOlder ones came with request {Brief.Join(older.Select(a => $"{a.Number}"), 200, ", ")}"
                        + $": `read {c.Code} pictures {older[older.Count - 1].Number}` gets those of one request."
                    : "")
            : "No pictures were found with those requests.";
    }

    private readonly HashSet<string> owed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Deletes pictures that were written out and are as old as said: all of them when permission is taken back and
    /// when Twinstance starts, else after a week. They can be asked for again. One that another program holds is
    /// tried again later.
    /// </summary>
    public void CleanUp(TimeSpan age)
    {
        lock (owed)
        {
            var until = DateTime.UtcNow - age;
            var dir = new DirectoryInfo(Path.Combine(Env.OwnDir, "work", "pictures"));
            try
            {
                if (dir.Exists)
                {
                    foreach (var f in dir.GetFiles("*", SearchOption.AllDirectories))
                        if (f.LastWriteTimeUtc <= until) owed.Add(f.FullName);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            foreach (var f in owed.ToList())
            {
                try
                {
                    if (File.Exists(f)) File.Delete(f);
                    owed.Remove(f);
                    if (Path.GetDirectoryName(f) is { } d
                        && Directory.Exists(d)
                        && !Directory.EnumerateFileSystemEntries(d).Any())
                    {
                        Directory.Delete(d);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static readonly HashSet<string> Filler = new(
        ("a about an and are at be did do for from how i in is it its of on or that the this to was we were "
            + "what when where which who with you").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    private string Find(Asker me, List<Conversation> all, string words)
    {
        var quoted = Regex.Match(words, @"[""“”']([^""“”']{2,})[""“”']");
        var wanted = quoted.Success
            ? new[] { quoted.Groups[1].Value }
            : Tokens(words).Where(w => !Filler.Contains(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (wanted.Length == 0) return "What should be looked for? For example: `find \"database schema\"`.";
        const int Most = 12, Each = 5;
        var hits = new List<string>();
        var looked = 0;
        var hidden = 0;
        var unseen = 0;
        var lost = 0;
        var more = false;
        var until = DateTime.UtcNow.AddSeconds(20);
        foreach (var c in Here(me, all))
        {
            if (!Sharing.May(me.Key, c))
            {
                hidden++;
                continue;
            }
            if (hits.Count >= Most || DateTime.UtcNow > until)
            {
                unseen++;
                continue;
            }
            if (List.Read(c) is not { } s)
            {
                lost++;
                continue;
            }
            looked++;
            var found = hits.Count;
            foreach (var a in s.Asks.AsEnumerable().Reverse())
            {
                Look(a.Text, $"request {a.Number}", a.AtUtc);
                foreach (var t in a.Answers) Look(t, $"answer {a.Number}", a.AtUtc);
                if (hits.Count - found >= Each)
                {
                    more |= a != s.Asks[0];
                    break;
                }
            }
            if (hits.Count - found < Each) Look(s.Summary, "summary", s.SummaryUtc);
            if (hits.Count > found) Record(me, c, "search", string.Join("\n", hits.Skip(found)));

            void Look(string text, string where, DateTime at)
            {
                bool Has(string t) => wanted.All(w => t.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!Has(text)) return;

                // Keys go before the text is split into lines and cut: a part of a key is not recognised.
                var lines = Brief.Clean(text).Split('\n').Where(Has).Take(3).ToList();
                more |= lines.Count > 2;
                foreach (var line in lines.Take(2))
                {
                    var from = Math.Max(0, line.IndexOf(wanted[0], StringComparison.OrdinalIgnoreCase) - 120);
                    more |= hits.Count >= Most;
                    if (hits.Count < Most)
                    {
                        hits.Add(
                            $"- `{c.Code}` {where} ({Brief.At(at)}): \"{(from > 0 ? "… " : "")}"
                                + $"{Words.Cut(Words.OneLine(line.Substring(from)), 300)}\"");
                    }
                }
            }
        }
        if (looked == 0 && hidden > 0)
        {
            return "Nothing was searched: "
                + (hidden == 1 ? "the one other conversation" : $"none of the {hidden} other conversations")
                + " in this project is shared with this account. `list` shows what there is; "
                + "`continue CODE` asks the person.";
        }
        return Brief.Clean(
            (hits.Count > 0
                ? $"Found in {me.Project}:\n{string.Join("\n", hits)}\n`read CODE turn N` shows the whole answer."
                : "Nothing found for "
                    + string.Join(", ", wanted.Select(w => $"\"{w}\""))
                    + $" in {looked} conversation"
                    + (looked == 1 ? "" : "s")
                    + " of this project.")
                + (more ? "\nNot every place is shown: more exact words, or a \"phrase\" in quotes, find fewer." : "")
                + (unseen > 0
                    ? $"\n{unseen} more conversation"
                        + (unseen == 1 ? " was" : "s were")
                        + " not searched"
                        + (hits.Count >= Most
                            ? $", since {Most} places had been found"
                            : DateTime.UtcNow > until ? ", since it took too long; ask again"
                            : "")
                        + "."
                    : "")
                + (lost > 0 && hits.Count == 0 ? $"\nThe text of {lost} more is not on this PC." : "")
                + (hidden > 0 ? $"\n{hidden} more {(hidden == 1 ? "is" : "are")} not shared with this account." : ""));
    }
}
