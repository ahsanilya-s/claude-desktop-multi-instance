using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>
/// One Claude the user can open. Number 1 is the normal Claude, which the app never changes or quits.
/// </summary>
public sealed class Instance
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Label { get; set; } = "";
    public string Color { get; set; } = "";
    public string DataDir { get; set; } = "";

    /// <summary>Its own Claude Code settings folder, or empty to share the normal one.</summary>
    public string CodeDir { get; set; } = "";

    /// <summary>A reset time the user typed in.</summary>
    public DateTime? ReminderUtc { get; set; }

    public bool IsMain => Number == 1;
    public string Title => Label.Length > 0 ? $"Claude {Number} - {Label}" : $"Claude {Number}";

    /// <summary>Identity Windows uses to group taskbar buttons. No spaces allowed.</summary>
    public string AppId => $"Twinstance.{Id}";
}

public sealed class Settings
{
    public bool ReopenAfterUpdate { get; set; } = true;
    public bool NotifyResets { get; set; } = true;
    public bool NotifyHighUsage { get; set; } = true;

    /// <summary>Minutes of warning before a known reset. 0 means only at the reset itself.</summary>
    public int ResetLeadMinutes { get; set; }
    public string Theme { get; set; } = "system";
    public bool DesktopShortcuts { get; set; } = true;
    public bool WelcomeSeen { get; set; }
}

/// <summary>Loads and saves the list of instances, and adopts the ones made by the v0.1 script.</summary>
public sealed class InstanceStore
{
    public static readonly string[] Palette = {
        "#2563EB", "#15803D", "#9333EA", "#B45309", "#DB2777", "#0F766E", "#475569", "#DC2626"
    };

    public const string MainId = "main";

    private readonly AppEnv env;
    public List<Instance> Instances { get; } = new();
    public Settings Settings { get; private set; } = new();

    /// <summary>E-mail address per account ID, found in Claude's local files. Kept on this PC only.</summary>
    public Dictionary<string, string> Accounts { get; } = new();

    /// <summary>Instances of the v0.1 script that the user removed, so they are not taken over again.</summary>
    public HashSet<string> RemovedOld { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Last exact weekly reset per account, as Claude reported it.</summary>
    public Dictionary<string, DateTime> WeeklyResets { get; } = new();

    /// <summary>Notifications already shown, so a restart does not repeat them.</summary>
    public HashSet<string> Notified { get; } = new();
    public Instance Main => Instances[0];

    public InstanceStore(AppEnv env)
    {
        this.env = env;
    }

    public static bool ValidId(string? id) => id != null && Regex.IsMatch(id, "^[A-Za-z0-9-]{1,32}$");

    /// <summary>A label that is safe in file names, window titles and shortcuts.</summary>
    public static string CleanLabel(string? text)
    {
        var clean = Regex.Replace(text ?? "", @"[\\/:*?""<>|\p{C}]", "");
        clean = Regex.Replace(clean, @"\s+", " ").Trim().TrimEnd('.');
        return clean.Length > 40 ? clean.Substring(0, 40).Trim() : clean;
    }

    public Instance? Find(string? idOrNumber) => Instances.FirstOrDefault(i =>
        string.Equals(i.Id, idOrNumber, StringComparison.OrdinalIgnoreCase) || i.Number.ToString() == idOrNumber);

    /// <param name="tries">How often to try if another program holds the file, 20 times a second.</param>
    public void Load(int tries = 80)
    {
        Instances.Clear();
        Accounts.Clear();
        Notified.Clear();
        WeeklyResets.Clear();
        RemovedOld.Clear();
        var root = ReadSettings(tries);
        var s = root.Map("settings");
        Settings = new Settings
        {
            ReopenAfterUpdate = s.Flag("reopenAfterUpdate", true),
            NotifyResets = s.Flag("notifyResets", true),
            NotifyHighUsage = s.Flag("notifyHighUsage", true),
            ResetLeadMinutes = (int)Math.Max(0, Math.Min(60, s.Number("resetLeadMinutes") ?? 0)),
            Theme = s.Text("theme", "system"),
            DesktopShortcuts = s.Flag("desktopShortcuts", true),
            WelcomeSeen = s.Flag("welcomeSeen", false),
        };
        foreach (var pair in root.Map("accounts") ?? new())
            if (pair.Value is string mail) Accounts[pair.Key] = mail;
        if (root.Map("weeklyResets") is { } resets)
        {
            foreach (var key in resets.Keys)
                if (Json.FromUnix(resets.Number(key), false) is { } at) WeeklyResets[key] = at;
        }
        if (root.Get("notified") is IEnumerable<object> keys)
            foreach (var k in keys.OfType<string>()) Notified.Add(k);
        if (root.Get("removedOld") is IEnumerable<object> gone)
            foreach (var id in gone.OfType<string>()) RemovedOld.Add(id);
        foreach (var item in root.Items("instances"))
        {
            var id = item.Text("id");
            var number = (int)(item.Number("number") ?? 0);
            if (!ValidId(id) || number < 1 || Find(id) != null || Instances.Any(i => i.Number == number))
                continue;
            Instances.Add(new Instance
            {
                Id = id,
                Number = number,
                Label = CleanLabel(item.Text("label")),
                Color = ColorOr(item.Text("color"), number),
                DataDir = item.Text("dataDir"),
                CodeDir = item.Text("codeDir"),
                ReminderUtc = Json.FromUnix(item.Number("reminder"), false),
            });
        }
        if (Instances.All(i => i.Number != 1))
            Instances.Add(new Instance { Id = MainId, Number = 1, Color = "" });
        Instances.RemoveAll(i => i.Number > 1 && i.DataDir.Length == 0);
        ImportOldInstances();
        Instances.Sort((a, b) => a.Number.CompareTo(b.Number));
    }

    private Dictionary<string, object?>? ReadSettings(int tries)
    {
        foreach (var file in new[] { env.SettingsFile, env.SettingsFile + ".bak" })
        {
            string? text;
            try
            {
                text = Json.ReadOwn(file, tries);
            }
            catch (IOException e)
            {
                // starting without them would lose the list of Claudes
                throw new IOException(
                    "Twinstance cannot read its settings, because another program holds the file. "
                        + "Try again in a moment.\n\n"
                        + file,
                    e);
            }
            if (text == null) continue;
            if (Json.ParseObject(text) is { } root) return root;
            Json.KeepDamaged(file);
        }
        return null;
    }

    public void Save() => Json.WriteFile(env.SettingsFile, new Dictionary<string, object?>
    {
        ["version"] = 1,
        ["settings"] = new Dictionary<string, object?>
        {
            ["reopenAfterUpdate"] = Settings.ReopenAfterUpdate,
            ["notifyResets"] = Settings.NotifyResets,
            ["notifyHighUsage"] = Settings.NotifyHighUsage,
            ["resetLeadMinutes"] = Settings.ResetLeadMinutes,
            ["theme"] = Settings.Theme,
            ["desktopShortcuts"] = Settings.DesktopShortcuts,
            ["welcomeSeen"] = Settings.WelcomeSeen,
        },
        ["instances"] =
            Instances.Select(i => new Dictionary<string, object?>
            {
                ["id"] = i.Id,
                ["number"] = i.Number,
                ["label"] = i.Label,
                ["color"] = i.Color,
                ["dataDir"] = i.DataDir,
                ["codeDir"] = i.CodeDir,
                ["reminder"] = i.ReminderUtc is { } r ? Json.ToUnix(r) : null,
            })
                .ToList(),
        ["accounts"] = Accounts.ToDictionary(p => p.Key, p => (object?)p.Value),
        ["weeklyResets"] = WeeklyResets.ToDictionary(p => p.Key, p => (object?)Json.ToUnix(p.Value)),
        ["removedOld"] = RemovedOld.ToList(),
        ["notified"] = Notified.Skip(Math.Max(0, Notified.Count - 200)).ToList(),
    });

    /// <summary>Adds the next Claude. Its folder is always new, so it can never overwrite another instance.</summary>
    public Instance Add(string label = "", bool separateCode = true)
    {
        var number = Instances.Max(i => i.Number) + 1;
        string id, dir;
        while (true)
        {
            id = $"Claude{number}";
            dir = Path.Combine(env.ClaudeDataRoot, $"twinstance-{number}");
            if (Find(id) == null && !Directory.Exists(dir)) break;
            number++;
        }
        var instance = new Instance
        {
            Id = id,
            Number = number,
            Label = CleanLabel(label),
            Color = DefaultColor(number),
            DataDir = dir,
            CodeDir = separateCode ? Path.Combine(env.Profile, $".claude-twinstance-{number}") : "",
        };
        Instances.Add(instance);
        Save();
        return instance;
    }

    public static string DefaultColor(int number) => Palette[Math.Max(0, number - 2) % Palette.Length];

    private static string ColorOr(string color, int number) =>
        Regex.IsMatch(color, "^#[0-9A-Fa-f]{6}$") ? color : number == 1 ? "" : DefaultColor(number);

    /// <summary>Takes over instances made by the v0.1 script. Their data is left exactly where it is.</summary>
    private void ImportOldInstances()
    {
        var labels = new Dictionary<string, (int Number, string Label)>(StringComparer.OrdinalIgnoreCase);
        var old = Json.ParseObject(Json.ReadShared(Path.Combine(env.Profile, @"ClaudeInstances\instances.json")) ?? "");
        foreach (var item in old.Items("instances"))
            labels[item.Text("name")] = ((int)(item.Number("number") ?? 0), CleanLabel(item.Text("label")));
        if (old != null
            && !File.Exists(env.SettingsFile)
            && Main.Label.Length == 0
            && old.Text("mainLabel") is { Length: > 0 } main
            && main != "Main")
        {
            Main.Label = CleanLabel(main);
        }

        var names = new SortedSet<string>(labels.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[] { env.Roaming, Path.Combine(env.PackageCache, "Roaming") })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var dir in Directory.GetDirectories(root, "Claude-*"))
            {
                if (File.Exists(Path.Combine(dir, "Local State")))
                    names.Add(Path.GetFileName(dir).Substring(7));
            }
        }
        foreach (var name in names)
        {
            var dir = Path.Combine(env.Roaming, "Claude-" + name);
            if (!ValidId(name)
                || RemovedOld.Contains(name)
                || Find(name) != null
                || Instances.Any(i => DataFolders.Same(i.DataDir, dir)))
            {
                continue;
            }
            labels.TryGetValue(name, out var known);
            var number = known.Number;
            if (number < 2 && Regex.Match(name, @"^Instance(\d{1,3})$") is { Success: true } m)
                number = int.Parse(m.Groups[1].Value);
            if (number < 2 || Instances.Any(i => i.Number == number))
                number = Instances.Max(i => i.Number) + 1;
            Instances.Add(new Instance
            {
                Id = name,
                Number = number,
                Label = known.Label ?? "",
                Color = DefaultColor(number),
                DataDir = dir
            });
            Log.Write($"Adopted {name} from the earlier version as Claude {number}");
        }
    }

    /// <summary>Drops what was remembered about an account that is no longer used here.</summary>
    public void Forget(string accountId)
    {
        Accounts.Remove(accountId);
        foreach (var key in WeeklyResets.Keys
                .Where(k => k.StartsWith(accountId + "/", StringComparison.Ordinal))
                .ToList())
        {
            WeeklyResets.Remove(key);
        }
        Notified.RemoveWhere(k => k.Contains("|" + accountId + "/"));
    }

    public void Remove(Instance instance)
    {
        if (instance.IsMain) throw new InvalidOperationException("The normal Claude cannot be removed.");
        Instances.Remove(instance);
        if (DataFolders.Same(Path.GetDirectoryName(instance.DataDir), env.Roaming))
            RemovedOld.Add(instance.Id);
        Save();
    }
}
