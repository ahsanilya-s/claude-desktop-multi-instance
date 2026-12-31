using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Twinstance.Core;

/// <summary>
/// The person allowed one account to read another account's work. Accounts are named as in <see cref="Account.Key"/>.
/// </summary>
internal sealed class Grant
{
    public string Owner = "", Reader = "";

    /// <summary>The project's main folder, or empty for all projects.</summary>
    public string Project = "";

    /// <summary>One conversation only, or empty.</summary>
    public string Conversation = "", Title = "";
    public DateTime AtUtc;
}

/// <summary>Something worth knowing in every conversation about a project, whichever account it is in.</summary>
internal sealed class Note
{
    public int Number;
    public string Owner = "", Project = "", Text = "";
    public DateTime AtUtc;
}

/// <summary>A piece of work that one conversation can take, so two of them do not do the same.</summary>
internal sealed class Job
{
    public int Number;
    public string Owner = "", Project = "", Text = "", Result = "";

    /// <summary>The account and the conversation that took it. Empty while it is free.</summary>
    public string TakenBy = "", TakenIn = "";
    public DateTime AtUtc, TakenUtc, DoneUtc;
    public bool Done => DoneUtc != default;
    public bool Taken => TakenIn.Length > 0 && !Done;
}

/// <summary>Who read what, so the person can look it up, and so a second read brings only what is new.</summary>
internal sealed class Reading
{
    public DateTime AtUtc, UpToUtc;
    public string Reader = "", ReaderIn = "", Owner = "", Conversation = "", Title = "", What = "";
    public int Tokens;
}

/// <summary>
/// What accounts share on this PC: permissions, notes, tasks and the list of reads. Nothing is shared until the person
/// says so. This is consent, not a lock: every account runs as the same Windows user, who can open all the
/// files anyway.
/// </summary>
internal sealed class Sharing
{
    private readonly string file;
    private readonly Projects projects;
    private readonly object gate = new();
    private readonly List<Grant> grants = new();
    private readonly List<Note> notes = new();
    private readonly List<Job> jobs = new();
    private readonly List<Reading> readings = new();
    private readonly HashSet<string> gone = new();
    private DateTime tried;
    public event Action? Changed;

    /// <summary>Permission was taken back, or an account left. What was written out for others has to go.</summary>
    public event Action? Ended;

    /// <summary>
    /// Why the last change is not on the disk, or empty. Until it is, the change is lost when the app closes.
    /// </summary>
    public string Unsaved { get; private set; } = "";

    /// <summary>
    /// Why the list cannot be read now, or empty. Until it can, nothing counts as shared and nothing can be
    /// changed: the change would write over what is in the file.
    /// </summary>
    public string Unread { get; private set; } = "";

    public Sharing(AppEnv env, Projects projects)
    {
        file = Path.Combine(env.OwnDir, "work", "shared.json");
        this.projects = projects;
        Load(20);
    }

    public List<Grant> Grants => Now(grants);
    public List<Note> Notes => Now(notes);
    public List<Job> Jobs => Now(jobs);
    public List<Reading> Readings => Now(readings);

    private List<T> Now<T>(List<T> list)
    {
        lock (gate)
        {
            if (Unread.Length > 0 && DateTime.UtcNow - tried > TimeSpan.FromMilliseconds(300)) Load(1);
            return list.ToList();
        }
    }

    /// <summary>Before each change.</summary>
    private void Ready()
    {
        if (Unread.Length > 0) Load(10);
        if (Unread.Length > 0)
        {
            throw new IOException(
                "Twinstance cannot change its permissions, notes and tasks right now, because another program "
                    + "holds their file. Nothing was changed. Try again in a moment.\n\n"
                    + file);
        }
    }

    // ---- permission

    /// <summary>An account may always read its own work. Another account's only with a grant that covers it.</summary>
    public bool May(string reader, Conversation c) =>
        reader.Length > 0
        && (reader == c.Owner
            || Grants.Any(g =>
                g.Owner == c.Owner
                && g.Reader == reader
                && (g.Conversation.Length > 0
                    ? g.Conversation == c.Id
                    : g.Project.Length == 0 || projects.Covers(g.Project, c.Root))));

    /// <summary>
    /// Whether it may see an account's notes and tasks for a project. A grant for one conversation is not
    /// enough.
    /// </summary>
    public bool May(string reader, string owner, string project) =>
        reader.Length > 0
        && (reader == owner
            || Grants.Any(g =>
                g.Owner == owner
                && g.Reader == reader
                && g.Conversation.Length == 0
                && (g.Project.Length == 0 || projects.Covers(g.Project, project))));

    public void Allow(Grant grant)
    {
        if (grant.Owner.Length == 0 || grant.Reader.Length == 0 || grant.Owner == grant.Reader) return;
        lock (gate)
        {
            Ready();
            grants.RemoveAll(g =>
                g.Owner == grant.Owner
                && g.Reader == grant.Reader
                && g.Conversation == grant.Conversation
                && (g.Project == grant.Project || DataFolders.Same(g.Project, grant.Project)));
            if (grant.AtUtc == default) grant.AtUtc = DateTime.UtcNow;
            grants.Add(grant);
            Save();
        }
        Log.Write(
            "Sharing allowed for "
                + (grant.Conversation.Length > 0
                    ? "one conversation"
                    : grant.Project.Length > 0 ? "one project"
                    : "all projects"));
        Changed?.Invoke();
    }

    /// <summary>Takes permission back. It counts from the next read on.</summary>
    public int Stop(Func<Grant, bool> which)
    {
        int n;

        // twice, so the previous version of the file has no trace of it either
        lock (gate)
        {
            Ready();
            n = grants.RemoveAll(g => which(g));
            if (n > 0)
            {
                Save();
                Save();
            }
        }
        if (n > 0)
        {
            Log.Write($"Sharing stopped: {n}");
            Ended?.Invoke();
            Changed?.Invoke();
        }
        return n;
    }

    // ---- notes and tasks

    public List<Note> NotesFor(string reader, string project) =>
        Notes.Where(n => projects.Same(n.Project, project) && May(reader, n.Owner, n.Project)).ToList();

    public List<Job> JobsFor(string reader, string project) =>
        Jobs.Where(j => projects.Same(j.Project, project) && May(reader, j.Owner, j.Project)).ToList();

    public Note AddNote(string owner, string project, string text)
    {
        var note = new Note { Owner = owner, Project = project, Text = text, AtUtc = DateTime.UtcNow };
        lock (gate)
        {
            Ready();
            note.Number = notes.Select(n => n.Number).DefaultIfEmpty().Max() + 1;
            notes.Add(note);
            Save();
        }
        Changed?.Invoke();
        return note;
    }

    public void Remove(Note note)
    {
        lock (gate)
        {
            Ready();
            notes.Remove(note);
            Save();
        }
        Changed?.Invoke();
    }

    public Job AddJob(string owner, string project, string text)
    {
        var job = new Job { Owner = owner, Project = project, Text = text, AtUtc = DateTime.UtcNow };

        // Counted over all projects: whoever works in the folder above two projects sees the tasks of both.
        // Finished ones go after a month.
        lock (gate)
        {
            Ready();
            jobs.RemoveAll(j => j.Done && j.DoneUtc < DateTime.UtcNow.AddDays(-30));
            job.Number = jobs.Select(j => j.Number).DefaultIfEmpty().Max() + 1;
            jobs.Add(job);
            Save();
        }
        Changed?.Invoke();
        return job;
    }

    /// <summary>Takes a task for a conversation. False if another conversation has it.</summary>
    public bool Take(Job job, string account, string conversation)
    {
        lock (gate)
        {
            Ready();
            if (job.Done || (job.Taken && job.TakenIn != conversation)) return false;
            job.TakenBy = account;
            job.TakenIn = conversation;
            job.TakenUtc = DateTime.UtcNow;
            Save();
        }
        Changed?.Invoke();
        return true;
    }

    public void Finish(Job job, string account, string conversation, string result)
    {
        lock (gate)
        {
            Ready();
            if (!job.Taken)
            {
                job.TakenBy = account;
                job.TakenIn = conversation;
            }
            job.DoneUtc = DateTime.UtcNow;
            job.Result = result;
            Save();
        }
        Changed?.Invoke();
    }

    public void Free(Job job)
    {
        lock (gate)
        {
            Ready();
            job.TakenBy = job.TakenIn = job.Result = "";
            job.TakenUtc = job.DoneUtc = default;
            Save();
        }
        Changed?.Invoke();
    }

    public void Remove(Job job)
    {
        lock (gate)
        {
            Ready();
            jobs.Remove(job);
            Save();
        }
        Changed?.Invoke();
    }

    /// <summary>Puts back what was just removed, for a click that was a mistake.</summary>
    public void Restore(object removed)
    {
        lock (gate)
        {
            Ready();
            if (removed is Note n && !notes.Contains(n)) notes.Add(n);
            if (removed is Job j && !jobs.Contains(j))
            {
                if (jobs.Any(x => x.Number == j.Number)) j.Number = jobs.Max(x => x.Number) + 1;
                jobs.Add(j);
            }
            Save();
        }
        Changed?.Invoke();
    }

    public void Read(Reading reading)
    {
        lock (gate)
        {
            if (Unread.Length > 0) return;
            readings.Add(reading);
            if (readings.Count > 400) readings.RemoveRange(0, readings.Count - 400);
            Save();
        }
        Changed?.Invoke();
    }

    /// <summary>Drops everything about an account that is no longer used here.</summary>
    public void Forget(string accountId)
    {
        lock (gate)
        {
            gone.Add(accountId);
            if (Unread.Length > 0)
                Load(10);
            else
                Drop();
        }
        Ended?.Invoke();
        Changed?.Invoke();
    }

    private void Drop()
    {
        if (gone.Count == 0) return;
        bool Of(string key) => gone.Contains(key.Split('/')[0]);
        grants.RemoveAll(g => Of(g.Owner) || Of(g.Reader));
        notes.RemoveAll(n => Of(n.Owner));
        jobs.RemoveAll(j => Of(j.Owner));
        readings.RemoveAll(r => Of(r.Owner) || Of(r.Reader));
        gone.Clear();
        if (File.Exists(file))
        {
            Save();
            Save();
        }
        foreach (var f in new[] { file, file + ".bak" })
        {
            try
            {
                File.Delete(f + ".damaged");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Tries again to read what could not be read, and to write what could not be written.</summary>
    public void Retry()
    {
        lock (gate)
        {
            if (Unread.Length > 0)
                Load(10);
            else if (Unsaved.Length > 0)
                Save();
        }
    }

    // ---- file

    /// <summary>
    /// Kept with each permission. One letter changed on a bad disk could otherwise turn "this conversation" into "all
    /// projects", so a permission that does not fit its value counts as none.
    /// </summary>
    private static string Sign(Grant g)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(
            sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", g.Owner, g.Reader, g.Project, g.Conversation))))
            .Substring(0, 12);
    }

    private void Load(int tries)
    {
        grants.Clear();
        notes.Clear();
        jobs.Clear();
        readings.Clear();
        Dictionary<string, object?>? root = null;
        var before = Unread;
        foreach (var f in new[] { file, file + ".bak" })
        {
            string? text;
            try
            {
                text = Json.ReadOwn(f, tries);
            }
            catch (IOException e)
            {
                // not the version before instead: what was added since would be lost with the next save
                Unread = e.Message;
                tried = DateTime.UtcNow;
                if (before != Unread) Log.Write("Shared work not read: " + e.Message);
                return;
            }
            if (text == null) continue;
            if ((root = Json.ParseObject(text)) != null) break;
            Json.KeepDamaged(f);
        }
        Unread = "";
        if (before.Length > 0) Log.Write("Shared work read");
        DateTime At(Dictionary<string, object?> m, string key) => Json.FromUnix(m.Number(key), false) ?? default;
        foreach (var m in root.Items("grants"))
        {
            var g = new Grant
            {
                Owner = m.Text("owner"),
                Reader = m.Text("reader"),
                Project = m.Text("project"),
                Conversation = m.Text("conversation"),
                Title = m.Text("title"),
                AtUtc = At(m, "at")
            };
            if (g.Owner.Length > 0 && g.Reader.Length > 0 && m.Text("sign") == Sign(g))
                grants.Add(g);
            else
                Log.Write("A damaged permission was dropped");
        }
        foreach (var m in root.Items("notes"))
        {
            notes.Add(new Note
            {
                Number = (int)(m.Number("number") ?? 0),
                Owner = m.Text("owner"),
                Project = m.Text("project"),
                Text = m.Text("text"),
                AtUtc = At(m, "at")
            });
        }
        foreach (var m in root.Items("tasks"))
        {
            jobs.Add(new Job
            {
                Number = (int)(m.Number("number") ?? 0),
                Owner = m.Text("owner"),
                Project = m.Text("project"),
                Text = m.Text("text"),
                Result = m.Text("result"),
                TakenBy = m.Text("takenBy"),
                TakenIn = m.Text("takenIn"),
                AtUtc = At(m, "at"),
                TakenUtc = At(m, "taken"),
                DoneUtc = At(m, "done")
            });
        }
        foreach (var m in root.Items("reads"))
        {
            readings.Add(new Reading
            {
                AtUtc = At(m, "at"),
                UpToUtc = At(m, "upTo"),
                Reader = m.Text("reader"),
                ReaderIn = m.Text("readerIn"),
                Owner = m.Text("owner"),
                Conversation = m.Text("conversation"),
                Title = m.Text("title"),
                What = m.Text("what"),
                Tokens = (int)(m.Number("tokens") ?? 0)
            });
        }
        Drop();
    }

    private void Save()
    {
        static object? T(DateTime at) => at == default ? null : Json.ToUnix(at);
        var all = new Dictionary<string, object?>
        {
            ["version"] = 1,
            ["grants"] =
                grants.Select(g => new Dictionary<string, object?>
                {
                    ["owner"] = g.Owner,
                    ["reader"] = g.Reader,
                    ["project"] = g.Project,
                    ["conversation"] = g.Conversation,
                    ["title"] = g.Title,
                    ["at"] = T(g.AtUtc),
                    ["sign"] = Sign(g)
                })
                    .ToList(),
            ["notes"] =
                notes.Select(n => new Dictionary<string, object?>
                {
                    ["number"] = n.Number,
                    ["owner"] = n.Owner,
                    ["project"] = n.Project,
                    ["text"] = n.Text,
                    ["at"] = T(n.AtUtc)
                })
                    .ToList(),
            ["tasks"] =
                jobs.Select(j => new Dictionary<string, object?>
                {
                    ["number"] = j.Number,
                    ["owner"] = j.Owner,
                    ["project"] = j.Project,
                    ["text"] = j.Text,
                    ["result"] = j.Result,
                    ["takenBy"] = j.TakenBy,
                    ["takenIn"] = j.TakenIn,
                    ["at"] = T(j.AtUtc),
                    ["taken"] = T(j.TakenUtc),
                    ["done"] = T(j.DoneUtc)
                })
                    .ToList(),
            ["reads"] =
                readings.Select(r => new Dictionary<string, object?>
                {
                    ["at"] = T(r.AtUtc),
                    ["upTo"] = T(r.UpToUtc),
                    ["reader"] = r.Reader,
                    ["readerIn"] = r.ReaderIn,
                    ["owner"] = r.Owner,
                    ["conversation"] = r.Conversation,
                    ["title"] = r.Title,
                    ["what"] = r.What,
                    ["tokens"] = r.Tokens
                })
                    .ToList(),
        };

        // A virus scanner or a backup can hold the file for a moment.
        for (var n = 1; ; n++)
        {
            try
            {
                Json.WriteFile(file, all);
                Unsaved = "";
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (n < 4)
                {
                    Thread.Sleep(30 * n);
                    continue;
                }
                Unsaved = e.Message;
                Log.Write("Shared work not saved: " + e.Message);
                return;
            }
        }
    }
}
