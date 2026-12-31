using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Permission in words: share and stop.
internal sealed partial class WorkDesk
{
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
        {
            return "Twinstance could not tell which account this conversation belongs to, so it cannot share it. "
                + "It works in the Code tab of Claude Desktop.";
        }
        var readers = Accounts(all).Where(k => k != me.Key).ToList();
        if (readers.Count == 0)
        {
            return "Twinstance knows no other account on this PC yet. "
                + "Add a Claude in Twinstance and sign in there first.";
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
                return $"This conversation is in {to[0].Name} itself, so there is nothing to allow, and nothing was "
                    + "changed. `share project with NAME` lets another account read this work; "
                    + "`continue from NAME` goes on here with work of another one.";
            }
            if (to.Count > 1 || (to[0].All && to[0].Keys.Count > 1))
            {
                return "Twinstance asks the person about one account at a time, so nothing was changed. "
                    + "Ask once for each: "
                    + string.Join(
                        ", ",
                        to.SelectMany(x => x.Keys).Distinct().Select(k => $"`share project with {Name(k)}`"))
                    + ".";
            }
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
        {
            return "Twinstance does not know this conversation yet, so nothing was shared. "
                + "Ask again after its first answer, or say `share project`.";
        }
        if (q.Reader.Length > 0
            && Sharing.Grants.Any(g =>
                g.Owner == q.Owner
                && g.Reader == q.Reader
                && (g.Conversation.Length > 0
                    ? q.Given == Reach.Conversation && g.Conversation == q.Item!.Id
                    : g.Project.Length == 0
                        || q.Given != Reach.Everything && List.Projects.Covers(g.Project, q.Project))))
        {
            return $"{Name(q.Reader)} may already read {Given(q)}, so there was nothing to ask. "
                + $"There, `/twinstance continue` goes on with it.{Others(q)} Tell the person in one line.";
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
                        $@"^\w+(?: out)? {Regex.Escape(who)}(?![\w-])|"
                            + @"(?:\b(?:of|for|access to|permissions? to|rights? to)|^(?!hide\b).*\bfrom)"
                            + $@" {Regex.Escape(who)}(?: any ?more| any longer| at all| again| now| only| alone)*"
                            + @"(?: for (?:me|us))?$",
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
            : $"\"{Words.First(who, 80)}\" is not the name of an account that Twinstance knows here. "
                + $"It knows {string.Join(", ", known.Select(Name))}";
        return null;
    }

    private static readonly HashSet<string> Ordinary = new(
        ("a all am and anything are at been codebase computer context current data decisions did directory do "
            + "doing done entire everything everywhere far files folder for from full have here history i in it "
            + "its just laptop me mine my notes of on only our pc place progress project projects repo repository "
            + "s so state stuff tasks that the them these things this those to together up was we were what whole "
            + "work worked working workspace you your every each conversations chats sessions threads convos").Split(
            ' '),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Words that only say that a conversation is meant: "everything we did for the login page". Every other
    /// word has to be in its title.
    /// </summary>
    private static readonly HashSet<string> Around = new(
        ("a about all an any are at been called chat conversation convo did do done everything for from had "
            + "have i in is it its just my named of on only our s session stuff that the thing things this thread "
            + "titled to was we were what which with work worked you").Split(' '),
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
                    @"^(?:(?:the|my|our|this) )?(?:(?:conversation|chat|session|thread) )?"
                        + @"(?:(?:called|named|titled|about) )?",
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
            $@"\b(?:of|by{(give ? "|from" : "")}) this (?:account|claude|instance)\b(?:'s)?|"
                + @"\bthis (?:account|claude|instance)'s\b",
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
                    @"^(?:(?:the|my|our) )?(?:last|latest|previous|newest|most recent)"
                        + @" (?:conversation|chat|session|thread|convo)$",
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
                    ? $"{said} can be "
                        + string.Join(
                            " or ",
                            fits.OrderByDescending(c => c.LastUtc)
                                .Take(4)
                                .Select(c => $"`{c.Code}` \"{c.Title}\" ({Ago(c.LastUtc, DateTime.UtcNow)})"))
                        + (fits.Count > 4 ? $" or {fits.Count - 4} more" : "")
                : Regex.IsMatch(
                    what,
                    @"\b(?:today|yesterday|\w+day|(?:this|last|past)"
                        + @" (?:morning|afternoon|evening|night|week|month|year))\b",
                    RegexOptions.IgnoreCase)
                    ? $"a permission has no exceptions, conditions or time limits, as in {said}"
                : $"no conversation of this account is called {said}, and a permission is for one conversation, "
                    + "one project or everything";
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

    private string Shared(Consent q) =>
        $"Done: {Name(q.Reader)} may now read {Given(q)}"
        + (q.BothWays && q.Given != Reach.Conversation ? ", and the other way round" : "")
        + $". There, `/twinstance continue` goes on with it. `/twinstance stop` ends it.{Others(q)} Tell the "
        + "person in one line.";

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
            : $" But it is not the only one: {string.Join(" and ", others)} may read this or a part of it too, "
                + "and that was not changed. "
                + string.Join(", ", others.Select(o => $"`stop with {o}`"))
                + " ends it.";
    }

    /// <summary>
    /// Ends sharing. As with giving it, nothing happens if the words are not understood to the last one.
    /// </summary>
    private string? Stop(Asker me, List<Conversation> all, Names names, Meaning m, ref string doubt)
    {
        if (me.Key.Length == 0)
        {
            return "Twinstance could not tell which account this conversation belongs to. "
                + "Sharing can be ended in the Twinstance window, under Shared work.";
        }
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
                    {
                        doubt = $"{x.Name} is the account of this conversation itself, so it is not plain whose "
                            + "sharing should end";
                    }
                    return null;
                }
                if (!x.All && x.Keys.Count == 0)
                {
                    return $"{x.Name} is not signed in to an account that Twinstance knows here, so nothing was "
                        + $"changed. {Grants(me)}";
                }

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
            ? "Stopped "
                + (back ? "reading from" : "for")
                + $" {With(ended)}: from now on nothing more of "
                + (named.Length > 0 ? named : "it")
                + " can be read through Twinstance. What was read before stays in those conversations."
                + (wide == null
                    ? ""
                    : " The permission was "
                        + (named.Length > 0 ? $"not only for {named} but " : "")
                        + "for "
                        + (wide.Project.Length == 0 ? "all projects" : "all work in " + wide.Project)
                        + " and ended as a whole, as no part can be taken out of it.")
            : "Nothing "
                + (back ? "is shared with this account" : "of this account was shared")
                + " here"
                + (keys is { Count: > 0 } && !back ? " with " + string.Join(" and ", keys.Select(Name)) : "")
                + ".")
            + (asked > 0 ? " The window that still asked the person about it was closed." : "")
            + (left.Count > 0 && !back
                ? $" Other sharing by this account goes on, with {With(left)}; `stop everything` ends that too."
                : "")
            + (other && !both && !back
                ? " This account can still read the other side's work; `stop both` ends that too."
                : "");
    }
}
