using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Twinstance.Core;

/// <summary>
/// Answers what conversations ask: go on with other work, look something up, share, notes and tasks. Everything is read
/// from Claude's files and kept in Twinstance's own folder. It never writes into Claude's files, starts no
/// conversation and calls no model.
/// </summary>
internal sealed partial class WorkDesk
{
    private const int Page = 22000;
    private readonly Func<List<InstanceState>> states;
    private readonly InstanceStore store;
    private readonly UsageReader usage;
    private readonly SemaphoreSlim one = new(1);
    private readonly Dictionary<string, string> mails = new();
    private readonly Dictionary<string, (Consent Shown, Task<bool> Answer)> asking = new();
    public AppEnv Env { get; }
    public Conversations List { get; }
    public Sharing Sharing { get; }

    /// <summary>
    /// Shows the permission window. The answer is true if the person allowed it; the choice is then in the
    /// question.
    /// </summary>
    public Func<Consent, Task<bool>>? Ask;

    public WorkDesk(AppEnv env, InstanceStore store, UsageReader usage, Func<List<InstanceState>> states)
    {
        Env = env;
        this.store = store;
        this.usage = usage;
        this.states = states;
        List = new Conversations(env);
        Sharing = new Sharing(env, List.Projects);
        Sharing.Ended += () => CleanUp(TimeSpan.Zero);
    }

    /// <summary>The side that asks: its account, its conversation if Claude's list has it, and its project.</summary>
    private sealed class Asker
    {
        public string Key = "", Folder = "", Project = "", In = "";
        public Conversation? Item;
    }

    public List<Conversation> All() => List.All(states().Select(s => s.Instance));

    public async Task<string> AnswerAsync(WorkRequest r)
    {
        try
        {
            Sharing.Retry();
            if (owed.Count > 0) CleanUp(TimeSpan.FromDays(7));
            if (Sharing.Unread.Length > 0 && r.Kind != "panel")
            {
                return "Twinstance cannot read its own list of permissions, notes and tasks right now, because "
                    + "another program holds the file. Nothing was read, shared or changed. Try again in a moment.";
            }
            var text = await AskAsync(r).ConfigureAwait(false);
            return r.Kind == "panel" || Sharing.Unsaved.Length == 0
                ? text
                : text
                    + $"\n\nBut Twinstance could not save its permissions, notes and tasks ({Sharing.Unsaved}). "
                    + "Until it can, this change is lost when Twinstance closes. Tell the person.";
        }
        catch (Exception e)
        {
            // the conversation must get an answer in any case
            Log.Write("Shared work failed: " + e);
            return "Twinstance could not do that: " + e.Message;
        }
    }

    private async Task<string> AskAsync(WorkRequest r)
    {
        // just started
        for (var n = 0; n < 100 && states().Count == 0; n++) await Task.Delay(100).ConfigureAwait(false);
        await one.WaitAsync().ConfigureAwait(false);
        Consent? question = null;
        string text;
        try
        {
            text = Answer(r, null, out question);
        }
        finally
        {
            one.Release();
        }
        if (question == null) return text;
        if (await Permit(question, r.Patience).ConfigureAwait(false) is { Length: > 0 } no) return no;
        await one.WaitAsync().ConfigureAwait(false);
        try
        {
            return question.Offered ? Shared(question) : Answer(r, question.Item, out _);
        }
        finally
        {
            one.Release();
        }
    }

    /// <summary>
    /// Asks the person. Empty if they allowed it, else what to tell the conversation. Without an answer in
    /// time the window stays, and a later answer still counts.
    /// </summary>
    private async Task<string> Permit(Consent question, int patience)
    {
        var nothing = question.Offered ? "shared" : "read";
        var shown = question;
        Task<bool>? answer = null;
        var key = question.Key; // taken now, as the person can still choose something else in the window
        if (Ask is { } ask)
        {
            lock (asking)
            {
                // A conversation wants one thing at a time. A window about what it asked before would only confuse.
                foreach (var old in asking.Where(a => a.Key != key).Select(a => a.Value.Shown).ToList())
                    if (question.From.Any(old.From.Remove) && old.From.Count == 0) old.Gone.Cancel();
                if (asking.TryGetValue(key, out var open) && !open.Shown.Gone.IsCancellationRequested)
                {
                    (shown, answer) = open;
                    shown.From.UnionWith(question.From);
                }
                else
                {
                    asking[key] = (
                        question,
                        answer = Task.Run(async () =>
                        {
                            try
                            {
                                var yes =
                                    await ask(question).ConfigureAwait(false) && !question.Gone.IsCancellationRequested;
                                if (yes) Allow(question);
                                return yes;
                            }
                            finally
                            {
                                lock (asking)
                                {
                                    if (asking.TryGetValue(key, out var now) && now.Shown == question)
                                        asking.Remove(key);
                                }
                            }
                        }));
                }
            }
        }
        if (answer == null || await Task.WhenAny(answer, Task.Delay(patience * 1000)).ConfigureAwait(false) != answer)
        {
            return "Twinstance is asking the person for permission in a window of its own, and they have not "
                + "answered yet. Tell them to look for that window. "
                + (question.Offered
                    ? "It is shared as soon as they click Allow there; nothing has to be repeated."
                    : "After they click Allow, run the same request again.");
        }
        (question.Reader, question.Reach, question.BothWays) = (shown.Reader, shown.Reach, shown.BothWays);
        if (await answer.ConfigureAwait(false)) return "";
        return shown.Stopped
            ? $"Sharing was stopped while the question was open, so it was taken back and nothing was {nothing}."
            : shown.Gone.IsCancellationRequested
                ? "This conversation asked something else after this, so that question was taken back and "
                    + $"nothing was {nothing}."
            : $"The person did not allow it, so nothing was {nothing}. Do not ask again unless they bring it up.";
    }

    /// <summary>
    /// Takes back open questions for the person that offer what was stopped just now. A click there would
    /// give it again.
    /// </summary>
    private int TakeBack(Func<Consent, bool> which)
    {
        lock (asking)
        {
            var some = asking.Values
                .Select(a => a.Shown)
                .Where(q => !q.Gone.IsCancellationRequested && which(q))
                .ToList();
            foreach (var q in some)
            {
                q.Stopped = true;
                q.Gone.Cancel();
            }
            return some.Count;
        }
    }

    internal void Allow(Consent q)
    {
        if (q.Given == Reach.Conversation)
        {
            if (q.Item != null)
            {
                Sharing.Allow(new Grant
                {
                    Owner = q.Owner,
                    Reader = q.Reader,
                    Project = q.Item.Root,
                    Conversation = q.Item.Id,
                    Title = q.Item.Title
                });
            }
            return;
        }
        var project = q.Given == Reach.Everything ? "" : q.Project; // without a folder it is for every project
        Sharing.Allow(new Grant { Owner = q.Owner, Reader = q.Reader, Project = project });
        if (q.BothWays) Sharing.Allow(new Grant { Owner = q.Reader, Reader = q.Owner, Project = project });
    }

    // ---- names

    /// <summary>What to call an account: the Claude it is signed in to, else its e-mail address.</summary>
    public string Name(string key)
    {
        var id = key.Split('/')[0];
        var all = states();
        if (all.Where(s => s.Account?.Key == key).OrderByDescending(s => s.SignedIn).FirstOrDefault() is { } shown)
            return shown.Instance.Title;

        // The same sign-in can belong to a private and a company organisation; Claude keeps their work apart,
        // and so does this.
        return (Mail(key) is { Length: > 0 } mail
            ? mail
            : $"another account (…{id.Substring(Math.Max(0, id.Length - 4))})")
            + (all.Any(s => s.Account?.Id == id) ? " in another organisation" : "");
    }

    /// <summary>The name with the e-mail address, for questions where a mix-up would matter.</summary>
    public string Full(string key) =>
        Name(key) is var name && Mail(key) is { Length: > 0 } mail && !name.StartsWith(mail, StringComparison.Ordinal)
            ? $"{name} ({mail})"
            : name;

    /// <summary>
    /// Whether an account is signed in to one of the Claudes now. On a PC that several people use, that tells
    /// whose work the person here can see anyway.
    /// </summary>
    // after a sign-out, Claude's settings still name the account
    public bool SignedIn(string key) =>
        key.Split('/')[0] is { Length: > 0 } id && states().Any(s => s.SignedIn && s.Account!.Id == id);

    /// <summary>
    /// Whether Twinstance's own windows show what a conversation is about: to its own account, and to one it
    /// was shared with.
    /// </summary>
    public bool Shown(Conversation c) =>
        SignedIn(c.Owner)
        || Sharing.Grants.Any(g => g.Owner == c.Owner && SignedIn(g.Reader) && Sharing.May(g.Reader, c));

    /// <summary>The same for an account's notes and tasks in a project.</summary>
    public bool Shown(string owner, string project) =>
        SignedIn(owner)
        || Sharing.Grants.Any(g => g.Owner == owner && SignedIn(g.Reader) && Sharing.May(g.Reader, owner, project));

    /// <summary>The names of the accounts that may read a conversation besides its own.</summary>
    public List<string> ReadersOf(Conversation c) => Sharing.Grants
        .Where(g => g.Owner == c.Owner && Sharing.May(g.Reader, c))
        .Select(g => Name(g.Reader))
        .Distinct()
        .ToList();

    public string Mail(string key)
    {
        var id = key.Split('/')[0];
        if (states().FirstOrDefault(s => s.Account?.Id == id && s.Email.Length > 0) is { } s) return s.Email;
        lock (mails)
        {
            if (!mails.TryGetValue(id, out var mail))
            {
                mails[id] = mail = states()
                    .Select(x => usage.FindEmail(x.Folder, new Account { Id = id }))
                    .FirstOrDefault(m => m != null)
                    ?? "";
            }
            return mail;
        }
    }

    /// <summary>Every account known on this PC: signed in now, or with conversations in one of the folders.</summary>
    public List<string> Accounts(IEnumerable<Conversation> all) => states()
        .Where(s => s.Account is { Id.Length: > 0, Org.Length: > 0 })
        .Select(s => s.Account!.Key)
        .Concat(all.Select(c => c.Owner))
        .Distinct()
        .ToList();

    // ---- requests

    private Asker Who(WorkRequest r, List<Conversation> all)
    {
        // Claude's own list says whose conversation this is; the variables are only used until it is in the list.
        var item = all.FirstOrDefault(c => c.Id == r.Conversation) ?? all.FirstOrDefault(c => c.FileId == r.File);
        var folder = r.Folder.Length > 0 ? r.Folder : item?.Folder ?? "";
        return new Asker
        {
            Item = item,
            In = item?.Id ?? (r.Conversation.Length > 0 ? r.Conversation : r.File),
            Key = item?.Owner
                ?? (Regex.IsMatch(r.Account + r.Org, "^[0-9A-Za-z-]{8,}$") && r.Account.Length > 0 && r.Org.Length > 0
                    ? r.Account + "/" + r.Org
                    : ""),
            Folder = folder,
            Project = List.Projects.Root(folder)
        };
    }

    /// <param name="allowed">The conversation the person just gave permission for, when the request is
    /// answered a second time.</param>
    private string Answer(WorkRequest r, Conversation? allowed, out Consent? question)
    {
        question = null;
        var all = All();
        var me = Who(r, all);
        if (r.Kind == "panel") return Panel(me, all);
        var names = new Names(states(), all, Accounts(all), Mail, me.Key);
        var doubt = "";

        // A slip of the finger is mended only if the words are not plain as they are. Then it counts before any guess.
        var say = Slips.Mended(r.Say, names.Words, all.SelectMany(c => Tokens(c.Title)));

        // nobody has the mistyped one, so it is not plain
        static string Address(string text) => Regex.Match(text, @"\S+@\S+").Value;
        if (say != r.Say
            && Address(say) == Address(r.Say)
            && Understood(me, all, names, r.Say, allowed, true, ref doubt, out question) is { } plain)
        {
            return plain;
        }
        doubt = "";
        if (Understood(me, all, names, say, allowed, false, ref doubt, out question) is { } answer)
            return answer;

        // Free words can still name a conversation: "/twinstance the login page".
        if (doubt.Length == 0
            && !Meaning.HasLimit(say)
            && !Meaning.Speaks(say)
            && (allowed != null
                ? new Picked { Item = allowed, Named = true }
                : Pick(me, all, names, say, false)) is { Item: { } c, Named: true } picked)
        {
            return Go(me, all, c, say, picked.Note, allowed != null, out question);
        }
        return Help(
            doubt.Length > 0
                ? $"Nothing was changed: {doubt}. "
                : $"Twinstance does not know for sure what \"{Words.First(r.Say, 80)}\" asks for. ");
    }

    /// <summary>The answer to words that are plain, or null with the reason why they are not.</summary>
    /// <param name="sure">Nothing may be guessed: every word has to be understood.</param>
    private string? Understood(
        Asker me,
        List<Conversation> all,
        Names names,
        string say,
        Conversation? allowed,
        bool sure,
        ref string doubt,
        out Consent? question)
    {
        question = null;
        foreach (var m in Meaning.Of(say))
        {
            if (sure
                && (m.Wide
                    || (m.Number == 0 && m.Act is Act.Take or Act.Done or Act.Drop or Act.Forget)
                    || (m.Why.Length > 0 && Slips.Mended(m.Why, names.Words) != m.Why)))
            {
                continue;
            }

            // "Share this so Client A can read it": a reason with a name in it says with whom, so it cannot
            // be left out.
            var why = m.Why;
            if (why.Length > 0 && (names.In(ref why) != null || names.Mentioned(why)))
            {
                if (doubt.Length == 0)
                    doubt = $"{Odd}\"{Words.First(m.Why.Trim(), 80)}\" says about who may read it";
                continue;
            }

            // A sentence about sharing counts only if the accounts and the work in it are known. If not, the
            // next way to read the words is tried.
            var answer = m.Act switch
            {
                Act.Continue => Continue(me, all, names, m, allowed, sure, ref doubt, out question),
                Act.Share => Share(me, all, names, m, allowed, sure, ref doubt, out question),
                Act.Stop => Stop(me, all, names, m, ref doubt),
                Act.Read => Gives(names, m, ref doubt)
                    ? null
                    : Read(me, all, names, m.Rest, allowed, sure, out question),
                Act.Find => Find(me, all, m.Rest),
                Act.List => Contents(me, all),
                Act.Status => Status(me, all),
                Act.Note or Act.Notes or Act.Forget => Notes(me, m),
                Act.Help => Help(""),
                Act.Unclear => null,
                _ => Tasks(me, m),
            };
            if (answer != null) return answer;
        }
        return null;
    }

    /// <summary>"Show this to Claude 2 when I am away" is no wish to look at something of Claude 2.</summary>
    private static bool Gives(Names names, Meaning m, ref string doubt)
    {
        var rest = m.Rest;
        if (!m.Direct
            || names.In(ref rest) is not { Of: false, Before: not ("from" or "of" or "by" or "in" or "on" or "at") } to)
        {
            return false;
        }
        if (doubt.Length == 0) doubt = $"{Odd}{to.Name} has to do with it in \"{Words.First(m.Rest, 80)}\"";
        return true;
    }

    private static string Help(string why) =>
        why
        + "These are the requests it knows; use the one that fits what the person wants, and if that is not "
        + "plain, ask them:\n"
        + "- `continue [from Claude 1] [words of the title]`: "
        + "go on here with work of another account in this project\n"
        + "- `list`, `status`: the work in this project, and who is working now\n"
        + "- `read CODE [turn 3 | turn 3 steps | requests | decisions | summary | files | pictures]`, `find "
        + "\"words\"`: look something up in it\n"
        + "- `share [conversation | project | everything | CODE] [with Claude 2]`, `stop [with Claude 2]`: "
        + "let another account read this work, or end that\n"
        + "- `note TEXT`, `notes`, `forget 2`: what every account should know about this project\n"
        + "- `tasks`, `add TEXT`, `take 2`, `done 2 RESULT`, `drop 2`: split work between conversations";

    /// <summary>The project's conversations except the one that asks, most recent first.</summary>
    private List<Conversation> Here(Asker me, List<Conversation> all) =>
        all.Where(c => c != me.Item && c.Id != me.In && List.Projects.Same(c.Root, me.Project)).ToList();
}
