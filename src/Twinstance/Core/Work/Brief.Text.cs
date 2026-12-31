using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Files, Claude's own summary, and how a text is quoted.
internal static partial class Brief
{
    /// <summary>Whether a file is named in a text, with this path and no longer one.</summary>
    private static bool Stands(string text, string file)
    {
        text = text.Replace('/', '\\');
        file = file.Replace('/', '\\');
        static bool Part(char c) => char.IsLetterOrDigit(c) || c is '\\' or '_' or '-';
        for (var at = text.IndexOf(file, StringComparison.OrdinalIgnoreCase);
            at >= 0 && file.Length > 0;
            at = text.IndexOf(file, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            if ((at == 0 || !(Part(text[at - 1]) || text[at - 1] == '.'))
                && (at + file.Length >= text.Length || !Part(text[at + file.Length])))
            {
                return true;
            }
        }
        return false;
    }

    /// <param name="named">Whether a file stands in full in what is told above. The person need not give any
    /// of them again, so none may be missing.</param>
    private static string FileList(BriefInput i, List<Ask> last, Func<string, bool> named, int most)
    {
        var s = i.Story;
        var lines = new List<string>();
        var same = StringComparer.OrdinalIgnoreCase;
        var with = last.SelectMany(a => a.Files).Distinct(same).ToList();
        var others = s.Asks
            .AsEnumerable()
            .Reverse()
            .Where(a => !a.Dropped && !last.Contains(a))
            .SelectMany(a => a.Files)
            .Distinct(same)
            .Except(with, same)
            .Where(f => !named(f))
            .ToList();
        with.RemoveAll(f => named(f));
        if (with.Count > 0)
        {
            lines.Add(
                "Given by the person with "
                    + (last[last.Count - 1].Finished ? "the last request" : "the unfinished request")
                    + ": "
                    + Join(with.Select(f => Short(f, i)), most / 2, ", "));
        }
        if (others.Count > 0)
        {
            lines.Add(
                "Given by the person with other requests, newest first: "
                    + Join(others.Select(f => Short(f, i)), most / 3, ", "));
        }
        if (s.Pulls.Count > 0)
            lines.Add("Pull requests: " + Join(s.Pulls.AsEnumerable().Reverse(), 300, ", "));

        // The files of the last request have a line of their own: that is where the work goes on.
        var now = new HashSet<string>(last.SelectMany(a => a.Edits), StringComparer.OrdinalIgnoreCase);
        var sorted = s.Files.OrderByDescending(f => f.Value.LastUtc).Select(f => f.Key).ToList();
        var room = most - lines.Sum(l => l.Length + 1);

        List<string> Which(bool wanted) => sorted.Where(f => now.Contains(f) == wanted)
            .Select(f => Short(f, i))
            .ToList();

        var here = Which(true);
        var before = Which(false);
        if (here.Count > 0)
        {
            lines.Add(
                "Changed for "
                    + (last[last.Count - 1].Finished ? "the last request" : "the unfinished request")
                    + $" ({here.Count}, newest first): "
                    + Folded(here, (before.Count > 0 ? room * 2 / 3 : room) - 60));
            room -= lines.Last().Length + 1;
        }
        if (before.Count > 0)
        {
            lines.Add(
                $"Changed{(here.Count > 0 ? " before that" : "")} ({before.Count}, newest first): "
                    + Folded(before, room - 45));
        }
        return string.Join("\n", lines);
    }

    /// <summary>As many files as fit. A folder is named once for all its files: src\{a.ts, b.ts}.</summary>
    internal static string Folded(List<string> files, int most)
    {
        static int Name(string f) => Math.Max(f.LastIndexOf('\\'), f.LastIndexOf('/')) + 1;
        for (var n = Math.Min(files.Count, 150); ; n = Math.Min(n - 1, n * 9 / 10))
        {
            var folders = files.Take(n)
                .GroupBy(f => f.Substring(0, Name(f)), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Key.Length == 0 || g.Count() == 1
                    ? string.Join(", ", g)
                    : $"{g.Key}{{{string.Join(", ", g.Select(f => f.Substring(Name(f))))}}}");
            var text = string.Join(", ", folders) + (n < files.Count ? $" and {files.Count - n} more" : "");
            if (text.Length <= most || n <= 1) return text;
        }
    }

    /// <summary>
    /// Claude's own summary without its lists of requests: the brief has those, and `requests` gives them in
    /// full.
    /// </summary>
    internal static string ForReading(string summary)
    {
        var parts = Sections(summary);
        if (parts.Count < 4) return summary;
        return string.Join(
            "\n\n",
            parts.Where(p => !Regex.IsMatch(p.Title, "all user messages|primary request", RegexOptions.IgnoreCase))
                .Select(p => $"## {p.Title}\n{p.Text}"));
    }

    /// <summary>The parts of Claude's own summary that say what is open, and what was learned the hard way.</summary>
    internal static string FromSummary(string summary, int most)
    {
        var parts = Sections(summary);
        var picked = new StringBuilder();
        foreach (var (find, share) in new[]
        {
            (@"pending|remaining|open|to.?do", 0.4),
            (@"next step|current work|current state", 0.35),
            (@"error|fix|problem|lesson|learned", 0.4),
            (@"concept|constraint|rule|decision", 0.5)
        })
        {
            foreach (var (title, text) in parts.Where(p => Regex.IsMatch(p.Title, find, RegexOptions.IgnoreCase))
                    .Take(1))
            {
                var room = Math.Min((int)(most * share), most - picked.Length - title.Length - 8);
                if (room < 120 || text.Length == 0) continue;
                picked.Append($"**{title}**: ")
                    .Append(Words.Cut(Regex.Replace(text, @"\n\s*\n+", "\n"), room))
                    .Append('\n');
            }
        }
        return picked.Length > 0 || parts.Count > 0 ? picked.ToString() : Words.Cut(summary, Math.Min(most, 900));
    }

    internal static List<(string Title, string Text)> Sections(string summary)
    {
        var heads =
            Regex.Matches(
                summary,
                @"(?m)^(?:#{1,4}[ \t]*)?\**\d{1,2}[.)][ \t]+\**([^\n:*]{3,90})\**:?\**[ \t]*(?=$|\S)")
                .Cast<Match>()
                .Where(m =>
                    m.Value.StartsWith("#", StringComparison.Ordinal)
                    || Regex.IsMatch(
                        summary.Substring(m.Index + m.Length, Math.Min(2, summary.Length - m.Index - m.Length)),
                        @"^(\n|$)"))
                .ToList();
        return heads.Select((m, n) => (
            m.Groups[1].Value.Trim(),
            summary.Substring(
                m.Index + m.Length,
                (n + 1 < heads.Count ? heads[n + 1].Index : summary.Length) - m.Index - m.Length)
                .Trim()))
            .ToList();
    }

    /// <summary>A step on one line. What a command printed can come from anywhere, so it is in quotes.</summary>
    internal static string Line(Step s, int text, int output) =>
        Words.Cut(Words.OneLine(s.Text), text)
        + (s.Times > 1 ? $" ({s.Times} times)" : "")
        + (s.Failed ? " - FAILED" : "")
        + (s.State.Length > 0
            ? ": " + s.State
            : s.Output.Length > 0 ? $": \"{Words.Cut(Words.OneLine(s.Output), output)}\""
            : "");

    internal static string Line(Job j) =>
        $"- Task {j.Number}: {Words.Cut(Words.OneLine(j.Text), 160)} ("
        + (j.Done
            ? "done" + (j.Result.Length > 0 ? ": " + Words.Cut(Words.OneLine(j.Result), 120) : "")
            : j.Taken ? "taken"
            : "free")
        + ")";

    /// <summary>
    /// Words of the conversation, marked as such on every line. Keys are taken out before the cut: half a key
    /// is not recognised.
    /// </summary>
    internal static string Quote(string text, int most)
    {
        text = Regex.Replace(Clean(text).Trim(), @"\n\s*\n+", "\n");
        if (text.Length > 1200) text = Words.Squeeze(text);
        for (var room = most - 2; ;)
        {
            var cut = Words.CutMiddle(text, room);
            var over = cut.Length + 2 + 2 * cut.Count(c => c == '\n') - most;
            if (over <= 0 || room < 60) return "> " + cut.Replace("\n", "\n> ");
            room -= over;
        }
    }

    /// <summary>The same for a whole text.</summary>
    internal static string Quote(string text) =>
        "> " + Regex.Replace(Clean(text).Trim(), @"\n\s*\n+", "\n\n").Replace("\n", "\n> ");

    internal static string Short(string file, BriefInput i)
    {
        var root = DataFolders.Normal(i.Item.Root) + "\\";
        return root.Length > 1 && file.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? file.Substring(root.Length)
            : file;
    }

    /// <summary>As many items as fit, and how many did not.</summary>
    internal static string Join(IEnumerable<string> items, int most, string between)
    {
        var all = items.Where(i => i.Length > 0).ToList();
        var b = new StringBuilder();
        var n = 0;
        foreach (var item in all)
        {
            if (b.Length + item.Length + between.Length + (n == all.Count - 1 ? 0 : 14) > most && n > 0)
                break;
            if (n++ > 0) b.Append(between);
            b.Append(item.Length > most ? Words.Cut(item, most) : item);
        }
        if (n < all.Count) b.Append(between).Append($"and {all.Count - n} more");
        return b.ToString();
    }

    /// <summary>
    /// Marks that the system, the app or a tool puts around its own words, and any mark with a sign in it
    /// that can not be seen.
    /// </summary>
    private static readonly Regex Marks = new(
        @"<(?=[\s/?!]*(?:system|function|antml|invoke\b|parameter\b|result\b|tool[_-]|task-notification|"
            + @"scheduled-task|command-|local-command|persisted-output|new-diagnostics|ide_|bash-|user-prompt|hook_|"
            + @"untrusted-|total_tokens|budget:|cross-session|agent-message|teammate-message|side-sessions|"
            + @"ci-monitor|request\b|\|)|[\w\s/:.-]{0,40}[\u00AD\u034F\u061C\u180E\u200C-\u200F])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Signs that show nothing and only hide what a text says: empty ones, ones that turn the direction, and
    /// letters of the tag alphabet.
    /// </summary>
    private static readonly Regex Unseen = new(
        @"[\u200B\u202A-\u202E\u2060-\u2064\u2066-\u2069\uFEFF]|\uDB40[\uDC00-\uDC7F]",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// The last step for every text that leaves: no keys, and nothing that passes for a message of the
    /// system. Such marks are written out, not taken out: what is left around them could join to a new one.
    /// </summary>
    internal static string Clean(string text) => Words.HideSecrets(Marks.Replace(Unseen.Replace(text, ""), "&lt;"));
}
