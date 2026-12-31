using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>
/// Something Claude did on the way: a command, an edit, a search. The command itself is kept only when one request is
/// read in detail. The texts are longer than they are shown: keys have to be taken out before the cut, and doing that
/// for every step of a long conversation would take seconds.
/// </summary>
internal sealed class Step
{
    public string Text = "", Command = "", Output = "", State = "";
    public bool Failed;
    public int Times = 1;
    public DateTime AtUtc, EndedUtc;
}

/// <summary>Something Claude said on the way.</summary>
internal sealed class Remark
{
    public string Text = "";
    public DateTime AtUtc;
}

/// <summary>
/// Something that runs on while Claude answers: a long command, a helper. Claude goes on by itself when it
/// ends.
/// </summary>
internal sealed class Errand
{
    public string Text = "";
    public DateTime SinceUtc;
    public Step? Step;
    public Ask? Ask;
}

/// <summary>One thing the person asked for, and what came of it.</summary>
internal sealed class Ask
{
    public int Number, Pictures, StepCount;
    public DateTime AtUtc, AnsweredUtc;
    public string Text = "";

    /// <summary>When something last happened on it.</summary>
    public DateTime MovedUtc;

    /// <summary>Where its line is in the file, so pictures can be read later.</summary>
    public long Place;

    /// <summary>Sent by a button of the app, or by another session, instead of typed.</summary>
    public bool Button, Other;

    /// <summary>The other session's name, if it gave one.</summary>
    public string From = "";

    /// <summary>Sent while Claude was still working on the one before, and read on the way.</summary>
    public bool Midway;

    /// <summary>
    /// Sent while Claude was still working on the one before, which ended that turn. Claude then goes on with
    /// both before it.
    /// </summary>
    public bool Amid;

    /// <summary>The message of the person that came while Claude was at this one.</summary>
    public Ask? Next;
    public readonly List<string> Files = new();
    public readonly List<Remark> Remarks = new();

    /// <summary>Claude's closing answers. More than one if something ended in the background later.</summary>
    public readonly List<string> Answers = new();
    public readonly List<Step> Steps = new();
    public readonly HashSet<string> Edits = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// What cut the work short, or empty, and when. It stays when Claude only says a word after that because
    /// something in the background has ended.
    /// </summary>
    public string Stopped = "";
    public DateTime StoppedUtc;
    public DateTime? ResetUtc;
    public const string ByPerson = "stopped by the person", TakenBack = "taken back by the person";

    /// <summary>What Claude asked the person, while there is no answer.</summary>
    public string Question = "";

    /// <summary>Claude was still at it when the file ended.</summary>
    public bool Working;
    public bool Finished => Answers.Count > 0 && !Working && Stopped.Length == 0;

    /// <summary>The person went back to a point before it and asked something else.</summary>
    public bool Dropped => Stopped == TakenBack;

    /// <summary>
    /// The words are a request to Twinstance that is not about the work, such as "share this", or a command
    /// the person ran.
    /// </summary>
    public bool Told;

    /// <summary>It goes on with other work: "/twinstance continue".</summary>
    public bool GoesOn;

    /// <summary>
    /// How many of the steps asked Twinstance something, how many of those only shared, listed or noted
    /// something, and how many shared or stopped sharing.
    /// </summary>
    public int Calls, SmallCalls, Shares;

    /// <summary>
    /// Steps that only looked something up, and steps for the app's own display, such as its task list.
    /// </summary>
    public int Looks, Shows;

    /// <summary>Steps that can have changed something.</summary>
    public int Acts => StepCount - Calls - Looks - Shows;

    /// <summary>Whether anything was done for it besides asking Twinstance.</summary>
    public bool Done => Edits.Count > 0 || Acts + Looks > 0;

    /// <summary>A question with an answer, or little more.</summary>
    public bool Small => Finished && Edits.Count == 0 && Acts < 3;
    private bool? shares;
    private (Go Go, string About)? onward;

    /// <summary>
    /// Only a request to Twinstance, in words that ask for nothing else. Whoever goes on with the
    /// conversation wants what
    /// was asked before it. Work in which Claude asked Twinstance something on the way is not one.
    /// </summary>
    public bool Aside =>
        (Told || (Shares > 0 && SmallCalls == Calls && (shares ??= Meaning.OnlyShares(Text))))
        && Edits.Count == 0
        && Acts < 3;

    /// <summary>
    /// Whether the words only say to go on with what was asked before, or agree to what Claude said, and the
    /// name they give it.
    /// </summary>
    public Go Go => (onward ??= Onward.Read(Text)).Go;
    public string About => (onward ??= Onward.Read(Text)).About;
}

/// <summary>What the person wants, as far as the file shows it.</summary>
internal sealed class Wish
{
    /// <summary>
    /// Their last request, after what it belongs to: what they added it to, or what a "continue" goes on
    /// with.
    /// </summary>
    public List<Ask> Lead = new();

    /// <summary>
    /// What stood open before that: stopped by the person, or cut short by a limit, an error or a closed app.
    /// </summary>
    public List<Ask> Behind = new();

    /// <summary>
    /// The one of those that was cut short last and that nothing took up again, with what belongs to it.
    /// </summary>
    public List<Ask> Cut = new();

    /// <summary>
    /// Real work was done after that. The person had seen that it was cut short and asked for other things,
    /// so it is theirs to say whether it still counts.
    /// </summary>
    public bool Parked;

    /// <summary>If the last request was only a small question: the last real work before it.</summary>
    public List<Ask> Work = new();
    public Ask? Last => Lead.LastOrDefault();
    public List<Ask> All => Behind.Concat(Work).Concat(Lead).OrderBy(a => a.Number).ToList();

    /// <summary>
    /// What is still to be done: the last request, or if that has its answer, the one that was cut short
    /// before it.
    /// </summary>
    public List<Ask> Open => Last is { Finished: true } && Cut.Count > 0 && !Parked ? Cut : Lead;

    /// <summary>What stood open before that.</summary>
    public List<Ask> Past => Behind.Except(Open).ToList();

    /// <summary>
    /// Of what belongs together, the last one says how it ended: a stop during "only those before 2019" stops
    /// the deleting too.
    /// </summary>
    public readonly Dictionary<Ask, Ask> Ends = new();
    public Ask End(Ask a) => Ends.TryGetValue(a, out var end) ? end : a;
    public bool ByPerson(Ask a) => End(a).Stopped == Ask.ByPerson;
}

internal sealed class PlanItem
{
    public string Text = "", State = "pending"; /* the request it was made for */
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
    /// What the person wants now. After a limit people type "continue", and after a stop "no, the other one":
    /// alone, such
    /// words say nothing. And a small question after a limit does not finish the work that the limit cut short.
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
    /// The one that "continue" goes on with: the nearest that is not finished with nothing but small
    /// questions after it, or
    /// else the last real work. If it has a name, "continue with the login page", the nearest that fits.
    /// "Yes" answers what
    /// Claude said last, so it means the work only if that was cut short, or if Claude had offered to go on with it.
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
    /// Cut short by a limit, an error or a closed app, and nothing later says that it was finished: no
    /// "continue", no real
    /// work on its files, and not the same request again.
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

/// <summary>
/// Reads the conversation files of Claude Code. Their layout is internal to Claude and changes, so every field is
/// optional and unknown lines are passed over. A file that grew is read on from where it was left.
/// </summary>
internal sealed class StoryReader
{
    // Claude shortens a long conversation every few megabytes and writes a summary, so the end holds what matters.
    private const long Most = 192L << 20, Beginning = 16L << 20;
    private const int LongText = 30000, Kept = 1200, KeptSteps = 14, KeptRemarks = 8;
    private readonly string path;
    private long place;
    private Story story = new();
    private Ask current = new();
    private readonly Dictionary<string, (Step? Step, string File, string Plan, string Errand)> open = new();
    private string words = "", wordsId = "";
    private DateTime wordsUtc;
    private bool wordsClose, wordsOpen, whole;

    /// <summary>Stands for the part of a long file that was not read.</summary>
    private Ask? gap;

    /// <summary>The request that Claude goes back to after one to Twinstance: the last one about the work.</summary>
    private Ask? Work
    {
        get
        {
            for (var n = story.Asks.Count - 1; n >= 0 && story.Asks[n] != gap; n--)
                if (story.Asks[n] is { Other: false, Dropped: false, Aside: false } ask) return ask;
            return null;
        }
    }

    /// <summary>
    /// Something in the background ended after the work was stopped, and the steps Claude has taken since.
    /// </summary>
    private bool woken;
    private int since;

    /// <summary>The request whose words came last with nothing but attachments since, and those words.</summary>
    private Ask? given;
    private string said = "";

    /// <summary>The step that asks the person something, and the message it is in.</summary>
    private string question = "", questionIn = "";

    /// <summary>The lines of the last few requests, to see when the person went back to an earlier point.</summary>
    private readonly List<(Ask Ask, HashSet<Guid> Lines)> turns = new();
    private Guid line, parent;

    /// <summary>
    /// The line says that nothing comes before it, and Claude has not shortened the conversation since the
    /// last request.
    /// </summary>
    private bool anew, shortened;

    public StoryReader(string path)
    {
        this.path = path;
    }

    public Story Read(long most = Most)
    {
        var length = new FileInfo(Lines.Long(path)).Length;
        if (length < place) Anew();
        if (place == 0 && length > most)
        {
            // What it was all about stands at the beginning.
            Lines.Read(path, 0, Math.Min(Beginning, length - most), false, (d, s, e, at) =>
            {
                Take(d, s, e, at);
                return true;
            });
            Say(true);
            story.Gap = true;
            open.Clear();
            turns.Clear();
            var from = length - most;
            story.Asks.Add(
                current = gap = new Ask
                {
                    Number = Next,
                    AtUtc = story.LastUtc,
                    Text = "(requests in a part of the file that was not read)",
                    Other = true
                });
            place = Lines.Read(path, from, length, true, (d, s, e, at) =>
            {
                Take(d, s, e, at);
                return true;
            });
            Settle();

            // The request that counts now can lie in the part that was passed over. It surely does not if
            // another one of the person stands between.
            var own = story.Asks.Where(a => a.Place >= from && !a.Other && !a.Aside && !a.Dropped).ToList();
            if (story.Now.All.FirstOrDefault() is { } first
                && own.Count > Story.Far + 1
                && own[0].Place < first.Place
                && first.Place >= from)
            {
                return story;
            }
            Anew();
        }
        if (length > place)
        {
            place = Lines.Read(path, place, length, false, (d, s, e, at) =>
            {
                Take(d, s, e, at);
                return true;
            });
        }
        Settle();
        return story;
    }

    private void Anew()
    {
        place = 0;
        story = new Story();
        current = new Ask();
        open.Clear();
        turns.Clear();
        words = question = questionIn = "";
        wordsClose = wordsOpen = woken = false;
        gap = given = null;
    }

    private int Next => (story.Last?.Number ?? 0) + 1;

    /// <summary>
    /// One request with everything Claude said and did for it. The story keeps only the last steps of each.
    /// </summary>
    public static Ask? Detail(string path, Ask ask)
    {
        if (ask.Place == 0 && ask.Number > 1) return null; // it stands for a part that was not read

        // On to the end, because something may have ended in the background later.
        var r = new StoryReader(path) { whole = true };
        Lines.Read(path, ask.Place, ask.Place + Most, false, (d, s, e, at) =>
        {
            r.Take(d, s, e, at);
            return true;
        });
        r.Settle();
        return r.story.Asks.FirstOrDefault();
    }

    private bool Whole => whole && story.Asks.Count > 0 && current == story.Asks[0];

    /// <summary>Words that ended the file may be the answer, or a remark before the next step.</summary>
    private void Settle()
    {
        if (wordsClose) Say();
        story.Unsaid = words;
        story.At = current;
    }

    private void Take(byte[] data, int start, int end, long at)
    {
        var c = new JsonCursor(data, start, end);
        JsonSlice type = default,
            sub = default,
            message = default,
            attachment = default,
            origin = default,
            turn = default,
            result = default,
            time = default,
            folder = default,
            branch = default,
            limit = default,
            error = default,
            extra = default,
            id = default,
            before = default;
        bool meta = false, summary = false, refused = false, button = false;
        while (c.Next())
        {
            var v = c.Value;
            if (c.Is("type"))
            {
                type = v;
                if (!Wanted(v)) return;
            }
            else if (c.Is("isSidechain"))
            {
                if (v.IsTrue) return;
            }
            else if (c.Is("message"))
            {
                message = v;
            }
            else if (c.Is("attachment"))
            {
                attachment = v;
            }
            else if (c.Is("subtype"))
            {
                sub = v;
            }
            else if (c.Is("origin"))
            {
                origin = v;
            }
            else if (c.Is("turnOrigin"))
            {
                turn = v;
            }
            else if (c.Is("toolUseResult"))
            {
                result = v;
            }
            else if (c.Is("timestamp"))
            {
                time = v;
            }
            else if (c.Is("cwd"))
            {
                folder = v;
            }
            else if (c.Is("uuid"))
            {
                id = v;
            }
            else if (c.Is("parentUuid"))
            {
                before = v;
            }
            else if (c.Is("gitBranch"))
            {
                branch = v;
            }
            else if (c.Is("isMeta"))
            {
                meta = v.IsTrue;
            }
            else if (c.Is("isCompactSummary"))
            {
                summary = v.IsTrue;
            }
            else if (c.Is("isApiErrorMessage"))
            {
                refused = v.IsTrue;
            }
            else if (c.Is("textNotTyped"))
            {
                button = v.IsTrue;
            }
            else if (c.Is("apiErrorParams"))
            {
                limit = v;
            }
            else if (c.Is("error"))
            {
                error = v;
            }
            else if (c.Is("compactMetadata")
                || c.Is("bashEditDiff")
                || c.Is("prUrl")
                || c.Is("customTitle")
                || c.Is("relocatedCwd"))
            {
                extra = v;
            }
        }
        if (!c.Complete || !type.Exists) return;
        if (type.Is("pr-link"))
        {
            var url = extra.Text(300);
            if (url.Length > 0 && !story.Pulls.Contains(url)) story.Pulls.Add(url);
            return;
        }
        if (type.Is("custom-title"))
        {
            story.Title = extra.Text(200);
            return;
        }
        if (type.Is("relocated"))
        {
            story.Folder = extra.Text(400);
            return;
        }

        var utc =
            DateTime.TryParse(
                time.Text(40),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var t)
                ? t
                : story.LastUtc;
        if (utc > story.LastUtc) story.LastUtc = utc;
        if (story.FirstUtc == default) story.FirstUtc = utc;
        if (folder.Exists) story.Folder = folder.Text(400);
        if (branch.IsString && !branch.Is("HEAD") && !branch.Is("")) story.Branch = branch.Text(200);
        line = IdOf(id);
        if (line != default && turns.Count > 0) turns[turns.Count - 1].Lines.Add(line);
        parent = IdOf(before);
        anew = before.IsNull;

        if (type.Is("user") || type.Is("assistant") || sub.Is("compact_boundary")) given = null;
        if (type.Is("user"))
        {
            var content = message["content"];
            if (summary)
            {
                story.Summary = CleanSummary(TextOf(content, 200000));
                story.SummaryUtc = utc;
                story.SummaryAsk = story.Asks.Count;
                return;
            }
            if (IsResult(content))
            {
                Results(content, result, utc, at);
                return;
            }
            if (origin["kind"].Is("task-notification") || turn.Is("task_notification"))
            {
                Ended(TextOf(content, LongText), utc);
                return;
            }
            if (!meta)
                Prompt(content, origin, turn, button, false, utc, at);
            else if (turn.Is("peer"))
                Peer(content, origin, utc, at);
        }
        else if (type.Is("assistant"))
        {
            if (refused)
                Refused(error, limit, utc);
            else
                Answer(message, utc);
        }
        else if (type.Is("attachment"))
        {
            Attached(attachment, utc, at);
        }
        else if (type.Is("system"))
        {
            if (sub.Is("compact_boundary")) shortened = true;
            if (sub.Is("compact_boundary"))
            {
                story.DroppedTokens = extra["cumulativeDroppedTokens"].Number
                    ?? story.DroppedTokens
                        + Math.Max(0, (extra["preTokens"].Number ?? 0) - (extra["postTokens"].Number ?? 0));
            }
            else if (sub.Is("subagent_file_changes"))
            {
                Changed(extra, utc);
            }
        }
    }

    /// <summary>
    /// The id of a line. Claude gives each one a GUID now; anything else becomes one here, so that a change
    /// there does no harm.
    /// </summary>
    private static Guid IdOf(JsonSlice id)
    {
        var text = id.Text(100);
        if (text.Length == 0) return default;
        if (Guid.TryParse(text, out var known)) return known;
        ulong a = 14695981039346656037, b = 1469598103934665603;
        foreach (var c in text)
        {
            a = (a ^ c) * 1099511628211;
            b = (b + c) * 0x9E3779B97F4A7C15;
        }
        return new Guid(BitConverter.GetBytes(a).Concat(BitConverter.GetBytes(b)).ToArray());
    }

    private static bool Wanted(JsonSlice type) =>
        type.Is("user")
        || type.Is("assistant")
        || type.Is("attachment")
        || type.Is("system")
        || type.Is("pr-link")
        || type.Is("custom-title")
        || type.Is("relocated");

    private static bool IsResult(JsonSlice content)
    {
        foreach (var item in content.Items()) return item["type"].Is("tool_result");
        return false;
    }

    private static string TextOf(JsonSlice content, int most)
    {
        if (content.IsString) return Limited(content, most);
        return string.Join(
            "\n",
            content.Items().Where(i => i["type"].Is("text")).Select(i => Limited(i["text"], most)));
    }

    /// <summary>A text that is too long ends with a whole word and says so.</summary>
    private static string Limited(JsonSlice text, int most)
    {
        var all = text.Text(most);
        if (all.Length < most - 1) return all;

        // Under a long paste stands what the person wants with it.
        var end = Regex.Replace(
            text.Tail(most / 3),
            @"^(?:(?!-----BEGIN )[\s\S])*?-----END [A-Z ]*PRIVATE KEY-----",
            "[private key left out]");
        all = all.Substring(0, most * 2 / 3);
        return $"{all.Substring(0, Math.Max(all.LastIndexOfAny(new[] { ' ', '\n' }), most / 3))} …\n(a part in the middle is not read, because the text is longer than {most:N0} characters)\n{end.TrimStart()}";
    }

    // ---- what came from elsewhere

    /// <summary>
    /// Something that ran in the background is over. What Claude does then belongs to the same request, but
    /// not to one to Twinstance.
    /// </summary>
    private void Ended(string text, DateTime utc)
    {
        if (current.Aside && Work is { } work)
        {
            Say(true);
            if (current.Answers.Count > 0 || current.Stopped.Length > 0) current = work;
        }
        woken = current.Stopped.Length > 0;
        foreach (Match m in Regex.Matches(
                text,
                @"<task-id>([^<\s]{1,80})</task-id>((?:(?!<task-id>)[\s\S])*?)<status>([^<]{1,40})</status>"))
        {
            if (story.Errands.TryGetValue(m.Groups[1].Value, out var errand))
            {
                story.Errands.Remove(m.Groups[1].Value);
                if (errand is not { Step: { } step, Ask: { } ask }) continue;
                step.Failed = !m.Groups[3].Value.StartsWith("completed", StringComparison.Ordinal);
                step.State = "in the background, " + m.Groups[3].Value;
                step.EndedUtc = utc;

                // other steps had taken its place
                if (!ask.Steps.Contains(step))
                {
                    ask.Steps.Add(step);
                    if (ask.Steps.Count > KeptSteps) ask.Steps.RemoveAt(0);
                }
            }
        }
    }

    /// <summary>
    /// Another conversation wrote to this one. What Claude does then is not the person's request. A helper's
    /// report is part of the work.
    /// </summary>
    private void Peer(JsonSlice content, JsonSlice origin, DateTime utc, long at)
    {
        if (!origin["kind"].Is("peer") || origin["handback"].Exists) return;
        var text = CleanPrompt(origin["body"].Text(LongText));
        if (text.Length == 0) text = CleanPrompt(TextOf(content, LongText));
        if (text.Length == 0) return;
        Say(true);
        Begin(new Ask
        {
            Number = Next,
            AtUtc = utc,
            MovedUtc = utc,
            Text = text,
            Place = at,
            Other = true,
            From = Words.OneLine(origin["name"].Text(80))
        });
    }

    private void Begin(Ask ask)
    {
        story.Asks.Add(ask);
        current = ask;
        woken = shortened = false;
        since = 0;
        turns.Add((ask, new HashSet<Guid> { line }));
        while (turns.Count > 80 || (turns.Count > 6 && turns.Sum(t => t.Lines.Count) > 200000))
            turns.RemoveAt(0);
    }

    /// <summary>
    /// The person can go back to an earlier point, or to the very beginning, and ask from there. What was
    /// asked after that point no longer counts; if Claude had begun with it, it stays as a record.
    /// </summary>
    private void Back(DateTime utc)
    {
        var start = anew && !shortened && story.Asks.Any(a => !a.Other);
        var at = start || parent == default ? -1 : turns.FindLastIndex(t => t.Lines.Contains(parent));
        if (!start && (at < 0 || at == turns.Count - 1)) return;
        foreach (var ask in start ? story.Asks.ToList() : turns.Skip(at + 1).Select(t => t.Ask))
        {
            if (ask.StepCount == 0 && ask.Answers.Count == 0 && ask.Remarks.Count == 0)
            {
                story.Asks.Remove(ask);
                ask.Stopped = Ask.TakenBack;
                ask.StoppedUtc = utc;
                if (!ask.Aside) story.Withdrawn.Add(ask);
            }
            else if (!ask.Dropped)
            {
                ask.Stopped = Ask.TakenBack;
                ask.StoppedUtc = ask.MovedUtc = utc;
                ask.ResetUtc = null;
                ask.Question = "";
            }
        }
        turns.RemoveRange(at + 1, turns.Count - at - 1);
        story.Choices.RemoveAll(c => c.Ask is { Dropped: true });
        story.Agreed.RemoveAll(c => c.Ask is { Dropped: true });
    }

    // ---- what the person said

    private void Prompt(
        JsonSlice content,
        JsonSlice origin,
        JsonSlice turn,
        bool button,
        bool midway,
        DateTime utc,
        long at)
    {
        var raw = TextOf(content, LongText);
        given = null;
        if (raw.StartsWith("[Request interrupted by user", StringComparison.Ordinal))
        {
            Say();
            Stop(Ask.ByPerson, utc);
            return;
        }
        var person = ByPerson(origin, turn, raw);
        var text = CleanPrompt(raw);
        var pictures = content.Items().Count(i => i["type"].Is("image"));
        if (turn.Is("host_synthetic")) woken = false; // the app itself has Claude go on
        if (!person && story.Asks.Count > 0) return;
        if (text.Length == 0 && pictures == 0) return;

        // the app's own opening line
        if (!whole
            && person
            && story.Last is { Other: true }
            && story.Asks.Count == 1
            && current.StepCount == 0
            && current.Answers.Count == 0)
        {
            story.Asks.Clear();
        }

        // Written twice, with nothing between. "Continue" after an answer is a new request, even if it was
        // the last one too.
        if (words.Length == 0
            && story.Last is { Stopped.Length: 0 } last
            && last == current
            && last.Text == text
            && pictures == 0
            && last.StepCount == 0
            && last.Answers.Count == 0
            && last.Remarks.Count == 0)
        {
            (given, said) = (last, raw);
            return;
        }
        Say(!midway);
        if (person && !midway) Back(utc);
        var request = Regex.Match(text, @"^/(?:[\w-]+:)?(?:twinstance|(?<panel>shared-work))(?!\S)(?<words>[\s\S]*)$");
        var kind = request.Success ? Meaning.Kind(request.Groups["words"].Value) : Act.Unclear;
        var told = request.Groups["panel"].Success
            || (kind is not (Act.Continue or Act.Take or Act.Unclear) && !Meaning.Else(request.Groups["words"].Value))
            || Regex.IsMatch(raw, @"^\s*<bash-input>");
        if (button) text = ButtonName(raw, text);
        var ask = new Ask
        {
            Number = Next,
            AtUtc = utc,
            MovedUtc = utc,
            Text = text,
            Pictures = pictures,
            Place = at,
            Button = button,
            Other = !person,
            Midway = midway,
            Told = told,
            GoesOn = request.Success && !told && kind == Act.Continue
        };

        // Claude answers it in passing and stays with what it is at
        if (told && midway)
        {
            story.Asks.Add(ask);
            return;
        }
        if (person && !told && current is { Finished: false, Stopped.Length: 0 } && current == Work)
        {
            // The person can write while Claude is at work. Longer after its last sign of life, the app was
            // closed or the PC asleep.
            ask.Amid = !midway && utc - current.MovedUtc < TimeSpan.FromMinutes(5);
            if (midway || ask.Amid) current.Next = ask;
        }

        // The app writes each file the person gave as @"path" in front of their words.
        if (person && !button)
        {
            (given, said) = (ask, raw);
            foreach (Match file in Regex.Matches(
                    raw.Length > 20000 ? raw.Substring(0, 20000) : raw,
                    "@\"([^\"\\n]{3,400})\""))
            {
                Give(ask, file.Groups[1].Value);
            }
        }
        Begin(ask);
    }

    private static void Give(Ask ask, string file)
    {
        file = file.Trim();
        if (file.IndexOfAny(new[] { '\\', '/', '.' }) >= 0
            && !ask.Files.Contains(file, StringComparer.OrdinalIgnoreCase))
        {
            ask.Files.Add(file);
        }
    }

    /// <summary>
    /// Many lines look like the person's but come from the app, a helper or a timer. Only the person's own
    /// words count.
    /// </summary>
    private static bool ByPerson(JsonSlice origin, JsonSlice turn, string text)
    {
        if (origin.Exists) return origin["kind"].Is("human");
        if (turn.Exists) return turn.Is("human");
        return !Regex.IsMatch(
            text,
            @"^\s*(<(task-notification|system-reminder|local-command|bash-std|teammate-message|cross-session|agent-message|ci-monitor|side-sessions|scheduled-task|user-prompt-submit-hook)|Caveat: |\[SYSTEM NOTIFICATION|This session is being continued)");
    }

    private static readonly HashSet<string> Housekeeping = new()
    {
        "clear", "compact", "config", "context", "cost", "effort", "exit", "fast", "help", "login", "logout", "mcp",
        "model", "permissions", "plugin", "reload-plugins", "rename", "resume", "rewind", "status", "theme", "usage"
    };

    internal static string CleanPrompt(string text)
    {
        text = Regex.Replace(text, @"<system-reminder>[\s\S]*?(</system-reminder>|$)", "");
        var command = Regex.Match(text, @"<command-name>\s*/?([^<\s]+)\s*</command-name>");
        if (command.Success)
        {
            if (Housekeeping.Contains(command.Groups[1].Value)) return "";
            return $"/{command.Groups[1].Value} {Regex.Match(text, @"<command-args>([\s\S]*?)</command-args>").Groups[1].Value}".Trim();
        }
        text = Regex.Replace(text, @"</?pasted_content[^>]*>", "");
        text = Regex.Replace(text, @"<bash-input>([\s\S]*?)</bash-input>", "! $1");
        text = Regex.Replace(text, @"<(local-command-[a-z]+|bash-stdout|bash-stderr)>[\s\S]*?</\1>", "");
        return Regex.Replace(text.Replace("\r", "").Trim(), @"\n{3,}", "\n\n");
    }

    private static string ButtonName(string raw, string text)
    {
        var tag = Regex.Match(raw, @"^\s*<([a-z-]+?)(?:-command)?>");
        var name = tag.Success ? tag.Groups[1].Value.Replace('-', ' ') : Words.First(text, 80);
        return $"[a button in Claude: {name}]";
    }

    private void Attached(JsonSlice attachment, DateTime utc, long at)
    {
        var type = attachment["type"];
        if (type.Is("queued_command"))
        {
            if (attachment["commandMode"].Is("task-notification")
                || attachment["origin"]["kind"].Is("task-notification"))
            {
                Ended(TextOf(attachment["prompt"], LongText), utc);
            }
            else if (attachment["origin"]["kind"].Is("human"))
            {
                Prompt(attachment["prompt"], attachment["origin"], default, false, true, utc, at);
            }
        }
        else if (type.Is("file") || type.Is("pdf_reference") || type.Is("directory"))
        {
            // When Claude has shortened a conversation, it attaches files it had read itself, even behind the
            // person's words. Theirs are named in the words.
            var file = attachment["filename"].Text(400).TrimEnd('\\', '/');
            if (given == null || file.Length == 0) return;
            var words = said.Replace('/', '\\');
            if (new[]
            {
                file,
                attachment["displayPath"].Text(400).TrimEnd('\\', '/'),
                file.Substring(file.LastIndexOfAny(new[] { '\\', '/' }) + 1)
            }.Any(n => n.Length > 3 && words.IndexOf(n.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase) >= 0))
            {
                Give(given, file);
            }
        }
        else if (type.Is("credential_org"))
        {
            story.Account = attachment["accountUuid"].Text(60) + "/" + attachment["organizationUuid"].Text(60);
        }
    }

    // ---- what Claude said and did

    private void Refused(JsonSlice error, JsonSlice limit, DateTime utc)
    {
        Say();
        var info = limit["rate_limit_info"];
        Stop(
            error.Is("rate_limit") || info.Exists
                ? "stopped by a usage limit"
                : "stopped by a connection or server error",
            utc);
        if (current.Stopped != Ask.ByPerson) current.ResetUtc = Json.FromUnix(info["resetsAt"].Number, false);
    }

    private void Stop(string why, DateTime utc)
    {
        current.MovedUtc = utc;

        // the work had been stopped before; this only met what came after
        if (woken && why != Ask.ByPerson) return;
        current.Stopped = why;
        current.StoppedUtc = utc;
        current.ResetUtc = null;
        since = 0;
    }

    private void Answer(JsonSlice message, DateTime utc)
    {
        JsonSlice content = default, stop = default, use = default;
        var id = "";
        var c = message.Fields;
        while (c.Next())
        {
            if (c.Is("content"))
                content = c.Value;
            else if (c.Is("stop_reason"))
                stop = c.Value;
            else if (c.Is("usage"))
                use = c.Value;
            else if (c.Is("id"))
                id = c.Value.Text(80);
            else if (c.Is("model") && c.Value.Is("<synthetic>"))
                return;
        }
        var held = (use["input_tokens"].Number ?? 0)
            + (use["cache_creation_input_tokens"].Number ?? 0)
            + (use["cache_read_input_tokens"].Number ?? 0)
            + (use["output_tokens"].Number ?? 0);
        if (held > 0) story.HeldTokens = held;
        current.MovedUtc = utc;
        if (!woken)
        {
            current.Stopped = "";
            current.ResetUtc = null;
        }
        if (id != questionIn) current.Question = "";
        foreach (var item in content.Items())
        {
            var type = item["type"];
            if (type.Is("text"))
            {
                var text = Limited(item["text"], LongText).Trim();
                if (text.Length == 0) continue;
                if (words.Length > 0 && id == wordsId)
                {
                    words += "\n\n" + text;
                }
                else
                {
                    Say();
                    words = text;
                    wordsId = id;
                }
                wordsUtc = utc;
                wordsOpen = stop.Is("tool_use");
            }
            // A step in the same message means the words before it were a remark. In a later one (something
            // ended in the background), they were the answer.
            else if (type.Is("tool_use"))
            {
                if (id == wordsId)
                {
                    wordsClose = false;
                    wordsOpen = true;
                }
                Say();
                Use(item["name"].Text(200), item["id"].Text(80), item["input"], utc, id);
            }
        }

        // A turn can end without a word. Then what Claude said last on the way is its answer.
        if (words.Length == 0 && stop.Is("end_turn") && content.Items().Any(i => i["type"].Is("text")))
        {
            if (current.Remarks.LastOrDefault() is { } said && said.AtUtc > current.AnsweredUtc)
            {
                current.Remarks.Remove(said);
                current.Answers.Add(said.Text);
                current.AnsweredUtc = said.AtUtc;
            }
            if (current.Answers.Count > 0) current.Working = false;
        }
        var cut = stop.Is("max_tokens") || stop.Is("model_context_window_exceeded");
        if (cut) Stop("cut off in the middle of a long answer", utc);
        wordsClose = words.Length > 0 && stop.IsString && !cut && !stop.Is("tool_use") && !stop.Is("pause_turn");
    }

    /// <summary>Files the last words: as the answer if they closed the turn, as a remark if a step followed.</summary>
    private void Say(bool ends = false)
    {
        if (words.Length == 0) return;
        if (wordsClose || (ends && !wordsOpen))
        {
            current.Answers.Add(words);
            current.AnsweredUtc = wordsUtc;
            current.Working = false;

            // Claude leaves the last step of its list to the app, which ticks it off when the turn ends.
            if (story.PlanAsk == current.Number
                && story.Plan.Count > 0
                && story.Plan.All(p => p.State != "pending")
                && story.Plan.Count(p => p.State == "in_progress") == 1)
            {
                foreach (var p in story.Plan) p.State = "completed";
            }
        }
        else
        {
            current.Remarks.Add(new Remark { Text = words, AtUtc = wordsUtc });
            if (current.Remarks.Count > KeptRemarks && !Whole) current.Remarks.RemoveAt(0);
            current.Working = true;
        }
        words = "";
        wordsClose = wordsOpen = false;
    }

    /// <summary>What a step asks Twinstance, with the skill or with the command.</summary>
    private static string? Request(string tool, JsonSlice input) =>
        tool == "Skill" ? Regex.IsMatch(input["skill"].Text(80), "(?:^|:)twinstance$") ? input["args"].Text(400) : null
        : tool is "Bash" or "PowerShell"
            && Regex.Match(
                input["command"].Text(800),
                @"\bTwinstance\.exe[""']? work (?:--\S+ )*['""]([\s\S]*?)['""]",
                RegexOptions.IgnoreCase) is { Success: true } m
            ? m.Groups[1].Value
        : null;

    /// <summary>
    /// Steps for the app's own display. They come with nearly every request and say nothing about the work.
    /// </summary>
    private static bool Shows(string tool) =>
        tool is "ToolSearch" or "TodoWrite" or "TaskCreate" or "TaskUpdate" or "TaskList" or "TaskGet"
        || Regex.IsMatch(tool, "^mcp__ccd_(?!.*__(?:start_session|send_message)$)|__(?:update_plan|mark_chapter)$");

    /// <summary>Steps that change nothing.</summary>
    private static bool Looks(string tool) =>
        tool is "Read" or "Grep" or "Glob" or "LS" or "NotebookRead" or "WebSearch" or "WebFetch" or "TaskOutput"
            or "BashOutput" or "Skill" or "AskUserQuestion" or "EnterPlanMode" or "ExitPlanMode"
        || Regex.IsMatch(tool, "^mcp__.*__(?:get|list|read|search|find|query|fetch|view|describe)(?:_|$)");

    private static bool Edits(string tool) => tool is "Edit" or "Write" or "MultiEdit" or "NotebookEdit";

    /// <summary>
    /// A word to Twinstance on the way, and on with the work. The word asks for nothing else, so real steps
    /// after it belong to what was asked before.
    /// </summary>
    private void Resume()
    {
        if (Work is not { Finished: false } work) return;
        current = work;
        current.Stopped = "";
        current.ResetUtc = null;
        since = 0;
    }

    private void Use(string tool, string id, JsonSlice input, DateTime utc, string message)
    {
        var request = Request(tool, input);
        var shows = request == null && Shows(tool);
        var looks = request == null && !shows && Looks(tool);
        var acts = request == null && !shows && !looks;
        if (acts && current.Told && (Edits(tool) || ++since > 2)) Resume();
        if (request != null)
        {
            current.Calls++;
            var kind = Meaning.Kind(request);
            if (kind == Act.Continue)
                current.GoesOn = true;
            else if (kind is not (Act.Take or Act.Read or Act.Find or Act.Unclear))
                current.SmallCalls++;
            if (kind is Act.Share or Act.Stop) current.Shares++;
        }
        else if (acts && woken && current.Stopped != Ask.ByPerson && ++since > 2)
        {
            // it took up the work again
            woken = false;
            current.Stopped = "";
            current.ResetUtc = null;
        }
        current.Working = true;
        current.StepCount++;
        if (shows) current.Shows++;
        if (looks) current.Looks++;
        string text = "", file = "", plan = "", errand = "", command = "";
        switch (tool)
        {
            case "Edit":
            case "Write":
            case "MultiEdit":
            case "NotebookEdit":
                file = input["file_path"].Text(400);
                if (file.Length == 0) file = input["notebook_path"].Text(400);
                text = "edited " + file;
                break;
            case "Bash":
            case "PowerShell":
                text = input["description"].Text(Kept);
                if (text.Length == 0) text = "ran " + input["command"].Text(Kept).Trim().Split('\n')[0];
                if (Whole) command = input["command"].Text(Kept);
                break;
            case "Agent":
            case "Task":
                text = "gave a helper the task: " + input["description"].Text(Kept);
                break;
            case "WebSearch":
                text = "searched the web for " + input["query"].Text(Kept);
                break;
            case "WebFetch":
                text = "read " + input["url"].Text(Kept);
                break;
            case "Skill":
                text = "used the skill " + input["skill"].Text(Kept);
                break;
            case "TodoWrite":
                SetPlan(input["todos"]);
                break;
            case "TaskCreate":
                story.Plan.Add(new PlanItem { Text = input["subject"].Text(Kept), Ask = current });
                story.PlanIn = current;
                break;
            case "TaskUpdate":
                if (int.TryParse(input["taskId"].Text(10), out var n)
                    && n >= 1
                    && n <= story.Plan.Count
                    && input["status"].IsString)
                {
                    story.Plan[n - 1].State = input["status"].Text(20);
                }
                break;
            case "ExitPlanMode":
                plan = input["plan"].Text(LongText);
                if (plan.Length > 0) current.Question = "Is this plan right?\n" + plan;
                break;
            case "AskUserQuestion":
                current.Question = string.Join(
                    "\n",
                    input["questions"].Items()
                        .Select(q =>
                            q["question"].Text(600)
                            + (string.Join(
                                " / ",
                                q["options"].Items().Select(o => o["label"].Text(80))) is { Length: > 0 } or
                                ? $" ({or})"
                                : "")));
                break;
            case "Monitor":
                errand = "watching " + input["description"].Text(Kept);
                break;
            case "Workflow":
                text = "started a workflow";
                break;
            case "Read":
            case "Grep":
            case "Glob":
            case "LS":
            case "ToolSearch":
            case "TaskOutput":
            case "BashOutput":
                break;
            default:
                if (tool.EndsWith("__update_plan", StringComparison.Ordinal))
                {
                    UpdatePlan(input);
                }
                else if (tool.StartsWith("mcp__", StringComparison.Ordinal))
                {
                    text = "used "
                        + tool.Substring(tool.LastIndexOf("__", StringComparison.Ordinal) + 2).Replace('_', ' ');
                }
                break;
        }
        Step? step = null;
        if (request != null) text = "";
        if (text.Length > 0)
        {
            if (current.Steps.Count > 0
                && current.Steps[current.Steps.Count - 1] is var previous
                && previous.Text == text
                && previous.Command == command)
            {
                step = previous;
                step.Times++;
                step.AtUtc = utc;
            }
            else
            {
                current.Steps.Add(step = new Step { Text = text, Command = command, AtUtc = utc });
                if (current.Steps.Count > KeptSteps && !Whole) current.Steps.RemoveAt(0);
            }
        }
        if (id.Length > 0) open[id] = (step, file, plan, errand.Length > 0 ? errand : text);
        if (tool == "AskUserQuestion" || plan.Length > 0)
        {
            question = id;
            questionIn = message;
        }
    }

    /// <summary>What the person wrote when they refused a step. Claude goes on with that.</summary>
    private static string Refusal(string text)
    {
        const string mark = "To tell you how to proceed, the user said:";
        var at = text.IndexOf(mark, StringComparison.Ordinal);
        return at > 0 && text.StartsWith("The user doesn't want to proceed", StringComparison.Ordinal)
            ? CleanPrompt(text.Substring(at + mark.Length))
            : "";
    }

    private void Results(JsonSlice content, JsonSlice result, DateTime utc, long at)
    {
        var said = "";
        JsonSlice answers = default, diff = default, output = default, away = default;
        var runs = false;
        var r = result.Fields;
        current.MovedUtc = utc;
        while (r.Next())
        {
            if (r.Is("answers"))
            {
                answers = r.Value;
            }
            else if (r.Is("bashEditDiff"))
            {
                diff = r.Value;
            }
            else if (r.Is("stdout"))
            {
                output = r.Value;
            }
            else if (r.Is("backgroundTaskId"))
            {
                away = r.Value;
                runs = true;
            }
            else if (r.Is("taskId") || r.Is("agentId"))
            {
                away = r.Value;
            }
            else if (r.Is("isAsync"))
            {
                runs |= r.Value.IsTrue;
            }
            else if (r.Is("runId") || r.Is("persistent"))
            {
                runs = true;
            }
            else if (r.Is("task_id"))
            {
                story.Errands.Remove(r.Value.Text(80));
            }
        } // Claude ended it itself
        foreach (var item in content.Items())
        {
            var id = item["tool_use_id"].Text(80);
            if (id == question) current.Question = "";
            var failed = item["is_error"].IsTrue;
            if (failed && said.Length == 0) said = Refusal(TextOf(item["content"], LongText));
            if (!open.TryGetValue(id, out var use)) continue;
            open.Remove(id);
            if (use.Plan.Length > 0 && failed)
            {
                current.Remarks.Add(new Remark
                {
                    Text = "A plan that the person did not agree to: " + use.Plan,
                    AtUtc = utc
                });
            }
            if (use.File.Length > 0 && !failed) Edited(use.File, utc);
            if (use.Plan.Length > 0 && !failed)
                story.Agreed.Add(new Choice { Answer = use.Plan, AtUtc = utc, Ask = current });
            if (runs && !failed && away.Text(80) is { Length: > 0 } job)
            {
                story.Errands[job] = new Errand
                {
                    Text = use.Errand.Length > 0 ? use.Errand : "a step",
                    SinceUtc = utc,
                    Step = use.Step,
                    Ask = current
                };
            }
            if (use.Step == null) continue;
            use.Step.Failed = failed;
            use.Step.State = !failed && runs ? "in the background, no result yet" : "";
            use.Step.Output =
                failed ? TextOf(item["content"], Kept).Trim().Split('\n')[0]
                : runs || use.File.Length > 0 ? ""
                : Words.Verdict(output.Tail(2000));
        }
        if (answers.Exists)
        {
            var c = answers.Fields;
            while (c.Next())
            {
                story.Choices.Add(new Choice
                {
                    AtUtc = utc,
                    Ask = current,
                    Question = c.Key,
                    Answer = c.Value.IsString
                        ? c.Value.Text(Kept)
                        : string.Join(", ", c.Value.Items().Select(v => v.Text(200)))
                });
            }
        }
        if (diff.Exists) Changed(diff, utc);
        if (said.Length > 0)
        {
            Say();
            Begin(new Ask
            {
                Number = Next,
                AtUtc = utc,
                MovedUtc = utc,
                Text = said,
                Place = at,
                Midway = story.Asks.Count > 0
            });
        }
    }

    private void Changed(JsonSlice diff, DateTime utc)
    {
        foreach (var file in diff["files"].Items()) Edited(file["filePath"].Text(400), utc);
        foreach (var file in diff["changedFiles"].Items()) Edited(file.Text(400), utc);
    }

    private void Edited(string file, DateTime utc)
    {
        // Throwaway files are no part of the work. The project itself may lie in such a place, so its own
        // folder is left out of the look.
        var home = story.Folder.TrimEnd('\\') + "\\";
        var place = home.Length > 1 && file.StartsWith(home, StringComparison.OrdinalIgnoreCase)
            ? file.Substring(home.Length - 1)
            : file;
        if (file.Length == 0
            || file.Any(char.IsControl)
            || Regex.IsMatch(
                place,
                @"\\AppData\\Local\\Temp\\|\\\.claude\\(plans|projects|dev-mods)\\|\\scratchpad\\",
                RegexOptions.IgnoreCase))
        {
            return;
        }
        if (!story.Files.TryGetValue(file, out var use)) story.Files[file] = use = new FileUse();
        use.Edits++;
        use.LastUtc = utc;
        current.Edits.Add(file);
    }

    private void SetPlan(JsonSlice items)
    {
        if (!items.IsList) return;
        var old = story.Plan.ToList();
        story.Plan.Clear();
        story.PlanIn = current;
        foreach (var item in items.Items())
        {
            var text = item["content"].Text(Kept);
            story.Plan.Add(new PlanItem
            {
                Text = text,
                State = item["status"].Text(20),
                Ask = old.FirstOrDefault(p => p.Text == text)?.Ask ?? current
            });
        }
    }

    /// <summary>The step list of Claude Desktop is sent whole once, and then only as changes to it.</summary>
    private void UpdatePlan(JsonSlice input)
    {
        if (input["items"].IsList)
        {
            SetPlan(input["items"]);
            return;
        }
        story.PlanIn = current;
        var plan = story.Plan;

        void Set(double? number, string state)
        {
            if (number is >= 1 && number <= plan.Count) plan[(int)number - 1].State = state;
        }

        if (input["advance"].IsTrue)
        {
            foreach (var p in plan.Where(p => p.State == "in_progress")) p.State = "completed";
            if (plan.FirstOrDefault(p => p.State == "pending") is { } next) next.State = "in_progress";
        }
        foreach (var done in input["done"].Items()) Set(done.Number, "completed");
        Set(input["start"].Number, "in_progress");
    }

    /// <summary>Claude's own summary without the sentences around it that are meant for Claude.</summary>
    internal static string CleanSummary(string text)
    {
        text = text.Replace("\r", "");
        var from = text.IndexOf("Summary:", StringComparison.Ordinal);
        if (from >= 0 && from < 1200)
            text = text.Substring(from + 8);
        else
            text = Regex.Replace(text, @"^This session is being continued[^\n]*\n+", "");
        text = Regex.Replace(text, @"<system-reminder>[\s\S]*?</system-reminder>", "");
        var tail = Regex.Match(
            text,
            @"\n(If you need specific details from before compaction|Continue the conversation from where it left off|Please continue the conversation from where)",
            RegexOptions.RightToLeft);
        return (tail.Success ? text.Substring(0, tail.Index) : text).Trim();
    }
}
