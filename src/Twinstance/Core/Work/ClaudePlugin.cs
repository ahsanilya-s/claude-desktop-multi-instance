using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Twinstance.Core;

/// <summary>
/// Places the small plugin that lets conversations ask for shared work ("/twinstance continue"). It goes into the
/// skills folder of Claude Code, which is where people put their own additions, only when asked to, and always in a
/// folder of its own, so taking it out leaves nothing behind.
/// </summary>
internal sealed class ClaudePlugin
{
    private const string Name = "twinstance", Mark = "Placed by Twinstance";
    private readonly AppEnv env;
    private readonly InstanceStore store;

    public ClaudePlugin(AppEnv env, InstanceStore store)
    {
        this.env = env;
        this.store = store;
    }

    /// <summary>
    /// Claude Code reads one settings folder per Claude: the normal one, and a separate one where that was
    /// chosen.
    /// </summary>
    public IEnumerable<string> Folders => new[] { env.SharedCodeDir }
        .Concat(store.Instances.Select(i => i.CodeDir))
        .Where(d => d.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(d => Path.Combine(d, "skills", Name));

    public bool IsOn => Ours(Folders.First());

    /// <summary>
    /// A folder with this plugin in it that this app made. One that is a link leads to files of someone else,
    /// even if they are a copy of the plugin.
    /// </summary>
    private static bool Ours(string folder) =>
        Directory.Exists(folder)
        && (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0
        && (Json.ReadShared(Path.Combine(folder, ".claude-plugin", "plugin.json"), 1 << 16) ?? "").Contains(Mark);

    public void Place()
    {
        foreach (var folder in Folders)
        {
            // Someone may have made a skill of the same name. It is theirs.
            if (Directory.Exists(folder) && !Ours(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            {
                throw new InvalidOperationException(
                    $"There is already another skill in this folder, so nothing was changed there: {folder}");
            }
            Write(folder);
        }
        Log.Write("Plugin added to Claude");
    }

    /// <summary>
    /// After an update of this app, or for a new Claude: brings the folders in line. Only if the plugin is in
    /// use.
    /// </summary>
    public void Refresh()
    {
        if (!IsOn) return;
        try
        {
            foreach (var folder in Folders)
                if (Ours(folder) || !Directory.Exists(folder)) Write(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("Plugin not refreshed: " + e.Message);
        }
    }

    public void Remove() => Remove(Folders);

    /// <summary>For a Claude that leaves the list: its own settings folder can stay, but this must not.</summary>
    public void Remove(Instance instance)
    {
        if (instance.CodeDir.Length > 0) Remove(new[] { Path.Combine(instance.CodeDir, "skills", Name) });
    }

    private static void Remove(IEnumerable<string> folders)
    {
        foreach (var folder in folders.Where(Ours).ToList())
        {
            try
            {
                Hub.DeleteTree(folder);
                Log.Write("Plugin removed from Claude");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write("Plugin not removed: " + e.Message);
            }
        }
    }

    /// <summary>The plugin's files, with this program's place filled in.</summary>
    internal Dictionary<string, string> Files()
    {
        var files = new Dictionary<string, string>();
        var from = Assembly.GetExecutingAssembly();
        var exe = env.ExePath;
        foreach (var name in from.GetManifestResourceNames()
                .Where(n => n.StartsWith("plugin/", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(from.GetManifestResourceStream(name)!, Encoding.UTF8);
            files[name.Substring(7).Replace('\\', '/')] = reader.ReadToEnd()
                .Replace("%TWINSTANCE_JS%", exe.Replace("\\", "\\\\").Replace("'", "\\'"))
                .Replace("%TWINSTANCE_BASH%", exe.Replace('\\', '/'))
                .Replace("%TWINSTANCE%", exe)
                .Replace("0.0.0-dev", Program.Version);
        }
        return files;
    }

    private void Write(string folder)
    {
        // Claude watches this folder and loads it again on every change, so files that are already right are
        // left alone.
        foreach (var file in Files())
        {
            var path = Path.Combine(folder, file.Key.Replace('/', '\\'));
            if (File.Exists(path) && File.ReadAllText(path) == file.Value) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Value, new UTF8Encoding(false));
        }
    }
}
