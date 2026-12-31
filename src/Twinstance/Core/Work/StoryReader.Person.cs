using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// What was said to Claude: by the person, by other conversations, and by what ran in the background.
internal sealed partial class StoryReader
{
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
            @"^\s*(<(task-notification|system-reminder|local-command|bash-std|teammate-message|cross-session|"
                + @"agent-message|ci-monitor|side-sessions|scheduled-task|user-prompt-submit-hook)|Caveat: |"
                + @"\[SYSTEM NOTIFICATION|This session is being continued)");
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
            return ($"/{command.Groups[1].Value} "
                + Regex.Match(text, @"<command-args>([\s\S]*?)</command-args>").Groups[1].Value).Trim();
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
}
