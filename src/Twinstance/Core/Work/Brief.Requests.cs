using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// What was asked, and what came of it.
internal static partial class Brief
{
    /// <summary>
    /// The request with everything that belongs to it, in order: "continue" after a limit stays below what it
    /// continues.
    /// Then what stood open before it, and why it did. The newest words get their room first, the older ones
    /// what is left.
    /// </summary>
    private static string Latest(Story s, Wish wish, int most)
    {
        var now = wish.Open;
        var main = now[0];
        var past = wish.Past;
        past.Reverse();
        if (past.Any(a => a.Go == Go.Not))
            past.RemoveAll(a => a.Go == Go.On && a.About.Length == 0 && a.Text.Length < 40);
        var all = now.AsEnumerable().Reverse().Concat(past).Where(a => a.Text.Length > 0 || a == main).ToList();
        var pictures = all.Sum(a => a.Pictures);
        const int Small = 160;

        string Label(Ask a)
        {
            if (a == main) return "";
            var at = At(a.AtUtc);
            var before = now.TakeWhile(b => b != a).LastOrDefault();
            if (past.Contains(a))
            {
                return $"Before that, at {at}, they had asked this. "
                    + (wish.ByPerson(a)
                        ? $"They stopped it themself at {At(wish.End(a).StoppedUtc)}, so it counts only as far "
                            + "as their later words ask for it"
                        : $"It {Ended(wish.End(a))}")
                    + ":\n";
            }

            // "Yes, go on" says nothing without the answer it was given to.
            if (!a.Midway
                && !BrokeIn(a, now)
                && a.Text.Length < 200
                && s.Asks.TakeWhile(b => b != a).LastOrDefault(b => !b.Aside && !b.Dropped) is { Finished: true } said)
            {
                return $"Claude had said: \"{LastWords(said, 400)}\"\nThen the person said, at {at}:\n";
            }
            return (a.Midway
                ? $"Added at {at}, while Claude was at it"
                : BrokeIn(a, now) ? $"Sent at {at}, while Claude was at it, and Claude went on from there"
                : before is not { Stopped.Length: > 0 } ? $"Then the person said, at {at}"
                : before.Stopped == Ask.ByPerson ? $"After the person had stopped it, they said at {at}"
                : $"After it was {before.Stopped}, the person said at {at}")
                + ":\n";
        }

        var texts = new Dictionary<Ask, string>();
        var room = most - (pictures > 0 ? 30 : 0) - 50;
        for (var n = 0; n < all.Count; n++)
        {
            var a = all[n];
            var label = Label(a);
            var mine =
                room - all.Skip(n + 1).Sum(b => Math.Min(b.Text.Length + 4, b == main ? 500 : Small) + Label(b).Length);
            mine = Math.Min(mine, room) - label.Length;
            if (mine < Small && mine < a.Text.Length + 4 && a != main) continue; // there is no room for it
            var text = label + Quote(a.Text, Math.Max(mine, 60));
            texts[a] = text;
            room -= text.Length + 1;
        }
        var left = all.Count - texts.Count;
        var whole = string.Join("\n", now.Concat(past).Where(texts.ContainsKey).Select(a => texts[a]))
            + (left > 0 ? $"\n({left} more: `requests` has them)" : "")
            + (pictures > 0 ? $"\n({pictures} picture{(pictures > 1 ? "s" : "")} with it)" : "");

        // "Yes, do it" says nothing without what it answered. That is only what Claude said directly before.
        var answered = s.Asks.TakeWhile(a => a != main).LastOrDefault(a => !a.Aside && !a.Dropped);
        var free = most - whole.Length;
        if (main.Text.Length >= 200 || main.GoesOn || answered is not { Answers.Count: > 0 } || free < 160)
            return whole;

        // If the words only agree, all of it counts: what they agreed to stands there.
        return main.Go == Go.Agree || Onward.AgreesAndAdds(main.Text)
            ? $"Claude had said:\n{Quote(answered.Answers.Last(), Math.Min(1800, free - 60))}\n"
                + "To that the person said:\n"
                + whole
            : $"Claude had said: \"{LastWords(answered, Math.Min(500, free - 30))}\"\n{whole}";
    }

    private static string LastWords(Ask a, int most) => Words.Ends(
        Clean(a.Answers.Last()).Trim().Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries).Last(),
        most);

    /// <summary>The work before a last small question: what it was, and what came of it.</summary>
    private static string Before(Story s, List<Ask> work, int most)
    {
        // The words of the person and what came of them have half of the room each, and what the other does not need.
        var last = work[work.Count - 1];
        var asked = work.Where(a => a.Text.Length > 0).ToList();
        var needs = asked.Select(a => a.Text.Length + 2 * a.Text.Count(c => c == '\n') + 5).ToArray();

        string Came(int room)
        {
            var head = last.Finished ? "What came of it:\n" : $"It {Ended(last)}.\n";
            return head + (last.Finished ? Result(last, room - head.Length) : SoFar(s, work, room - head.Length));
        }

        var each = Shares(Shares(most, needs.Sum(), Came(most).Length + 1)[0], needs);
        var text = string.Join("\n", asked.Select((a, n) => Quote(a.Text, Math.Max(120, each[n]))));
        return $"{text}\n{Came(Math.Max(100, most - text.Length - 1))}";
    }

    private static string Progress(Story s, Wish wish, int most)
    {
        var text = SoFar(s, wish.Open, most);
        var past = wish.Past.Where(a => a.Steps.Count + a.Remarks.Count > 0).ToList();
        if (past.Count == 0 || most - text.Length < 300) return text;
        return $"{text.TrimEnd()}\nFor what they had asked before it:\n{SoFar(s, past, most - text.Length - 40)}";
    }

    /// <summary>
    /// The closing answer. When something ended in the background, Claude often adds a short one after its
    /// real report, so that is given too if there is room.
    /// </summary>
    private static string Result(Ask ask, int most)
    {
        var all = ask.Answers;
        var text = Quote(all[all.Count - 1], most);
        if (all.Count < 2 || most - text.Length < 300) return text;
        return "Its answer before the last one:\n"
            + $"{Quote(all[all.Count - 2], most - text.Length - 50)}\n"
            + $"The last one:\n{text}";
    }

    private static string SoFar(Story s, List<Ask> now, int most, DateTime since = default)
    {
        var b = new StringBuilder();
        var last = now[now.Count - 1];
        var answered = now.LastOrDefault(a => a.Answers.Count > 0 && a.AnsweredUtc > since);
        var words = now.SelectMany(a => a.Remarks).Where(r => r.AtUtc > since).Select(r => r.Text).ToList();
        if (s.At != null && now.Contains(s.At) && s.Unsaid.Length > 0) words.Add(s.Unsaid);
        if (last.Question.Length > 0)
        {
            b.Append("Claude waits for the person's answer to this:\n")
                .Append(Quote(last.Question, most / 2))
                .Append('\n');
        }
        if (answered != null)
        {
            b.Append(
                answered.Stopped.Length > 0 && answered.AnsweredUtc > answered.StoppedUtc
                    ? "After it was stopped, something in the background ended, and Claude said at "
                        + $"{At(answered.AnsweredUtc)}:\n"
                    : answered.Dropped ? "What it had answered:\n"
                    : "What it had answered before it went on:\n")
                .Append(Quote(answered.Answers.Last(), most / 2 - 40))
                .Append('\n');
        }
        if (words.Count > 0)
        {
            var said = Backwards(
                words.Select(w => $"- \"{Words.Cut(Words.OneLine(w), 420)}\""),
                Math.Max(240, most * 6 / 10 - b.Length));
            b.Append("What Claude said while working, latest last:").Append(said).Append('\n');
        }
        var steps = now.SelectMany(a => a.Steps)
            .Where(x =>
                (x.AtUtc > since || x.EndedUtc > since)
                && (!x.Text.StartsWith("edited ", StringComparison.Ordinal) || x.Failed))
            .ToList();
        if (steps.Count > 0)
        {
            var count = now.Sum(a => a.StepCount);
            var shown = Backwards(steps.Select(step => "- " + Line(step, 130, 110)), most - b.Length - 30);
            b.Append(
                since != default
                    ? "Steps since then:"
                    : shown.Count(c => c == '\n') < count ? $"Last of its {count} steps:"
                    : "Its steps so far:")
                .Append(shown);
        }
        return b.Length > 0
            ? b.ToString()
            : since == default ? "Nothing yet."
            : "Nothing else since then, or only small steps such as reading or changing files.";
    }

    /// <summary>The last lines that fit.</summary>
    private static string Backwards(IEnumerable<string> lines, int room)
    {
        var kept = new List<string>();
        foreach (var line in lines.Reverse())
        {
            if ((room -= line.Length + 1) < 0 && kept.Count > 0) break;
            kept.Insert(0, "\n" + line);
        }
        return string.Concat(kept);
    }

    /// <param name="told">Those that stand under the rules in full already.</param>
    private static string Between(List<Ask> asks, int most, int nearest = 260, HashSet<Ask>? told = null)
    {
        // The nearer to the end, the more it matters: first some words of as many as fit, then what is left
        // of the room for all the words of the newest.
        static string Line(Ask a, int words, int outcome) =>
            $"{a.Number}. "
            + (a.Other && a.Number > 1 ? $"({(a.From.Length > 0 ? a.From : "another conversation")}) " : "")
            + $"\"{Words.Ends(words > 400 ? Words.Squeeze(Short(a.Text)) : Heading(a.Text), words)}\""
            + Came(a, outcome);

        int Usual(int n, Ask a) => told?.Contains(a) == true ? 60 : n < 3 ? 240 : 110;
        var lines = new List<string>();
        var newest = asks.AsEnumerable().Reverse().ToList();
        for (var n = 0; n < newest.Count; n++)
        {
            var line = Line(newest[n], Usual(n, newest[n]), n == 0 ? nearest : n < 3 ? 260 : 90);
            if (most - line.Length - 1 < 40) break;
            most -= line.Length + 1;
            lines.Add(line);
        }
        for (var n = 0; n < Math.Min(8, lines.Count) && most > 80; n++)
        {
            if (told?.Contains(newest[n]) == true) continue;
            int words = Usual(n, newest[n]), outcome = n == 0 ? nearest : n < 3 ? 260 : 90;

            void Grow(string more)
            {
                if (more.Length <= lines[n].Length || more.Length - lines[n].Length > most) return;
                most -= more.Length - lines[n].Length;
                lines[n] = more;
            }

            var wide = Math.Min(2000, words + most - 40);
            Grow(Line(newest[n], wide, outcome));
            if (n < 3 && most > 80) Grow(Line(newest[n], wide, Math.Min(800, outcome + most - 40)));
        }
        if (lines.Count < asks.Count) lines.Add($"({asks.Count - lines.Count} older ones left out)");
        lines.Reverse();
        return string.Join("\n", lines);
    }

    /// <summary>What came of a request, in a few words. A stop after the answer is told as well.</summary>
    internal static string Came(Ask a, int most) =>
        (a.Answers.Count > 0 ? $" -> \"{Words.Gist(a.Answers.Last(), most)}\"" : "")
        + (a.Stopped.Length > 0
            ? a.Answers.Count > 0 ? $" ({a.Stopped})" : $" -> {a.Stopped}"
            : a.Next != null && !a.Finished ? " -> the next one came while Claude was at it"
            : "");

    /// <summary>A pasted brief starts with its title; that says more than its first hundred characters.</summary>
    private static string Heading(string text) => Short(Title(text));

    /// <summary>
    /// Of the files that came with a request the names are enough in a list. Their places stand under
    /// "Files".
    /// </summary>
    private static string Short(string text) => Regex.Replace(text, "@\"[^\"\\n]*?([^\"\\\\/\\n]+)[\\\\/]?\"", "[$1]");

    private static string Title(string text) =>
        Regex.Match(text, @"^\s*(@""[^""]+""\s*)*#{1,3} +([^\n]{8,})") is { Success: true } m
            ? m.Groups[2].Value
            : text;

    /// <summary>
    /// What a conversation was about when another one took it over: how it began, and what the person wanted
    /// then.
    /// </summary>
    internal static string Wanted(Story s, DateTime then)
    {
        string Say(Ask a, int most) => $"\"{Words.Cut(Words.OneLine(Heading(a.Text)), most)}\"";
        var first = s.Asks.FirstOrDefault(a => !a.Button && !a.Aside && !a.Dropped && a.Text.Length > 0);
        if (first == null) return "";
        var wish = s.NowAt(then);
        var now = wish.Open.Where(a => a.Text.Length > 0).ToList();
        var more = now.Count > 0 && now[0] != first;
        var before = wish.Past.Concat(wish.Work).LastOrDefault(a => a.Text.Length > 0 && a != first);
        return $" It began with: {Say(first, more ? 420 : 900)}."
            + (more ? $" What the person wanted when this one took over: {Say(now[0], 900)}." : "")
            + (now.Count > 1 ? $" And then: {Say(now[now.Count - 1], 240)}." : "")
            + (before != null
                ? $" Before that they had asked: {Say(before, 420)}"
                    + (wish.ByPerson(before) ? ", and stopped it themself" : "")
                    + "."
                : "");
    }
}
