using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// Going on with other work: the brief, what is new since the last one, and who may have it.
internal sealed partial class WorkDesk
{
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
        {
            return $"The text of \"{c.Title}\" is no longer on this PC. "
                + "Claude deletes old conversation files after a while.";
        }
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
                        ? $"- A conversation of {Name(o.Owner)} that is not shared with this account. "
                            + $"`continue {o.Code}` asks the person."
                        : $"- \"{o.Title}\" of {Name(o.Owner)} (`read {o.Code}`)."
                            + (List.Read(o) is { } s ? Brief.Wanted(s, from.AtUtc) : ""));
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
            ? $"- `{c.Code}` \"{c.Title}\" - {who}, {when}"
                + (c.Detail.Length > 0 ? ": " + Words.Cut(c.Detail, 120) : "")
            : $"- `{c.Code}` a conversation of {who}, {when}, not shared with this account (`continue {c.Code}` "
                + "asks the person)";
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
            no = "Twinstance could not tell which account this conversation belongs to, so it cannot check the "
                + "permission and read nothing.";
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
}
