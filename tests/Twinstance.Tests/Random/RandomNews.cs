using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// A second look in the same conversation: everything asked, said, decided, changed, stopped and taken back since the
/// first look has to be in it, and nothing that is known already.
/// </summary>
internal static class RandomNews
{
    // One request of the person and what became of it.
    private sealed class Q
    {
        public string Text = "", Said = "";
        public DateTime At, SaidAt, StopAt, GoneAt, Moved;
        public int Line;
        public DateTime RemovedAt;
        public bool Things, Midway, Slash, Gone, Removed;
        public List<(string Name, DateTime At)> Files = new();
    }

    private static bool Long;

    public static int Run(int seed, int many, bool longer)
    {
        Long = longer;
        var bad = 0;
        var kinds = new SortedDictionary<string, int>();
        var sizes = new List<int>();
        var file = Path.Combine(Runner.Root, "t.jsonl");
        var went = 0;
        var most = 0;
        for (var n = 0; n < many; n++)
        {
            var r = new Random(seed * 100000 + n);
            var t = new WorkTests.Talk(@"C:\p", DateTime.UtcNow.AddHours(-9));
            var log = new List<string>();
            var number = 0;
            var closing = 0;
            var idle = true;
            var parts = r.Next(1, 5);
            var look = r.Next(1, parts + 1);
            DateTime since = default;
            Story? story = null;
            File.WriteAllText(file, "");
            var reader = new StoryReader(file);
            var chosen = new List<(string Text, DateTime At, Q In)>();
            var all = new List<Q>();
            var back = new Dictionary<int, int>();
            var state = "";
            string One(params string[] of) => of[r.Next(of.Length)];

            string More(int most, string end) => !Long
                ? ""
                : string.Concat(
                    Enumerable.Range(1, r.Next(2) == 0 ? r.Next(most) : r.Next(4))
                        .Select(k =>
                            $"\nPoint {k} says a little more about "
                            + $"{One("the header", "the footer", "the prices", "the orders")} and "
                            + $"{One("the export", "the mail", "the login")}."))
                    + "\n"
                    + end;

            int Count() => t.ToString().Count(c => c == '\n');

            BriefInput Input() => new()
            {
                Item = new Conversation { Id = "local_12345678", Title = "T", Folder = @"C:\p", Root = @"C:\p" },
                Story = story!,
                Owner = "Claude 1",
                Folder = @"C:\p"
            };

            void Save()
            {
                var lines = t.ToString().TrimEnd('\n').Split('\n');
                if (lines[0].Length == 0)
                {
                    File.WriteAllText(file, "");
                    return;
                }
                var parents = new int[lines.Length];
                string Id(int k) => new Guid(k + 1, 7, 7, 1, 2, 3, 4, 5, 6, 7, 8).ToString();
                using var w = new StreamWriter(file);
                for (var k = 0; k < lines.Length; k++)
                {
                    var q = parents[k] = back.TryGetValue(k, out var to) ? parents[to] : k - 1;
                    w.Write(
                        "{\"uuid\":\""
                            + Id(k)
                            + "\",\"parentUuid\":"
                            + (q < 0 ? "null" : "\"" + Id(q) + "\"")
                            + ","
                            + lines[k].Substring(1)
                            + "\n");
                }
            }

            Q Now() => all.Last(q => !q.Slash && !q.Gone && !q.Removed);
            for (var p = 1; p <= parts + 1; p++)
            {
                for (var e = r.Next(p == 1 ? 2 : 0, n % 5 == 0 ? 40 : 8); e > 0; e--)
                {
                    var kind = r.Next(100);
                    var line = Count();
                    if (idle && kind < 75 || !all.Any(q => !q.Slash))
                    {
                        var x = $"{One("Build", "Write", "Change")} part {++number} of the "
                            + $"{One("shop", "report", "site")}.";
                        var before = all.Where(q => !q.Midway && !q.Gone && !q.Removed).ToList();
                        List<Q>? leave = null;
                        if (kind < 14 && before.Count > 1)
                        {
                            var from = before[r.Next(Math.Max(0, before.Count - 4), before.Count)];
                            back[line] = from.Line;
                            leave = all.Skip(all.IndexOf(from)).Where(q => !q.Gone && !q.Removed).ToList();
                            log.Add("<<" + leave.Count);
                            went++;
                        }
                        t.Person(x + More(70, $"End of request {number}."));
                        if (leave != null)
                        {
                            foreach (var q in leave)
                            {
                                if (q.Things || q.Said.Length > 0)
                                {
                                    q.Gone = true;
                                    q.GoneAt = t.At;
                                }
                                else
                                {
                                    q.Removed = true;
                                    q.RemovedAt = t.At;
                                }
                            }
                        }
                        all.Add(new Q { Text = x, At = t.At, Moved = t.At, Line = line });
                        log.Add("P" + number);
                        idle = false;
                        state = "open";
                    }
                    else if (idle)
                    {
                        t.Slash(One("list", "status", "note Prices are in rupees"))
                            .Claude("Twinstance says " + r.Next(100));
                        all.Add(new Q { Slash = true, Line = line, At = t.At, Said = "x" });
                        log.Add("/x");
                    }
                    else if (kind < 36 && !idle)
                    {
                        var x = $"colour {++number}";
                        t.Tool(
                            "AskUserQuestion",
                            new
                            {
                                questions = new[]
                                {
                                    new
                                    {
                                        question = $"Which colour for {number}?",
                                        options = new[] { new { label = x }, new { label = "none" } }
                                    }
                                }
                            },
                            "answered",
                            false,
                            new { answers = new Dictionary<string, object> { [$"Which colour for {number}?"] = x } });
                        var q = Now();
                        chosen.Add((x, t.At, q));
                        q.Things = true;
                        q.Moved = t.At;
                        log.Add("chose " + x);
                    }
                    else if (kind < 50)
                    {
                        var name = $"f{r.Next(30)}.ts";
                        t.Tool("Edit", new { file_path = $@"C:\p\src\{name}" });
                        var q = Now();
                        q.Things = true;
                        q.Moved = t.At;
                        q.Files.Add((name, t.At));
                        log.Add(name);
                    }
                    else if (kind < 75)
                    {
                        var x = $"Answer {++closing} is given here.";
                        t.Claude(x + More(60, $"\nEnd of answer {closing}."));
                        var q = Now();
                        q.Said = x;
                        q.SaidAt = q.Moved = t.At;
                        log.Add("A" + closing);
                        idle = true;
                        state = "done";
                    }
                    else if (kind < 85)
                    {
                        t.Limit(DateTime.UtcNow.AddHours(1));
                        log.Add("limit");
                        var q = Now();
                        q.StopAt = q.Moved = t.At;
                        idle = true;
                        state = "limit";
                    }
                    else if (kind < 90)
                    {
                        t.Esc();
                        log.Add("esc");
                        var q = Now();
                        q.StopAt = q.Moved = t.At;
                        idle = true;
                        state = "esc";
                    }
                    else
                    {
                        var x = $"{One("Build", "Write", "Change")} part {++number} too.";
                        t.Also(x + More(20, $"End of request {number}."));
                        all.Add(new Q { Text = x, At = t.At, Moved = t.At, Midway = true, Line = line });
                        log.Add("also P" + number);
                    }
                }
                Save();
                if (p == look)
                {
                    story = reader.Read();
                    since = story.LastUtc.AddSeconds(1);
                    log.Add("|LOOK|");
                }
            }
            var why = "";
            string text = "";
            try
            {
                story = reader.Read();
                text = Brief.News(Input(), since);
                var fresh = Brief.News(Input(), since);
                if (fresh != text) why = "twice the same question, two answers";
                var whole = new StoryReader(file).Read();
                var kept = story;
                story = whole;
                if (Brief.News(Input(), since) != text) why = "read in one piece it is different";
                story = kept;
            }
            catch (Exception x)
            {
                why = "exception " + x.GetType().Name + " " + x.StackTrace?.Split('\n')[0];
            }
            if (why.Length == 0)
            {
                sizes.Add(text.Length);
                var own = all.Where(q => !q.Slash && !q.Removed).ToList();
                var news = 0;
                bool Moved(Q q) => q.At > since || q.Moved > since || q.GoneAt > since;

                // Taken back before anything was done for it: told only if it was in the first brief.
                var withdrawn = all.Where(q => q.Removed && !q.Slash && q.At <= since && q.RemovedAt > since)
                    .OrderBy(q => q.RemovedAt)
                    .ToList();
                news += withdrawn.Count;
                var toldBack =
                    Regex.Matches(
                        text,
                        @"## Taken back by the person at [^\n]*\n[^\n]*Nothing had been done for it:\n> ([^\n]*)")
                        .Cast<Match>()
                        .Select(m => m.Groups[1].Value)
                        .ToList();
                if (!withdrawn.Skip(Math.Max(0, withdrawn.Count - 4)).Select(q => q.Text).SequenceEqual(toldBack))
                {
                    why = "taken back without a trace: "
                        + string.Join(" / ", withdrawn.Select(q => q.Text))
                        + " <> "
                        + string.Join(" / ", toldBack);
                }
                foreach (var q in all.Where(q => q.Removed && !withdrawn.Contains(q)))
                {
                    if (text.Contains("> " + q.Text + "\n"))
                        why = "taken back before the first look, and still told: " + q.Text;
                }

                // The newest eight are told in full, the older ones in a line each.
                var fresh2 = own.Where(Moved).ToList();
                var brief = fresh2.Take(Math.Max(0, fresh2.Count - 8)).ToList();
                var list = Regex.Match(text, @"## Asked before those\n([\s\S]*?)(?=\n\n)").Groups[1].Value;
                if (brief.Count == 0 != (list.Length == 0)) why = "the list of the older ones";
                most = Math.Max(most, fresh2.Count);
                foreach (var q in brief)
                {
                    news++;
                    if (!list.Contains("\"" + q.Text + (Long ? "" : "\""))
                        && !list.Contains("older ones left out")
                        && !list.Contains("older one left out"))
                    {
                        why = "an older one is missing: " + q.Text;
                    }
                }
                foreach (var d in chosen.Where(d => d.In.Gone || d.In.Removed))
                {
                    if (Regex.IsMatch(text, "## Decided since then\n[\\s\\S]*" + Regex.Escape(d.Text) + "\\b\""))
                        why = "a decision that was taken back: " + d.Text;
                }
                foreach (var d in chosen.Where(d => d.At > since && !d.In.Gone && !d.In.Removed))
                {
                    if (!Regex.IsMatch(text, "## Decided since then\n[\\s\\S]*" + Regex.Escape(d.Text) + "\\b"))
                        why = "a decision is missing: " + d.Text;
                }
                foreach (var d in chosen.Where(d => d.At <= since))
                {
                    if (Regex.IsMatch(text, "## Decided since then\n[\\s\\S]*" + Regex.Escape(d.Text) + "\\b"))
                        why = "a decision that is known: " + d.Text;
                }
                foreach (var q in own.Except(brief))
                {
                    var known = q.At <= since;
                    var part = Regex.Match(
                        text,
                        @"## Request \d+ \([^)]*\)"
                            + (known ? ", which you know" : "")
                            + "\n> "
                            + Regex.Escape(q.Text)
                            + @"\n[\s\S]*?(?=\n\n## |\n\nChanged since|\n\nEverything quoted|$)");
                    var moved = Moved(q);
                    if (moved) news++;
                    if (moved != part.Success)
                    {
                        why =
                            (moved ? "a request with news is missing: " : "a request without news is there: ") + q.Text;
                        continue;
                    }
                    if (!moved) continue;
                    if (q.Gone != part.Value.Contains("The person took this back at"))
                        why = $"taken back {q.Gone}: {q.Text}";
                    if (q.SaidAt > since != part.Value.Contains(q.Said.Length > 0 ? q.Said : "?!?")
                        && !(q.Gone && q.Said.Length > 0))
                    {
                        why = "its answer: " + q.Text;
                    }
                    if (!q.Gone && q.Said.Length == 0 && q.StopAt > since != part.Value.Contains("This was stopped by"))
                        why = "its stop: " + q.Text;
                    if (part.Value.Contains("in the background"))
                        why = "nothing ran in the background: " + q.Text;
                }
                foreach (var f in own.SelectMany(q => q.Files).Where(f => f.At > since).Select(f => f.Name).Distinct())
                {
                    if (!Regex.IsMatch(text, @"Changed since: [^\n]*\b" + Regex.Escape(f)))
                        why = "a changed file is missing: " + f;
                }
                if (Words.Tokens(text.Length) > Brief.Usual)
                    why = $"it is too long, {text.Length} characters";
                if (Long && own.LastOrDefault(Moved) is { } newest)
                {
                    var id = Regex.Match(newest.Text, @"\d+").Value;
                    if (newest.At > since && !text.Contains($"End of request {id}."))
                        why = "the end of the newest request is missing: " + newest.Text;
                    if (newest.SaidAt > since
                        && newest.StopAt < newest.SaidAt
                        && !newest.Gone
                        && !text.Contains($"End of answer {Regex.Match(newest.Said, @"\d+").Value}."))
                    {
                        why = "the end of the newest answer is missing: " + newest.Said;
                    }
                }
                if (text.Contains("winstance says")) why = "Twinstance's own words are in it";
                if (news == 0 != text.StartsWith("Nothing new")) why = "nothing is new: " + (news == 0);
                var ok = state switch
                {
                    "limit" => text.Contains("stopped by a usage limit"),
                    "esc" => text.Contains("The person stopped Claude"),
                    "open" => text.Contains("stops in the middle"),
                    _ =>
                        text.Contains("Its last request is finished")
                        || text.Contains("nothing says that it was finished")
                };
                if (!ok) why = "state should be " + state;
            }
            if (why.Length > 0)
            {
                bad++;
                var key = Regex.Replace(why, @"\d+|: .*", "");
                kinds[key] = kinds.TryGetValue(key, out var v) ? v + 1 : 1;
                if (kinds[key] <= 3)
                {
                    Console.WriteLine(
                        $"#{seed}/{n} {string.Join(" ", log)}\n"
                            + $"     -> {why.Substring(0, Math.Min(330, why.Length))}\n"
                            + $"     {text.Substring(0, Math.Min(1500, text.Length)).Replace("\n", "\n     ")}");
                }
            }
        }
        Console.WriteLine(
            $"seed {seed}: {many} second looks, {went} times back, up to {most} requests with news, about "
                + $"{sizes.Average() / 2.75:0} tokens, at most {sizes.Max() / 2.75:0}; {bad} to look at: "
                + string.Join("; ", kinds.Select(k => k.Value + "x " + k.Key)));
        return bad;
    }
}
