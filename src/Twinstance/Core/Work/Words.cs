using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>Shortening and cleaning of text taken from conversations.</summary>
internal static class Words
{
    /// <summary>
    /// Characters per token in Claude's own answers: 2.75 on average over 354 of them (30 Dec 2026), from 2.5 to 3.0
    /// for most. Good enough to keep a text to a size; shown to people only as "about".
    /// </summary>
    public const double PerToken = 2.75;
    public static int Tokens(int characters) => (int)Math.Ceiling(characters / PerToken);

    public static string About(double tokens) =>
        tokens >= 999500 ? $"{tokens / 1000000:0.0} million"
        : tokens >= 10000 ? $"{Math.Round(tokens / 1000) * 1000:#,0}"
        : tokens >= 200 ? $"{Math.Round(tokens / 100) * 100:#,0}"
        : $"{tokens:0}";

    public static string OneLine(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    /// <summary>
    /// How far a key may reach past a cut and is still recognised. Longer ones are known by their beginning.
    /// </summary>
    private const int Beyond = 1000;

    /// <summary>
    /// Cuts at the end of a sentence, a line or a word, and shows that something is missing. Keys go before
    /// the cut: half a key would not be recognised any more.
    /// </summary>
    public static string Cut(string text, int most)
    {
        text = text.Trim();
        if (text.Length <= most) return text;
        if (most < 8) return "";
        var part = text.Length > most + Beyond;
        text = HideSecrets(part ? text.Substring(0, most + Beyond) : text);
        if (!part && text.Length <= most) return text;
        var room = text.Substring(0, Math.Min(text.Length, most - 2));
        var at = -1;
        foreach (Match m in Regex.Matches(room, @"[.!?:;](?=\s)|\n"))
            if (m.Index > most * 0.6) at = m.Index + (room[m.Index] == '\n' ? 0 : 1);
        if (at < 0) at = room.LastIndexOf(' ');
        if (at < most / 2) at = char.IsHighSurrogate(room[room.Length - 1]) ? room.Length - 1 : room.Length;
        return room.Substring(0, at).TrimEnd() + " …";
    }

    /// <summary>
    /// Keeps the beginning and the end: people often put the actual question last, and Claude its next step.
    /// </summary>
    public static string CutMiddle(string text, int most)
    {
        text = text.Trim();
        if (text.Length <= most) return text;
        if (most < 200) return Cut(text, most);
        text = HideSecrets(text);
        if (text.Length <= most) return text;
        var tail = text.Substring(text.Length - most / 3);
        var at = Regex.Match(tail, @"\n|(?<=[.!?])\s");
        tail =
            tail.Substring(at.Success && at.Index < tail.Length / 2 ? at.Index + 1 : Math.Max(0, tail.IndexOf(' ') + 1))
                .Trim();
        return Cut(text.Substring(0, text.Length - tail.Length), most - tail.Length - 1) + "\n" + tail;
    }

    /// <summary>
    /// Of many lines that differ only in their numbers, as in a pasted log, the first two and the last one say enough.
    /// What stays are the lines that are different, such as the error, and what the person wrote about it.
    /// </summary>
    public static string Squeeze(string text)
    {
        var lines = text.Split('\n');
        if (lines.Length < 24) return text;
        var left = 0;
        var b = new List<string>();
        var seen = new Dictionary<string, int>();
        var shapes = lines.Select(l => Regex.Replace(l.Length > 400 ? l.Substring(0, 400) : l, @"\w*\d\w*", "0").Trim())
            .ToList();
        var many = shapes.Where(s => s.IndexOf('0') >= 0 && s.Count(c => c is ' ' or ',' or ';' or '\t' or '|') > 1)
            .GroupBy(s => s)
            .Where(g => g.Count() >= 12)
            .ToDictionary(g => g.Key, g => g.Count());
        if (many.Count == 0) return text;

        void Told()
        {
            if (left > 0) b.Add($"(… {left} more like {(left == 1 ? "this" : "these")})");
            left = 0;
        }

        for (var n = 0; n < lines.Length; n++)
        {
            if (many.TryGetValue(shapes[n], out var all))
            {
                seen[shapes[n]] = seen.TryGetValue(shapes[n], out var k) ? ++k : k = 1;
                if (k > 2 && k < all)
                {
                    left++;
                    continue;
                }
            }
            Told();
            b.Add(lines[n]);
        }
        Told();
        return string.Join("\n", b);
    }

    /// <summary>The same on one line. Rules and exceptions often stand at the end of a request.</summary>
    public static string Ends(string text, int most)
    {
        text = OneLine(text);
        if (text.Length <= most || most < 160) return Cut(text, most);
        text = HideSecrets(text);
        if (text.Length <= most) return text;
        var tail = text.Substring(text.Length - most * 2 / 5);
        var at = Regex.Match(tail, @"(?<=[.!?;:])\s");
        tail =
            tail.Substring(at.Success && at.Index < tail.Length / 2 ? at.Index + 1 : Math.Max(0, tail.IndexOf(' ') + 1))
                .Trim();
        return Cut(text.Substring(0, text.Length - tail.Length), most - tail.Length - 1) + " " + tail;
    }

    /// <summary>The first line of a text, on one line.</summary>
    public static string First(string text, int most) => Cut(OneLine(text.Trim().Split('\n')[0]), most);

    /// <summary>
    /// The last line of a command's output, if it reads like a result: "12 passed", "Build succeeded",
    /// "error: ...".
    /// </summary>
    public static string Verdict(string text)
    {
        var line = OneLine(text.Split('\n').LastOrDefault(l => Regex.IsMatch(l, @"[\p{L}\p{N}]{2}")) ?? "");
        return line.Length < 400
            && !Regex.IsMatch(line, @"[{};]\s*$|=>")
            && Regex.IsMatch(
                line,
                @"(?i)\b(\d+ (passed|failed|tests?|errors?|warnings?|files?)|pass(ed)?|fail(ed|ure|s)?|"
                    + @"errors?|warnings?|ok|success(ful(ly)?)?|succeeded|complete[d]?|installed|published|created|"
                    + @"merged|pushed|deployed|finished|not found|denied)\b")
            ? line
            : "";
    }

    /// <summary>
    /// What an answer says first, without its markup: Claude's answers usually begin with the outcome.
    /// </summary>
    public static string Outcome(string answer, int most)
    {
        foreach (var line in answer.Split('\n'))
        {
            var plain = Plain(line);
            if (plain.Length > 14
                && !line.TrimStart().StartsWith("```", StringComparison.Ordinal)
                && !line.TrimStart().StartsWith("|", StringComparison.Ordinal))
            {
                return Cut(plain, most);
            }
        }
        return Cut(Plain(answer), most);
    }

    /// <summary>
    /// What an answer says, on one line: with room its end too, because what is left to do often stands
    /// there.
    /// </summary>
    public static string Gist(string answer, int most) => most < 300
        ? Outcome(answer, most)
        : Ends(
            string.Join(
                " ",
                answer.Split('\n')
                    .Where(l => !l.TrimStart().StartsWith("```", StringComparison.Ordinal))
                    .Select(Plain)),
            most);

    public static string Plain(string markdown)
    {
        var s = Regex.Replace(markdown, @"!?\[([^\[\]]*)\]\([^()]*\)", "$1");
        s = Regex.Replace(s, @"^\s*(#{1,6}\s+|[-*+]\s+|\d+[.)]\s+|>\s*)", "");
        return OneLine(Regex.Replace(s, @"\*\*|__|`", ""));
    }

    /// <summary>In quotes, or a word with a digit or a sign in it: "password: required" is no password.</summary>
    private const string Value =
        @"(""[^""\r\n]{3,}""|'[^'\r\n]{3,}'|(?=(?>[^\s""',;)\]}\d!@#$%^&*]{0,200})[\d!@#$%^&*])[^\s""',;)\]}]{4,})";

    // Every search here has a limit, so that no odd text can hold it up. They run before each cut, so they
    // start from something rare: a sign or a capital letter.
    private static readonly (Regex Find, string Put)[] Secret = new (string, string)[]
    {
        (@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|$)", "[private key left out]"),
        (
            @"\b(?:sk-[A-Za-z0-9_-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|"
                + @"glpat-[A-Za-z0-9_-]{16,}|xox[abeprs]-[A-Za-z0-9-]{10,}|A(?:KIA|SIA)[0-9A-Z]{16}|"
                + @"AIza[0-9A-Za-z_-]{30,}|npm_[A-Za-z0-9]{30,}|hf_[A-Za-z0-9]{20,}|SG\.[\w-]{16,}\.[\w-]{16,}|"
                + @"ya29\.[\w-]{20,}|[rs]k_(?:live|test)_[A-Za-z0-9]{16,})",
            "[key left out]"),
        (@"(?<![A-Za-z0-9_-])eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}(?:\.[A-Za-z0-9_-]*)?", "[token left out]"),
        (@"(?i)\b(Bearer|Basic)\s+(?=\S*\d)[A-Za-z0-9+/_.=-]{16,}", "$1 [left out]"),
        (
            @"(?i)\b(AccountKey|SharedAccessKey|SharedAccessSignature|sig|code|access_token|refresh_token|"
                + @"id_token)=[A-Za-z0-9%+/=._~-]{12,}",
            "$1=[left out]"),
        (@"(?<=[a-z0-9])(://[^\s:/@]{1,200}:)[^\s@/]{3,}(?=@)", "$1[left out]"),
        (
            @"(?i)(?<![a-z0-9])((?:pass(?:word|wd|phrase|code)?|pwd|pin|secret|api[_-]?key|access[_-]?key|"
                + @"private[_-]?key|(?:auth|access|refresh|bot|api)[_-]?token)(?>(?:[_-][a-z0-9]{1,40}){0,6}))"
                + @"(""?\s*(?:[:=]|\bis\b)\s*)"
                + Value,
            "$1$2[left out]"),
        (
            @"(Password|Passwd|Passphrase|Secret|ApiKey|AccessKey|PrivateKey|"
                + @"(?:Auth|Access|Refresh|Bot|Api)Token)(?<=(?<![A-Za-z0-9])[a-z][A-Za-z0-9]{1,60})(""?\s*[:=]\s*)"
                + Value,
            "$1$2[left out]"), // dbPassword
    }
        .Select(p => (new Regex(p.Item1, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)), p.Item2))
        .ToArray();

    /// <summary>Takes out what looks like a key or a password. It catches the common forms, not every one.</summary>
    public static string HideSecrets(string text)
    {
        try
        {
            foreach (var (find, put) in Secret) text = find.Replace(text, put);
            return text;
        }
        catch (RegexMatchTimeoutException)
        {
            return "[this text could not be checked for keys, so it was left out]";
        }
    }
}
