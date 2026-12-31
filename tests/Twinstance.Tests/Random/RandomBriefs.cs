using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// Made-up conversations next to a simple model of what the person wants: limits, stops, a closed app, messages in
/// between, going back, background work, standing rules, requests to Twinstance. The brief must name the right state,
/// the right open request and every rule, stay within its size, and be the same whether the file was read at once or
/// while it grew.
/// </summary>
internal static class RandomBriefs
{
    // One request of the person and what became of it. State: open, finished, limit or esc. Go: 0 a request,
    // 1 agrees, 2 goes on.
    private sealed class A
    {
        public string Text = "", State = "open", Said = "", Did = "";
        public bool GoOn, Midway, Amid, Dropped, Aside, Peer;
        public bool With => Midway || (Amid && (!Fin || Acts >= 5));
        public int Acts, Line, Things;
        public HashSet<int> Files = new();
        public int Go;
        public bool Adds;
        public string About = "", Off = "";
        public string? Offer;
        public bool Fin => State == "finished";
        public bool Small => Fin && Files.Count == 0 && Acts < 3;
    }

    private const int Far = 8;
    private static bool Long;

    public static int Run(int seed, int many, bool longer, int only = -1)
    {
        Long = longer;
        var bad = 0;
        int ruled = 0, many2 = 0, doubled = 0;
        var kinds = new SortedDictionary<string, int>();
        var seen = new SortedDictionary<string, int>();
        for (var n = 0; n < many; n++)
        {
            if (only >= 0 && n != only) continue;
            var r = new Random(seed * 100000 + n);
            var t = new WorkTests.Talk(@"C:\p", DateTime.UtcNow.AddHours(-19));
            var log = new List<string>();
            T One<T>(params T[] of) => of[r.Next(of.Length)];

            string Syllables() => string.Concat(
                Enumerable.Range(0, 3)
                    .Select(_ =>
                        One("ba", "ke", "lo", "mi", "nu", "ra", "so", "ti", "vu", "we", "zor", "pen", "dal", "fir")));

            var all = new List<A>();
            A now = null!;
            A work = null!;
            var idle = true;
            var closed = false;
            var jobs = new List<string>();
            int number = 0, job = 0, closing = 0, step = 0, since = 0;
            var back = new Dictionary<int, int>();
            bool woken = false;
            int Lines() => t.ToString().Count(c => c == '\n');
            List<A> Own() => all.Where(x => !x.Aside && !x.Peer && !x.Dropped).ToList();

            string Request()
            {
                number++;
                var x = $"{One("Build", "Write", "Change", "Remove", "Check", "Rename")} {Syllables()} {Syllables()} "
                    + $"{Syllables()} of the {One("shop", "report", "site", "import")}"
                    + One(
                        "",
                        ", but keep the old one",
                        " and tell me when it is done",
                        ". Never touch the prices.",
                        " like last time");
                for (var k = Long && r.Next(2) == 0 ? r.Next(70) : r.Next(4); k > 0; k--)
                    x += (Long && r.Next(6) == 0 ? "\n" : " ") + $"Line {k} says a little more about {Syllables()}.";
                if (r.Next(4) == 0)
                {
                    x += $" From now on, never touch the {Syllables()} of {Syllables()}"
                        + $"{One("", "", ", since the accountant has booked it already and nobody can change that any more")}.";
                }
                return x;
            }

            void Act(int k)
            {
                for (; k > 0; k--)
                {
                    var edit = r.Next(4) == 0;
                    Took(edit);
                    if (edit)
                    {
                        var f = r.Next(12);
                        t.Tool("Edit", new { file_path = $@"C:\p\src\f{f}.ts" });
                        now.Files.Add(f);
                    }
                    else
                    {
                        now.Did = $"Step {++step}.";
                        t.Tool("Bash", new { command = "x", description = now.Did });
                    }
                    now.Acts++;
                    now.Things++;
                    now.State = now.State == "finished" ? "open" : now.State;
                }
            }

            // A word to Twinstance and then work: it belongs to what was asked before, from the first change
            // or the third step on.
            void Took(bool edit)
            {
                if (now.Aside
                    && !now.Peer
                    && now.Text.StartsWith("/")
                    && work is { Fin: false, Dropped: false }
                    && (edit || ++since > 2))
                {
                    now = work;
                    now.State = "open";
                    since = 0;
                    woken = false;
                }
                else if (woken && now.State == "limit" && ++since > 2)
                {
                    woken = false;
                    now.State = "open";
                }
                if (!woken && now.State != "finished") now.State = "open";
            }

            void Look(int k)
            {
                for (; k > 0; k--)
                {
                    t.Tool(One("Read", "Grep"), new { file_path = @"C:\p\x.ts" });
                    now.Things++;
                    if (!woken && now.State is "limit" or "esc") now.State = "open";
                }
            }

            string Two()
            {
                var from = Own().Where(x => x.Go == 0 && !x.Adds && x.Off.Length == 0).ToList();
                if (from.Count == 0) return "";
                var w = from[r.Next(from.Count)].Text
                    .Split(' ')
                    .Where(z => Regex.IsMatch(z, "^(?:ba|ke|lo|mi|nu|ra|so|ti|vu|we|zor|pen|dal|fir){3}$"))
                    .ToList();
                return w.Count < 2 ? "" : w[0] + " " + w[1];
            }

            void Says()
            {
                var x = $"Answer {++closing} is given here.";
                now.Offer = null;
                var more = "";
                var how = r.Next(9);
                if (how == 0)
                {
                    more = "\n\nShall I continue?";
                    now.Offer = "";
                }
                else if (how == 1 && Two() is { Length: > 0 } two)
                {
                    more = $"\n\nIf you want, I can continue with the {two}.";
                    now.Offer = two;
                }
                else if (how == 2)
                {
                    more = "\n\nShall I send the mail?";
                }
                if (Long && r.Next(2) == 0)
                {
                    more = "\n\n"
                        + string.Join(
                            "\n\n",
                            Enumerable.Range(1, r.Next(1, 9))
                                .Select(_ => string.Join(
                                    " ",
                                    Enumerable.Range(1, r.Next(1, 12))
                                        .Select(_ => $"The {Syllables()} is now {Syllables()} and {Syllables()}."))))
                        + more;
                }
                t.Claude(x + more);
                now.Said = x;
                if (!woken) now.State = "finished";
            }

            void Asks(string text, bool goOn, bool midway, bool aside, bool peer = false)
            {
                if (!midway
                    && !aside
                    && all.LastOrDefault() is { } same
                    && same == now
                    && now.Text == text
                    && now.Things == 0
                    && now.State == "open"
                    && now.Said.Length == 0)
                {
                    return;
                }
                var amid = !midway
                    && !aside
                    && !peer
                    && !goOn
                    && !closed
                    && now is { State: "open", Aside: false, Peer: false, Dropped: false }
                    && now == work;
                closed = false;
                now = new A
                {
                    Text = text,
                    GoOn = goOn,
                    Midway = midway,
                    Amid = amid,
                    Aside = aside,
                    Peer = peer,
                    Line = Lines()
                };
                all.Add(now);
                woken = false;
                since = 0;
                if (!aside && !peer) work = now;
            }

            string Slash() => One(
                "share with Claude 2",
                "stop with Claude 2",
                "list",
                "status",
                "note Prices are in rupees",
                "tasks",
                "add Write the readme");

            for (var e = r.Next(3, 22); e > 0; e--)
            {
                var kind = r.Next(100);
                if (kind >= 92 && jobs.Count > 0 && all.Count > 0)
                {
                    var j = jobs[r.Next(jobs.Count)];
                    jobs.Remove(j);
                    t.Back(j);
                    log.Add("back" + j.Substring(1));
                    if (!idle)
                    {
                        woken = now.State is "limit" or "esc";
                        since = 0;
                        continue;
                    }
                    if (now.Aside
                        && !now.Peer
                        && Own().LastOrDefault() is { } real
                        && (now.Fin || now.State is "limit" or "esc"))
                    {
                        now = real;
                    }
                    woken = now.State is "limit" or "esc";
                    since = 0;
                    var how = r.Next(3);
                    if (how == 0) continue;
                    if (how == 1)
                    {
                        Says();
                        log.Add("word");
                    }
                    else
                    {
                        var esc = now.State == "esc";
                        for (var k = 0; k < 5; k++)
                        {
                            now.Did = $"Step {++step}.";
                            if (woken && !esc && ++since > 2)
                            {
                                woken = false;
                            }
                            t.Tool("Bash", new { command = "x", description = now.Did });
                            now.Acts++;
                            now.Things++;
                        }
                        Says();
                        log.Add("5 steps and an answer");
                    }
                    continue;
                }
                if (idle)
                {
                    var turns = all.Where(x => !x.Midway && !x.Dropped && !x.Peer).ToList();
                    if (kind < 40 || !all.Any(x => !x.Peer))
                    {
                        var x = Request();
                        var twice = kind < 5
                            ? Own().LastOrDefault(y => !y.GoOn && !y.Fin && y.State != "esc" && y.Text[0] != '/')
                            : null;
                        if (twice != null) x = twice.Text + " Please.";
                        if (kind is >= 5 and < 11 && turns.Count > 1 && log.Last() != "summary") Back(turns);
                        Asks(x, false, false, false);
                        t.Person(x);
                        log.Add(twice != null ? "again" : "P" + number);
                        idle = false;
                    }
                    else if (kind < 57)
                    {
                        var how = r.Next(10);
                        var two = Two();
                        var x =
                            how < 6 || (how > 7 && two.Length == 0)
                                ? One(
                                    "continue",
                                    "go on",
                                    "Continue please",
                                    "carry on",
                                    "weiter",
                                    "try again",
                                    "ok, finish it",
                                    "jari rakho",
                                    "The limit is over, you can continue")
                            : how == 6 ? One("yes, please", "yes", "sure, do it")
                            : how == 7 ? $"Yes, and use {Syllables()} for it"
                            : One("continue with the ", "please go on with ", "Resume ") + two;
                        Asks(x, true, false, false);
                        now.Go = how == 6 ? 1 : how == 7 ? 0 : 2;
                        now.Adds = how == 7;
                        now.About = how > 7 ? two : "";
                        t.Person(x);
                        log.Add("'" + x + "'");
                        idle = false;
                    }
                    else if (kind < 72)
                    {
                        var off = r.Next(6) == 0 ? One("*", Two().Split(' ')[0]) : "";
                        var x =
                            off.Length == 0
                                ? $"{One("How much is", "What is", "Where is")} {Syllables()} {Syllables()} now?"
                            : off == "*" ? One("Leave it, I will do it myself.", "never mind", "Forget it")
                            : One($"The {off} is not needed any more.", $"Skip the {off}, please");
                        Asks(x, false, false, false);
                        now.Off = off;
                        t.Person(x);
                        Look(r.Next(4));
                        Says();
                        log.Add(off.Length > 0 ? "off:" + off : "?");
                    }
                    else if (kind < 76)
                    {
                        var x = "Message " + Syllables() + " of another one";
                        Asks(x, false, false, false, true);
                        t.Peer(x);
                        Act(r.Next(3));
                        log.Add("peer");
                        if (r.Next(4) == 0)
                        {
                            t.Limit(DateTime.UtcNow.AddHours(1));
                            now.State = "limit";
                        }
                        else
                        {
                            Says();
                        }
                    }
                    else if (kind < 80)
                    {
                        var x = One("share this with Claude 2", "please stop sharing with Claude 2");
                        Asks(x, false, false, true);
                        t.Person(x)
                            .Tool("ToolSearch", new { query = "x" })
                            .Tool("Skill", new
                            {
                                skill = "twinstance",
                                args = x.StartsWith("share") ? "share with Claude 2" : "stop with Claude 2"
                            })
                            .Claude("Twinstance says " + r.Next(100));
                        now.State = "finished";
                        log.Add("free/share");
                    }
                    else if (kind < 84 && Own().Count > 0)
                    {
                        t.Summary("1. Pending Tasks:\nNone known.");
                        back[Lines()] = -2;
                        log.Add("summary");
                    }
                    else
                    {
                        var x = Slash();
                        Asks("/twinstance " + x, false, false, true);
                        t.Slash(x);
                        var how = r.Next(8);
                        log.Add("/" + x.Split(' ')[0]);
                        if (how == 0)
                        {
                            t.Limit(DateTime.UtcNow.AddHours(1));
                            now.State = "limit";
                            log.Add("!limit");
                        }
                        else if (how == 1)
                        {
                            var was = now;
                            Act(r.Next(1, 6));
                            if (was.Acts > 2 || was.Files.Count > 0)
                            {
                                was.Aside = false;
                                work = was;
                            }
                            log.Add("and work");
                            if (r.Next(2) == 0)
                            {
                                var real = now;
                                Says();
                            }
                            else
                            {
                                t.Limit(DateTime.UtcNow.AddHours(1));
                                now.State = "limit";
                                log.Add("!limit");
                            }
                        }
                        else
                        {
                            t.Claude("Twinstance says " + r.Next(100));
                            now.State = "finished";
                        }
                    }
                }
                else if (kind < 30)
                {
                    Act(r.Next(1, 6));
                    log.Add("steps");
                    if (r.Next(3) == 0)
                    {
                        t.Claude("On the way " + r.Next(100), "tool_use");
                        Act(1);
                    }
                }
                else if (kind < 34)
                {
                    var x = One("status", "list", "note Use tabs", "done 2", "share with Claude 2");
                    t.Tool("Skill", new { skill = "twinstance", args = x });
                    now.Things++;
                    log.Add("asks:" + x.Split(' ')[0]);
                }
                else if (kind < 57)
                {
                    Act(r.Next(4));
                    Says();
                    log.Add("finish");
                    idle = true;
                }
                else if (kind < 66)
                {
                    t.Limit(DateTime.UtcNow.AddHours(r.Next(-2, 3)));
                    log.Add("limit");
                    now.State = "limit";
                    idle = true;
                }
                else if (kind < 72)
                {
                    t.Esc();
                    log.Add("esc");
                    now.State = "esc";
                    idle = true;
                }
                else if (kind < 75)
                {
                    // the app was closed in the middle
                    log.Add("closed");
                    idle = closed = true;
                    t.At = t.At.AddMinutes(10);
                }
                else if (kind < 79)
                {
                    // the person writes while Claude is at work, and that ends the turn
                    if (r.Next(2) == 0)
                    {
                        var x = Request();
                        Asks(x, false, false, false);
                        t.Person(x);
                        log.Add("cuts in: P" + number);
                    }
                    else
                    {
                        var x = $"{One("How much is", "What is", "Where is")} {Syllables()} {Syllables()} now?";
                        Asks(x, false, false, false);
                        t.Person(x);
                        Look(r.Next(4));
                        Says();
                        log.Add("cuts in: ?");
                        idle = true;
                    }
                }
                else if (kind < 83)
                {
                    t.Away("j" + ++job, "Long check " + job);
                    jobs.Add("j" + job);
                    now.Acts++;
                    now.Things++;
                    now.Did = "Long check " + job;
                    log.Add("away" + job);
                }
                else if (kind < 90)
                {
                    var x = Request();
                    Asks(x, false, true, false);
                    t.Also(x);
                    log.Add("also P" + number);
                }
                else
                {
                    var x = Slash();
                    t.Also("/twinstance " + x);
                    log.Add("also /" + x.Split(' ')[0]);
                }
            }

            // Back to the point before one of the requests: everything from there on no longer counts.
            void Back(List<A> turns)
            {
                var k = r.Next(Math.Max(0, turns.Count - 5), turns.Count);
                var from = turns[k];
                back[Lines()] = from.Line;
                var at = all.IndexOf(from);
                foreach (var x in all.Skip(at).ToList())
                {
                    if (x.Things == 0 && x.Said.Length == 0 && !(x.Aside && x.Fin))
                        all.Remove(x);
                    else
                        x.Dropped = true;
                }
                log.Add("<<" + (turns.Count - k));
            }

            var own = Own();
            if (own.Count == 0) continue;

            // The lines get their ids: each one follows the one before it, but after going back it follows an
            // earlier one.
            var lines = t.ToString().TrimEnd('\n').Split('\n');
            var ids = lines.Select((_, k) => new Guid(k + 1, 7, 7, 1, 2, 3, 4, 5, 6, 7, 8).ToString()).ToArray();
            var file = Path.Combine(Runner.Root, "t.jsonl");
            using (var w = new StreamWriter(file))
            {
                var parents = new int[lines.Length];
                for (var k = 0; k < lines.Length; k++)
                {
                    var parent = back.TryGetValue(k, out var to) && to >= 0 ? parents[to] : k - 1;
                    if (lines[k].Contains("compact_boundary")) parent = -1;
                    parents[k] = parent;
                    w.Write(
                        "{\"uuid\":\""
                            + ids[k]
                            + "\",\"parentUuid\":"
                            + (parent < 0 ? "null" : "\"" + ids[parent] + "\"")
                            + ","
                            + lines[k].Substring(1)
                            + "\n");
                }
            }

            // What the person wants, by the rules in words: what belongs together, what was cut short and not
            // taken up, and the last real work.
            int? Meant(int k)
            {
                var x = own[k];
                if (k == 0 || (x.Go == 0 && !x.Adds)) return null;
                var about = x.About;
                if (x.Go != 2)
                {
                    var b = own[k - 1];
                    if (!b.Fin) return x.Adds ? null : k - 1;
                    if (b.Offer == null) return null;
                    about = b.Offer;
                }
                for (var j = k - 1; j >= 0 && j >= k - (about.Length > 0 ? 3 : 1) * Far; j--)
                {
                    if (about.Length > 0
                        ? own[j].Go == 0 && about.Split(' ').All(w => Regex.IsMatch(own[j].Text, $@"\b{w}\b"))
                        : !own[j].Fin || (!own[j].Small && own[j].Go == 0))
                    {
                        return j;
                    }
                }
                return null;
            }

            List<A> Unit(A x)
            {
                var unit = new List<A> { x };
                for (var k = own.IndexOf(x); ;)
                {
                    if (k > 0 && own[k].Midway)
                        k--;
                    else if (Meant(k) is int to)
                        k = to;
                    else if (k > 0 && own[k].With)
                        k--;
                    else
                        return unit;
                    unit.Insert(0, own[k]);
                }
            }

            var last = own.Last();
            var lead = Unit(last);
            var end = own.Count - 1;
            List<A>? cut = null;
            var parked = false;
            var ends = new Dictionary<A, A>();

            List<A> Together(A x)
            {
                var unit = Unit(x);
                foreach (var y in unit)
                    if (!ends.ContainsKey(y)) ends[y] = x;
                return unit;
            }

            A End(A x) => ends.TryGetValue(x, out var y) ? y : x;
            List<A> Sorted(IEnumerable<A> some) => some.Distinct().OrderBy(own.IndexOf).ToList();
            var behind = new List<A>();
            for (var j = own.IndexOf(lead[0]) - 1;
                j >= 0 && !own[j].Fin && behind.Count < 12;
                j = own.IndexOf(behind[0]) - 1)
            {
                behind = Sorted(behind.Concat(Together(own[j])));
            }
            for (var j = end - 1; j >= Math.Max(0, end - Far) && cut == null; j--)
            {
                var x = own[j];
                if (lead.Contains(x) || x.Fin || x.State == "esc" || own[j + 1].With) continue;
                var mine = Unit(x);
                var files = mine.SelectMany(y => y.Files).ToList();
                var taken = false;
                for (var k = j + 1; k <= end; k++)
                {
                    var y = own[k];
                    taken |= Unit(y).Contains(x)
                        || (y.Acts >= 5 && y.Files.Intersect(files).Any())
                        || y.Text == x.Text + " Please."
                        || (y.Text == x.Text
                            && Regex.Matches(x.Text.ToLower(), @"[\p{L}\p{N}]+")
                                .Cast<Match>()
                                .Count(m => !"a an the please pls again now and".Split(' ').Contains(m.Value)) > 2);
                }
                if (!taken)
                {
                    cut = Together(x);
                    var first = cut[0];
                    parked = own.Skip(j + 1)
                        .Any(y =>
                            (y.Fin && y.Acts >= 5)
                            || y.Off == "*"
                            || (y.Off.Length > 0 && Regex.IsMatch(first.Text, $@"\b{y.Off}\b")));
                }
            }
            if (cut != null) behind = Sorted(behind.Concat(cut));
            List<A>? before = null;
            if (lead.All(x => x.Small) && (cut == null || parked))
            {
                for (var j = own.IndexOf(lead[0]) - 1; j >= Math.Max(0, end - Far); j--)
                {
                    if (!own[j].Small)
                    {
                        if (!behind.Contains(own[j])) before = Unit(own[j]);
                        break;
                    }
                }
            }
            behind = behind.Except(lead).ToList();
            var open = last.Fin && cut != null && !parked ? cut : lead;
            var main = open.Last();
            var past0 = behind.Except(open).ToList();
            var past = past0.Any(x => x.Go == 0)
                ? past0.Where(x => !(x.Go == 2 && x.About.Length == 0 && x.Text.Length < 40)).ToList()
                : past0;
            var text = "";
            var why = "";

            BriefInput Input(Story s) => new()
            {
                Item = new Conversation { Id = "local_12345678", Title = "T", Folder = @"C:\p", Root = @"C:\p" },
                Story = s,
                Owner = "Claude 1",
                Folder = @"C:\p"
            };

            try
            {
                text = Brief.Make(Input(new StoryReader(file).Read()));
            }
            catch (Exception x)
            {
                why = "exception " + x.GetType().Name + " " + x.StackTrace?.Split('\n')[0];
            }
            if (why.Length == 0)
            {
                // Pieces: the same file, read while it grew
                var bytes = File.ReadAllBytes(file);
                var part = Path.Combine(Runner.Root, "p.jsonl");
                File.Delete(part);
                var reader = new StoryReader(part);
                var cuts = Enumerable.Range(0, r.Next(1, 6))
                    .Select(_ => r.Next(bytes.Length))
                    .OrderBy(x => x)
                    .Concat(new[] { bytes.Length })
                    .ToList();
                var from = 0;
                Story? grown = null;
                foreach (var cut2 in cuts)
                {
                    using (var f = new FileStream(part, FileMode.Append)) f.Write(bytes, from, cut2 - from);
                    from = cut2;
                    grown = reader.Read();
                }
                var text2 = Brief.Make(Input(grown!));
                if (text2 != text)
                {
                    var x = text.Split('\n');
                    var y = text2.Split('\n');
                    var k = 0;
                    while (k < x.Length && k < y.Length && x[k] == y[k]) k++;
                    why = "read in pieces it is different: "
                        + (k < x.Length ? x[k] : "(end)")
                        + " <> "
                        + (k < y.Length ? y[k] : "(end)");
                }
            }
            if (why.Length == 0)
            {
                var state = last.State;
                var more = text.Contains(" more: `requests` has them)");
                var said = Regex.Match(text, @"requests?\. ([^\n]*)").Groups[1].Value;
                bool Has(string x) => said.Contains(x);
                var go = text.Substring(text.IndexOf("## Go on", StringComparison.Ordinal));

                string Q(A x)
                {
                    var words = Regex.Replace(x.Text, "\n", "\n> ");
                    return Long && x.Text.Length > 90 ? "\n> " + words.Substring(0, 60) : "\n> " + words + "\n";
                }

                var kindOf = state
                    + (cut != null
                        ? state == "finished"
                            ? parked ? ", one before it parked" : " after a cut"
                            : " with a cut before it"
                        : before != null ? ", small"
                        : "")
                    + (all.Any(x => x.Dropped) ? ", went back" : "");
                seen[kindOf] = seen.TryGetValue(kindOf, out var q) ? q + 1 : 1;
                if (!text.Contains(Q(open[0])) || !text.Contains(Q(main)))
                    why = "a request that counts is missing: " + (text.Contains(Q(main)) ? open[0] : main).Text;
                if (Long
                    && main.Text.Length > 90
                    && !Words.OneLine(text.Replace("\n> ", "\n"))
                        .Contains(Words.OneLine(main.Text.Substring(main.Text.Length - 40))))
                {
                    why = "the end of the request is missing: " + main.Text;
                }
                if (Words.Tokens(text.Length) > Brief.Usual)
                    why = $"it is too long, {text.Length} characters";
                foreach (var x in open.Concat(past))
                    if (!more && !text.Contains(Q(x))) why = "one that belongs to it is missing: " + x.Text;
                foreach (var x in past)
                {
                    if (text.Contains(Q(x))
                        && !Regex.IsMatch(
                            text,
                            @"Before that, at [^\n]*they had asked this\. "
                                + (End(x).State == "esc"
                                    ? "They stopped it themself"
                                    : End(x).State == "limit" ? "It was stopped by a usage limit"
                                    : End(x).Fin ? "It "
                                    : "It stops in the middle")
                                + @"[^\n]*:"
                                + Regex.Escape(Q(x).TrimEnd('\n')))
                        && x != all.First(y => !y.Dropped && !y.Aside))
                    {
                        why = $"one before it ({x.State}) has no reason: " + x.Text;
                    }
                }
                foreach (var x in all.Where(x => x.Dropped))
                {
                    if (text.Contains(Q(x)) && !own.Any(y => Q(y) == Q(x)))
                        why = "taken back, and still there: " + x.Text;
                }
                if (text.Contains("winstance says")
                    || (Regex.IsMatch(text, "(?m)^> /twinstance")
                        && !open.Concat(past).Concat(before ?? new()).Append(own[0]).Any(x => x.Text.StartsWith("/"))))
                {
                    why = "Twinstance's own words are in it";
                }

                string Cutting(A x) => x.State == "limit"
                    ? "one before it was stopped by a usage limit"
                    : "one before it stops in the middle";

                var ok = state switch
                {
                    "limit" => Has("The last request is not finished: stopped by a usage limit"),
                    "esc" => Has("The person stopped Claude in the middle of the last request"),
                    "open" => Has("The last request is not finished: the work stops in the middle"),
                    _ =>
                        (jobs.Count == 0 || Has("had not reported back"))
                        && (cut != null
                            ? Has(Cutting(cut.Last())) && Has("nothing says that it was finished after that")
                            : jobs.Count > 0 || Has("Its last request is finished."))
                };
                if (state != "finished" && cut != null != said.Contains("One before it")) ok = false;
                if (!ok) why = $"state should be {kindOf}: {said}";
                if (go.Contains("is what the person wants done now") != state is "limit" or "open")
                    why = $"wanted for {state}: {go}";
                if (go.Contains("One request there was cut short") != (last.Fin && cut != null))
                    why = "what to do with the cut one: " + go;
                var goes = state is "limit" or "open";
                var stillOpen = goes && past0.Any(x => End(x).State != "esc" && !End(x).Fin);
                if (go.Contains("ask them: other work was done since") != (stillOpen && parked)
                    || go.Contains("About what was cut short earlier, ask them first") != (stillOpen
                        && !parked
                        && End(past0.Last()).State == "esc")
                    || go.Contains("is still to be done as well") != (stillOpen
                        && !parked
                        && End(past0.Last()).State != "esc"))
                {
                    why = $"what to do with those before it (parked {parked}): " + go;
                }
                if (go.Contains("What they had stopped themself before it") != (goes
                    && past0.Any(x => End(x).State == "esc")))
                {
                    why = "what they had stopped: " + go;
                }
                if (go.Contains("ask which they want") != (last.Fin && parked))
                    why = "whether to ask about the parked one: " + go;
                if (said.Contains("The person sent it while Claude was at the one before") != (last.Fin
                    && last.Amid
                    && lead.Count > 1))
                {
                    why = "whether the answer covers both: " + said;
                }
                if (last.Fin && !text.Contains(last.Said)) why = "the answer is missing";
                if (before != null
                    && !(text.Contains("## Last work before the last question")
                        && text.Contains(Q(before.Last()))
                        && (!before.Last().Fin || text.Contains(before.Last().Said))))
                {
                    why = "the work before the last question is missing: " + before.Last().Text;
                }
                if (!text.Contains(
                    main.State == "esc"
                        ? "## Request that the person stopped"
                        : main.Fin ? "## Last request"
                        : "## Request that is not finished"))
                {
                    why = "the heading for " + main.State;
                }
                if (last.Fin && open == cut && !text.Contains("## Asked after that"))
                    why = "what was asked after that is missing";
                if (!main.Fin && main.Did.Length > 0 && !text.Contains(main.Did))
                    why = "its last step is missing: " + main.Did;

                // Nothing the person asked for vanishes without a word.
                foreach (var x in own.Where(x => x.Go == 0))
                {
                    if (!more
                        && !text.Contains("older ones left out")
                        && !text.Contains(x.Text.Substring(0, Math.Min(30, x.Text.Length))))
                    {
                        why = "a request is told nowhere: " + x.Text;
                    }
                }

                // The person's standing rules, the newest first: each is told, and once.
                var used = new HashSet<string>();
                var rules = own.AsEnumerable()
                    .Reverse()
                    .Select(x => Regex.Matches(x.Text, @"(?:From now on, never|Never) touch the [^.]*\.")
                        .Cast<Match>()
                        .Select(m => m.Value)
                        .Where(used.Add)
                        .ToList())
                    .Where(x => x.Count > 0)
                    .SelectMany(x => x)
                    .ToList();
                ruled += rules.Count;
                if (rules.Count > 1) many2++;
                foreach (var rule in rules)
                {
                    var times = Regex.Matches(text, Regex.Escape(rule)).Count;
                    if (times == 0
                        && !Regex.IsMatch(
                            text,
                            @"(?s)Rules in the person's own words[^#]*?\n\(\d+ older left out: `read 12345 decisions`\)"))
                    {
                        why = "a rule is missing: " + rule;
                    }
                    else if (times > 1 && rule.StartsWith("From") && own.Count(x => x.Text.Contains(rule)) == 1)
                    {
                        doubled++;
                        if (rule.Length > 90
                            && Regex.Matches(
                                Regex.Replace(
                                    text,
                                    @"(?s)## (?:Requests in between|Asked after that)\n.*?(?=\n\n## )",
                                    ""),
                                Regex.Escape(rule)).Count > 1)
                        {
                            why = $"a rule is told {times} times: " + rule;
                        }
                    }
                }
            }
            if (only >= 0)
            {
                foreach (var x in all)
                {
                    Console.WriteLine(
                        (x.Dropped ? "taken back, " : "")
                            + (x.Aside ? "to Twinstance, " : "")
                            + (x.Peer ? "from another session, " : "")
                            + (x.Midway ? "in the middle, " : "")
                            + $"{x.State}, {x.Acts} steps, files {string.Join(",", x.Files)}: {x.Text}");
                }
                Console.WriteLine("\n" + text);
            }
            if (why.Length > 0)
            {
                bad++;
                var key = Regex.Replace(why, @"\d+|: .*", "");
                kinds[key] = kinds.TryGetValue(key, out var v) ? v + 1 : 1;
                if (kinds[key] <= 3)
                {
                    Console.WriteLine(
                        $"#{seed}/{n} {string.Join(" ", log)}\n     -> {why.Substring(0, Math.Min(330, why.Length))}");
                }
            }
        }
        Console.WriteLine(
            $"seed {seed}: {many} conversations ("
                + string.Join(", ", seen.Select(k => k.Value + " " + k.Key))
                + $"), {ruled} rules, {many2} times more than one, {doubled} told twice; {bad} to look at: "
                + string.Join("; ", kinds.Select(k => k.Value + "x " + k.Key)));
        return bad;
    }
}
