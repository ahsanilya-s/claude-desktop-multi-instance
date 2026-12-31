using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

internal enum Go
{
    /// <summary>A request of its own.</summary>
    Not,
    /// <summary>It agrees to what Claude said last: "yes, please".</summary>
    Agree,
    /// <summary>It goes on with the work: "continue", "ok, finish it".</summary>
    On,
}

/// <summary>
/// What short words such as "continue" and "yes, please" go on with. They say nothing alone, so a brief has to show the
/// request they mean, and never another one: a "yes" to a test mail is no order to write to all customers.
/// </summary>
internal static class Onward
{
    private const string Verb =
        @"(?:continue|go on|carry on|resume|proceed|keep (?:going|working|on|at it)|weiter(?:machen)?|"
            + @"jari rakh(?:o|ein|en|na)|aage (?:barho|badho|chalo|karo))";

    /// <summary>
    /// What stands directly before the verb if it is said to Claude. "My resume", "the Continue button" and
    /// "do not continue" are something else.
    /// </summary>
    private const string Before =
        @"(?:please|pls|plz|kindly|and|then|so|now|just|ok|okay|yes|yeah|sure|good|great|fine|perfect|"
            + @"you (?:can|may|should|could)|(?:can|could|will|would) you|let'?s|let us|(?:want|need|like) you to|"
            + @"go ahead and|mach|bitte)";

    /// <summary>How Claude offers something.</summary>
    private const string Offered =
        @"(?:(?:shall|should|may|can|could) i|(?:want|like|wish) me to|i (?:can|could|will|would|should)|i'll|"
            + @"i'd|let me|if you|say|ready to)";

    private static bool Fits(string text, string form) =>
        Regex.IsMatch(text, form, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// What the words are, and the name they give the work, if they give one: "continue with the login page".
    /// </summary>
    public static (Go Go, string About) Read(string text)
    {
        if (text.StartsWith("[a button in Claude: ", StringComparison.Ordinal))
            text = text.Substring(21).TrimEnd(']');
        text = text.Trim();
        if (text.Length == 0) return (Go.Not, "");

        // At the beginning of a text of any length, or anywhere in a short one.
        var start = Regex.Match(
            text,
            $@"^\W*(?:{Before}\W+)*{Verb}\b(?<rest>[^.!?\n]*)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!start.Success && text.Length <= 200)
        {
            start = Regex.Match(
                text,
                $@"(?:[.!?,;\n]|\b{Before})\s+{Verb}\b(?<rest>[^.!?\n]*)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        if (start.Success)
        {
            return Fits(start.Groups["rest"].Value, @"\b(?:claude|accounts?|twinstance)\b")
                ? (Go.Not, "")
                : (Go.On, Name(start.Groups["rest"].Value));
        }
        if (Typo(text)) return (Go.On, "");

        // Nothing but such words, and one that says to do it.
        if (Fits(
            text,
            @"^\W*(?:(?:please|pls|plz|ok|okay|k|yes|yeah|yep|yup|sure|fine|good|great|perfect|nice|right|"
                + @"correct|now|and|then|so|just|again|you|can|could|may|i|am|back|it|that|this|the|rest|work|"
                + @"working|task|same|with|from|where|left|off|stopped|were|was|your|limit|is|has|been|reset|over|"
                + @"go|ahead|retry|try|do|finish|complete|all|both|for|me|bitte|mach|ja|haan|han|ji|theek|thik|hai|"
                + @"kar|karo|karein|karen|karte|raho|rakho|jari|thanks|thank|thx|claude)\b\W*){1,16}$"))
        {
            if (Fits(text, @"\b(?:again|retry|finish|complete|limit|jari|raho|back|left off|the rest)\b"))
                return (Go.On, "");

            // "Ok, thanks" ends a talk. "Yes, thanks" agrees.
            return Fits(
                text,
                @"\b(?:yes|yeah|yep|yup|sure|go ahead|do (?:it|that|this|both|all)|haan|karo|kar do|karein|mach|ja)\b")
                || (Fits(text, @"\b(?:ok|okay|k|theek|thik)\b") && !Fits(text, @"\b(?:thanks|thank|thx)\b"))
                ? (Go.Agree, "")
                : (Go.Not, "");
        }
        return (Go.Not, "");
    }

    /// <summary>"Yes, but in blue": it agrees, and adds something.</summary>
    public static bool AgreesAndAdds(string text) =>
        text.Length <= 400
        && Fits(
            text,
            @"^\W*(?:yes|yeah|yep|yup|sure|go ahead|haan)"
                + @"\b(?:\W+(?:and|but|also|then|please|with|only|just)\b|\s*[,.!;:-])");

    /// <summary>
    /// Whether Claude's last words offer to go on with the work: the name they give it, or an empty text.
    /// Null if they ask for something else, or for nothing.
    /// </summary>
    public static string? Offer(string answer)
    {
        answer = answer.TrimEnd();
        if (answer.Length > 700) answer = answer.Substring(answer.Length - 700);
        foreach (var part in Regex.Split(answer, @"(?<=[.!?])\s+|\n+")
                .Where(p => p.Trim().Length > 0)
                .Reverse()
                .Take(3))
        {
            var m = Regex.Match(
                part,
                $@"\b{Offered}\b[^.!?\n]*?\b(?:{Verb}|finish|complete|do the rest|start with|begin with)"
                    + @"\b(?<rest>[^.!?\n]*)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success) return Name(m.Groups["rest"].Value);

            // it asks for something else
            if (part.TrimEnd().EndsWith("?", StringComparison.Ordinal)) return null;
        }
        return null;
    }

    /// <summary>Whether a request is the one with that name: more than half of the telling words are in it.</summary>
    public static bool Names(string about, string request)
    {
        var wanted = Telling(about);
        if (wanted.Count == 0) return true;
        var words = new HashSet<string>(All(request));

        // "Exports" is the export, and "analysis" what "analyse" asked for.
        static bool Akin(string a, string b)
        {
            var n = 0;
            while (n < a.Length && n < b.Length && a[n] == b[n]) n++;
            return n >= 4 && n * 3 >= Math.Max(a.Length, b.Length) * 2;
        }

        return wanted.Count(w => words.Contains(w) || words.Any(x => Akin(w, x))) * 2 > wanted.Count;
    }

    /// <summary>
    /// What "continue" is followed by, if that names the work. "And put it on the right" adds something, and
    /// "with the rest" names nothing.
    /// </summary>
    private static string Name(string rest)
    {
        rest = rest.Trim();
        if (rest.Length == 0
            || Fits(
                rest,
                @"^(?:[,;:(\u2013-]|(?:and|but|then|please|pls|now|again|here|there|thanks?|until|till|if|"
                    + @"when|while|as|so|because|since|after|before|unless|later|today|tomorrow|only|also|ahead|"
                    + @"where|without)\b)"))
        {
            return "";
        }
        rest = Regex.Split(
            rest,
            @"[,;:(]|\s(?:and|but|then|until|if|when|because|so|after|before|please|now|again|where|as)\s",
            RegexOptions.IgnoreCase)[0];
        return Telling(rest).Count == 0 ? "" : rest.Trim();
    }

    /// <summary>Words that say nothing about which work is meant.</summary>
    private static readonly HashSet<string> Empty = new(
        ("a an the this that these those it its my your our his her their of with on to at in for from by and "
            + "or all both each every rest remaining remainder work works working task tasks job jobs plan plans "
            + "planned step steps part parts phase phases point points item items thing things stuff same next "
            + "last latest "
            + "previous above other others one ones any more anymore some project implementation implementing "
            + "development developing coding building writing testing fixing doing change changes what where "
            + "you we i were was are is be been left off stopped started did had have has before earlier again "
            + "now please first second third everything anything further forward ahead here there list todo "
            + "todos process session conversation chat request requests following current open unfinished good "
            + "great nice today tonight tomorrow soon later monday tuesday wednesday thursday friday saturday "
            + "sunday").Split(' '));

    private static IEnumerable<string> All(string text) =>
        Regex.Matches(text.Length > 4000 ? text.Substring(0, 4000) : text, @"[\p{L}\p{N}]+")
            .Cast<Match>()
            .Select(m => m.Value.ToLowerInvariant());

    private static List<string> Telling(string text) =>
        All(
            Regex.Replace(
                text,
                @"\b(?:part|step|phase|task|point|item|number|section|chapter|stage|batch)s? ?#?\d+\b",
                "",
                RegexOptions.IgnoreCase))
            .Where(w => (w.Length > 2 || w.Any(char.IsDigit)) && !Empty.Contains(w))
            .Distinct()
            .ToList();

    /// <summary>One or two words, and one of them is "continue" with a slip in it.</summary>
    private static bool Typo(string text)
    {
        var words = All(text).ToList();
        return text.Length <= 24
            && words.Count is 1 or 2
            && words.Any(w => w[0] == 'c' && w.Length is >= 6 and <= 10 && Distance(w, "continue") <= 2)
            && words.All(w => w[0] == 'c' || w is "please" or "pls" or "now" or "it" or "ok" or "yes");
    }

    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var up = row[j];
                row[j] = Math.Min(Math.Min(up, row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                corner = up;
            }
        }
        return row[b.Length];
    }

    /// <summary>
    /// Whether a later request is an earlier one once more, perhaps with something added. If each has a word the other
    /// lacks, they are two: the report for March is not the one for April.
    /// </summary>
    public static bool Same(string later, string earlier)
    {
        static HashSet<string> Words(string text) => new(
            All(text).Where(w => w is not ("a" or "an" or "the" or "please" or "pls" or "again" or "now" or "and")));

        var (x, y) = (Words(later), Words(earlier));
        return Math.Min(x.Count, y.Count) >= 3 && (y.IsSubsetOf(x) || (x.IsSubsetOf(y) && x.Count * 2 >= y.Count));
    }

    /// <summary>
    /// Whether later words call a request off: "leave it, I will do it myself", "the export is not needed any
    /// more".
    /// </summary>
    public static bool CallsOff(string text, string request)
    {
        const string Off = @"\b(?:leave|forget|skip|drop|cancel|abandon) (?:about )?the\b|"
            + @"\b(?:not|no longer|n't) (?:be )?(?:needed|necessary|wanted|required)\b|\bno (?:longer )?need\b|"
            + @"\b(?:don't|do not|dont) (?:need|want|bother)\b|\bmyself\b|\bby hand\b";
        var words = new HashSet<string>(Telling(request));
        foreach (var said in Regex.Split(text.Length > 3000 ? text.Substring(0, 3000) : text, @"(?<=[.!?;])\s+|\n+"))
        {
            if (Fits(
                said,
                @"\b(?:leave|forget|skip|drop|cancel|abandon) (?:it|that|this|them)"
                    + @"\b(?! (?:to|for|out|in|on|at|open|running|blank|empty)\b)|\bnever ?mind\b|"
                    + @"\binstead\s*[.!]?\s*$|\bi(?:'ll|'ve| will| can| did| have)?"
                    + @" (?:do|did|done|make|made|handle|handled|finish|finished) (?:it|that|this|them)"
                    + @"\b[^.!?]{0,40}\b(?:myself|by hand|already)\b"))
            {
                return true;
            }

            // With a name for it: only if that is a word of the request. "Needed" and "any more" name nothing.
            if (Fits(said, Off)
                && Telling(Regex.Replace(said, Off, " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    .Any(words.Contains))
            {
                return true;
            }
        }
        return false;
    }
}
