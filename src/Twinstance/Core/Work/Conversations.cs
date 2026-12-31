using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Twinstance.Core;

/// <summary>One conversation, as Claude Desktop's own list on this PC describes it.</summary>
internal sealed class Conversation
{
    /// <summary>Claude Desktop's ID, and the ID of the file that holds the text.</summary>
    public string Id = "", FileId = "";

    /// <summary>The account and organisation it belongs to, as in <see cref="Account.Key"/>.</summary>
    public string Owner = "";
    public string Title = "", Folder = "", Branch = "", Detail = "", Needs = "", Record = "";

    /// <summary>The main folder of the project: the git repository, or the folder itself.</summary>
    public string Root = "";

    /// <summary>The Claude it was held in.</summary>
    public Instance Instance = null!;
    public DateTime CreatedUtc, LastUtc;
    public int Turns;
    public bool Archived, Cowork;

    /// <summary>
    /// When its record was read here, by a clock that nobody sets. Its text can be newer than a list of files
    /// made before that.
    /// </summary>
    public long ReadAt;
    private string? code;

    /// <summary>A short name to ask for it by: the beginning of its ID, at least five characters.</summary>
    public string Code { get => code ??= Short(5); private set => code = value; }

    /// <summary>The ID without its fixed parts, so that any length of its beginning can be a code.</summary>
    public static string Bare(string id) =>
        (id.StartsWith("local_", StringComparison.OrdinalIgnoreCase) ? id.Substring(6) : id).Replace("-", "");

    private string Short(int length)
    {
        var id = Bare(Id);
        return id.Substring(0, Math.Min(length, id.Length));
    }

    /// <summary>
    /// Gives each one a code that no other has. The older of two that begin the same keeps the short one, so a code
    /// that was told before stays right. One without a digit could be a word: "added".
    /// </summary>
    public static void Name(IEnumerable<Conversation> all)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in all.OrderBy(c => c.CreatedUtc).ThenBy(c => c.Id, StringComparer.Ordinal))
        {
            var length = 5;
            string next;
            while ((taken.Contains(next = c.Short(length)) || !next.Any(char.IsDigit)) && length < 32)
                length++;
            c.Code = next;
            taken.Add(next);
        }
    }
}

/// <summary>Which folders are the same project.</summary>
internal sealed class Projects
{
    private readonly string profile;
    private readonly string[] wide;
    private readonly Dictionary<string, (string Root, DateTime At)> known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (bool There, DateTime At)> places = new(StringComparer.OrdinalIgnoreCase);

    public Projects(AppEnv env)
    {
        profile = DataFolders.Normal(env.Profile);
        wide =
            new[]
            {
                env.Desktop,
                Path.Combine(env.Profile, "Desktop"),
                Path.Combine(env.Profile, "Documents"),
                Path.Combine(env.Profile, "Downloads"),
                env.Roaming,
                env.Local
            }
                .Select(DataFolders.Normal)
                .ToArray();
    }

    /// <summary>
    /// The main folder of the git repository a folder is in; worktrees count as their repository. Without
    /// git, the folder itself.
    /// </summary>
    public string Root(string folder)
    {
        var start = DataFolders.Normal(folder);
        if (start.Length == 0) return "";
        lock (known)
        {
            if (known.TryGetValue(start, out var k) && DateTime.UtcNow - k.At < TimeSpan.FromMinutes(2))
                return k.Root;
        }
        var root = start;
        for (var dir = Reachable(start) ? start : null; dir != null && !Wide(dir); dir = Path.GetDirectoryName(dir))
        {
            var git = Path.Combine(dir, ".git");
            if (Directory.Exists(git))
            {
                root = dir;
                break;
            }
            if (!File.Exists(git)) continue;

            // A worktree has a file here that points into the main repository.
            var link = Regex.Match(Json.ReadShared(git, 4096) ?? "", @"gitdir:\s*(\S[^\r\n]*)");
            var to = link.Success
                ? DataFolders.Normal(Path.Combine(dir, link.Groups[1].Value.Trim().Replace('/', '\\')))
                : "";
            var at = to.LastIndexOf(@"\.git\worktrees\", StringComparison.OrdinalIgnoreCase);
            root = at > 0 ? to.Substring(0, at) : dir;
            break;
        }
        lock (known) known[start] = (root, DateTime.UtcNow);
        return root;
    }

    /// <summary>
    /// A network folder that is away can take half a minute to say so, at every look. One look for each
    /// server or drive decides, and it gets two seconds.
    /// </summary>
    private bool Reachable(string dir)
    {
        var place = Path.GetPathRoot(dir);
        if (place.Length <= 3 && (place.Length < 3 || new DriveInfo(place).DriveType != DriveType.Network))
            return true;
        lock (known)
        {
            if (places.TryGetValue(place, out var p) && DateTime.UtcNow - p.At < TimeSpan.FromMinutes(5))
                return p.There;
        }
        var look = Task.Run(() => Directory.Exists(place));
        var there = look.Wait(2000) && look.Result;
        lock (known) places[place] = (there, DateTime.UtcNow);
        return there;
    }

    /// <summary>
    /// The same project, or one folder inside the other. Folders that hold everything, such as a drive, do
    /// not count.
    /// </summary>
    public bool Same(string a, string b) =>
        a.Length > 0 && b.Length > 0 && (DataFolders.Same(a, b) || Inside(a, b) || Inside(b, a));

    /// <summary>Whether a permission for one folder also counts for another: the same one, or one inside it.</summary>
    public bool Covers(string project, string folder) =>
        folder.Length > 0 && (DataFolders.Same(project, folder) || Inside(folder, project));

    private bool Inside(string inner, string outer) =>
        !Wide(outer)
        && DataFolders.Normal(inner).StartsWith(DataFolders.Normal(outer) + "\\", StringComparison.OrdinalIgnoreCase);

    private bool Wide(string dir) =>
        Path.GetPathRoot(dir).TrimEnd('\\') == dir.TrimEnd('\\')
        || (profile + "\\").StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)
        || wide.Contains(dir, StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Lists the conversations of every account on this PC. Read only. The folder a record lies in says whose it is, so
/// accounts that took turns in one window are told apart.
/// </summary>
internal sealed class Conversations
{
    private readonly AppEnv env;
    public Projects Projects { get; }

    private readonly Dictionary<string, (long Size, DateTime Time, Conversation? Item)> known = new(
        StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, (long At, Dictionary<string, (string Path, DateTime Time)> Files)> homes = new(
        StringComparer.OrdinalIgnoreCase);

    private readonly LinkedList<(string Path, StoryReader Reader)> stories = new();

    public Conversations(AppEnv env)
    {
        this.env = env;
        Projects = new Projects(env);
    }

    /// <summary>All conversations, the most recently used first.</summary>
    public List<Conversation> All(IEnumerable<Instance> instances)
    {
        var all = new List<Conversation>();
        lock (known)
        {
            foreach (var instance in instances)
            {
                var dir = DataFolders.Resolve(env, instance);
                all.AddRange(Records(instance, Path.Combine(dir, "claude-code-sessions"), false));
                all.AddRange(Records(instance, Path.Combine(dir, "local-agent-mode-sessions"), true));
            }
        }
        all = all.GroupBy(c => c.Id)
            .Select(g => g.OrderByDescending(c => c.LastUtc).First())
            .OrderByDescending(c => c.LastUtc)
            .ToList();
        lock (known) Conversation.Name(all);
        return all;
    }

    private List<Conversation> Records(Instance instance, string dir, bool cowork)
    {
        var found = new List<Conversation>();
        dir = Lines.Long(dir);
        try
        {
            if (!Directory.Exists(dir)) return found;
            foreach (var account in new DirectoryInfo(dir).GetDirectories())
            {
                foreach (var org in account.GetDirectories())
                {
                    foreach (var file in org.GetFiles("local_*.json"))
                    {
                        if (!known.TryGetValue(file.FullName, out var k)
                            || k.Size != file.Length
                            || k.Time != file.LastWriteTimeUtc)
                        {
                            if (Parse(file.FullName, account.Name + "/" + org.Name, cowork, out var item))
                                known[file.FullName] = k = (file.Length, file.LastWriteTimeUtc, item);
                        }
                        if (k.Item == null) continue;
                        k.Item.Instance = instance;
                        k.Item.Root = Projects.Root(k.Item.Folder);
                        found.Add(k.Item);
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return found;
    }

    /// <summary>
    /// Reads a record. False if another program holds it just now: then what was known before stays, and the
    /// next look tries again.
    /// </summary>
    private static bool Parse(string path, string owner, bool cowork, out Conversation? found)
    {
        byte[] data;
        found = null;
        var now = Stopwatch.GetTimestamp();
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > 64 << 20) return true;
            data = new byte[stream.Length];
            int used = 0, n;
            while (used < data.Length && (n = stream.Read(data, used, data.Length - used)) > 0) used += n;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var item = new Conversation
        {
            Owner = owner,
            Record = path,
            Cowork = cowork,
            ReadAt = now,
            Id = Path.GetFileNameWithoutExtension(path)
        };
        string folder = "", origin = "";
        var c = new JsonCursor(data, 0, data.Length);
        while (c.Next())
        {
            var v = c.Value;
            if (c.Is("cliSessionId"))
            {
                item.FileId = v.Text(80);
            }
            else if (c.Is("title"))
            {
                item.Title = Words.OneLine(v.Text(200));
            }
            else if (c.Is("cwd"))
            {
                folder = v.Text(400);
            }
            else if (c.Is("originCwd"))
            {
                origin = v.Text(400);
            }
            else if (c.Is("userSelectedFolders"))
            {
                foreach (var f in v.Items())
                {
                    origin = f.Text(400);
                    break;
                }
            }
            else if (c.Is("createdAt"))
            {
                item.CreatedUtc = Json.FromUnix(v.Number, true) ?? default;
            }
            else if (c.Is("lastActivityAt"))
            {
                item.LastUtc = Json.FromUnix(v.Number, true) ?? default;
            }
            else if (c.Is("isArchived"))
            {
                item.Archived = v.IsTrue;
            }
            else if (c.Is("completedTurns"))
            {
                item.Turns = (int)(v.Number ?? 0);
            }
            else if (c.Is("workedBranches"))
            {
                foreach (var b in v.Items()) item.Branch = b.Text(200);
            }
            else if (c.Is("postTurnSummary"))
            {
                item.Detail = Words.OneLine(v["status_detail"].Text(300));
                item.Needs = Words.OneLine(v["needs_action"].Text(300));
            }
        }

        // In Cowork the working folder is inside its own small computer; the folder the person chose is the real one.
        item.Folder = cowork || folder.Length == 0 ? origin : folder;
        if (c.Complete && Regex.IsMatch(item.FileId, "^[0-9A-Za-z-]{8,64}$") && item.LastUtc != default)
            found = item;
        return true;
    }

    /// <summary>The file with the text of a conversation, or null if it is gone.</summary>
    public string? FileOf(Conversation c) => Locate(c)?.Path;

    /// <summary>Whether something was written in it in the last minutes, so Claude is probably at work in it.</summary>
    public bool Active(Conversation c) => Locate(c) is { } f && DateTime.UtcNow - f.Time < TimeSpan.FromMinutes(4);

    private (string Path, DateTime Time)? Locate(Conversation c)
    {
        // Two places are searched: an instance can have its own settings folder or share the normal one.
        foreach (var home in c.Cowork
                ? new[] { Path.Combine(c.Record.Substring(0, c.Record.Length - 5), ".claude") }
                : new[] { c.Instance.CodeDir, env.SharedCodeDir })
        {
            if (home.Length > 0 && Files(home, c.ReadAt).TryGetValue(c.FileId, out var file)) return file;
        }
        return null;
    }

    /// <summary>
    /// The text files of a Claude. One look is good for three seconds, but not for a conversation that came
    /// after it.
    /// </summary>
    private Dictionary<string, (string Path, DateTime Time)> Files(string home, long since)
    {
        lock (homes)
        {
            var now = Stopwatch.GetTimestamp();
            if (homes.TryGetValue(home, out var known) && known.At > since && now - known.At < 3 * Stopwatch.Frequency)
                return known.Files;
            var files = new Dictionary<string, (string, DateTime)>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var projects = new DirectoryInfo(Lines.Long(Path.Combine(home, "projects")));
                if (projects.Exists)
                {
                    foreach (var dir in projects.GetDirectories())
                    {
                        foreach (var file in new DirectoryInfo(Lines.Long(dir.FullName)).GetFiles("*.jsonl"))
                            files[Path.GetFileNameWithoutExtension(file.Name)] = (file.FullName, file.LastWriteTimeUtc);
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            homes[home] = (now, files);
            return files;
        }
    }

    /// <summary>
    /// Reads what happened in a conversation. The last few stay in memory, so a second look only reads what
    /// is new.
    /// </summary>
    public Story? Read(Conversation c)
    {
        if (FileOf(c) is not { } path) return null;
        lock (stories)
        {
            var at = stories.First;
            while (at != null && at.Value.Path != path) at = at.Next;
            if (at != null)
                stories.Remove(at);
            else
                at = new LinkedListNode<(string, StoryReader)>((path, new StoryReader(path)));
            try
            {
                var story = at.Value.Reader.Read();
                stories.AddFirst(at);
                if (stories.Count > 6) stories.RemoveLast();
                return story;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write("Conversation not read: " + e.GetType().Name);
                return null;
            }
        }
    }
}
