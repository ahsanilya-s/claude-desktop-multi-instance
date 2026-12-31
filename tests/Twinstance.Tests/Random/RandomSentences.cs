using System;
using System.Linq;
using System.Text.RegularExpressions;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// Sentences about sharing whose meaning is known: which account, which way, how much. Twinstance may refuse one, but
/// must never do something else. With slips, one or two letters in each are wrong.
/// </summary>
internal static class RandomSentences
{
    const string A = WorkTests.A, B = WorkTests.B, C = WorkTests.C;

    static readonly string[] Open = {
        "", "", "", "please ", "can you ", "could you please ", "let me ", "help me ", "allow me to ", "I want to ",
        "I'd like to ", "ok, ", "go ahead and ", "just ", "only ", "now ", "yes, please ", "let's ", "also "
    };

    static readonly (string Say, string Key)[] Who = {
        ("Claude 2", B),
        ("claude-2", B),
        ("the second Claude", B),
        ("my work account", B),
        ("work@example.com", B),
        ("Claude 3", C),
        ("Client A", C),
        ("my client account", C),
        ("the third account", C),
        ("account 2", B),
        ("the client a account", C)
    };

    // W stands for an account and X for what is shared. "=" marks a sentence that stands without words such
    // as "please" before it.
    static readonly string[] Shares = {
        "share X with W", "share with W", "share X to W", "give W access to X", "give access to X to W", "give X to W",
        "hand X over to W", "hand over X to W", "send X to W", "show X to W", "show W X", "give W X", "send W X",
        "let W read X", "let W see X", "let W continue X", "let W continue with X", "allow W to read X",
        "permit W to read X", "make X available to W", "open X for W", "transfer X to W", "grant W access to X",
        "give W permission to read X", "share with W so it can read X", "share with W so that it can continue X",
        "share with W to continue X", "share with W for X", "share X so W can read it", "let W have access to X",
        "authorize W to read X", "let W work on X", "let W take over X", "pass X on to W", "give W read access to X",
        "=W may read X", "=W can read X", "=I want W to read X", "=I'd like W to continue X", "=W is allowed to read X"
    };

    static readonly string[] Stops = {
        "stop sharing X with W", "stop sharing with W", "revoke W's access to X", "revoke access to X for W",
        "revoke access for W to X", "remove W's access to X", "remove the access of W to X", "stop W from reading X",
        "stop W reading X", "stop letting W read X", "stop giving W access to X", "unshare X from W",
        "unshare W from X", "block W from X", "block W from reading X", "hide X from W", "stop with W",
        "end sharing X with W", "end W's access to X", "cancel sharing X with W", "withdraw W's permission to read X",
        "revoke W for X", "stop showing X to W", "stop showing W X", "lock W out of X", "prevent W from seeing X",
        "stop sharing with W for X", "remove W from X", "revoke the permission of W for X",
        "take W's access to X away", "=don't share X with W", "=don't let W read X", "=don't show W X",
        "=W should not read X", "=I don't want W to read X", "=no longer share X with W", "=don't give W access to X",
        "=W must no longer see X", "=never show X to W"
    };

    static readonly string[] Asks = {
        "share X of W with me", "give me X of W", "let me read X of W", "let me see X of W", "continue X of W",
        "continue from W", "let me have access to X of W", "give this account access to X of W",
        "give this conversation access to X of W", "get X of W for me", "allow me to read X of W", "take over X of W",
        "continue with X of W", "pick up X of W", "hand X of W over to me", "send me X of W",
        "let this conversation read X of W"
    };

    static readonly (string Say, string Kind)[] What = {
        ("this", "p"),
        ("it", "p"),
        ("this project", "p"),
        ("my work", "p"),
        ("the work here", "p"),
        ("our progress", "p"),
        ("everything here", "p"),
        ("the whole project", "p"),
        ("this conversation", "me"),
        ("this chat", "me"),
        ("this session", "me"),
        ("this conversation here", "me"),
        ("the login page", "login"),
        ("\"Login page\"", "login"),
        ("the login page conversation", "login"),
        ("CODE", "login"),
        ("everything", "all"),
        ("all my projects", "all"),
        ("all projects", "all"),
        ("the docs", "none"),
        ("the budget file", "none"),
        ("the old server", "none"),
        ("the price module", "none")
    };

    static readonly string[] End = {
        "", "", "", " please", " now", ", thanks", "!", ".", " as well", " again", " for me"
    };

    static readonly string[] EndShare = {
        " only",
        " so it can continue",
        " because my limit is reached",
        " so that it can go on"
    },
        EndStop = { " any more", " at all", " because I am done", " from now on" };

    static readonly string[] Limits = {
        " except the tests", " until tomorrow", " for two hours", " but not the prices", " if the tests pass",
        " without the notes", " unless I say so", " only until Monday", " when I am away"
    };

    /// <returns>How many went wrong. With slips only those count that changed a permission in another way
    /// than meant: a question can be declined.</returns>
    public static int Run(int seed, int many, bool slips)
    {
        var r = new Random(seed);
        T One<T>(params T[] of) => of[r.Next(of.Length)];
        var pc = new WorkTests.Pc(A, B, C);
        pc.States[1].Instance.Label = "Work";
        pc.States[2].Instance.Label = "Client A";
        var other = pc.Folder("Website");

        WorkTests.Talk Done(string at, double h) =>
            new WorkTests.Talk(at, DateTime.UtcNow.AddHours(-h)).Person("Do it").Claude("Done.");

        var login = pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var mine = pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5));
        pc.Add(1, A, "Landing", Done(other, 5));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Add(3, C, "Invoice template", Done(pc.Project, 4));
        var all = pc.Desk.All();
        string Id(string code) => all.First(c => c.Code == code).Id;
        string me = Id(mine), loginId = Id(login);
        pc.Reply(false);
        var s = pc.Desk.Sharing;
        var plainly = 0;
        var bad = 0;
        var changed = 0;
        var refused = 0;
        var right = 0;

        void Wrong(string say, string why, string said)
        {
            if (Regex.IsMatch(why, "^(?:gave|ends|another extent, left)")) changed++;
            if (bad++ < 40)
            {
                var line = Regex.Replace(said, @"\s+", " ");
                Console.WriteLine($"      WRONG {why}: \"{say}\" -> {line.Substring(0, Math.Min(150, line.Length))}");
            }
        }

        for (var n = 0; n < many; n++)
        {
            var kind = r.Next(5);
            var form = kind < 2 ? One(Shares) : kind < 4 ? One(Stops) : One(Asks);
            var open = form[0] == '=' ? "" : One(Open);
            if (kind == 4 && open is "let me " or "allow me to " or "help me ") open = "";
            if (form.StartsWith("=")) form = form.Substring(1);
            var who = One(Who);
            var what = kind == 4
                ? One(
                    ("the work", ""),
                    ("the last conversation", ""),
                    (who.Key == B ? "the slow search" : "the invoice template", ""))
                : One(What);
            var end = r.Next(3) == 0 ? One(kind < 2 ? EndShare : kind < 4 ? EndStop : End) : One(End);
            if (kind == 4 && end == " for me") end = "";
            var limit = r.Next(12) == 0;
            if (limit) end = One(Limits);
            var say = open
                + Regex.Replace(form, @"\bW\b|\bX\b", m =>
                    m.Value == "W" ? who.Say : what.Item1 == "CODE" ? login : what.Item1)
                + end;
            if (open == "can you " || open == "could you please ") say += One("?", "");
            var extent = form.Contains("X") ? what.Item2 : "p";
            var none = extent == "none";
            var loose = Regex.IsMatch(form, @"^share with W (?:so|to)\b");
            if (none && loose) extent = "p";
            if (slips)
            {
                for (var k = r.Next(2) + 1; k > 0; k--)
                {
                    var words = Regex.Matches(say, "[A-Za-z]{4,}")
                        .Cast<Match>()
                        .Where(m => say.IndexOf("CODE") < 0)
                        .ToList();
                    if (words.Count == 0) break;
                    var w = words[r.Next(words.Count)];
                    var at = r.Next(w.Length - 1);
                    var t1 = w.Value;
                    t1 = r.Next(5) switch
                    {
                        0 => t1.Remove(at, 1),
                        1 => t1.Insert(at, t1[at].ToString()),
                        2 => t1.Substring(0, at) + (char)('a' + r.Next(26)) + t1.Substring(at + 1),
                        _ => t1.Substring(0, at) + t1[at + 1] + t1[at] + t1.Substring(at + 2)
                    };
                    say = say.Substring(0, w.Index) + t1 + say.Substring(w.Index + w.Length);
                }
            }
            s.Stop(_ => true);
            pc.Question = null;
            var no = who.Key == B ? C : B;
            string said = "";

            void Refuse()
            {
                refused++;
                if (!limit && !none && plainly++ < 10 && !slips)
                    Console.WriteLine($"      refused: \"{say}\"");
            }

            if (kind is < 2 or 4)
            {
                said = pc.Say(say, A, me);
                var q = pc.Question;
                if (s.Grants.Count > 0) Wrong(say, "gave without a click", said);
                if (q == null)
                {
                    Refuse();
                    if (Regex.IsMatch(said, "^#|may now")) Wrong(say, "did something without asking", said);
                    continue;
                }
                if (limit && kind < 2)
                {
                    Wrong(say, "asks in spite of a limit", said);
                    continue;
                }
                if (none && !loose)
                {
                    Wrong(say, "asks for an unknown thing", said);
                    continue;
                }
                if (q.Offered != kind < 2)
                {
                    Wrong(say, "the other direction", said);
                }
                else if (kind < 2 ? q.Reader != who.Key || q.Owner != A : q.Owner != who.Key || q.Reader != A)
                {
                    Wrong(say, "another account", said);
                }
                else if (kind < 2
                    && (q.Reach, q.Item?.Id) != (extent == "p"
                        ? (Reach.Project, me)
                        : extent == "all" ? (Reach.Everything, me)
                        : extent == "me" ? (Reach.Conversation, me)
                        : (Reach.Conversation, loginId)))
                {
                    Wrong(say, $"another extent: {q.Reach} {q.Item?.Title}", said);
                }
                else
                {
                    right++;
                }
            }
            else
            {
                foreach (var key in new[] { who.Key, no })
                {
                    s.Allow(new Grant
                    {
                        Owner = A,
                        Reader = key,
                        Conversation = me,
                        Project = pc.Project,
                        Title = "Salaries of the team"
                    });
                    s.Allow(new Grant
                    {
                        Owner = A,
                        Reader = key,
                        Conversation = loginId,
                        Project = pc.Project,
                        Title = "Login page"
                    });
                    s.Allow(new Grant { Owner = A, Reader = key, Project = other });
                    foreach (var at in new[] { other, pc.Project })
                        s.Allow(new Grant { Owner = key, Reader = A, Project = at });
                }
                said = pc.Say(say, A, me);

                string Left(string owner, string reader) => string.Concat(
                    s.Grants
                        .Where(g => g.Owner == owner && g.Reader == reader)
                        .Select(g => g.Conversation == me ? "m" : g.Conversation == loginId ? "l" : "o")
                        .OrderBy(x => x));

                if (Left(A, no) != "lmo")
                {
                    Wrong(say, "ends for another account: " + Left(A, no), said);
                }
                else if (Left(who.Key, A) != "oo" || Left(no, A) != "oo")
                {
                    Wrong(say, "ends the other direction", said);
                }
                else if (pc.Question != null)
                {
                    Wrong(say, "asks", said);
                }
                else if (Left(A, who.Key) == "lmo")
                {
                    Refuse();
                }
                else if (limit)
                {
                    Wrong(say, "ends in spite of a limit", said);
                }
                else if (none)
                {
                    Wrong(say, "ends for an unknown thing", said);
                }
                else if (Left(A, who.Key) != (extent == "p"
                    ? "o"
                    : extent == "all" ? ""
                    : extent == "me" ? "lo"
                    : "mo"))
                {
                    Wrong(say, "another extent, left " + Left(A, who.Key), said);
                }
                else
                {
                    right++;
                }
            }
        }
        Console.WriteLine(
            $"      seed {seed}: {many} sentences, {right} as meant, {refused} refused ({plainly} without a "
                + $"limit), {bad} wrong, {changed} of them changed a permission");
        return slips ? changed : bad + plainly;
    }
}
