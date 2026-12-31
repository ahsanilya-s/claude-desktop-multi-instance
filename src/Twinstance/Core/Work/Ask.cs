using System;
using System.Collections.Generic;
using System.Linq;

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
    /// Only a request to Twinstance, in words that ask for nothing else. Whoever goes on with the conversation wants
    /// what was asked before it. Work in which Claude asked Twinstance something on the way is not one.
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
