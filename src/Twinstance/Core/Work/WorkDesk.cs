using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Twinstance.Core;

/// <summary>
/// What a conversation sends when the person asked for shared work. It is made from Claude's own variables
/// and the person's words.
/// </summary>
internal sealed class WorkRequest
{
    /// <summary>"say" for words, "panel" for the figures behind the panel in Claude.</summary>
    public string Kind = "say", Say = "", Folder = "", Conversation = "", File = "", Account = "", Org = "";

    /// <summary>How long the asking side can wait for the person, in seconds.</summary>
    public int Patience = 90;

    public string Write() => new System.Web.Script.Serialization.JavaScriptSerializer
    {
        MaxJsonLength = int.MaxValue
    }.Serialize(new Dictionary<string, object>
    {
        ["kind"] = Kind,
        ["say"] = Say,
        ["folder"] = Folder,
        ["conversation"] = Conversation,
        ["file"] = File,
        ["account"] = Account,
        ["org"] = Org,
        ["patience"] = Patience
    });

    public static WorkRequest? Read(string text) => Json.ParseObject(text) is { } m
        ? new WorkRequest
        {
            Kind = m.Text("kind", "say"),
            Say = m.Text("say"),
            Folder = m.Text("folder"),
            Conversation = m.Text("conversation"),
            File = m.Text("file"),
            Account = m.Text("account"),
            Org = m.Text("org"),
            Patience = (int)Math.Max(1, Math.Min(600, m.Number("patience") ?? 90)),
        }
        : null;
}

internal enum Reach { Conversation, Project, Everything }

/// <summary>A permission the person is asked for, in a window of Twinstance. Only a click there can give it.</summary>
internal sealed class Consent
{
    public string Owner = "", Project = "";
    public Conversation? Item;

    /// <summary>Who would read. Empty if the person still has to choose one of <see cref="Readers"/>.</summary>
    public string Reader = "";
    public List<string> Readers = new();

    /// <summary>The owner's side asked (share), not the reader's (continue).</summary>
    public bool Offered;
    public Reach Reach = Reach.Project;
    public bool BothWays;

    /// <summary>The person said "only": then they are told who else may read it.</summary>
    public bool Only;

    /// <summary>
    /// The conversations that wait for the answer. If each of them has asked something else meanwhile, the
    /// question is taken back. Also if the sharing it offers was stopped.
    /// </summary>
    public readonly HashSet<string> From = new();
    public readonly CancellationTokenSource Gone = new();
    public bool Stopped;

    /// <summary>
    /// What a click on Allow gives. A conversation without a folder has no project, and that must never turn
    /// into all projects.
    /// </summary>
    public Reach Given => Reach == Reach.Project && Project.Length == 0 ? Reach.Conversation : Reach;
    public string Key => $"{Owner}|{Reader}|{string.Join(",", Readers)}|{Project}|{Item?.Id}|{Offered}|{Reach}";
}

/// <summary>
/// Answers what conversations ask: go on with other work, look something up, share, notes and tasks. Everything is read
/// from Claude's files and kept in Twinstance's own folder. It never writes into Claude's files, starts no
/// conversation and calls no model.
/// </summary>
internal sealed class WorkDesk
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
                return "Twinstance cannot read its own list of permissions, notes and tasks right now, because another program holds the file. Nothing was read, shared or changed. Try again in a moment.";
            var text = await AskAsync(r).ConfigureAwait(false);
            return r.Kind == "panel" || Sharing.Unsaved.Length == 0
                ? text
                : text
                    + $"\n\nBut Twinstance could not save its permissions, notes and tasks ({Sharing.Unsaved}). Until it can, this change is lost when Twinstance closes. Tell the person.";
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
            return "Twinstance is asking the person for permission in a window of its own, and they have not answered yet. Tell them to look for that window. "
                + (question.Offered
                    ? "It is shared as soon as they click Allow there; nothing has to be repeated."
                    : "After they click Allow, run the same request again.");
        }
        (question.Reader, question.Reach, question.BothWays) = (shown.Reader, shown.Reach, shown.BothWays);
        if (await answer.ConfigureAwait(false)) return "";
        return shown.Stopped
            ? $"Sharing was stopped while the question was open, so it was taken back and nothing was {nothing}."
            : shown.Gone.IsCancellationRequested
                ? $"This conversation asked something else after this, so that question was taken back and nothing was {nothing}."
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
        + "These are the requests it knows; use the one that fits what the person wants, and if that is not plain, ask them:\n"
        + "- `continue [from Claude 1] [words of the title]`: go on here with work of another account in this project\n- `list`, `status`: the work in this project, and who is working now\n- `read CODE [turn 3 | turn 3 steps | requests | decisions | summary | files | pictures]`, `find \"words\"`: look something up in it\n"
        + "- `share [conversation | project | everything | CODE] [with Claude 2]`, `stop [with Claude 2]`: let another account read this work, or end that\n- `note TEXT`, `notes`, `forget 2`: what every account should know about this project\n- `tasks`, `add TEXT`, `take 2`, `done 2 RESULT`, `drop 2`: split work between conversations";

    /// <summary>The project's conversations except the one that asks, most recent first.</summary>
    private List<Conversation> Here(Asker me, List<Conversation> all) =>
        all.Where(c => c != me.Item && c.Id != me.In && List.Projects.Same(c.Root, me.Project)).ToList();

    // ---- go on with other work

    private string? Continue(
        Asker me,
        List<Conversation> all,
        Names names,
        Meaning m,
        Conversation? allowed,
        bool sure,
        ref string doubt,
        out Consent? question)
    {
        // What the person said yes to is what is read, even if another conversation became the newest meanwhile.
        question = null;
        var picked = allowed != null
            ? new Picked { Item = allowed, Sure = true }
            : Pick(me, all, names, m.Rest, m.Others);
        if (sure && !picked.Sure) return null;
        if (picked.Item is { } c)
            return Go(me, all, c, m.Rest + " " + m.Text, picked.Note, allowed != null, out question);
        if (!m.Others) return picked.Note;
        if (doubt.Length == 0) doubt = picked.Note.TrimEnd('.');
        return null;
    }

    private string Go(
        Asker me,
        List<Conversation> all,
        Conversation c,
        string words,
        string note,
        bool asked,
        out Consent? question)
    {
        if (!Permitted(me, c, asked, out question, out var no)) return no;
        if (List.Read(c) is not { } story)
            return $"The text of \"{c.Title}\" is no longer on this PC. Claude deletes old conversation files after a while.";
        var input = Input(me, c, story, all);
        var before =
            Sharing.Readings.LastOrDefault(x => x.ReaderIn == me.In && x.Conversation == c.Id && x.What == "brief");
        if (Later(me, all, c).FirstOrDefault() is { } o)
        {
            note = (note.Length > 0 ? note + "\n" : "")
                + "This work was already taken up in another conversation, which went on with it: "
                + Line(me, o, input.NowUtc).Substring(2);
        }
        input.Note = note;
        var text =
            me.In.Length > 0
                && before != null
                && before.UpToUtc != default
                && !Regex.IsMatch(words, @"\b(again|whole|full)\b", RegexOptions.IgnoreCase)
                ? Brief.News(input, before.UpToUtc)
                : Brief.Make(input);
        Record(me, c, "brief", text, story.LastUtc.AddSeconds(1));
        return text;
    }

    private BriefInput Input(Asker me, Conversation c, Story story, List<Conversation> all)
    {
        var i = new BriefInput
        {
            Item = c,
            Story = story,
            Owner = Name(c.Owner),
            Folder = me.Folder,
            SameAccount = c.Owner == me.Key,
            SameProject = List.Projects.Same(c.Root, me.Project),
            Open = IsOpen(c),
            Notes = Sharing.NotesFor(me.Key, c.Root),
            Jobs = Sharing.JobsFor(me.Key, c.Root).Where(j => !j.Done).ToList()
        };

        // Work can pass through several accounts. What it was handed over from says what it is all about.
        var earlier = Sharing.Readings
            .Where(x =>
                x.ReaderIn == c.Id
                && x.What == "brief"
                && x.Conversation != c.Id
                && all.Any(o => o.Id == x.Conversation))
            .GroupBy(x => x.Conversation)
            .Select(g => g.Last())
            .OrderByDescending(x => x.AtUtc)
            .ToList();
        foreach (var from in earlier.Take(2))
        {
            if (all.FirstOrDefault(o => o.Id == from.Conversation) is { } o)
            {
                i.Before.Add(
                    !Sharing.May(me.Key, o)
                        ? $"- A conversation of {Name(o.Owner)} that is not shared with this account. `continue {o.Code}` asks the person."
                        : $"- \"{o.Title}\" of {Name(o.Owner)} (`read {o.Code}`).{(List.Read(o) is { } s ? Brief.Wanted(s, from.AtUtc) : "")}");
            }
        }
        if (earlier.Count > 2) i.Before.Add($"- Before those it went on from {earlier.Count - 2} more.");
        var others = Here(me, all)
            .Where(o => o != c && !o.Archived && i.NowUtc - o.LastUtc < TimeSpan.FromDays(14))
            .ToList();
        i.Others.AddRange(others.Take(3).Select(o => Line(me, o, i.NowUtc)));
        if (others.Count > 3) i.Others.Add($"- {others.Count - 3} more in the last two weeks: `list`");
        return i;
    }

    /// <summary>Whether the Claude a conversation was held in is open, so that it can still be at work.</summary>
    private bool IsOpen(Conversation c) => states().Any(s => s.Instance == c.Instance && s.Open);

    private string Line(Asker me, Conversation c, DateTime now)
    {
        var who = c.Owner == me.Key ? "this account" : Name(c.Owner);
        var when = List.Active(c) ? "active now" : Ago(c.LastUtc, now);

        // A title can say a lot, so it is only shown to accounts that may read the conversation.
        return Sharing.May(me.Key, c)
            ? $"- `{c.Code}` \"{c.Title}\" - {who}, {when}{(c.Detail.Length > 0 ? ": " + Words.Cut(c.Detail, 120) : "")}"
            : $"- `{c.Code}` a conversation of {who}, {when}, not shared with this account (`continue {c.Code}` asks the person)";
    }

    private static string Ago(DateTime utc, DateTime now)
    {
        var m = (now - utc).TotalMinutes;
        return m < 2
            ? "just now"
            : m < 90 ? $"{m:0} min ago"
            : m < 48 * 60 ? $"{m / 60:0} h ago"
            : $"{m / 1440:0} days ago";
    }

    /// <summary>Whether it may be read. If not, the question for the person, or the reason why not.</summary>
    private bool Permitted(Asker me, Conversation c, bool asked, out Consent? question, out string no)
    {
        question = null;
        no = "";
        if (Sharing.May(me.Key, c)) return true;
        if (me.Key.Length == 0)
        {
            no = "Twinstance could not tell which account this conversation belongs to, so it cannot check the permission and read nothing.";
        }
        else if (asked)
        {
            no = "That conversation is still not shared with this account.";
        }
        else
        {
            // what was asked for, and no more unless the person chooses it
            question = new Consent
            {
                Owner = c.Owner,
                Reader = me.Key,
                Item = c,
                Project = c.Root,
                Reach = Reach.Conversation
            };
            if (me.In.Length > 0) question.From.Add(me.In);
        }
        return false;
    }

    private void Record(Asker me, Conversation c, string what, string text, DateTime upTo = default)
    {
        if (c.Owner != me.Key || what == "brief")
        {
            Sharing.Read(new Reading
            {
                AtUtc = DateTime.UtcNow,
                UpToUtc = upTo,
                Reader = me.Key,
                ReaderIn = me.In,
                Owner = c.Owner,
                Conversation = c.Id,
                Title = c.Title,
                What = what,
                Tokens = Words.Tokens(text.Length)
            });
        }
    }

    // ---- which conversation the words mean

    /// <summary>Words that say nothing about a title.</summary>
    private static readonly HashSet<string> Small = new(
        ("a an the this that these those it its is are was were be been being am do does did done doing has have had having will would can could should shall may might must i me my mine we us our ours you your yours he him his she her hers they them their who whom whose what which when where why how here there then now again also too just only still yet already and or but not no nor so as at by for from in into of off on onto over out to up down with within about after before between through than both all any each every some other others another same such own one ones two three once twice first second third last latest newest recent recently previous next new old end begin beginning began start started starting stop stopped stopping left leave let go goes going gone went come came get got give gave take took taken make made put keep kept want wants wanted need needs needed like please thanks thank try tried trying use used using see seen show shown look looked looking tell told ask asked say said says saying know known think find found finding work works worked working piece pieces bit part parts task tasks project projects folder conversation conversations chat chats session sessions thread account accounts claude instance side person stuff thing things something anything everything nothing rest remaining unfinished whole full half complete finish finished finishing continue continued continues continuing resume resumed proceed carry pick picked picking switch move today yesterday tomorrow tonight morning afternoon evening night week weeks month months day days hour hours minute minutes ago earlier later long short share shared sharing access permission exactly right really maybe hit reached yes ok okay turn turns step steps request requests exact words title called named").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The words up to where another thought begins: "the login page, but keep the old colours". In quotes
    /// they stay as they are.
    /// </summary>
    private static string Clause(string words) => Regex.IsMatch(words, "[\"\u201C\u201D]")
        ? Regex.Replace(words, "[\"\u201C\u201D]", " ")
        : Regex.Split(
            words,
            @"[,;.!?](?=\s|$)|\s[-\u2013\u2014]\s|\b(?:(?<!\blast )but|but(?! one\b)|and|then|so|because|without|until|while|(?<!\bone )before|before(?=\s+\w)|after|when|if|as)\b",
            RegexOptions.IgnoreCase)[0];

    private static List<string> Tokens(string text) =>
        Regex.Matches(text, @"[\p{L}\p{M}\p{N}]+(?:\.[\p{L}\p{N}]+)*[+#]*").Cast<Match>().Select(m => m.Value).ToList();

    private static List<string> Telling(string words) => Tokens(words)
        .Where(w => (w.Length > 1 || w[0] > '\u2E80') && !Small.Contains(w))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Words that many titles have. "The checkout page" is about the checkout.</summary>
    private static readonly HashSet<string> Vague = new(
        "app application bug bugs button buttons change changes code component data error errors feature features file files fix fixes form forms function issue issues list menu module page pages problem problems program screen screens section site system table test tests tool update updates version view web website".Split(' '),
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
        public string Note = ""; /* its code, or nearly all words of its title */
        public bool Named; /* words that fit no title */
        public bool Missed; /* no word was left over */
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
                        $"A conversation goes on in another account only when the person opens a new one there. In {of.Name}, {string.Format(type, "they type")}. Tell them that; nothing was done yet.",
                        titled != null);
                }
                if (with && (this1 || mine))
                {
                    return No(
                        $"\"With {of.Name}\" can mean two things, so nothing was done yet. To go on here with work of {of.Name}: `continue from {of.Name}`. To go on there with work of this side, the person opens a new conversation in {of.Name}, {string.Format(type, "and types")}. If this conversation does not show which one they want, ask them.",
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
            const string Stuck = @"\bunfinished\b|\b(?:that|which) (?:is|was|are|were)(?:n'?t| not| never)(?: yet)? (?:finished|done|ready|complete)\b|\b(?:that|which) (?:was |were |got |has been |had been )?(?:stopped|cut|interrupted)\b|\b(?:that|which) (?:has |had )?(?:hit|reached|ran into) (?:the|its|my|a) (?:\w+ )?limit\b|\b(?:stopped|interrupted|cut off|cut short) (?:one|chat|conversation|session|work)\b";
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
                    @"^\W*(?:number |no\.? ?|#)?\d{1,3}\W*$|\b(?:first|second|third|fourth|fifth|last but one|one before|old|older|oldest|earlier|unfinished|(?:this|last|past) (?:morning|afternoon|evening|night|week|month)|(?:to|yester|mon|tues|wednes|thurs|fri|satur|sun)day)\b",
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
                        : $"This is the newest {whose}here that ended {(one is "today" or "yesterday" ? "" : "on ")}{char.ToUpperInvariant(one[0]) + one.Substring(1)}; `list` shows the others."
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
                        ? $"Which conversation \"{one}\" means is not plain; this is the newest {whose}here. `list` shows the others."
                    : ""
            };
        }
        return No(
            whose.Length > 0
                ? $"No conversation {whose}was found for this project ({me.Folder}). `list` shows what there is."
                : $"No other conversation was found on this PC for {me.Folder}. Conversations in Claude's Chat tab are not stored here, only those of the Code tab and Cowork.");
    }

    /// <summary>
    /// The one that "continue" means comes first: the latest work of another account. Own work counts as a
    /// day older, unless
    /// it took over work of others itself. Work that was taken over already comes after that.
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

    /// <summary>
    /// Claude's own link for a new conversation with the request filled in; the person sends it. The Code tab gets the
    /// short request, which the plugin answers. Cowork cannot run the plugin, so there the brief itself is the text.
    /// </summary>
    public string? Handover(Conversation c, string reader)
    {
        // A worktree can be gone or in use, so it goes on in the main folder; the brief says where the changes are.
        var folder = Directory.Exists(c.Folder) && c.Folder.IndexOf("worktrees", StringComparison.OrdinalIgnoreCase) < 0
            ? c.Folder
            : c.Root;
        var at = folder.Length > 0 ? "&folder=" + Uri.EscapeDataString(folder) : "";
        if (!c.Cowork)
            return "claude://code/new?q=" + Uri.EscapeDataString("/twinstance continue " + c.Code) + at;
        one.Wait(); // a request may be reading the same conversation on
        try
        {
            if (List.Read(c) is not { } story) return null;
            var me = new Asker { Key = reader, Folder = folder, Project = c.Root };

            // Claude takes about 14,000 characters of text, and the whole link may have about 26,000 on Windows.
            for (var tokens = Brief.Usual; tokens >= 600; tokens -= 400)
            {
                var i = Input(me, c, story, new List<Conversation>());
                i.Tokens = tokens;
                i.Alone = true;
                var text = Brief.Make(i);
                var link = "claude://cowork/new?q=" + Uri.EscapeDataString(text) + at;
                if (link.Length <= LinkRouter.Longest)
                {
                    Record(me, c, "brief", text, story.LastUtc.AddSeconds(1));
                    return link;
                }
            }
            return null;
        }
        finally
        {
            one.Release();
        }
    }

    // ---- look something up

    private string Contents(Asker me, List<Conversation> all)
    {
        var now = DateTime.UtcNow;
        var here = Here(me, all).Where(c => !c.Archived).ToList();
        if (here.Count == 0) return $"No other conversation was found on this PC for {me.Folder}.";
        return Brief.Clean($"Other work in {me.Project}, newest first:\n{string.Join("\n", here.Take(12).Select(c => Line(me, c, now)))}{(here.Count > 12 ? $"\n(and {here.Count - 12} older: ask for one by words of its title)" : "")}\n{Grants(me)}\n`continue CODE` goes on with one here; `read CODE` only looks.");
    }

    private string Grants(Asker me)
    {
        var lines = Sharing.Grants
            .Where(g =>
                (g.Owner == me.Key || g.Reader == me.Key)
                && (g.Project.Length == 0 || List.Projects.Same(g.Project, me.Project)))
            .Select(
                g => $"{(g.Reader == me.Key ? "This account" : Name(g.Reader))} may read {(g.Conversation.Length > 0 ? $"the conversation \"{g.Title}\"" : g.Project.Length > 0 ? "this project's work" : "all work")} of {(g.Owner == me.Key ? "this account" : Name(g.Owner))}, since {Brief.At(g.AtUtc)}.")
            .ToList();
        return lines.Count > 0
            ? "Sharing: " + string.Join(" ", lines)
            : "Nothing is shared between accounts for this project yet.";
    }

    private string Status(Asker me, List<Conversation> all)
    {
        var now = DateTime.UtcNow;
        var b = new StringBuilder($"In {me.Project} now:\n");
        var lately = Here(me, all).Where(c => now - c.LastUtc < TimeSpan.FromHours(3)).ToList();
        foreach (var c in lately.Take(6))
        {
            b.Append(Line(me, c, now));
            if (!Sharing.May(me.Key, c))
            {
                b.Append('\n');
                continue;
            }
            if (List.Read(c) is { } s)
            {
                var files = s.Files
                    .Where(f => now - f.Value.LastUtc < TimeSpan.FromHours(3))
                    .OrderByDescending(f => f.Value.LastUtc)
                    .Select(f => Brief.Short(f.Key, new BriefInput { Item = c }))
                    .ToList();
                if (s.At is { Finished: false, Stopped.Length: 0 }
                    && IsOpen(c)
                    && now - s.LastUtc < TimeSpan.FromMinutes(4))
                {
                    b.Append(". WORKING NOW");
                }
                else if (IsOpen(c) && s.Running is { Count: > 0 } running)
                {
                    b.Append(". Waits for something in the background: ")
                        .Append(Words.Cut(Words.OneLine(running[running.Count - 1].Text), 100));
                }
                if (files.Count > 0) b.Append(". Changed lately: ").Append(Brief.Folded(files, 400));
            }
            b.Append('\n');
        }
        if (lately.Count == 0) b.Append("No other conversation was active in the last three hours.\n");
        if (lately.Count > 6) b.Append($"- {lately.Count - 6} more in the last three hours: `list`\n");
        var jobs = Sharing.JobsFor(me.Key, me.Project)
            .Where(j => !j.Done || now - j.DoneUtc < TimeSpan.FromDays(2))
            .ToList();
        if (jobs.Count > 0) b.Append(string.Join("\n", jobs.Select(j => Line(me, j)))).Append('\n');
        return Brief.Clean(b.Append(Grants(me)).ToString());
    }

    private string? Read(
        Asker me,
        List<Conversation> all,
        Names names,
        string words,
        Conversation? allowed,
        bool sure,
        out Consent? question)
    {
        const string Parts = @"\b(summary|requests?|decisions|turn|files?|pictures?|images?|plan|last(?! (?:conversation|chat|session|work|one)\b))\b\s*#?(\d{1,6}\b)?";
        question = null;
        var picked = new Picked { Item = allowed ?? Coded(words, all)?.Item };
        if (picked.Item == null
            && Regex.IsMatch(words, @"\bthis (?:conversation|chat|session)\b", RegexOptions.IgnoreCase))
        {
            return "That is this conversation itself; Twinstance only looks into other ones. `list` shows them with their codes.";
        }
        if (picked.Item == null || sure)
        {
            picked = allowed != null
                ? new Picked { Item = allowed, Sure = true }
                : Pick(
                    me,
                    all,
                    names,
                    Regex.Replace(words, Parts + @"|\bpage\s*#?\d+|\bsteps?\b", " ", RegexOptions.IgnoreCase),
                    false);
        }
        if (sure && !picked.Sure) return null;
        if (picked.Item is not { } c || picked.Missed)
            return "Which conversation? `list` shows them with their codes.";
        if (!Permitted(me, c, allowed != null, out question, out var no)) return no;
        if (List.Read(c) is not { } s) return $"The text of \"{c.Title}\" is no longer on this PC.";
        var part = Regex.Match(words, Parts, RegexOptions.IgnoreCase);
        var at = Regex.Match(words, @"\bpage\s*#?(\d{1,4})\b", RegexOptions.IgnoreCase);
        int? given = at.Success ? int.Parse(at.Groups[1].Value) : null;
        var what = part.Groups[1].Value.ToLowerInvariant();
        var list = what == "requests";
        what = what.TrimEnd('s');
        int? number = part.Groups[2].Success ? int.Parse(part.Groups[2].Value) : null;
        var steps = Regex.IsMatch(words, @"\bsteps?\b", RegexOptions.IgnoreCase);
        if (steps && what.Length == 0) what = "last";
        if (what.Length == 0)
        {
            var brief = Brief.Make(Input(me, c, s, all));
            Record(me, c, "brief", brief, s.LastUtc.AddSeconds(1));
            return brief;
        }
        string text, name = what;
        var page = given ?? number ?? 1;
        switch (what)
        {
            case "summary":
                text = s.Summary.Length > 0
                    ? $"Claude's own summary of \"{c.Title}\", written {Brief.At(s.SummaryUtc)}, without its lists of requests (`read {c.Code} requests`):\n\n{Brief.Quote(Brief.ForReading(s.Summary))}"
                    : "Claude has not written a summary in this conversation: it was never too long. Use `requests`.";
                break;
            case "decision":
                name = "decisions";
                var rules = Brief.Rules(s, Brief.MostRules).Select(r => Brief.Law(r.Ask, r.Said, 2000)).ToList();
                text = (s.Choices.Count > 0
                    ? $"What the person chose in \"{c.Title}\" when Claude asked:\n{string.Join("\n", s.Choices.Select(x => $"- {Brief.At(x.AtUtc)}: \"{Words.OneLine(x.Question)}\" -> \"{Words.OneLine(x.Answer)}\""))}"
                    : $"Claude asked the person no question with choices in \"{c.Title}\".")
                    + (rules.Count > 0
                        ? "\n\nRules in their own words, newest first:\n" + string.Join("\n", rules)
                        : "")
                    + (s.AgreedPlan.Length > 0 ? $"\n\nThey also agreed to a plan: `read {c.Code} plan`." : "");
                break;
            case "file":
                name = "files";
                var gave = s.Asks
                    .Where(a => !a.Dropped)
                    .SelectMany(a => a.Files.Select(f => $"{f} (request {a.Number})"))
                    .ToList();
                text = (gave.Count > 0 ? $"Given by the person in \"{c.Title}\":\n{string.Join("\n", gave)}\n\n" : "")
                    + (s.Files.Count == 0
                        ? "No file was changed there, as far as is known."
                        : $"Files changed in \"{c.Title}\", newest first:\n")
                    + string.Join(
                        "\n",
                        s.Files
                            .OrderByDescending(f => f.Value.LastUtc)
                            .Select(
                                f => $"{Brief.Short(f.Key, new BriefInput { Item = c })} ({f.Value.Edits}x, {Brief.At(f.Value.LastUtc)})"));
                break;
            case "plan":
                text = s.AgreedPlan.Length > 0
                    ? "The plan the person agreed to:\n" + Brief.Quote(s.AgreedPlan)
                    : "The person did not agree to a written plan in this conversation.";
                break;
            case "picture":
            case "image":
                name = "pictures";
                text = Pictures(c, s, number);
                page = 1;
                break;
            case "turn":
            case "last":
            case "request" when number != null && !list:
                var ask = what == "last" ? s.Asks.LastOrDefault() : s.Asks.FirstOrDefault(a => a.Number == number);
                if (ask == null) return $"There is no request {number}; it has {s.Asks.Count}.";
                name = $"turn {ask.Number}";
                page = given ?? 1;
                var how = steps || !ask.Finished ? Steps(c, ask) : new List<string>();
                var everything = $"`read {c.Code} {name} steps`";
                if (steps)
                {
                    name += " steps";
                    text = how.Count > 0
                        ? $"What Claude did for request {ask.Number} of \"{c.Title}\", newest first:\n{string.Join("\n", how)}"
                        : $"No steps are known for request {ask.Number}.";
                    break;
                }
                text = $"Request {ask.Number} of \"{c.Title}\" ({Brief.At(ask.AtUtc)}{(ask.Other ? ", from another conversation, not from the person" : "")}):\n{Brief.Quote(ask.Text)}\n\n{(ask.Answers.Count > 1 ? $"Claude's {ask.Answers.Count} answers, the last one after what had run in the background" : "Claude's answer")}:\n{(ask.Answers.Count > 0 ? string.Join("\n\n", ask.Answers.Select(a => Brief.Quote(a))) : "(none: " + (ask.Stopped.Length > 0 ? ask.Stopped : "the next request came first, or it was cut off") + ")")}{(how.Count > 0 ? $"\n\nHow far it got, newest first (everything: {everything}):\n{Brief.Join(how, 4000, "\n")}" : "")}{(ask.Edits.Count > 0 ? "\n\nChanged: " + Brief.Folded(ask.Edits.Select(f => Brief.Short(f, new BriefInput { Item = c })).ToList(), 2000) : "")}{(ask.Stopped.Length > 0 && ask.Answers.Count > 0 ? $"\n\nIt was {ask.Stopped} at {Brief.At(ask.StoppedUtc)}." : "")}{(ask.Finished && ask.StepCount > 0 ? $"\n\n(How it was done, with the commands: {everything}.)" : "")}";
                break;
            default:
                name = "requests";
                text = $"What the person asked in \"{c.Title}\":\n"
                    + string.Join(
                        "\n",
                        s.Asks.Select(
                            a => $"\n{a.Number}. ({Brief.At(a.AtUtc)}{(a.Other ? ", from another conversation" : "")})\n{Brief.Quote(a.Text, 1500)}{(Brief.Came(a, 300) is { Length: > 0 } came ? "\n  " + came : "")}"));
                break;
        }
        text = Paged(Brief.Clean(text), page, $"read {c.Code} {name}");
        Record(me, c, name, text);
        return text;
    }

    /// <summary>
    /// What Claude said and did for one request, newest first, with the commands: for those who need to know
    /// how, and not only what.
    /// </summary>
    private List<string> Steps(Conversation c, Ask ask)
    {
        if (List.FileOf(c) is not { } path || StoryReader.Detail(path, ask) is not { } whole)
            return new List<string>();
        var root = DataFolders.Normal(c.Root) + "\\";
        string Inside(string text) => root.Length > 1 ? text.Replace(root, "") : text;
        var lines = whole.Steps
            .Select(s => (
                s.AtUtc,
                Text: Brief.Line(
                    new Step
                    {
                        Text = Inside(s.Text),
                        Output = s.Output,
                        State = s.State,
                        Failed = s.Failed,
                        Times = s.Times
                    },
                    200,
                    160)
                    + (s.Command.Length > 0 ? $"\n    \"{Words.Cut(Words.OneLine(Inside(s.Command)), 400)}\"" : "")))
            .Concat(whole.Remarks.Select(r => (r.AtUtc, Text: $"said: \"{Words.Cut(Words.OneLine(r.Text), 500)}\"")))
            .Reverse()
            .OrderByDescending(x => x.AtUtc)
            .ToList();
        var oneDay = lines.Select(x => x.AtUtc.ToLocalTime().Date).Distinct().Count() == 1;
        return lines.Select(x => $"- {(oneDay ? x.AtUtc.ToLocalTime().ToString("HH:mm") : Brief.At(x.AtUtc))} {x.Text}")
            .ToList();
    }

    /// <summary>
    /// Long texts come in pages, so one question never costs more than it has to. A page ends with a line
    /// where it can.
    /// </summary>
    internal static string Paged(string text, int page, string again)
    {
        var ends = new List<int>();
        var from = 0;
        while (text.Length - from > Page)
        {
            var line = text.LastIndexOf('\n', from + Page - 1, Page / 2);
            from = line > from ? line + 1 : from + Page - (char.IsHighSurrogate(text[from + Page - 1]) ? 1 : 0);
            ends.Add(from);
        }
        if (ends.Count == 0) return text;
        ends.Add(text.Length);
        page = Math.Max(1, Math.Min(page, ends.Count));
        var start = page == 1 ? 0 : ends[page - 2];
        return $"{(start > 0 && text[start - 1] != '\n' ? "> … " : "")}{text.Substring(start, ends[page - 1] - start).TrimEnd('\n')}\n\n(Page {page} of {ends.Count}{(page < ends.Count ? $". The next: `{again} page {page + 1}`" : ", the last")}.)";
    }

    /// <summary>
    /// Pictures the person pasted are inside the conversation file. They are written out so that Claude can
    /// open them.
    /// </summary>
    private string Pictures(Conversation c, Story s, int? number)
    {
        if (List.FileOf(c) is not { } path) return "The conversation file is gone.";
        var dir = Path.Combine(Env.OwnDir, "work", "pictures", c.Code);
        var lines = new List<string>();
        var with = s.Asks.Where(a => a.Pictures > 0 && (number == null || a.Number == number)).ToList();
        var older = with.Take(Math.Max(0, with.Count - 6)).ToList();
        foreach (var ask in with.Skip(older.Count))
        {
            var n = 0;
            Lines.Read(path, ask.Place, long.MaxValue, false, (d, start, end, _) =>
            {
                var line = new JsonSlice(d, start, end);
                var content = line["message"]["content"];
                if (!content.IsList) content = line["attachment"]["prompt"];
                foreach (var source in content.Items().Where(i => i["type"].Is("image")).Select(i => i["source"]))
                {
                    var kind = Regex.Match(source["media_type"].Text(40), "^image/(png|jpeg|gif|webp)$");
                    if (!kind.Success) continue;
                    try
                    {
                        Directory.CreateDirectory(dir);
                        var file = Path.Combine(dir, $"request-{ask.Number}-{++n}.{kind.Groups[1].Value}");
                        var data = Convert.FromBase64String(source["data"].Text());

                        // still there, and open in another program
                        lock (owed)
                        {
                            try
                            {
                                File.WriteAllBytes(file, data);
                                owed.Remove(file);
                            }
                            catch (IOException) when (File.Exists(file) && new FileInfo(file).Length == data.Length) { }
                        }
                        lines.Add($"- with request {ask.Number} ({Words.First(ask.Text, 80)}): {file}");
                    }
                    catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException) { }
                }
                return false;
            });
        }
        return lines.Count > 0
            ? "Pictures from the conversation, as files. Open only the ones you need; Twinstance deletes them after a week, or when it starts again.\n"
                + string.Join("\n", lines)
                + (older.Count > 0
                    ? $"\nOlder ones came with request {Brief.Join(older.Select(a => $"{a.Number}"), 200, ", ")}: `read {c.Code} pictures {older[older.Count - 1].Number}` gets those of one request."
                    : "")
            : "No pictures were found with those requests.";
    }

    private readonly HashSet<string> owed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Deletes pictures that were written out and are as old as said: all of them when permission is taken
    /// back and when
    /// Twinstance starts, else after a week. They can be asked for again. One that another program holds is
    /// tried again later.
    /// </summary>
    public void CleanUp(TimeSpan age)
    {
        lock (owed)
        {
            var until = DateTime.UtcNow - age;
            var dir = new DirectoryInfo(Path.Combine(Env.OwnDir, "work", "pictures"));
            try
            {
                if (dir.Exists)
                {
                    foreach (var f in dir.GetFiles("*", SearchOption.AllDirectories))
                        if (f.LastWriteTimeUtc <= until) owed.Add(f.FullName);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            foreach (var f in owed.ToList())
            {
                try
                {
                    if (File.Exists(f)) File.Delete(f);
                    owed.Remove(f);
                    if (Path.GetDirectoryName(f) is { } d
                        && Directory.Exists(d)
                        && !Directory.EnumerateFileSystemEntries(d).Any())
                    {
                        Directory.Delete(d);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static readonly HashSet<string> Filler = new(
        "a about an and are at be did do for from how i in is it its of on or that the this to was we were what when where which who with you".Split(' '),
        StringComparer.OrdinalIgnoreCase);

    private string Find(Asker me, List<Conversation> all, string words)
    {
        var quoted = Regex.Match(words, @"[""“”']([^""“”']{2,})[""“”']");
        var wanted = quoted.Success
            ? new[] { quoted.Groups[1].Value }
            : Tokens(words).Where(w => !Filler.Contains(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (wanted.Length == 0) return "What should be looked for? For example: `find \"database schema\"`.";
        const int Most = 12, Each = 5;
        var hits = new List<string>();
        var looked = 0;
        var hidden = 0;
        var unseen = 0;
        var lost = 0;
        var more = false;
        var until = DateTime.UtcNow.AddSeconds(20);
        foreach (var c in Here(me, all))
        {
            if (!Sharing.May(me.Key, c))
            {
                hidden++;
                continue;
            }
            if (hits.Count >= Most || DateTime.UtcNow > until)
            {
                unseen++;
                continue;
            }
            if (List.Read(c) is not { } s)
            {
                lost++;
                continue;
            }
            looked++;
            var found = hits.Count;
            foreach (var a in s.Asks.AsEnumerable().Reverse())
            {
                Look(a.Text, $"request {a.Number}", a.AtUtc);
                foreach (var t in a.Answers) Look(t, $"answer {a.Number}", a.AtUtc);
                if (hits.Count - found >= Each)
                {
                    more |= a != s.Asks[0];
                    break;
                }
            }
            if (hits.Count - found < Each) Look(s.Summary, "summary", s.SummaryUtc);
            if (hits.Count > found) Record(me, c, "search", string.Join("\n", hits.Skip(found)));

            void Look(string text, string where, DateTime at)
            {
                bool Has(string t) => wanted.All(w => t.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!Has(text)) return;

                // Keys go before the text is split into lines and cut: a part of a key is not recognised.
                var lines = Brief.Clean(text).Split('\n').Where(Has).Take(3).ToList();
                more |= lines.Count > 2;
                foreach (var line in lines.Take(2))
                {
                    var from = Math.Max(0, line.IndexOf(wanted[0], StringComparison.OrdinalIgnoreCase) - 120);
                    more |= hits.Count >= Most;
                    if (hits.Count < Most)
                        hits.Add($"- `{c.Code}` {where} ({Brief.At(at)}): \"{(from > 0 ? "… " : "")}{Words.Cut(Words.OneLine(line.Substring(from)), 300)}\"");
                }
            }
        }
        if (looked == 0 && hidden > 0)
            return $"Nothing was searched: {(hidden == 1 ? "the one other conversation" : $"none of the {hidden} other conversations")} in this project is shared with this account. `list` shows what there is; `continue CODE` asks the person.";
        return Brief.Clean(
            (hits.Count > 0
                ? $"Found in {me.Project}:\n{string.Join("\n", hits)}\n`read CODE turn N` shows the whole answer."
                : $"Nothing found for {string.Join(", ", wanted.Select(w => $"\"{w}\""))} in {looked} conversation{(looked == 1 ? "" : "s")} of this project.")
                + (more ? "\nNot every place is shown: more exact words, or a \"phrase\" in quotes, find fewer." : "")
                + (unseen > 0
                    ? $"\n{unseen} more conversation{(unseen == 1 ? " was" : "s were")} not searched{(hits.Count >= Most ? $", since {Most} places had been found" : DateTime.UtcNow > until ? ", since it took too long; ask again" : "")}."
                    : "")
                + (lost > 0 && hits.Count == 0 ? $"\nThe text of {lost} more is not on this PC." : "")
                + (hidden > 0 ? $"\n{hidden} more {(hidden == 1 ? "is" : "are")} not shared with this account." : ""));
    }

    // ---- sharing

    /// <summary>
    /// Asks the person whether an account may read this work. Null if the words are not understood to the
    /// last one, with the reason in <paramref name="doubt"/>.
    /// </summary>
    private string? Share(
        Asker me,
        List<Conversation> all,
        Names names,
        Meaning m,
        Conversation? allowed,
        bool sure,
        ref string doubt,
        out Consent? question)
    {
        question = null;
        if (me.Key.Length == 0)
            return "Twinstance could not tell which account this conversation belongs to, so it cannot share it. It works in the Code tab of Claude Desktop.";
        var readers = Accounts(all).Where(k => k != me.Key).ToList();
        if (readers.Count == 0)
        {
            return "Twinstance knows no other account on this PC yet. Add a Claude in Twinstance and sign in there first.";
        }
        if (m.Who.Length > 0)
        {
            if (Whom(names, m, m.Who, readers, ref doubt) is not { } to) return null;
            if (to.Any(x => x.Own))
            {
                // "Let Claude 2 read Claude 1", said in Claude 2, asks for work and gives none.
                var work = m.What;
                if (to.Count == 1 && names.In(ref work) is { Own: false })
                {
                    return Continue(
                        me,
                        all,
                        names,
                        new Meaning { Act = Act.Continue, Rest = m.What, Others = true },
                        allowed,
                        sure,
                        ref doubt,
                        out question);
                }
                return $"This conversation is in {to[0].Name} itself, so there is nothing to allow, and nothing was changed. `share project with NAME` lets another account read this work; `continue from NAME` goes on here with work of another one.";
            }
            if (to.Count > 1 || (to[0].All && to[0].Keys.Count > 1))
                return $"Twinstance asks the person about one account at a time, so nothing was changed. Ask once for each: {string.Join(", ", to.SelectMany(x => x.Keys).Distinct().Select(k => $"`share project with {Name(k)}`"))}.";
            if (to[0].Keys.Count == 0)
                return $"{to[0].Name} is not signed in to another account, so there is nobody to share with.";
            readers = to[0].Keys.ToList();
        }
        if (Extent(me, all, names, m.What, true, true, ref doubt) is not var (reach, item)) return null;
        var q = new Consent
        {
            Owner = me.Key,
            Reader = readers.Count == 1 ? readers[0] : "",
            Readers = readers,
            Item = item,
            Project = item != null && item != me.Item ? item.Root : me.Project,
            Offered = true,
            Reach = reach,
            Only = m.Only
        };
        if (me.In.Length > 0) q.From.Add(me.In);
        if (q.Given == Reach.Conversation && q.Item == null)
            return "Twinstance does not know this conversation yet, so nothing was shared. Ask again after its first answer, or say `share project`.";
        if (q.Reader.Length > 0
            && Sharing.Grants.Any(g =>
                g.Owner == q.Owner
                && g.Reader == q.Reader
                && (g.Conversation.Length > 0
                    ? q.Given == Reach.Conversation && g.Conversation == q.Item!.Id
                    : g.Project.Length == 0
                        || q.Given != Reach.Everything && List.Projects.Covers(g.Project, q.Project))))
        {
            return $"{Name(q.Reader)} may already read {Given(q)}, so there was nothing to ask. There, `/twinstance continue` goes on with it.{Others(q)} Tell the person in one line.";
        }
        question = q;
        return "";
    }

    /// <summary>
    /// The accounts in a sentence about sharing. Null if there is anything in the words that is no name.
    /// </summary>
    private List<Meant>? Whom(Names names, Meaning m, string who, List<string> known, ref string doubt)
    {
        var found = names.Whole(who);

        // no name was said
        if (Regex.IsMatch(who.Trim(), "^(?:me|us|it|this|that|them|these|those)$", RegexOptions.IgnoreCase))
            return null;

        // "Remove my work" may mean the account with the label "Work", or the work. After "with" it can only
        // be the account.
        if (found != null
            && !(Names.Loose(who)
                && (m.Direct
                    || Regex.IsMatch(
                        m.Text,
                        $@"^\w+(?: out)? {Regex.Escape(who)}(?![\w-])|(?:\b(?:of|for|access to|permissions? to|rights? to)|^(?!hide\b).*\bfrom) {Regex.Escape(who)}(?: any ?more| any longer| at all| again| now| only| alone)*(?: for (?:me|us))?$",
                        RegexOptions.IgnoreCase))))
        {
            return found;
        }
        if (doubt.Length > 0 && !doubt.StartsWith(Odd, StringComparison.Ordinal)) return null;
        if (found != null)
        {
            doubt = $"\"{Words.First(who, 80)}\" can be the account {found[0].Name} or the work itself";
            return null;
        }
        doubt = Meaning.HasLimit(who)
            ? $"a permission has no exceptions, conditions or time limits, as in \"{Words.First(who, 80)}\""
            : $"\"{Words.First(who, 80)}\" is not the name of an account that Twinstance knows here. It knows {string.Join(", ", known.Select(Name))}";
        return null;
    }

    private static readonly HashSet<string> Ordinary = new(
        "a all am and anything are at been codebase computer context current data decisions did directory do doing done entire everything everywhere far files folder for from full have here history i in it its just laptop me mine my notes of on only our pc place progress project projects repo repository s so state stuff tasks that the them these things this those to together up was we were what whole work worked working workspace you your every each conversations chats sessions threads convos".Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Words that only say that a conversation is meant: "everything we did for the login page". Every other
    /// word has to be in its title.
    /// </summary>
    private static readonly HashSet<string> Around = new(
        "a about all an any are at been called chat conversation convo did do done everything for from had have i in is it its just my named of on only our s session stuff that the thing things this thread titled to was we were what which with work worked you".Split(' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>The words are the whole title, whatever is in it: "Claude 2 does not start".</summary>
    private static bool Titled(string words, Conversation c)
    {
        static string Bare(string text) => string.Join(" ", Tokens(text)).ToLowerInvariant();
        var (said, title) = (Bare(words), Bare(c.Title));
        return title.Length > 0
            && (said == title
                || Regex.Replace(
                    said,
                    @"^(?:(?:the|my|our|this) )?(?:(?:conversation|chat|session|thread) )?(?:(?:called|named|titled|about) )?",
                    "") == title);
    }

    /// <summary>
    /// What a sentence about sharing means with "this", "everything here" or "the login page": how much, and which
    /// conversation. Null if a word in it is not understood, with the reason in <paramref name="doubt"/>.
    /// </summary>
    /// <param name="give">To share it, so "from Claude 1" is where it comes from. In "stop sharing from
    /// Claude 1" that is not plain.</param>
    /// <param name="named">The title of a conversation counts. "Stop working on the login page" says nothing
    /// about sharing.</param>
    private (Reach Reach, Conversation? Item)? Extent(
        Asker me,
        List<Conversation> all,
        Names names,
        string what,
        bool give,
        bool named,
        ref string doubt)
    {
        what = what.Trim(' ', '"', '\'', '.', ':');
        if (what.Length == 0 || Meaning.IsMe(what)) return (Reach.Project, me.Item);
        var said = $"\"{Words.First(what.Replace('\u0001', ' '), 80)}\"";
        string no;
        var own = all.Where(c => c.Owner == me.Key).ToList();
        var code = Coded(what, all);
        var coded = code?.Item;
        if (code != null)
        {
            what = Regex.Replace(
                what,
                $@"(?<![\w-])(?:(?:code|number) )?{Regex.Escape(code.Value.Code)}(?![\w-])",
                " ",
                RegexOptions.IgnoreCase);
        }

        // "The work of this account" and "Claude 1's work", said in Claude 1, are its own.
        var left = Regex.Replace(
            what,
            $@"\b(?:of|by{(give ? "|from" : "")}) this (?:account|claude|instance)\b(?:'s)?|\bthis (?:account|claude|instance)'s\b",
            " ",
            RegexOptions.IgnoreCase);
        Meant? other;
        while ((other = names.In(ref left)) is { Own: true } mine && (mine.Of || (give && mine.Before == "from"))) { }
        var words = Tokens(left);
        bool Has(params string[] any) => words.Any(w => any.Contains(w, StringComparer.OrdinalIgnoreCase));

        // Of several that fit, those in this project; and if it is still not one, the person has to say which.
        List<Conversation> Near(IEnumerable<Conversation> some)
        {
            var fit = some.ToList();
            return fit.Where(c => List.Projects.Same(c.Root, me.Project)).ToList() is { Count: > 0 } here ? here : fit;
        }

        var fits = coded != null || !named ? new List<Conversation>() : Near(own.Where(c => Titled(what, c)));
        if (coded != null && coded.Owner != me.Key)
        {
            no = $"{coded.Code} is a conversation of {Name(coded.Owner)}, and only that account can share it";
        }
        else if (fits.Count == 0 && Meaning.HasLimit(what))
        {
            no = $"a permission has no exceptions, conditions or time limits, as in {said}";
        }
        else if (fits.Count == 0 && other != null)
        {
            no = $"{Odd}{other.Name} has to do with it in {said}";
        }
        else if (coded != null)
        {
            if (words.All(w => Around.Contains(w) || Within(words, coded).Contains(w)))
                return (Reach.Conversation, coded);
            no = $"it is not plain how much {said} is";
        }
        else if (words.Count > 0
            && words.All(w =>
                Ordinary.Contains(w)
                || w.ToLowerInvariant() is "conversation" or "chat" or "session" or "thread" or "convo"))
        {
            // The narrowest thing the words can mean is chosen beforehand; the person can choose more in the window.
            if (Has("projects", "everywhere")
                || (Has("every", "each") && Has("project"))
                || (Has("everything", "all") && Has("pc", "computer", "laptop"))
                || (Has("everything")
                    && words.All(w => w.ToLowerInvariant() is "everything" or "all" or "of" or "my" or "mine" or "our"
                        or "work" or "just" or "the" or "entire" or "whole")))
            {
                return (Reach.Everything, me.Item);
            }
            if (!Has("conversation", "chat", "session", "thread", "convo") || Has("every", "each"))
                return (Reach.Project, me.Item);
            if (!Has("and")) return (Reach.Conversation, me.Item);
            no = $"it is not plain how much {said} is";
        }
        else
        {
            // "The shop project", by the name of its folder. Without the word "project", a conversation with
            // that title comes first.
            var folder = Tokens(Path.GetFileName(me.Project.TrimEnd('\\')));
            var rest = words.Where(w => !Ordinary.Contains(w) && !Around.Contains(w)).ToList();
            var called = named
                && fits.Count == 0
                && rest.Count > 0
                && rest.All(w => folder.Contains(w, StringComparer.OrdinalIgnoreCase))
                && folder.All(w => words.Contains(w, StringComparer.OrdinalIgnoreCase));
            if (called && Has("project", "folder", "repo", "repository", "codebase", "workspace"))
                return (Reach.Project, me.Item);
            if (give && named && fits.Count == 0)
            {
                // "My last conversation" is the newest other one here. "The website project" is another
                // folder with work of this account.
                if (Regex.IsMatch(
                    what,
                    @"^(?:(?:the|my|our) )?(?:last|latest|previous|newest|most recent) (?:conversation|chat|session|thread|convo)$",
                    RegexOptions.IgnoreCase)
                    && own.Where(c => c != me.Item && c.Id != me.In && List.Projects.Same(c.Root, me.Project))
                        .OrderByDescending(c => c.LastUtc)
                        .FirstOrDefault(Works) is { } recent)
                {
                    return (Reach.Conversation, recent);
                }
                if (rest.Count > 0
                    && Has("project", "folder", "repo", "repository", "codebase", "workspace")
                    && own.Where(c =>
                        c.Root.Length > 0
                        && !List.Projects.Same(c.Root, me.Project)
                        && Tokens(Path.GetFileName(c.Root.TrimEnd('\\'))) is { Count: > 0 } there
                        && rest.All(w => there.Contains(w, StringComparer.OrdinalIgnoreCase))
                        && there.All(w => words.Contains(w, StringComparer.OrdinalIgnoreCase)))
                        .GroupBy(c => c.Root, StringComparer.OrdinalIgnoreCase)
                        .ToList() is { Count: 1 } places)
                {
                    return (Reach.Project, places[0].OrderByDescending(c => c.LastUtc).First());
                }
            }
            if (fits.Count == 0 && named)
            {
                var title = words.Where(w => !Around.Contains(w)).ToList();

                List<Conversation> Best(List<string> of)
                {
                    var best = own.Where(c => of.Except(Within(of, c)).All(Vague.Contains))
                        .Select(c => (c, Fit: Fit(of, c)))
                        .Where(x => x.Fit >= Close)
                        .ToList();
                    return Near(best.Where(x => x.Fit == best.Max(b => b.Fit)).Select(x => x.c));
                }

                fits = Best(title);

                // the title is shown or told
                if (fits.Count == 0 && Spelled(title, own) is { } mended) fits = Best(mended);
            }
            if (fits.Count == 1) return (Reach.Conversation, fits[0]);
            if (fits.Count == 0 && called) return (Reach.Project, me.Item);
            no =
                fits.Count > 1
                    ? $"{said} can be {string.Join(" or ", fits.OrderByDescending(c => c.LastUtc).Take(4).Select(c => $"`{c.Code}` \"{c.Title}\" ({Ago(c.LastUtc, DateTime.UtcNow)})"))}{(fits.Count > 4 ? $" or {fits.Count - 4} more" : "")}"
                : Regex.IsMatch(
                    what,
                    @"\b(?:today|yesterday|\w+day|(?:this|last|past) (?:morning|afternoon|evening|night|week|month|year))\b",
                    RegexOptions.IgnoreCase)
                    ? $"a permission has no exceptions, conditions or time limits, as in {said}"
                : $"no conversation of this account is called {said}, and a permission is for one conversation, one project or everything";
        }
        if (doubt.Length == 0 || doubt.StartsWith(Odd, StringComparison.Ordinal)) doubt = no;
        return null;
    }

    /// <summary>The weakest reason: another way to read the words may give a better one.</summary>
    private const string Odd = "it is not plain what ";

    private static string Given(Consent q) =>
        q.Given == Reach.Conversation
            ? q.From.Contains(q.Item!.Id) ? "this conversation" : $"the conversation \"{q.Item.Title}\""
        : q.Given == Reach.Project ? $"the work in {q.Project}"
        : "all work of this account in the Code tab and Cowork";

    private string Shared(
        Consent q) => $"Done: {Name(q.Reader)} may now read {Given(q)}{(q.BothWays && q.Given != Reach.Conversation ? ", and the other way round" : "")}. There, `/twinstance continue` goes on with it. `/twinstance stop` ends it.{Others(q)} Tell the person in one line.";

    /// <summary>"Only Claude 2" ends nothing by itself, so the person has to know who else may read it.</summary>
    private string Others(Consent q)
    {
        if (!q.Only) return "";
        var root = q.Given == Reach.Conversation ? q.Item!.Root : q.Project;
        var others = Sharing.Grants
            .Where(g =>
                g.Owner == q.Owner
                && g.Reader != q.Reader
                && (q.Given == Reach.Everything
                    || (g.Conversation.Length == 0 && (g.Project.Length == 0 || List.Projects.Covers(g.Project, root)))
                    || (q.Given == Reach.Conversation
                        ? g.Conversation == q.Item!.Id
                        : List.Projects.Covers(root, g.Project))))
            .Select(g => Name(g.Reader))
            .Distinct()
            .ToList();
        return others.Count == 0
            ? ""
            : $" But it is not the only one: {string.Join(" and ", others)} may read this or a part of it too, and that was not changed. {string.Join(", ", others.Select(o => $"`stop with {o}`"))} ends it.";
    }

    /// <summary>
    /// Ends sharing. As with giving it, nothing happens if the words are not understood to the last one.
    /// </summary>
    private string? Stop(Asker me, List<Conversation> all, Names names, Meaning m, ref string doubt)
    {
        if (me.Key.Length == 0)
            return "Twinstance could not tell which account this conversation belongs to. Sharing can be ended in the Twinstance window, under Shared work.";
        string who = m.Who, what = m.What;
        var both = Regex.IsMatch(what, "^(?:in |for )?both(?: ways| directions| sides)?$", RegexOptions.IgnoreCase);
        if (both) what = "";
        if (who.Length == 0 && !Tokens(what).All(Ordinary.Contains) && names.Whole(what) != null)
            (who, what) = (what, "");
        HashSet<string>? keys = null;
        var back = false;
        if (who.Length == 0 && Meaning.HasMe(what))
        {
            if (doubt.Length == 0) doubt = "it is not plain whose sharing should end";
            return null;
        }
        if (Meaning.IsMe(who))
        {
            // "for me" can also be only polite
            if (Regex.IsMatch(m.Text, @"\bfor (?:me|us|myself)\b", RegexOptions.IgnoreCase))
            {
                if (doubt.Length == 0) doubt = "it is not plain whose sharing should end";
                return null;
            }

            // "Stop sharing Claude 1's work with me": the reading side may end it too.
            if (names.In(ref what) is not { Keys.Count: > 0 } from)
            {
                if (doubt.Length == 0) doubt = "it is not plain whose sharing should end";
                return null;
            }
            keys = from.Keys;
            back = true;
            if (Telling(what).Count == 0) what = "";
        }
        else if (who.Length > 0)
        {
            if (Whom(names, m, who, Accounts(all).Where(k => k != me.Key).ToList(), ref doubt) is not { } list)
                return null;
            keys = new HashSet<string>();
            var reads = new HashSet<string>(Sharing.Grants.Where(g => g.Owner == me.Key).Select(g => g.Reader));
            foreach (var x in list)
            {
                if (x.Own)
                {
                    if (doubt.Length == 0)
                        doubt = $"{x.Name} is the account of this conversation itself, so it is not plain whose sharing should end";
                    return null;
                }
                if (!x.All && x.Keys.Count == 0)
                    return $"{x.Name} is not signed in to an account that Twinstance knows here, so nothing was changed. {Grants(me)}";

                // Two accounts can have the same name. Then it is the one that may read something, if only one may.
                var some = x.All || x.Keys.Count == 1 ? x.Keys : x.Keys.Where(reads.Contains);
                if (!x.All && some.Count() > 1)
                {
                    if (doubt.Length == 0)
                        doubt = $"\"{Words.First(who, 80)}\" can be {string.Join(" or ", some.Select(Full))}";
                    return null;
                }
                keys.UnionWith(some);
            }
        }
        if (Extent(me, all, names, what, false, m.Plain || keys != null, ref doubt) is not var (reach, item))
            return null;

        // "Stop all tasks with Claude 2" is not about sharing. A title together with an account, or a code, is.
        if (!m.Plain
            && !Meaning.Short(m.Text, what, keys != null)
            && Coded(what, all) == null
            && (keys == null
                || reach != Reach.Conversation
                || item == null
                || Tokens(what).All(w => Ordinary.Contains(w) || Around.Contains(w))))
        {
            if (doubt.Length == 0)
                doubt = $"\"{Words.First(m.Text, 80)}\" does not say that it is about sharing";
            return null;
        }
        var everywhere = reach == Reach.Everything
            || Regex.IsMatch(what, "^(?:(?:it |this )?all|anything)$", RegexOptions.IgnoreCase)
            || (keys != null && !back && Meaning.IsMe(what))
            || Regex.IsMatch(
                m.Text,
                @"\b(?:all|any|every) (?:sharing|access|permissions?|rights?)\b",
                RegexOptions.IgnoreCase);

        // One conversation cannot be taken out of a permission for its whole project, so that one ends with it.
        bool Place(Grant g) =>
            everywhere
            || (g.Conversation.Length == 0 && g.Project.Length == 0)
            || (reach == Reach.Conversation && item != null
                ? g.Conversation.Length > 0 ? g.Conversation == item.Id : List.Projects.Covers(g.Project, item.Root)
                : g.Conversation == (me.Item?.Id ?? "-") || List.Projects.Same(g.Project, me.Project));

        bool Which(Grant g) =>
            Place(g)
            && ((!back && g.Owner == me.Key && keys?.Contains(g.Reader) != false)
                || ((both || back) && g.Reader == me.Key && keys?.Contains(g.Owner) != false));

        var asked = back
            ? 0
            : TakeBack(q =>
                q.Offered
                && q.Owner == me.Key
                && (keys == null || q.Readers.Any(keys.Contains))
                && (everywhere
                    || q.Given == Reach.Everything
                    || (List.Projects.Same(
                        q.Project,
                        item != null && reach == Reach.Conversation ? item.Root : me.Project)
                        && (reach != Reach.Conversation || q.Given != Reach.Conversation || q.Item?.Id == item?.Id))));
        var ended = Sharing.Grants.Where(Which).ToList();
        Sharing.Stop(Which);

        string With(IEnumerable<Grant> some) =>
            string.Join(" and ", some.Select(g => Name(g.Owner == me.Key ? g.Reader : g.Owner)).Distinct());

        var left = Sharing.Grants.Where(g => g.Owner == me.Key).ToList();
        var other = Sharing.Grants.Any(g => g.Reader == me.Key && Place(g));
        var place = reach == Reach.Conversation && item != null ? item.Root : me.Project;
        var wide = everywhere
            ? null
            : ended.Where(g =>
                g.Conversation.Length == 0
                && (reach == Reach.Conversation
                    || g.Project.Length == 0
                    || (!DataFolders.Same(g.Project, place) && List.Projects.Covers(g.Project, place))))
                .OrderBy(g => g.Project.Length)
                .FirstOrDefault();

        // The title is named, as the person may have written it in another way.
        var named = reach == Reach.Conversation && item != null && !everywhere ? $"\"{item.Title}\"" : "";
        return (ended.Count > 0
            ? $"Stopped {(back ? "reading from" : "for")} {With(ended)}: from now on nothing more of {(named.Length > 0 ? named : "it")} can be read through Twinstance. What was read before stays in those conversations.{(wide == null ? "" : $" The permission was {(named.Length > 0 ? $"not only for {named} but " : "")}for {(wide.Project.Length == 0 ? "all projects" : "all work in " + wide.Project)} and ended as a whole, as no part can be taken out of it.")}"
            : $"Nothing {(back ? "is shared with this account" : "of this account was shared")} here{(keys is { Count: > 0 } && !back ? " with " + string.Join(" and ", keys.Select(Name)) : "")}.")
            + (asked > 0 ? " The window that still asked the person about it was closed." : "")
            + (left.Count > 0 && !back
                ? $" Other sharing by this account goes on, with {With(left)}; `stop everything` ends that too."
                : "")
            + (other && !both && !back
                ? " This account can still read the other side's work; `stop both` ends that too."
                : "");
    }

    // ---- notes and tasks

    /// <summary>What does not fit is not lost without a word.</summary>
    private static string Kept(string text, int most) => text.Length > most
        ? $" Only its first {most:N0} characters fit; say the rest in another one."
        : "";

    private string Notes(Asker me, Meaning m)
    {
        if (me.Key.Length == 0)
            return "Twinstance could not tell which account this conversation belongs to.";
        var seen = Sharing.NotesFor(me.Key, me.Project);
        if (m.Act == Act.Forget)
        {
            if (seen.FirstOrDefault(x => x.Number == m.Number) is not { } gone)
                return "Which note? `notes` lists them with their numbers.";
            if (gone.Owner != me.Key)
                return $"Note {gone.Number} belongs to {Name(gone.Owner)}, so it is not removed from here. The person can do that in Twinstance, under Shared work.";
            Sharing.Remove(gone);
            return $"Note {gone.Number} is removed.";
        }
        if (m.Act == Act.Notes || m.Rest.Length == 0)
        {
            return seen.Count == 0
                ? "No notes for this project yet. `note TEXT` adds one."
                : Brief.Clean(
                    "Notes for this project:\n"
                        + string.Join(
                            "\n",
                            seen.Select(
                                x => $"{x.Number}. {x.Text} ({(x.Owner == me.Key ? "this account" : Name(x.Owner))}, {Brief.At(x.AtUtc)})")));
        }
        if (seen.Any(x => string.Equals(x.Text, m.Rest, StringComparison.OrdinalIgnoreCase)))
            return "That note is already there.";
        var note = Sharing.AddNote(me.Key, me.Project, Brief.Clean(Words.Cut(m.Rest, 1000)));
        return $"Noted as {note.Number}.{Kept(m.Rest, 1000)} Every account that may read this project's work of this account gets it with the brief.";
    }

    private string Line(
        Asker me,
        Job j) => $"{Brief.Line(j)}{(j.TakenIn.Length == 0 ? "" : j.TakenIn == me.In ? ", by this conversation" : j.TakenBy == me.Key ? ", by another conversation of this account" : ", by " + Name(j.TakenBy))}";

    private string Tasks(Asker me, Meaning m)
    {
        if (me.Key.Length == 0)
            return "Twinstance could not tell which account this conversation belongs to.";
        var jobs = Sharing.JobsFor(me.Key, me.Project);
        if (m.Act == Act.Tasks)
        {
            return jobs.Count == 0
                ? "No tasks for this project yet. `add TEXT` makes one."
                : Brief.Clean(
                    "Tasks in this project:\n"
                        + string.Join(
                            "\n",
                            jobs.OrderBy(j => j.Done)
                                .ThenBy(j => j.Done ? -j.Number : j.Number)
                                .Take(30)
                                .OrderBy(j => j.Done)
                                .ThenBy(j => j.Number)
                                .Select(j => Line(me, j)))
                        + (jobs.Count > 30
                            ? $"\n(and {jobs.Count - 30} more{(jobs.Count(j => !j.Done) is var left && left > 30 ? $", {left - 30} of them not done" : ", all done")})"
                            : ""));
        }
        if (m.Act == Act.Add)
        {
            if (m.Rest.Length == 0) return "What is the task? `add TEXT`.";
            var made = Sharing.AddJob(me.Key, me.Project, Brief.Clean(Words.Cut(m.Rest, 1500)));
            return $"Added as task {made.Number}.{Kept(m.Rest, 1500)} In any conversation about this project that may see it, `take {made.Number}` takes it.";
        }
        if (jobs.FirstOrDefault(j => j.Number == m.Number) is not { } job)
        {
            return "Which task? `tasks` lists them with their numbers."
                + (m.Act == Act.Done ? " One at a time, and only when it is finished: `done 2: RESULT`." : "");
        }
        switch (m.Act)
        {
            case Act.Take:
                if (job.Done)
                    return $"Task {job.Number} is already done{(job.Result.Length > 0 ? ": " + job.Result : "")}.";
                if (!Sharing.Take(job, me.Key, me.In.Length > 0 ? me.In : me.Key))
                    return $"Task {job.Number} is taken by {(job.TakenBy == me.Key ? "another conversation of this account" : Name(job.TakenBy))} since {Brief.At(job.TakenUtc)}. Do not work on it here. If that one stopped, the person can free it: `drop {job.Number}`.";
                return Brief.Clean($"Task {job.Number} is yours: {job.Text}\nOther conversations now leave it alone. When it is finished: `done {job.Number} RESULT`.");
            case Act.Done:
                if (job.Done)
                    return $"Task {job.Number} was already done{(job.Result.Length > 0 ? ": " + Words.OneLine(job.Result) : "")}.";
                if (job.Taken && job.TakenIn != (me.In.Length > 0 ? me.In : me.Key))
                    return $"Task {job.Number} is taken by {(job.TakenBy == me.Key ? "another conversation of this account" : Name(job.TakenBy))}, which says when it is done. If that one stopped, `drop {job.Number}` frees it first.";
                Sharing.Finish(job, me.Key, me.In.Length > 0 ? me.In : me.Key, Brief.Clean(Words.Cut(m.Rest, 600)));
                return $"Task {job.Number} is marked as done.{(m.Rest.Length > 600 ? " Only the first 600 characters of the result fit." : "")}";
            default:
                if (job.Done)
                    return $"Task {job.Number} is done, so it stays as it is. `add TEXT` makes a new one.";
                Sharing.Free(job);
                return $"Task {job.Number} is free again.";
        }
    }

    // ---- the panel in Claude

    private string Panel(Asker me, List<Conversation> all)
    {
        var now = DateTime.UtcNow;
        var here = Here(me, all).Where(c => !c.Archived).ToList();
        var jobs = Sharing.JobsFor(me.Key, me.Project).Where(j => !j.Done).ToList();
        var first = Order(me, all, here.Where(c => c.Owner != me.Key)).FirstOrDefault(Works);
        return Json.Write(new Dictionary<string, object?>
        {
            ["project"] = Path.GetFileName(me.Project),
            ["me"] = me.Key.Length > 0 ? Name(me.Key) : "",
            ["items"] = here.Take(12)
                .Select(c =>
                {
                    var may = Sharing.May(me.Key, c);
                    return new Dictionary<string, object?>
                    {
                        ["code"] = c.Code,
                        ["title"] = may ? Brief.Clean(c.Title) : "",
                        ["who"] = c.Owner == me.Key ? "" : Name(c.Owner),
                        ["when"] = List.Active(c) ? "active now" : Ago(c.LastUtc, now),
                        ["may"] = may,
                        ["detail"] = may ? Words.Cut(Brief.Clean(c.Detail), 140) : ""
                    };
                })
                .ToList(),
            ["moreItems"] = Math.Max(0, here.Count - 12),
            ["moreTasks"] = Math.Max(0, jobs.Count - 12),
            ["tasks"] = jobs.Take(12)
                .Select(j => new Dictionary<string, object?>
                {
                    ["number"] = j.Number,
                    ["text"] = Words.Cut(Words.OneLine(j.Text), 160),
                    ["taken"] = j.Taken,
                    ["mine"] = j.TakenIn == me.In && me.In.Length > 0,
                    ["by"] = j.Taken ? Name(j.TakenBy) : ""
                })
                .ToList(),
            ["readers"] = Sharing.Grants
                .Where(g =>
                    g.Owner == me.Key
                    && (g.Conversation.Length > 0
                        ? me.Item != null && g.Conversation == me.Item.Id
                        : g.Project.Length == 0 || List.Projects.Covers(g.Project, me.Project)))
                .Select(g => Name(g.Reader))
                .Distinct()
                .ToList(),
            ["other"] = first == null
                ? null
                : new Dictionary<string, object?>
                {
                    ["code"] = first.Code,
                    ["who"] = Name(first.Owner),
                    ["when"] = Ago(first.LastUtc, now),
                    ["minutes"] = Math.Round((now - first.LastUtc).TotalMinutes)
                },
        });
    }
}
