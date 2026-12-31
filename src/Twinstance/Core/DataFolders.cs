using System;
using System.IO;
using System.Linq;

namespace Twinstance.Core;

/// <summary>
/// Finds where an instance's files really are. Claude is a packaged app, so what it writes below AppData can
/// land in the
/// package's own LocalCache folder while the folder everyone else sees stays empty.
/// </summary>
public static class DataFolders
{
    public static bool Same(string? a, string? b) =>
        Normal(a) is { Length: > 0 } x && string.Equals(x, Normal(b), StringComparison.OrdinalIgnoreCase);

    public static string Normal(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetFullPath(path!.Trim().Trim('"')).TrimEnd('\\', '/');
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return "";
        }
    }

    private static bool HasData(string dir) =>
        File.Exists(Path.Combine(dir, "config.json")) || File.Exists(Path.Combine(dir, "Local State"));

    /// <summary>The redirected twin of an AppData folder, or null if the path is not below AppData.</summary>
    public static string? Redirected(AppEnv env, string dir)
    {
        foreach (var (root, name) in new[] { (env.Roaming, "Roaming"), (env.Local, "Local") })
        {
            var prefix = Normal(root) + "\\";
            var full = Normal(dir);
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return Path.Combine(env.PackageCache, name, full.Substring(prefix.Length));
        }
        return null;
    }

    /// <summary>
    /// The folder that holds the instance's files. Falls back to the asked-for folder if there are none yet.
    /// </summary>
    public static string Resolve(AppEnv env, Instance instance)
    {
        if (instance.IsMain) return MainFolder(env);
        if (HasData(instance.DataDir)) return instance.DataDir;
        return Redirected(env, instance.DataDir) is { } other && HasData(other) ? other : instance.DataDir;
    }

    public static string MainFolder(AppEnv env)
    {
        var named = Path.Combine(env.ClaudeDataRoot, AppEnv.ClaudeFamily);
        if (HasData(named)) return named;
        foreach (var dir in new[]
        {
            Path.Combine(env.PackageCache, @"Roaming\Claude"),
            Path.Combine(env.Roaming, "Claude")
        })
        {
            if (HasData(dir)) return dir;
        }
        return named;
    }

    /// <summary>
    /// Whether a folder may be deleted when its instance is removed: only a folder that belongs to this instance alone,
    /// in one of the places the app or the v0.1 script uses.
    /// </summary>
    /// <summary>
    /// The existing folders that belong to an instance: data, its redirected twin, the old separate log
    /// folder, Claude Code settings.
    /// </summary>
    public static string[] All(AppEnv env, Instance i) =>
        new[]
        {
            i.DataDir,
            Redirected(env, i.DataDir),
            Same(Path.GetDirectoryName(i.DataDir), env.Roaming)
                ? Path.Combine(env.Local, Path.GetFileName(i.DataDir))
                : null,
            i.CodeDir
        }
            .Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d))
            .Select(d => d!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static bool MayDelete(AppEnv env, Instance instance, string dir)
    {
        if (instance.IsMain) return false;
        var full = Normal(dir);
        if (full.Length == 0 || Path.GetDirectoryName(full) == null) return false;
        var parent = Normal(Path.GetDirectoryName(full));
        var name = Path.GetFileName(full);
        var ours = (Same(parent, env.ClaudeDataRoot)
            || Same(parent, Path.Combine(env.PackageCache, @"Local\Claude-Data")))
            && name.StartsWith("twinstance-", StringComparison.OrdinalIgnoreCase);
        var old = name.StartsWith("Claude-", StringComparison.OrdinalIgnoreCase)
            && name.Length > 7
            && new[]
            {
                env.Roaming,
                Path.Combine(env.PackageCache, "Roaming"),
                env.Local,
                Path.Combine(env.PackageCache, "Local")
            }.Any(r => Same(parent, r))
            && string.Equals(name.Substring(7), instance.Id, StringComparison.OrdinalIgnoreCase)
            && !new[] { "Claude-Data", "Claude-3p", "Claude-NativeHost" }.Contains(
                name,
                StringComparer.OrdinalIgnoreCase);
        var code =
            Same(parent, env.Profile) && name.StartsWith(".claude-twinstance-", StringComparison.OrdinalIgnoreCase);
        if (!ours && !old && !code) return false;
        try
        {
            return !Directory.Exists(full) || (File.GetAttributes(full) & FileAttributes.ReparsePoint) == 0;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
