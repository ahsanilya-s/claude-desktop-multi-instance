using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>
/// Slips of the finger: "stop shareing with cluade 2". They count only where the words mean nothing as they are, so
/// what is plain never changes. What would be given is still shown to the person first.
/// </summary>
internal static class Slips
{
    /// <summary>The words that decide what a request is about.</summary>
    private static readonly HashSet<string> Known = new(
        ("share shared sharing unshare unsharing stop stopping revoke revoking remove removing withdraw "
            + "cancel disable block exclude disallow prevent keep hide lock kick turn switch quit make private "
            + "give giving grant granting send sending hand handing pass passing show showing open opening "
            + "transfer offer invite connect include link allow allowing permit permitting enable authorize "
            + "authorise letting read reading access view viewing look continue continuing resume proceed carry "
            + "pick take over finish complete work working want need like would could should might please kindly "
            + "thanks thank again ahead also only just here there this that these those with from about into onto "
            + "everything everyone everybody anyone anybody nobody nothing both other others another first second "
            + "third fourth fifth last latest newest previous next today yesterday "
            + "project projects folder folders conversation conversations chat chats session sessions thread "
            + "threads account accounts claude instance instances permission permissions right rights "
            + "available visible readable accessible task tasks note notes list status done drop forget find "
            + "help because since until unless except without while when longer anymore needed limit limits "
            + "reached usage unfinished stopped interrupted progress everywhere computer laptop workspace "
            + "codebase repository decisions history context current entire files stuff things").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>Real words that are one letter away from one of those.</summary>
    private static readonly HashSet<string> Real = new(
        ("form lats odes dose stoop shape shapes shade shades shame shave shake shale shark sharks sharp "
            + "shard shards shore spare stare scare snare shear shaping shaking shading shaving shaming sharding "
            + "sparing staring scaring snaring clause clauses protect protects projected remote remotes evoke "
            + "cancer alloy allot hermit hallow present presents black bloke blocs threat threats tread fist forth "
            + "filth mother bother otter outer pleas thinks think tanks world wound mould cloud linger lounger "
            + "leading heading slowing snowing shoving seeding spending handling hanging pausing parsing posing "
            + "wording words three theme white whole whine whale chart charts nodes notice lines finnish compete "
            + "excerpt curry stitch snitch stats statue statues grand giant grunt forge forgot abort mighty shout "
            + "folded thirst parts fields miles").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>The same words with their slips mended, or the very same text if there are none.</summary>
    /// <param name="names">What the accounts on this PC are called: words, and whole addresses.</param>
    /// <param name="keep">Words that are right as they are, such as those of titles.</param>
    public static string Mended(string words, IEnumerable<string>? names = null, IEnumerable<string>? keep = null)
    {
        if (words.Length > 400) return words;
        var called = new HashSet<string>(names ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(
            Known.Concat(called).Where(w => w.Length > 3 && w.IndexOf('@') < 0),
            StringComparer.OrdinalIgnoreCase);
        var right = new HashSet<string>(keep ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var free = false;

        // what follows these is the person's own text
        bool Own(string w) => Regex.IsMatch(w, "^(?:note|notes|add|new|done|find)$", RegexOptions.IgnoreCase);
        var text = Regex.Replace(words, @"[\w.+-]+@[\w-]+(?:\.[\w-]+)+|(?<![\w@.-])[A-Za-z]{2,}(?![\w@]|\.\w)", m =>
        {
            var w = m.Value;

            // in quotes it is a title
            if (free || words.Take(m.Index).Count(c => c is '"' or '\u201C' or '\u201D') % 2 == 1) return w;
            if (w.IndexOf('@') > 0)
            {
                return !called.Contains(w)
                    && Closest(w.ToLowerInvariant(), called.Where(n => n.IndexOf('@') > 0)) is { Length: > 0 } mail
                    ? mail
                    : w;
            }
            if (Own(w))
            {
                free = true;
                return w;
            }
            if (right.Contains(w)) return w;
            if (Short.TryGetValue(w, out var small)) return small;
            if (w.Length < 4 || Fine(w, known)) return w;
            var one = Closest(w.ToLowerInvariant(), known, called);
            free = Own(one);
            return one.Length > 0 ? one : w;
        });
        return Regex.Replace(
            text,
            @"\bform(?= (?:(?:the|my|our) )?(?:\w+ )?(?:claude|"
                + $@"account{string.Concat(called.Select(n => "|" + Regex.Escape(n)))})\b)",
            "from",
            RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Short words are other real words after one slip, so only these few count. "Acc 2" is how some write it
    /// on purpose.
    /// </summary>
    private static readonly Dictionary<string, string> Short =
        ("wth with wit with whit with witht with teh the hte the adn and nad and shar share shear share shre "
            + "share shae share stp stop sop stop opn open giv give gve give snd send tis this ths this frm from "
            + "fro from ony only agin again acc account acct account proj project")
            .Split(' ')
            .Select((w, n) => (w, n))
            .GroupBy(x => x.n / 2, x => x.w)
            .ToDictionary(g => g.First(), g => g.Last(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Known, a real word, or a known one with another ending.</summary>
    private static bool Fine(string w, HashSet<string> known) =>
        known.Contains(w)
        || Real.Contains(w)
        || new[] { "s", "d", "r", "y", "n", "ed", "er", "es", "ly" }.Any(e =>
            w.EndsWith(e, StringComparison.OrdinalIgnoreCase)
            && w.Length - e.Length > 3
            && known.Contains(w.Substring(0, w.Length - e.Length)));

    /// <summary>
    /// The one word that is a single slip away, or nothing. Letters that changed places or came twice are the
    /// commonest slips, so these count first.
    /// </summary>
    /// <param name="names">Of these the first letter can be the wrong one as well.</param>
    public static string Closest(string w, IEnumerable<string> known, HashSet<string>? names = null)
    {
        var best = 2;
        var one = "";
        foreach (var k in known)
        {
            var kind = Slip(w, k.ToLowerInvariant(), k.Length > 5 && names?.Contains(k) == true);
            if (kind < best)
            {
                best = kind;
                one = k;
            }
            else if (kind == best && kind < 2)
            {
                one = "";
            }
        }
        return one;
    }

    /// <summary>
    /// 0: two letters changed places, or one is there twice, or only once instead of twice. 1: another letter
    /// is missing, too many or wrong. 2: more than that.
    /// </summary>
    private static int Slip(string w, string k, bool name)
    {
        if (k.Length < 4 || Math.Abs(w.Length - k.Length) > 1 || w == k) return 2;
        var n = 0;
        while (n < w.Length && n < k.Length && w[n] == k[n]) n++;

        // A wrong letter makes another real word of a short one far too often, and so does a wrong first letter.
        var other =
            w.Length > 4
                && k.Length > 4
                && (n > 0 || name || k == "claude" || (k.Length > 6 && !k.EndsWith("ing", StringComparison.Ordinal)))
                ? 1
                : 2;
        if (w.Length == k.Length)
        {
            return n + 1 < w.Length && w[n] == k[n + 1] && w[n + 1] == k[n] && w.Substring(n + 2) == k.Substring(n + 2)
                ? 0
                : w.Substring(n + 1) == k.Substring(n + 1) ? other
                : 2;
        }
        var (a, b) = w.Length > k.Length ? (w, k) : (k, w);
        return a.Substring(n + 1) != b.Substring(n) ? 2 : n > 0 && a[n] == a[n - 1] ? 0 : other;
    }
}
