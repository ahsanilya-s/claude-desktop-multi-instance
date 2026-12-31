using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>An account, as the person's words name it.</summary>
internal sealed class Meant
{
    /// <summary>What to call it in an answer.</summary>
    public string Name = "";

    /// <summary>
    /// The other accounts it can be. None if it is the asking account itself, or if nobody is signed in
    /// there. Several if the words fit several.
    /// </summary>
    public HashSet<string> Keys = new();

    /// <summary>The Claude, label or address of the account that asks.</summary>
    public bool Own;

    /// <summary>"Everyone": all of them, and not one of several.</summary>
    public bool All;

    /// <summary>The word before it in a sentence: from, in, to.</summary>
    public string Before = "";

    /// <summary>"Of Claude 1", "Claude 1's": whose something is.</summary>
    public bool Of;

    /// <summary>
    /// A label that is also an everyday word, and nothing beside it says that the account is meant: "with my
    /// work".
    /// </summary>
    public bool Loose;
}

/// <summary>
/// What people call the accounts on this PC: "Claude 2", "the second Claude", a label, an e-mail address, "the other
/// account". A label can be an everyday word, so it is only a name where a name is expected.
/// </summary>
internal sealed class Names
{
    /// <summary>
    /// Words that people give a Claude as its name or have before the @ of their address, but also use
    /// without meaning it.
    /// </summary>
    private static readonly HashSet<string> Everyday = new(StringComparer.OrdinalIgnoreCase)
    {
        "work", "info", "mail", "admin", "support", "contact", "web", "me", "private", "personal", "home", "business",
        "office", "company", "school", "study", "main", "first", "second", "test", "dev", "client", "customer", "free",
        "pro", "max", "team", "design", "code", "coding", "project", "new", "old", "last", "here", "there", "scratch",
        "yesterday", "today"
    };

    // "The second account number" is a number, no account.
    private const string Named = "(?:claude|account|instance)(?:'?s)?(?: (?:account|instance|window|desktop|code))*",
        Kind = Named + "(?: (?:no\\.?|number|nr\\.?))?",
        The = "(?:(?:the|my|our|your|that) )?",
        Noun = "(?: (?:account|claude|instance|window|one|side))?";

    private const string Order = "first|second|third|fourth|fifth|sixth|1st|2nd|3rd|4th|5th|6th",
        Other = "other(?: (?:claude|account|instance|window|side|one|person)(?: "
            + "account)?)?|another (?:claude|account|instance|one)";

    /// <summary>"What I did with Claude 2 days ago" is not about Claude 2.</summary>
    private const string NoCount =
        @"(?![\d.,]*\d|\s*(?:%|(?:sec(?:ond)?s?|min(?:ute)?s?|hours?|days?|weeks?|months?|years?|times?|"
            + @"tasks?|files?|pages?|turns?|steps?|notes?|am|pm|o'clock)\b))";

    /// <summary>A label that is also an everyday word, without "account" or "Claude" beside it: "my work".</summary>
    public static bool Loose(string words) =>
        Find(words.Trim(), $"^{The}(?<name>\\S+)$") is { Success: true } m && Everyday.Contains(m.Groups["name"].Value);

    private sealed class Window
    {
        public int Number;
        public string Label = "";
        public Meant Is = new();
    }

    private readonly List<Window> windows = new();
    private readonly Lazy<List<(string Mail, string Key)>> mails;
    private readonly HashSet<string> others;
    private readonly string own;

    public Names(
        IEnumerable<InstanceState> states,
        List<Conversation> all,
        List<string> accounts,
        Func<string, string> mail,
        string own)
    {
        this.own = own;
        others = new HashSet<string>(accounts.Where(k => k != own));
        mails = new(() => accounts.Select(k => (mail(k), k)).Where(m => m.Item1.Length > 3).ToList());
        foreach (var s in states)
        {
            // The account in that window now; if that is the one that asks, the others that used the window before.
            var w = new Window
            {
                Number = s.Instance.Number,
                Label = s.Instance.Label,
                Is = new Meant { Name = s.Instance.Title }
            };
            var now = s.Account is { Id.Length: > 0, Org.Length: > 0 } a ? a.Key : "";
            w.Is.Own = own.Length > 0 && now == own;
            if (now.Length > 0 && !w.Is.Own)
            {
                w.Is.Keys.Add(now);
            }
            else
            {
                foreach (var c in all)
                    if (c.Instance == s.Instance && c.Owner != own) w.Is.Keys.Add(c.Owner);
            }
            windows.Add(w);
        }
    }

    /// <summary>The addresses, and the words that they and the labels are made of.</summary>
    public IEnumerable<string> Words => windows.Select(w => w.Label)
        .Concat(mails.Value.Select(m => m.Mail.Split('@')[0]))
        .SelectMany(n => Regex.Matches(n, @"\p{L}{4,}").Cast<Match>().Select(m => m.Value))
        .Concat(mails.Value.Select(m => m.Mail));

    private static bool Same(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static Match Find(string text, string form) =>
        Regex.Match(text, form, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private Meant Number(int n) => windows.FirstOrDefault(w => w.Number == n)?.Is ?? new Meant { Name = "Claude " + n };

    private static int Ordinal(string word) => char.IsDigit(word[0])
        ? word[0] - '0'
        : Array.IndexOf(new[] { "first", "second", "third", "fourth", "fifth", "sixth" }, word.ToLowerInvariant()) + 1;

    private Meant Rest(string name, bool all) => new() { Name = name, Keys = new HashSet<string>(others), All = all };

    private Meant Mail(string address)
    {
        var keys = mails.Value.Where(m => Same(m.Mail, address)).Select(m => m.Key).ToList();
        return new Meant
        {
            Name = address,
            Keys = new HashSet<string>(keys.Where(k => k != own)),
            Own = keys.Contains(own)
        };
    }

    /// <summary>Everything that has this as its label, or before the @ of its address.</summary>
    private Meant? Called(string name)
    {
        var fit = windows.Where(w => w.Label.Length > 0 && Same(w.Label, name))
            .Select(w => w.Is)
            .Concat(mails.Value.Where(m => Same(m.Mail.Split('@')[0], name)).Select(m => Mail(m.Mail)))
            .ToList();
        if (fit.Count == 0) return null;

        // The asking account is only meant if no other one fits.
        var some = fit.Where(m => m.Keys.Count > 0 && !m.Own).ToList();
        if (some.Count == 0) return fit[0];
        return new Meant { Name = some[0].Name, Keys = new HashSet<string>(some.SelectMany(m => m.Keys)) };
    }

    /// <summary>
    /// For words that are nothing but a name, or several of them: "Claude 2", "my work account", "Claude 2
    /// and 3". Null if anything else is in them.
    /// </summary>
    public List<Meant>? Whole(string words)
    {
        if (One(words) is { } one) return new List<Meant> { one }; // a label can have an "and" in it
        var parts = Regex.Split(
            words,
            @"\s*(?:,\s*and\s+|,\s*|\s+and\s+|\s*&\s*|\s*\+\s*)(?:with\s+|also\s+)*",
            RegexOptions.IgnoreCase);
        if (parts.Length < 2) return null;
        var list = new List<Meant>();
        foreach (var p in parts)
        {
            if ((One(p) ?? (Find(p, @"^\d{1,2}$").Success ? One("Claude " + p) : null)) is { } m)
                list.Add(m);
            else
                return null;
        }
        return list.Any(m => m.All) ? null : list; // "all, Claude 3" is no list
    }

    private Meant? One(string words)
    {
        var w = words.Trim(' ', '"', '.', ':', '!');
        if (w.Length == 0) return null;
        if (Find(w, @"^\S+@\S+$").Success) return Mail(w);
        if (Find(w, $@"^{The}{Kind}[\s-]*#?\s*(?<n>\d{{1,2}})(?!\d)(?<rest>.*)$") is { Success: true } m)
        {
            // "Claude 2 - Work" and "Claude 2 (work@example.com)" are what Twinstance itself calls it.
            var n = int.Parse(m.Groups["n"].Value);
            var is2 = Number(n);
            var tail = m.Groups["rest"].Value;
            var rest = Regex.Replace(tail, @"^'s?(?!\w)", "").Trim(' ', '-', '\u2013', '(', ')', ':', ',', '"');
            if (rest.Length == 0 || Find(rest, "^(?:account|claude|instance|window|side|one)$").Success)
                return is2;

            // "Claude 2's work" is work, even if the label is "Work"
            if (tail.StartsWith("'", StringComparison.Ordinal)) return null;
            var said = Regex.Split(rest, @"\s*[()]\s*").Where(p => p.Length > 0).ToList();
            var window = windows.FirstOrDefault(x => x.Number == n);
            return window != null
                && said.All(p =>
                    Same(p, window.Label)
                    || mails.Value.Any(x => Same(x.Mail, p) && (is2.Keys.Contains(x.Key) || (is2.Own && x.Key == own))))
                ? is2
                : null;
        }
        if (Find(w, $"^{The}(?<o>{Order}) (?:{Named}|one)$") is { Success: true } o)
            return Number(Ordinal(o.Groups["o"].Value));
        if (Find(w, $"^{The}(?:{Other})$").Success) return Rest("the other account", false);
        if (Find(
            w,
            "^(?:everyone|everybody|anyone|anybody|all|both|each|any|every)(?: else)?(?: "
                + "of (?:them|the|my))?(?: (?:my|the))?(?: other)?(?: "
                + $"(?:accounts?|claudes?|instances?|others|ones?))?$|^{The}(?:others|other (?:claude "
                + ")?(?:accounts|claudes|instances|ones|people))$").Success)
        {
            return Rest("every other account", true);
        }
        return Called(w)
            ?? (Find(w, $"^{The}(?<name>.+?){Noun}$") is { Success: true } c && c.Groups["name"].Length < w.Length
                ? Called(c.Groups["name"].Value)
                : null)
            ?? (Find(w, "^(?:claude|account|instance) (?<name>.+)$") is { Success: true } d
                ? Called(d.Groups["name"].Value)
                : null);
    }

    /// <summary>
    /// Whether a label or an address stands anywhere in the words. Labels that are everyday words do not
    /// count.
    /// </summary>
    public bool Mentioned(string words) => windows.Select(w => w.Label)
        .Concat(mails.Value.Select(m => m.Mail))
        .Any(n =>
            n.Length > 2 && !Everyday.Contains(n) && Find(words, $@"(?<![\w.@+-]){Regex.Escape(n)}(?![\w@-])").Success);

    /// <summary>Finds a name in free words, such as "the login page from Claude 1", and takes it out of them.</summary>
    public Meant? In(ref string words)
    {
        const string Before = @"(?:\b(?<before>from|of|by|with|in|into|to|on|onto|for|at|using)\s+)?",
            After = @"(?:'s?(?!\w))?(?:\s+(?:account|claude|instance|window|side)\b(?:'s?(?!\w))?)?";
        var forms = new List<(string Form, Func<Match, Meant> Is)>();
        string Word(string text) => $@"(?<![\w.@+-]){Regex.Escape(text)}(?![\w@-]|\.\w)";
        if (words.Trim().Length == 0) return null;
        if (words.IndexOf('@') > 0)
            foreach (var (mail, _) in mails.Value) forms.Add((Word(mail), _ => Mail(mail)));
        forms.Add((@"(?<name>[\w.+-]+@[\w-]+(?:\.[\w-]+)+)", m => Mail(m.Groups["name"].Value)));
        foreach (var w in windows.Where(w => w.Label.Length > 0))
        {
            forms.Add(
                ($@"\b(?:claude|account|instance)\s*{w.Number}\s*[-\u2013(]\s*{Regex.Escape(w.Label)}(?!\w)\)?", _ =>
                    w.Is));
        }
        forms.Add(
            ($@"(?<![\w-]){The}{Kind}[\s-]*#?\s*(?<n>\d{{1,2}}){NoCount}", m =>
                Number(int.Parse(m.Groups["n"].Value))));
        forms.Add(
            ($@"(?<![\w-]){The}(?<o>{Order}) {Named}\b(?! (?:no|number|nr)\b)", m =>
                Number(Ordinal(m.Groups["o"].Value))));
        forms.Add(
            (
                $@"(?<![\w-]){The}(?:{Other})\b(?! (?:chat|conversation|session|thread|convo|project|folder|"
                    + @"page|task|part|thing|half|day|way)s?\b)",
                _ => Rest("the other account", false)));
        foreach (var (form, find) in forms)
            if (Find(words, Before + form + After) is { Success: true } m) return Take(ref words, m, find(m));

        // A label or the name in an address counts only where a name is expected: "from work", "Sara's work",
        // "my client account".
        foreach (var name in windows.Select(w => w.Label)
                .Concat(mails.Value.Select(m => m.Mail.Split('@')[0]))
                .Where(n => n.Length > 1)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(n => n.Length))
        {
            var word = $@"(?<![\w.-]){Regex.Escape(name)}";

            // An everyday word such as "work" is taken for a name in fewer places than "Sara".
            var plain = Everyday.Contains(name);
            var before = plain ? "from|with" : "from|with|of|by|in";
            var after = @"and|to|again|now|please|so|because|then|but|for|unless|until|till|if|when|while|without|"
                + "except|or|only|too"
                + (plain ? "" : "|just|also|in|on|at|about|from|with|as|since|that|which|where|after|before|during");
            var owner = plain ? "" : @"|'s(?=\s)|\s+(?=did\b|was\b|had\b|has\b|left\b|started\b)";

            // "from work", "with Sara, please"
            var alone = $@"\b(?<before>{before})\s+{The}{word}(?![\w-])(?:'s?(?!\w))?"
                + $@"(?:\s+(?:account|claude|instance))?\s*(?=$|[,.;:!?]|\b(?:{after})\b)";
            if (Find(words, alone) is { Success: true } a) return Take(ref words, a, Called(name)!);

            // "my work account", "Sara's work", "the account Sara"
            var called = $@"(?:\b(?<before>from|of|by|with|in|to|on)\s+)?{The}{word}"
                + $@"(?:\s+(?:account|claude|instance)\b(?:'s?(?!\w))?|'s\s+(?:account|claude|instance)\b{owner})"
                + $@"|\b(?<before>from|of|by|with|in|to|on)?\s*\b(?:claude|account|instance)\s+{Regex.Escape(name)}(?![\w-])";
            if (Find(words, called) is { Success: true } b) return Take(ref words, b, Called(name)!);
        }
        return null;
    }

    private static Meant Take(ref string words, Match m, Meant found)
    {
        // the mark keeps what stood on both sides apart
        words = words.Substring(0, m.Index) + "\u0001" + words.Substring(m.Index + m.Length);
        return new Meant
        {
            Name = found.Name,
            Keys = found.Keys,
            Own = found.Own,
            All = found.All,
            Loose = Loose(
                Regex.Replace(
                    m.Value,
                    @"^\w+\s+(?=\S+\s)|^(?:from|with|of|by|in|to|on)\s+",
                    "",
                    RegexOptions.IgnoreCase)),
            Before = m.Groups["before"].Value.ToLowerInvariant(),
            Of = Find(m.Value, @"^(?:of|by)\s|'s?(?:\s|$)").Success
        };
    }
}
