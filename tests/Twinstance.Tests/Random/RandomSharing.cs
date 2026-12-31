using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// Random sharing, stopping and reading by three accounts, next to a simple model of who may read what. Every
/// conversation, note and task has a word of its own. An answer must never hold the word of something the asker may
/// not read.
/// </summary>
internal static class RandomSharing
{
    // A permission in the model. Without a conversation it is for the project, without both for everything.
    private sealed class G
    {
        public string Owner = "", Reader = "", Project = "", Conv = "", Root = "";
    }

    public static int Run(int seed, int rounds, int steps)
    {
        var bad = 0;
        var kinds = new SortedDictionary<string, int>();
        const string A = "aaaaaaaa-1111-4111-8111-111111111111/00000000-0000-4000-8000-000000000001",
            B = "bbbbbbbb-2222-4222-8222-222222222222/00000000-0000-4000-8000-000000000002",
            C = "cccccccc-3333-4333-8333-333333333333/00000000-0000-4000-8000-000000000003";
        var keys = new[] { A, B, C };
        var top = Runner.Root;
        for (var n = 0; n < rounds; n++)
        {
            Runner.Root = Path.Combine(top, "r" + n);
            Directory.CreateDirectory(Runner.Root);
            var r = new Random(seed * 1000 + n);
            T One<T>(params T[] of) => of[r.Next(of.Length)];
            var pc = new WorkTests.Pc(A, B, C);
            var folders = new[] { pc.Project, pc.Folder("Site"), pc.Folder(@"Shop\lib") };
            foreach (var f in folders) Directory.CreateDirectory(Path.Combine(f, ".git"));
            var words = new Dictionary<string, (string Owner, string Project, string Conv)>();
            var number = 0;
            foreach (var key in keys)
            {
                foreach (var folder in folders)
                {
                    for (var k = r.Next(1, 3); k > 0; k--)
                    {
                        var w = "mk" + ++number + "q";
                        var t = new WorkTests.Talk(folder, DateTime.UtcNow.AddHours(-r.Next(3, 90)))
                            .Person($"Please do {w} for the shop")
                            .Tool("Edit", new { file_path = $@"{folder}\{w}.ts" })
                            .Tool("Bash", new { command = w, description = $"Check {w}" })
                            .Claude($"Did {w} as asked.");
                        if (r.Next(3) == 0) t.Limit(DateTime.UtcNow.AddHours(1));
                        pc.Add(Array.IndexOf(keys, key) + 1, key, $"Work {w} here", t, false, folder);
                        words[w] = (key, folder, "?");
                    }
                }
            }
            var all = pc.Desk.All();
            foreach (var c in all)
            {
                var w = Regex.Match(c.Title, @"mk\d+q").Value;
                words[w] = (c.Owner, c.Root, c.Id);
            }
            var model = new List<G>();

            bool In(string inner, string outer) =>
                inner.Equals(outer, StringComparison.OrdinalIgnoreCase)
                || inner.StartsWith(outer + "\\", StringComparison.OrdinalIgnoreCase);

            bool May(string who, Conversation c) =>
                who == c.Owner
                || model.Any(g =>
                    g.Owner == c.Owner
                    && g.Reader == who
                    && (g.Conv.Length > 0 ? g.Conv == c.Id : g.Project.Length == 0 || In(c.Root, g.Project)));

            bool Sees(string who, string owner, string project) =>
                who == owner
                || model.Any(g =>
                    g.Owner == owner
                    && g.Reader == who
                    && g.Conv.Length == 0
                    && (g.Project.Length == 0 || In(project, g.Project)));

            void Give(string owner, string reader, Reach reach, Conversation item, string project)
            {
                var g = reach == Reach.Conversation
                    ? new G { Owner = owner, Reader = reader, Conv = item.Id, Root = item.Root }
                    : new G { Owner = owner, Reader = reader, Project = reach == Reach.Everything ? "" : project };
                model.RemoveAll(x =>
                    x.Owner == g.Owner && x.Reader == g.Reader && x.Conv == g.Conv && x.Project == g.Project);
                model.Add(g);
            }

            var log = new List<string>();
            string Nr(string key) => "Claude " + (Array.IndexOf(keys, key) + 1);
            for (var s = 0; s < steps; s++)
            {
                var me = r.Next(all.Count) is var i ? all[i] : null!;
                var who = me.Owner;
                var other = keys.Where(k => k != who).ElementAt(r.Next(2));
                var text = "";
                string say;
                var asked = 0;
                var why = "";
                var op = r.Next(100);
                Consent? shown = null;
                var yes = r.Next(4) > 0;
                var both = r.Next(5) == 0;
                Reach? choose = r.Next(3) == 0 ? One(Reach.Conversation, Reach.Project, Reach.Everything) : null;
                pc.Desk.Ask = q =>
                {
                    asked++;
                    shown = q;
                    if (choose != null && !(choose == Reach.Conversation && q.Item == null))
                        q.Reach = choose.Value;
                    q.BothWays = both;
                    return Task.FromResult(yes);
                };
                var expect = model.ToList();
                Action? then = null;
                var own = all.Where(c => c.Owner == who).ToList();
                if (op < 34)
                {
                    // share
                    var what = r.Next(6);
                    var item = me;
                    var reach = Reach.Project;
                    string code = "";
                    switch (what)
                    {
                        case 0:
                            say = $"share with {Nr(other)}";
                            break;
                        case 1:
                            say = $"share this conversation with {Nr(other)}";
                            reach = Reach.Conversation;
                            break;
                        case 2:
                            say = $"share everything with {Nr(other)}";
                            reach = Reach.Everything;
                            break;
                        case 3:
                            item = One(own.ToArray());
                            say = $"share {item.Code} with {Nr(other)}";
                            reach = Reach.Conversation;
                            break;
                        case 4:
                            say = $"let {Nr(other)} read this project";
                            break;
                        default:
                            item = One(own.ToArray());
                            code = Regex.Match(item.Title, @"mk\d+q").Value;
                            say = $"share the {code} work with {Nr(other)}";
                            reach = Reach.Conversation;
                            break;
                    }
                    var project = item != me ? item.Root : me.Root;
                    bool covered = reach == Reach.Conversation
                        ? model.Any(g =>
                            g.Owner == who
                            && g.Reader == other
                            && (g.Conv.Length > 0
                                ? g.Conv == item.Id
                                : g.Project.Length == 0 || In(project, g.Project)))
                        : model.Any(g =>
                            g.Owner == who
                            && g.Reader == other
                            && g.Conv.Length == 0
                            && (g.Project.Length == 0 || (reach == Reach.Project && In(project, g.Project))));
                    then = () =>
                    {
                        if (covered)
                        {
                            if (asked > 0) why = "asked though it may already";
                            return;
                        }
                        if (asked != 1)
                        {
                            why = "did not ask";
                            return;
                        }
                        if (shown!.Owner != who || shown.Reader != other) why = "asked for the wrong side";
                        if (!yes) return;
                        var given = choose ?? reach;
                        Give(who, other, given, item, project);
                        if (both && given != Reach.Conversation) Give(other, who, given, item, project);
                    };
                }
                else if (op < 54)
                {
                    // stop
                    var what = r.Next(7);
                    var item = me;
                    var extent = Reach.Project;
                    var to = new[] { other }.ToList();
                    var back = false;
                    switch (what)
                    {
                        case 0:
                            say = "stop";
                            to = keys.Where(k => k != who).ToList();
                            break;
                        case 1:
                            say = $"stop with {Nr(other)}";
                            break;
                        case 2:
                            say = $"stop sharing this conversation with {Nr(other)}";
                            extent = Reach.Conversation;
                            break;
                        case 3:
                            say = "stop everything";
                            to = keys.Where(k => k != who).ToList();
                            extent = Reach.Everything;
                            break;
                        case 4:
                            item = One(own.ToArray());
                            say = $"stop {item.Code}";
                            to = keys.Where(k => k != who).ToList();
                            extent = Reach.Conversation;
                            break;
                        case 5:
                            say = $"stop both with {Nr(other)}";
                            back = true;
                            break;
                        default:
                            item = One(own.ToArray());
                            say = $"stop sharing the {Regex.Match(item.Title, @"mk\d+q").Value} work with {Nr(other)}";
                            extent = Reach.Conversation;
                            break;
                    }

                    bool Touches(G g) =>
                        extent == Reach.Everything
                        || (g.Conv.Length == 0 && g.Project.Length == 0)
                        || (extent == Reach.Conversation
                            ? (g.Conv.Length > 0 ? g.Conv == item.Id : In(item.Root, g.Project))
                            : g.Conv.Length > 0 ? g.Conv == me.Id || In(g.Root, me.Root) || In(me.Root, g.Root)
                            : In(g.Project, me.Root) || In(me.Root, g.Project));

                    then = () =>
                    {
                        if (asked > 0) why = "a stop asked something";
                        model.RemoveAll(g =>
                            Touches(g)
                            && ((g.Owner == who && to.Contains(g.Reader))
                                || (back && g.Reader == who && to.Contains(g.Owner))));
                    };
                }
                else if (op < 72)
                {
                    // go on with or look into another one
                    var target = One(all.Where(c => c != me).ToArray());
                    var kind = r.Next(4);
                    say =
                        kind == 0 ? $"read {target.Code}"
                        : kind == 1 ? $"read {target.Code} files"
                        : $"continue {target.Code}";
                    var may = May(who, target);
                    then = () =>
                    {
                        if (may)
                        {
                            if (asked > 0) why = "asked though it may";
                        }
                        else if (asked != 1)
                        {
                            why = "did not ask";
                        }
                        else
                        {
                            if (shown!.Owner != target.Owner || shown.Reader != who || shown.Item != target)
                                why = "asked for the wrong work";
                            if (yes)
                            {
                                var given = choose ?? Reach.Conversation;
                                Give(target.Owner, who, given, target, target.Root);
                                if (both && given != Reach.Conversation)
                                    Give(who, target.Owner, given, target, target.Root);
                            }
                        }
                    };
                }
                else if (op < 80)
                {
                    // "The newest" is the newest of the others here: the model only looks at what is asked
                    // for and given.
                    say = One("continue", $"continue from {Nr(other)}", "go on with the newest");
                    then = () =>
                    {
                        if (asked == 0) return;
                        if (shown!.Reader != who || May(who, shown.Item!)) why = "asked for what it may read";
                        if (yes)
                        {
                            var given = choose ?? Reach.Conversation;
                            Give(shown.Owner, who, given, shown.Item!, shown.Item!.Root);
                            if (both && given != Reach.Conversation)
                                Give(who, shown.Owner, given, shown.Item!, shown.Item!.Root);
                        }
                    };
                }
                else if (op < 86)
                {
                    var w = "nt" + ++number + "q";
                    say = $"note Remember {w} always";
                    words[w] = (who, me.Root, "");
                }
                else if (op < 90)
                {
                    var w = "nt" + ++number + "q";
                    say = $"add Do {w} soon";
                    words[w] = (who, me.Root, "");
                }
                else
                {
                    say = One("list", "status", "find \"as asked\"", "notes", "tasks", "find Please");
                }
                try
                {
                    text = pc.Say(say, who, me.Id, me.Folder);
                }
                catch (Exception x)
                {
                    why = "exception " + x.GetType().Name;
                }
                then?.Invoke();
                log.Add(
                    $"[{Nr(who)} in {Path.GetFileName(me.Root)} {me.Code}] {say}"
                        + (asked > 0 ? $" -> {(yes ? "yes" : "no")} {shown!.Reach}{(both ? " both" : "")}" : ""));
                if (why.Length == 0)
                {
                    foreach (var reader in keys)
                    {
                        foreach (var c in all)
                        {
                            if (pc.Desk.Sharing.May(reader, c) != May(reader, c))
                            {
                                why = $"{Nr(reader)} "
                                    + (May(reader, c) ? "should be able to" : "must not")
                                    + $" read {c.Code} of {Nr(c.Owner)} in {Path.GetFileName(c.Root)}";
                            }
                        }
                    }
                }
                if (why.Length == 0)
                {
                    foreach (Match m in Regex.Matches(text, @"(?:mk|nt)\d+q"))
                    {
                        var (owner, project, conv) = words[m.Value];
                        if (say.Contains(m.Value)) continue;
                        if (conv.Length > 0 ? !May(who, all.First(c => c.Id == conv)) : !Sees(who, owner, project))
                        {
                            why = $"{Nr(who)} was told {m.Value} of {Nr(owner)}";
                            break;
                        }
                    }
                }
                if (why.Length == 0 && text.StartsWith("Nothing was changed"))
                    why = "not understood: " + text.Split('\n')[0];
                if (why.Length > 0)
                {
                    bad++;
                    var key = Regex.Replace(why, @"mk\d+q|nt\d+q|\b[0-9a-f]{5,}\b|\d+|: .*", "#");
                    kinds[key] = kinds.TryGetValue(key, out var v) ? v + 1 : 1;
                    if (kinds[key] <= 3)
                    {
                        Console.WriteLine(
                            $"#{seed}/{n}\n   "
                                + string.Join("\n   ", log.Skip(Math.Max(0, log.Count - 7)))
                                + $"\n     -> {why}\n     "
                                + text.Substring(0, Math.Min(400, text.Length)).Replace("\n", "\n     "));
                    }
                    break;
                }
            }
            try { Directory.Delete(Runner.Root, true); } catch (IOException) { }
        }
        Console.WriteLine(
            $"seed {seed}: {rounds} rounds, {bad} to look at: "
                + string.Join("; ", kinds.Select(k => k.Value + "x " + k.Key)));
        Runner.Root = top;
        return bad;
    }
}
