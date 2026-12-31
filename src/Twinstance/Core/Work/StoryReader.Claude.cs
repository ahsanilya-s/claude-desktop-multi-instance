using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

// What Claude said and did.
internal sealed partial class StoryReader
{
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
            @"\n(If you need specific details from before compaction|"
                + @"Continue the conversation from where it left off|Please continue the conversation from where)",
            RegexOptions.RightToLeft);
        return (tail.Success ? text.Substring(0, tail.Index) : text).Trim();
    }
}
