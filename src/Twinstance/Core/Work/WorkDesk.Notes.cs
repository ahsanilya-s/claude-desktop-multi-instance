using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Twinstance.Core;

// Notes and tasks, and the panel in Claude.
internal sealed partial class WorkDesk
{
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
            {
                return $"Note {gone.Number} belongs to {Name(gone.Owner)}, so it is not removed from here. "
                    + "The person can do that in Twinstance, under Shared work.";
            }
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
                            seen.Select(x =>
                                $"{x.Number}. {x.Text} ("
                                + (x.Owner == me.Key ? "this account" : Name(x.Owner))
                                + $", {Brief.At(x.AtUtc)})")));
        }
        if (seen.Any(x => string.Equals(x.Text, m.Rest, StringComparison.OrdinalIgnoreCase)))
            return "That note is already there.";
        var note = Sharing.AddNote(me.Key, me.Project, Brief.Clean(Words.Cut(m.Rest, 1000)));
        return $"Noted as {note.Number}.{Kept(m.Rest, 1000)} Every account that may read this project's work of this "
            + "account gets it with the brief.";
    }

    private string Line(Asker me, Job j) =>
        Brief.Line(j)
        + (j.TakenIn.Length == 0
            ? ""
            : j.TakenIn == me.In ? ", by this conversation"
            : j.TakenBy == me.Key ? ", by another conversation of this account"
            : ", by " + Name(j.TakenBy));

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
                            ? $"\n(and {jobs.Count - 30} more"
                                + (jobs.Count(j => !j.Done) is var left && left > 30
                                    ? $", {left - 30} of them not done"
                                    : ", all done")
                                + ")"
                            : ""));
        }
        if (m.Act == Act.Add)
        {
            if (m.Rest.Length == 0) return "What is the task? `add TEXT`.";
            var made = Sharing.AddJob(me.Key, me.Project, Brief.Clean(Words.Cut(m.Rest, 1500)));
            return $"Added as task {made.Number}.{Kept(m.Rest, 1500)} In any conversation about this project that "
                + $"may see it, `take {made.Number}` takes it.";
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
                {
                    return $"Task {job.Number} is taken by "
                        + (job.TakenBy == me.Key ? "another conversation of this account" : Name(job.TakenBy))
                        + $" since {Brief.At(job.TakenUtc)}. Do not work on it here. "
                        + $"If that one stopped, the person can free it: `drop {job.Number}`.";
                }
                return Brief.Clean(
                    $"Task {job.Number} is yours: {job.Text}\n"
                        + $"Other conversations now leave it alone. When it is finished: `done {job.Number} RESULT`.");
            case Act.Done:
                if (job.Done)
                {
                    return $"Task {job.Number} was already done"
                        + (job.Result.Length > 0 ? ": " + Words.OneLine(job.Result) : "")
                        + ".";
                }
                if (job.Taken && job.TakenIn != (me.In.Length > 0 ? me.In : me.Key))
                {
                    return $"Task {job.Number} is taken by "
                        + (job.TakenBy == me.Key ? "another conversation of this account" : Name(job.TakenBy))
                        + $", which says when it is done. If that one stopped, `drop {job.Number}` frees it first.";
                }
                Sharing.Finish(job, me.Key, me.In.Length > 0 ? me.In : me.Key, Brief.Clean(Words.Cut(m.Rest, 600)));
                return $"Task {job.Number} is marked as done."
                    + (m.Rest.Length > 600 ? " Only the first 600 characters of the result fit." : "");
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
