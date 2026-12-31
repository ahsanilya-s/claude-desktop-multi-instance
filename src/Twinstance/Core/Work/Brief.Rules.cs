using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Decisions, the plan, and the rules that the person set.
internal static partial class Brief
{
    /// <param name="untold">The rules that cannot be read above this, the newest first, each in at most so
    /// many characters.</param>
    /// <param name="above">Whether the first request, which stands above this, has rules as well.</param>
    private static string Decisions(BriefInput i, Func<int, List<string>> untold, int most, bool above)
    {
        // Each gets the room it needs, as long as the others have their share.
        const int Shown = 12, Long = 420, Short = 190;
        var s = i.Story;
        var rules = untold(Long);
        var notes = i.Notes.Select(n => "- " + Words.Ends(n.Text, 300)).ToList();
        var chosen = s.Choices.Select(Line).ToList();
        static int Size(List<string> x, int head) => x.Count == 0 ? 0 : head + x.Sum(t => t.Length + 1);
        var few = rules.Take(Shown).ToList();
        var look = i.Alone ? "" : $"`read {i.Item.Code} decisions`";
        var plan = s.AgreedPlan.Length == 0 ? 0 : s.AgreedPlan.Length + s.AgreedPlan.Count(c => c == '\n') * 2 + 90;
        var room = Shares(most, Size(notes, 0), Size(few, rules.Count > few.Count ? 90 : 36), Size(chosen, 18), plan);
        var b = new List<string>();
        if (notes.Count > 0) b.Add(Newest(notes, room[0], i.Alone ? "" : "`notes`"));
        if (rules.Count > 0 || above)
        {
            b.Add(
                rules.Count == 0
                    ? "Rules: those in the first request above."
                    : $"Rules in the person's own words{(above ? ", besides those in the first request above" : "")}:\n"
                        + Laws(room[1] - 36));
        }
        if (chosen.Count > 0)
            b.Add((b.Count > 0 ? "What they chose:\n" : "") + Newest(chosen, room[2] - 18, look));
        if (plan > 0 && room[3] >= Math.Min(150, plan))
        {
            b.Add(
                $"Plan the person agreed to at {At(s.AgreedUtc)}, in request {s.AgreedAsk}:\n"
                    + Quote(s.AgreedPlan, room[3] - 80));
        }
        return string.Join("\n", b);

        // Each of them in fewer words is better than some of them not at all.
        string Laws(int space)
        {
            foreach (var wide in new[] { Long, 280 })
            {
                if (untold(wide).Take(Shown).ToList() is var part
                    && Size(part, rules.Count > part.Count ? 54 : 0) <= space + 1)
                {
                    return First(part, rules.Count, space, look);
                }
            }
            return First(untold(Short).Take(Shown).ToList(), rules.Count, space, look);
        }
    }

    private static int[] Shares(int room, params int[] needs)
    {
        var given = new int[needs.Length];
        var open = Enumerable.Range(0, needs.Length).Where(n => needs[n] > 0).ToList();
        while (open.Count > 0)
        {
            var each = room / open.Count;
            var small = open.Where(n => needs[n] <= each).ToList();
            if (small.Count == 0)
            {
                foreach (var n in open) given[n] = each;
                break;
            }
            foreach (var n in small)
            {
                given[n] = needs[n];
                room -= needs[n];
                open.Remove(n);
            }
        }
        return given;
    }

    /// <summary>
    /// The newest that fit, in their order, and how many older ones did not. A later decision can change an
    /// earlier one, so it is the older ones that go.
    /// </summary>
    private static string Newest(List<string> items, int most, string where)
    {
        if (items.Sum(x => x.Length + 1) > most + 1) most -= 26 + where.Length;
        var kept = new List<string>();
        foreach (var item in items.AsEnumerable().Reverse())
        {
            if (kept.Count > 0 && item.Length + 1 > most) break;
            var text = item.Length > most ? Words.Cut(item, Math.Max(60, most)) : item;
            most -= text.Length + 1;
            kept.Insert(0, text);
        }
        if (kept.Count < items.Count)
            kept.Insert(0, $"({items.Count - kept.Count} older left out{(where.Length > 0 ? ": " + where : "")})");
        return string.Join("\n", kept);
    }

    /// <summary>The newest that fit of a list that begins with the newest, and how many there are besides.</summary>
    private static string First(List<string> items, int all, int most, string where)
    {
        string Left(int n) => n < all ? $"\n({all - n} older left out{(where.Length > 0 ? ": " + where : "")})" : "";
        if (all == items.Count && items.Sum(x => x.Length + 1) <= most + 1) return string.Join("\n", items);
        var n = 1;
        var size = items[0].Length;
        while (n < items.Count && size + 1 + items[n].Length + Left(n + 1).Length <= most)
            size += 1 + items[n++].Length;
        return (n > 1 ? string.Join("\n", items.Take(n)) : Words.Cut(items[0], Math.Max(40, most - Left(1).Length)))
            + Left(n);
    }

    /// <summary>
    /// What is open comes first, then a few of the finished steps, the last ones first. They keep their
    /// order.
    /// </summary>
    private static string Plan(Story s, int most)
    {
        const int Usual = 850;
        var lines = s.Plan
            .Where(p => Story.Open(p) || (p.State == "completed" && p.Ask is not { Dropped: true }))
            .Select(p => (
                Step: p,
                Text: "- ["
                    + (p.State == "completed" ? "x" : p.State == "in_progress" ? ">" : " ")
                    + $"] {Words.Cut(Words.OneLine(p.Text), 140)}"))
            .ToList();
        var kept = new HashSet<PlanItem>();
        var room = most - (lines.Sum(l => l.Text.Length + 1) > Math.Min(most, Usual) ? 50 : 0);
        foreach (var l in lines.Where(l => Story.Open(l.Step)).Concat(lines.Where(l => !Story.Open(l.Step)).Reverse()))
        {
            if (kept.Count > 0 && l.Text.Length + 1 > (Story.Open(l.Step) ? room : room - Math.Max(0, most - Usual)))
                break;
            room -= l.Text.Length + 1;
            kept.Add(l.Step);
        }
        var open = lines.Count(l => Story.Open(l.Step) && !kept.Contains(l.Step));
        var done = lines.Count - kept.Count - open;
        return string.Join("\n", lines.Where(l => kept.Contains(l.Step)).Select(l => l.Text))
            + (open > 0 ? $"\nand {open} more that {(open == 1 ? "is" : "are")} open" : "")
            + (done > 0 ? $"\n({done} that {(done == 1 ? "is" : "are")} done left out)" : "");
    }

    private static string Line(Choice c) => $"- \"{Words.Ends(c.Question, 160)}\" -> \"{Words.Ends(c.Answer, 300)}\"";

    internal const int MostRules = 200;

    /// <summary>
    /// What the person said is to hold from then on: "from now on, never push to main". It stands in some request
    /// long ago and counts for all later work, so it goes along in their words. The newest first.
    /// </summary>
    /// <param name="whole">Gets those requests that say nothing else.</param>
    internal static List<(Ask Ask, List<string> Said)> Rules(Story s, int most, HashSet<Ask>? whole = null)
    {
        // One of these words is in every rule below. Looking for them first saves most of the time.
        static bool Can(string text) => new[]
        {
            "never", "always", "rule", "from now on", "circumstances", "at all times", "future", "in mind",
            "principle", "requirement", "instruction", "ab jetzt", "hamesha", "kabhi"
        }.Any(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);

        // "From now on ...", "never ..." and "always ..." as an order, "functions never throw" but not "the
        // page never loads", and "one more rule for all of it: ...".
        const string Rule = @"\b(?:from now on|under no circumstances|at all times|in (?:the )?future|as a rule|"
            + @"(?:keep|bear) (?:this |that |it )?in mind|(?:standing|permanent) (?:[\w-]+ )?"
            + @"(?:rule|principle|requirement|instruction)s?|ab jetzt|hamesha|kabhi (?:nahi|mat))\b"
            + @"|(?:^|[,;:(\u2013-]\s*|\b(?:please|and|but|or|must|should|may|can|will|you|we|also|to|so|is|"
            + @"are)\s+)(?:never|always)\b"
            + @"|\b(?!(?:was|were|has|have|had|did|i)\s)\w+\s+never\s+(?!(?:\w+ed|"
            + @"(?:load|work|open|appear|end|finish|start|show|come|save|update|respond|react|match|arrive|"
            + @"get|happen|reach|return|change|stop|close|connect)(?:s|es)?|came|got|been|seen|saw|knew|had|did)\b)\w"
            + @"|^\W*(?:(?:and|also|one|another|my|our|the|a|two|three|some)\s+)*"
            + @"(?:(?:more|new|standing|general|important|basic|last|second|third)\s+)*"
            + @"rules?\b(?!\s+(?:fail|is broken|break|says|complain))[^.!?]{0,60}:";
        var found = new List<(Ask, List<string>)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in s.Asks
                .AsEnumerable()
                .Reverse()
                .Where(a => !a.Other && !a.Button && !a.Aside && !a.Dropped && Can(a.Text)))
        {
            var lines = a.Text.Split('\n');
            var mine = new List<string>();
            var listed = 0;
            for (var n = 0; n < lines.Length && n < 400; n = Math.Max(n + 1, listed))
            {
                foreach (var part in lines[n].Length > 12000 || !Can(lines[n])
                        ? new[] { "" }
                        : Regex.Split(lines[n], @"(?<=[.!?])\s+").Where(Can))
                {
                    Match At(string words) =>
                        Regex.Match(words, Rule, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

                    if (part.TrimEnd().EndsWith("?", StringComparison.Ordinal) || !At(part).Success) continue;

                    // Of a dictated sentence without an end, what comes long before the rule is left out, not the rule.
                    var text = part;
                    if (part.Length > 420 && At(text = Words.HideSecrets(part)) is { Success: true, Index: > 100 } m)
                        text = "… " + text.Substring(text.LastIndexOf(' ', m.Index - 60) + 1);

                    // "From now on:" and a list under it.
                    if (part.TrimEnd().EndsWith(":", StringComparison.Ordinal))
                    {
                        for (var k = n + 1;
                            k < lines.Length && k <= n + 8 && Regex.IsMatch(lines[k], @"^\s*(?:[-*\u2022]|\d+[.)])\s");
                            k++)
                        {
                            text += " " + lines[k].Trim();
                            listed = k + 1;
                        }
                    }
                    mine.Add(Words.OneLine(text));
                }
            }
            mine.RemoveAll(m => !seen.Add(m));
            var length = mine.Sum(m => m.Length + 1);
            if (length is > 9 and <= 420 && length * 10 > a.Text.Length * 9) whole?.Add(a);
            if (length > 9) found.Add((a, mine));
            if (found.Count == most) break;
        }
        return found;
    }

    internal static string Law(Ask a, IEnumerable<string> said, int most) =>
        string.Join(" ", said) is { Length: > 8 } text
            ? $"- \"{Words.Ends(Clean(text), most)}\" (request {a.Number})"
            : "";

    /// <summary>A part as one line, without the marks of a quote.</summary>
    private static string Flat(Part p) => Words.OneLine(Regex.Replace(p.Text, "(?m)^> ?", ""));
}
