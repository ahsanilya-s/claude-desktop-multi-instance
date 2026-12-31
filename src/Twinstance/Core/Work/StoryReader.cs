using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>
/// Reads the conversation files of Claude Code. Their layout is internal to Claude and changes, so every field is
/// optional and unknown lines are passed over. A file that grew is read on from where it was left.
/// </summary>
internal sealed partial class StoryReader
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
        return $"{all.Substring(0, Math.Max(all.LastIndexOfAny(new[] { ' ', '\n' }), most / 3))} …\n"
            + $"(a part in the middle is not read, because the text is longer than {most:N0} characters)\n"
            + end.TrimStart();
    }
}
