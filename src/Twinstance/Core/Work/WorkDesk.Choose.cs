using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Which conversation the person's words mean.
internal sealed partial class WorkDesk
{
    /// <summary>Words that say nothing about a title.</summary>
    private static readonly HashSet<string> Small = new(
        ("a an the this that these those it its is are was were be been being am do does did done doing has "
            + "have had having will would can could should shall may might must i me my mine we us our ours you "
            + "your yours he him his she her hers they them their who whom whose what which when where why how "
            + "here there then now again also too just only still yet already and or but not no nor so as at by "
            + "for from in into of off on onto over out to up down with within about after before between through "
            + "than both all any each every some other others another same such own one ones two three once twice "
            + "first second third last latest newest recent recently previous next new old end begin beginning "
            + "began start started starting stop stopped stopping left leave let go goes going gone went come came "
            + "get got give gave take took taken make made put keep kept want wants wanted need needs needed like "
            + "please thanks thank try tried trying use used using see seen show shown look looked looking tell "
            + "told ask asked say said says saying know known think find found finding work works worked working "
            + "piece pieces bit part parts task tasks project projects folder conversation conversations chat "
            + "chats session sessions thread account accounts claude instance side person stuff thing things "
            + "something anything everything nothing rest remaining unfinished whole full half complete finish "
            + "finished finishing continue continued continues continuing resume resumed proceed carry pick picked "
            + "picking switch move today yesterday tomorrow tonight morning afternoon evening night week weeks "
            + "month months day days hour hours minute minutes ago earlier later long short share shared sharing "
            + "access permission exactly right really maybe hit reached yes ok okay turn turns step steps request "
            + "requests exact words title called named").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The words up to where another thought begins: "the login page, but keep the old colours". In quotes
    /// they stay as they are.
    /// </summary>
    private static string Clause(string words) => Regex.IsMatch(words, "[\"\u201C\u201D]")
        ? Regex.Replace(words, "[\"\u201C\u201D]", " ")
        : Regex.Split(
            words,
            @"[,;.!?](?=\s|$)|\s[-\u2013\u2014]\s|\b(?:(?<!\blast )but|but(?! one\b)|and|then|so|because|"
                + @"without|until|while|(?<!\bone )before|before(?=\s+\w)|after|when|if|as)\b",
            RegexOptions.IgnoreCase)[0];

    private static List<string> Tokens(string text) =>
        Regex.Matches(text, @"[\p{L}\p{M}\p{N}]+(?:\.[\p{L}\p{N}]+)*[+#]*").Cast<Match>().Select(m => m.Value).ToList();

    private static List<string> Telling(string words) => Tokens(words)
        .Where(w => (w.Length > 1 || w[0] > '\u2E80') && !Small.Contains(w))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Words that many titles have. "The checkout page" is about the checkout.</summary>
    private static readonly HashSet<string> Vague = new(
        ("app application bug bugs button buttons change changes code component data error errors feature "
            + "features file files fix fixes form forms function issue issues list menu module page pages problem "
            + "problems program screen screens section site system table test tests tool update updates version "
            + "view web website").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>The words that a title fits well enough to be meant, without anything else that says so.</summary>
    private const double Close = 0.74;

    /// <summary>
    /// How many of the words are in the title: whole ones, or their beginning, so that "refund" finds
    /// "refunds".
    /// </summary>
    private static double Fit(List<string> words, Conversation c)
    {
        static double Weight(string w) => Vague.Contains(w) ? 1 / 3.0 : 1;
        return words.Count == 0 ? 0 : Within(words, c).Sum(Weight) / words.Sum(Weight);
    }

    /// <summary>
    /// "The lgoin page": the same words as they stand in a title, if one of them is a letter away from one
    /// there.
    /// </summary>
    private static List<string>? Spelled(List<string> words, IEnumerable<Conversation> of)
    {
        var known = of.SelectMany(c => Tokens(c.Title))
            .Where(w => w.Length > 3)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var mended =
            words.Select(w =>
                w.Length > 3
                    && !Small.Contains(w)
                    && !known.Contains(w, StringComparer.OrdinalIgnoreCase)
                    && Slips.Closest(w.ToLowerInvariant(), known) is { Length: > 0 } near
                    ? near
                    : w)
                .ToList();
        return mended.SequenceEqual(words) ? null : mended;
    }

    private static IEnumerable<string> Within(List<string> words, Conversation c)
    {
        var title = Tokens(c.Title);
        static bool Begins(string a, string b) => b.Length >= 4 && a.StartsWith(b, StringComparison.OrdinalIgnoreCase);

        // some languages write no spaces
        return words.Where(w =>
            title.Any(t =>
                string.Equals(t, w, StringComparison.OrdinalIgnoreCase)
                || Begins(t, w)
                || (Begins(w, t) && w.Length - t.Length < 4))
            || (w[0] > '\u2E80' && c.Title.Contains(w)));
    }

    /// <summary>
    /// The conversation whose code or ID is in the words, and the code as it stands there. A longer beginning
    /// of the ID is as good.
    /// </summary>
    private static (Conversation Item, string Code)? Coded(string words, IEnumerable<Conversation> of)
    {
        foreach (Match m in Regex.Matches(words, @"(?<![\w-])[0-9A-Za-z][\w-]{4,}(?![\w-])"))
        {
            if (Conversation.Bare(m.Value) is { Length: >= 5 } said
                && (of.FirstOrDefault(c => string.Equals(c.Code, said, StringComparison.OrdinalIgnoreCase))
                    ?? of.FirstOrDefault(c =>
                        said.Length > c.Code.Length
                        && Conversation.Bare(c.Id).StartsWith(said, StringComparison.OrdinalIgnoreCase))) is { } c)
            {
                return (c, m.Value);
            }
        }
        return null;
    }

    /// <summary>What was chosen, and what has to be said about it. Without a conversation the note says why.</summary>
    private sealed class Picked
    {
        public Conversation? Item;
        public string Note = "";

        /// <summary>By its code, or by nearly all words of its title.</summary>
        public bool Named;

        /// <summary>There were words that fit no title.</summary>
        public bool Missed;

        /// <summary>No word was left over.</summary>
        public bool Sure;
    }

    /// <summary>
    /// The conversation that free words mean: by its code, an account, or words of its title. Else the newest
    /// one.
    /// </summary>
    /// <param name="others">Only work of other accounts can be meant.</param>
    private Picked Pick(Asker me, List<Conversation> all, Names names, string words, bool others)
    {
        var clause = Clause(words);
        var of = names.In(ref clause);
        var whose = "";
        var title = Telling(clause);
        Picked No(string why, bool sure = false) => new() { Note = why, Sure = sure || title.Count == 0 };
        var pool = all.Where(c => c != me.Item && c.Id != me.In).ToList();
        if (Coded(words, pool) is var (coded, code))
        {
            var left = Regex.Replace(words, $@"(?<![\w-]){Regex.Escape(code)}(?![\w-])", " ");
            names.In(ref left);
            var all1 = Telling(left) is var more && (more.Count == 0 || Fit(more, coded) == 1);
            return new Picked { Item = coded, Named = all1, Sure = all1 };
        }
        if (Regex.IsMatch(words.Trim(), @"^(?=\D*\d)[0-9a-f]{5,12}$", RegexOptions.IgnoreCase))
        {
            return No(
                $"No conversation with the code {words.Trim()} was found on this PC. `list` shows what there is.",
                true);
        }
        bool Here1(Conversation c) => List.Projects.Same(c.Root, me.Project);
        bool Says(string form) => Regex.IsMatch(clause, form, RegexOptions.IgnoreCase);
        if (of != null)
        {
            // "Go on in Claude 2" says where, and not whose work. So does "this with Claude 2", but not "with
            // Claude 2's work". A title says it too, if only this side has it.
            var titled =
                title.Count == 0 ? null
                : all.Where(c => c.Owner == me.Key && Here1(c))
                    .OrderByDescending(c => Fit(title, c))
                    .ThenByDescending(c => c.LastUtc)
                    .FirstOrDefault() is { } t
                    && Fit(title, t) is >= Close and var well
                    && !all.Any(c => of.Keys.Contains(c.Owner) && Fit(title, c) >= well)
                    ? t
                : null;
            if (!of.Own
                && !of.Of
                && (titled != null || (title.Count == 0 && !Says(@"\b(what|work|did|was|were|started|left)\b"))))
            {
                var given = titled ?? me.Item;
                var mine = titled != null || (given != null && Works(given));
                var type = $"in the same folder, {{0}}: /twinstance continue{(mine ? " " + given!.Code : "")}";
                var with = of.Before is "with" or "using" or "at" && !of.Loose;
                var this1 = titled != null || Says(@"\b(?:this|it|that|here|chat|conversation|session|thread|convo)\b");
                if (of.Before is "in" or "into" or "to" or "on" or "onto" || (with && this1 && mine))
                {
                    return No(
                        "A conversation goes on in another account only when the person opens a new one "
                            + $"there. In {of.Name}, {string.Format(type, "they type")}. Tell them that; "
                            + "nothing was done yet.",
                        titled != null);
                }
                if (with && (this1 || mine))
                {
                    return No(
                        $"\"With {of.Name}\" can mean two things, so nothing was done yet. "
                            + $"To go on here with work of {of.Name}: `continue from {of.Name}`. "
                            + "To go on there with work of this side, the person opens a new conversation in "
                            + $"{of.Name}, {string.Format(type, "and types")}. "
                            + "If this conversation does not show which one they want, ask them.",
                        titled != null);
                }
            }
            if (of.Keys.Count == 0 && (!of.Own || others))
            {
                return No(
                    of.Own
                        ? $"{of.Name} is the account of this conversation itself, so say whose work is meant."
                        : $"No account is known on this PC for {of.Name}. `list` shows what there is.");
            }
            pool = pool.Where(c => of.Keys.Count > 0 ? of.Keys.Contains(c.Owner) : c.Owner == me.Key).ToList();
            whose = of.Own && of.Keys.Count == 0 ? "of this account " : $"of {of.Name} ";
        }
        else if (Says(@"\bthis (?:account|claude|instance|side)\b|\bmy own\b"))
        {
            pool = pool.Where(c => c.Owner == me.Key).ToList();
        }
        // "Give me the login page" asks for work of others, unless only this account has one.
        else if (others
            && pool.Where(c => c.Owner != me.Key).ToList() is var theirs
            && (title.Count == 0
                || theirs.Any(c => Fit(title, c) >= 0.5)
                || !pool.Any(c => Here1(c) && Fit(title, c) >= Close)))
        {
            pool = theirs;
        }
        var here = Order(me, all, pool.Where(Here1));
        var said = Words.First(clause.Replace('\u0001', ' '), 60);

        // A title from another folder counts only if the words fit it well.
        if (here.OrderByDescending(c => Fit(title, c)).FirstOrDefault() is { } best
            && Fit(title, best) is >= 0.5 and var fit)
        {
            return new Picked
            {
                Item = best,
                Named = fit >= Close,
                Sure = fit == 1,
                Note = fit < 1 ? $"This is the closest title to \"{said}\"; `list` shows the others." : ""
            };
        }
        if (title.Count > 1
            && pool.OrderByDescending(c => Fit(title, c)).FirstOrDefault() is { } far
            && Fit(title, far) >= Close)
        {
            return new Picked { Item = far, Named = true, Sure = Fit(title, far) == 1 };
        }
        if (title.Count > 0 && of is null or { Own: true } && me.Item != null && Fit(title, me.Item) >= Close)
        {
            return No(
                $"\"{me.Item.Title}\" is this conversation itself, so there is nothing to fetch: go on here.",
                Fit(title, me.Item) == 1);
        }

        // "The chekout": one letter away from a word in a title.
        if (Spelled(title, here) is { } mended
            && here.OrderByDescending(c => Fit(mended, c)).FirstOrDefault() is { } alike
            && Fit(mended, alike) >= 0.5)
        {
            return new Picked
            {
                Item = alike,
                Note = $"This is the closest title to \"{said}\"; `list` shows the others."
            };
        }
        if ((here.FirstOrDefault(Works) ?? here.FirstOrDefault()) is { } newest)
        {
            // No title has these words. A day, or how it ended, can still say which one is meant.
            title =
                title.Where(w => !Regex.IsMatch(
                    w,
                    "^(?:(?:mon|tues|wednes|thurs|fri|satur|sun)day|older|oldest|limits?|ran|cut|interrupted)$",
                    RegexOptions.IgnoreCase))
                    .ToList();

            // "The one that hit the limit": the newest whose work is not finished.
            const string Stuck = @"\bunfinished\b|\b(?:that|which) (?:is|was|are|were)(?:n'?t| not| never)(?: yet)?"
                + @" (?:finished|done|ready|complete)\b|\b(?:that|which) (?:was |were |got |has been |had been )?"
                + @"(?:stopped|cut|interrupted)\b|\b(?:that|which) (?:has |had )?(?:hit|reached|ran into)"
                + @" (?:the|its|my|a) (?:\w+ )?limit\b|\b(?:stopped|interrupted|cut off|cut short)"
                + @" (?:one|chat|conversation|session|work)\b";
            if (here.Count > 1 && title.Count == 0 && Says(Stuck))
            {
                return here.Take(12)
                    .FirstOrDefault(c =>
                        List.Read(c)?.Now is { Last: { } end } now && (!end.Finished || now.Cut.Count > 0)) is { } stuck
                    ? new Picked { Item = stuck, Named = true, Sure = true }
                    : new Picked
                    {
                        Item = newest,
                        Missed = true,
                        Note = $"No conversation {whose}here was seen to end unfinished; this is the newest."
                    };
            }

            // "The one from yesterday": the newest that ended then.
            static string Day(Conversation c)
            {
                var d = c.LastUtc.ToLocalTime().Date;
                return d == DateTime.Today
                    ? "today"
                    : d == DateTime.Today.AddDays(-1) ? "yesterday"
                    : d > DateTime.Today.AddDays(-7)
                        ? d.ToString("dddd", System.Globalization.CultureInfo.InvariantCulture).ToLowerInvariant()
                    : "";
            }

            var one = title.Count > 0 || here.Count < 2
                ? ""
                : Regex.Match(
                    clause,
                    @"^\W*(?:number |no\.? ?|#)?\d{1,3}\W*$|\b(?:first|second|third|fourth|fifth|last but one|"
                        + @"one before|old|older|oldest|earlier|unfinished|"
                        + @"(?:this|last|past) (?:morning|afternoon|evening|night|week|month)|"
                        + @"(?:to|yester|mon|tues|wednes|thurs|fri|satur|sun)day)\b",
                    RegexOptions.IgnoreCase).Value
                    .Trim()
                    .ToLowerInvariant();
            if (one.Length > 0 && here.FirstOrDefault(c => Day(c) == one && Works(c)) is { } then)
            {
                return new Picked
                {
                    Item = then,
                    Sure = true,
                    Note = then == newest
                        ? ""
                        : ($"This is the newest {whose}here that ended "
                            + (one is "today" or "yesterday" ? "" : "on ")
                            + $"{char.ToUpperInvariant(one[0]) + one.Substring(1)}; `list` shows the others.")
                            .Replace("Yesterday", "yesterday")
                            .Replace("Today", "today")
                };
            }
            return new Picked
            {
                Item = newest,
                Missed = title.Count > 0 || one.Length > 0,
                Sure = title.Count == 0 && one.Length == 0,
                Note =
                    title.Count > 0 ? $"No conversation {whose}here is called \"{said}\"; this is the newest."
                    : one.Length > 0
                        ? $"Which conversation \"{one}\" means is not plain; this is the newest {whose}here. "
                            + "`list` shows the others."
                    : ""
            };
        }
        return No(
            whose.Length > 0
                ? $"No conversation {whose}was found for this project ({me.Folder}). `list` shows what there is."
                : $"No other conversation was found on this PC for {me.Folder}. "
                    + "Conversations in Claude's Chat tab are not stored here, only those of the Code tab and "
                    + "Cowork.");
    }

    /// <summary>
    /// The one that "continue" means comes first: the latest work of another account. Own work counts as a day older,
    /// unless it took over work of others itself. Work that was taken over already comes after that.
    /// </summary>
    private List<Conversation> Order(Asker me, List<Conversation> all, IEnumerable<Conversation> some)
    {
        var took = new HashSet<string>(
            Sharing.Readings.Where(x => x.What == "brief" && x.ReaderIn != x.Conversation).Select(x => x.ReaderIn));

        // Work of this same account that is going on right now runs next to this conversation; it is not what stopped.
        bool Beside(Conversation c) => c.Owner == me.Key && List.Active(c);
        return some.OrderBy(c => c.Archived || Beside(c))
            .ThenBy(c => Later(me, all, c).Any())
            .ThenByDescending(c => c.Owner == me.Key && !took.Contains(c.Id) ? c.LastUtc.AddDays(-1) : c.LastUtc)
            .ToList();
    }

    /// <summary>The conversations that went on with this one after its end, the latest first.</summary>
    private IEnumerable<Conversation> Later(Asker me, List<Conversation> all, Conversation c) => Sharing.Readings
        .Where(x =>
            x.What == "brief"
            && x.Conversation == c.Id
            && x.ReaderIn != me.In
            && x.ReaderIn != c.Id
            && x.AtUtc > c.LastUtc)
        .Select(x => all.FirstOrDefault(o => o.Id == x.ReaderIn && o.LastUtc > x.AtUtc))
        .Where(o => o != null && Works(o))
        .Select(o => o!)
        .Distinct()
        .OrderByDescending(o => o.LastUtc);

    /// <summary>
    /// Whether there is work in it, and not only a request to Twinstance such as "share this". A big file
    /// surely has some.
    /// </summary>
    private bool Works(Conversation c) =>
        List.FileOf(c) is { } path
        && (new FileInfo(Lines.Long(path)) is { Exists: true, Length: > 2 << 20 } || List.Read(c) is { HasWork: true });
}
