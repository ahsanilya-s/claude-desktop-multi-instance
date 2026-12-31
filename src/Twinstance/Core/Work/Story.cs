using System;
using System.Collections.Generic;
using System.Linq;

namespace Twinstance.Core;

internal sealed class PlanItem
{
    public string Text = "", State = "pending";

    /// <summary>The request it was made for.</summary>
    public Ask? Ask;
}

/// <summary>
/// What the person chose when Claude asked, or a plan they agreed to. It counts as long as they did not take
/// back the request it was made in.
/// </summary>
internal sealed class Choice
{
    public DateTime AtUtc;
    public string Question = "", Answer = "";
    public Ask? Ask;
}

internal sealed class FileUse
{
    public int Edits;
    public DateTime LastUtc;
}

/// <summary>What a conversation file says happened, in the few facts someone needs to go on with the work.</summary>
internal sealed class Story
{
    public readonly List<Ask> Asks = new();
    public readonly List<Choice> Choices = new();
    public readonly List<PlanItem> Plan = new();

    /// <summary>The request in which Claude's plan last changed.</summary>
    public Ask? PlanIn;

    public int PlanAsk => PlanIn is { Dropped: false } a
        ? a.Number
        : Plan.Where(p => p.Ask is { Dropped: false }).Select(p => p.Ask!.Number).DefaultIfEmpty().Max();

    public readonly Dictionary<string, FileUse> Files = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Pulls = new();

    /// <summary>The plans the person agreed to. The last one counts.</summary>
    public readonly List<Choice> Agreed = new();
    private Choice? Agreement => Agreed.Count > 0 ? Agreed[Agreed.Count - 1] : null;
    public string AgreedPlan => Agreement?.Answer ?? "";
    public DateTime AgreedUtc => Agreement?.AtUtc ?? default;
    public int AgreedAsk => Agreement?.Ask?.Number ?? 0;

    /// <summary>
    /// What the person took back before Claude had begun with it. It is in no list; only who has read it
    /// before has to know.
    /// </summary>
    public readonly List<Ask> Withdrawn = new();

    /// <summary>
    /// The summary Claude itself last wrote when the conversation became too long, and how many requests came
    /// before it.
    /// </summary>
    public string Summary = "";
    public DateTime SummaryUtc;
    public int SummaryAsk;

    /// <summary>Sizes as Claude counted them: what it held at the last step, and what it had dropped before.</summary>
    public double HeldTokens, DroppedTokens;
    public string Folder = "", Branch = "", Title = "", Account = "";
    public DateTime FirstUtc, LastUtc;

    /// <summary>The file is so long that a part in the middle was not read.</summary>
    public bool Gap;

    /// <summary>
    /// The last words, when the file ends in the middle of a turn, and the request Claude was at then.
    /// </summary>
    public string Unsaid = "";
    public Ask? At;
    public readonly Dictionary<string, Errand> Errands = new();

    /// <summary>
    /// What still ran when the file ended. A server that was started days before says nothing about the work,
    /// so old ones do not count.
    /// </summary>
    public List<Errand> Running => Errands.Values
        .Where(e => LastUtc - e.SinceUtc < TimeSpan.FromHours(12))
        .OrderBy(e => e.SinceUtc)
        .ToList();

    /// <summary>
    /// What the person wants now. After a limit people type "continue", and after a stop "no, the other one": alone,
    /// such words say nothing. And a small question after a limit does not finish the work that the limit cut short.
    /// </summary>
    public Wish Now => NowAt(DateTime.MaxValue);

    public Wish NowAt(DateTime utc)
    {
        var wish = new Wish();
        var own = Asks.Where(a => !a.Other && !a.Dropped && a.AtUtc <= utc).ToList();
        if (own.Any(a => !a.Aside)) own.RemoveAll(a => a.Aside);
        if (own.Count == 0) return wish;
        List<Ask> Pick(IEnumerable<int> which) => which.OrderBy(n => n).Select(n => own[n]).ToList();
        var last = own.Count - 1;
        var lead = Chain(own, last);
        var behind = new HashSet<int>();
        wish.Lead = Pick(lead);

        List<int> Together(int n)
        {
            var chain = Chain(own, n);
            foreach (var k in chain)
                if (!wish.Ends.ContainsKey(own[k])) wish.Ends[own[k]] = own[n];
            return chain;
        }

        // directly before it, everything that was not finished
        for (var n = lead.Min() - 1; n >= 0 && !own[n].Finished && behind.Count < 12; n = behind.Min() - 1)
            behind.UnionWith(Together(n));
        for (var n = last - 1; n >= Math.Max(0, last - Far); n--)
        {
            // further back, only what was cut short
            if (!lead.Contains(n) && CutShort(own, n))
            {
                var chain = Together(n);
                wish.Cut = Pick(chain);
                wish.Parked = own.Skip(n + 1)
                    .Any(a => (a.Finished && a.Acts >= Real) || Onward.CallsOff(a.Text, own[chain.Min()].Text));
                behind.UnionWith(chain);
                break;
            }
        }
        if (lead.All(n => own[n].Small) && (wish.Cut.Count == 0 || wish.Parked))
        {
            for (var n = lead.Min() - 1; n >= Math.Max(0, last - Far); n--)
            {
                if (!own[n].Small)
                {
                    if (!behind.Contains(n)) wish.Work = Pick(Chain(own, n));
                    break;
                }
            }
        }
        wish.Behind = Pick(behind.Except(lead));
        return wish;
    }

    /// <summary>How many requests back something that was cut short still counts as open.</summary>
    internal const int Far = 8;

    /// <summary>
    /// A request with what it belongs to: the one it was added to while Claude was at work, or the one that a
    /// "continue" means.
    /// </summary>
    private static List<int> Chain(List<Ask> own, int n)
    {
        for (var chain = new List<int> { n }; ; chain.Add(n))
        {
            if (n > 0 && own[n].Midway)
                n--;
            else if (Meant(own, n) is { } meant)
                n = meant;
            else if (Joined(own, n))
                n--;
            else
                return chain;
        }
    }

    /// <summary>
    /// Whether it belongs to the one before, because Claude was at that when it came. A small thing that ended the turn
    /// does not: it has its answer, and the work it broke into is still open.
    /// </summary>
    private static bool Joined(List<Ask> own, int n) =>
        n > 0
        && (own[n].Midway || (own[n].Amid && own[n - 1].Next == own[n] && (!own[n].Finished || own[n].Acts >= Real)));

    /// <summary>So many steps that change something are real work, and not a word in passing.</summary>
    private const int Real = 5;

    /// <summary>
    /// The one that "continue" goes on with: the nearest that is not finished with nothing but small questions after
    /// it, or else the last real work. If it has a name, "continue with the login page", the nearest that fits. "Yes"
    /// answers what Claude said last, so it means the work only if that was cut short, or if Claude had offered to go
    /// on with it.
    /// </summary>
    private static int? Meant(List<Ask> own, int n)
    {
        var a = own[n];
        var about = a.About;
        var adds = a.Go == Go.Not && Onward.AgreesAndAdds(a.Text);
        if (n == 0 || (a.Go == Go.Not && !adds)) return null;
        if (a.Go != Go.On)
        {
            var before = own[n - 1];
            if (!before.Finished) return adds ? null : n - 1;
            if (Onward.Offer(before.Answers[before.Answers.Count - 1]) is not { } offer) return null;
            about = offer;
        }
        for (var k = n - 1; k >= 0 && k >= n - (about.Length > 0 ? 3 : 1) * Far; k--)
        {
            if (about.Length > 0
                ? own[k].Go == Go.Not && Onward.Names(about, own[k].Text)
                : !own[k].Finished || (!own[k].Small && own[k].Go == Go.Not))
            {
                return k;
            }
        }
        return null;
    }

    /// <summary>
    /// Cut short by a limit, an error or a closed app, and nothing later says that it was finished: no "continue", no
    /// real work on its files, and not the same request again.
    /// </summary>
    private static bool CutShort(List<Ask> own, int n)
    {
        var a = own[n];
        if (a.Finished || a.Stopped == Ask.ByPerson || Joined(own, n + 1)) return false;
        var files = new HashSet<string>(Chain(own, n).SelectMany(k => own[k].Edits), StringComparer.OrdinalIgnoreCase);
        for (var k = n + 1; k < own.Count; k++)
        {
            if (Chain(own, k).Contains(n)
                || (own[k].Acts >= Real && own[k].Edits.Overlaps(files))
                || Onward.Same(own[k].Text, a.Text))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Whether there is anything to go on with. Asking to go on with other work, and no more, is nothing yet.
    /// </summary>
    public bool HasWork => Asks.Any(a => !a.Aside && !a.Dropped && (!a.GoesOn || a.Done));
    public static bool Open(PlanItem p) => p.State is "pending" or "in_progress" && p.Ask is not { Dropped: true };
    public Ask? Last => Asks.Count > 0 ? Asks[Asks.Count - 1] : null;
}
