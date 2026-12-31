using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

public sealed class ShortcutInfo
{
    public string Target = "", Arguments = "", Icon = "", Description = "";
    public string? AppId;
}

/// <summary>
/// Start menu, desktop and taskbar shortcuts. Each carries the same identity as its instance's windows, which is what
/// makes Windows show the window under that shortcut's taskbar icon.
/// </summary>
public sealed class Shortcuts
{
    private readonly AppEnv env;
    private readonly Icons icons;

    public Shortcuts(AppEnv env, Icons icons)
    {
        this.env = env;
        this.icons = icons;
    }

    public static string OpenArguments(Instance instance) => $"open {instance.Id}";

    private ShortcutInfo For(Instance instance) => new()
    {
        Target = env.ExePath,
        Arguments = OpenArguments(instance),
        Icon = icons.PathFor(instance),
        Description = $"Opens {instance.Title}",
        AppId = instance.AppId,
    };

    /// <summary>
    /// Makes the instance's Start menu shortcut and, if wanted, its desktop one. Replaces those under an old
    /// name.
    /// </summary>
    public void Create(Instance instance, bool desktop)
    {
        if (instance.IsMain) return;
        var file = instance.Title + ".lnk";
        desktop |= Owned(env.Desktop, instance).Length > 0;
        Remove(instance, false);
        Write(Path.Combine(env.StartMenuDir, file), For(instance));
        if (desktop) Write(Path.Combine(env.Desktop, file), For(instance));
        Repair(instance);
    }

    /// <summary>
    /// Points existing shortcuts and taskbar pins at this copy of the app and gives them the right identity. Never adds
    /// one the user deleted, and touches only shortcuts that open this very instance.
    /// </summary>
    public void Repair(Instance instance)
    {
        if (instance.IsMain) return;
        var info = For(instance);
        foreach (var link in new[] { env.StartMenuDir, env.Programs, env.Desktop, env.PinnedDir }.SelectMany(dir =>
                Owned(dir, instance)))
        {
            var now = Read(link);
            if (now == null
                || (now.AppId == info.AppId
                    && now.Arguments == info.Arguments
                    && now.Icon == info.Icon
                    && string.Equals(now.Target, info.Target, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            try
            {
                Backup(link);
                Write(link, info);
                Log.Write($"Repaired a shortcut of Claude {instance.Number}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException)
            {
                Log.Write($"Could not repair a shortcut: {e.Message}");
            }
        }
    }

    public void Remove(Instance instance, bool pins)
    {
        foreach (var dir in pins
                ? new[] { env.StartMenuDir, env.Desktop, env.Programs, env.PinnedDir }
                : new[] { env.StartMenuDir, env.Desktop, env.Programs })
        {
            foreach (var link in Owned(dir, instance))
            {
                try
                {
                    Backup(link);
                    File.Delete(link);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Log.Write($"Could not remove a shortcut: {e.Message}");
                }
            }
        }
    }

    /// <summary>
    /// Shortcuts that open this instance, made by this app or by the v0.1 script. Judged by what they run,
    /// not by name.
    /// </summary>
    private string[] Owned(string dir, Instance instance)
    {
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir, "*.lnk")
            .Where(file => Read(file) is { } info && Opens(info, instance))
            .ToArray();
    }

    internal static bool Opens(ShortcutInfo info, Instance instance)
    {
        if (Path.GetFileName(info.Target).Equals("Twinstance.exe", StringComparison.OrdinalIgnoreCase))
            return info.Arguments == OpenArguments(instance);
        return Path.GetFileName(info.Target).Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(
                info.Arguments,
                $@"\\Open-ClaudeInstance\.ps1""?\s+-Name\s+{Regex.Escape(instance.Id)}\s*$",
                RegexOptions.IgnoreCase);
    }

    private void Backup(string link)
    {
        // Only shortcuts from the earlier version are worth keeping; ours can be made again.
        if (Read(link) is { } info
            && Path.GetFileName(info.Target).Equals("Twinstance.exe", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        Directory.CreateDirectory(env.BackupDir);
        var copy =
            Path.Combine(env.BackupDir, Path.GetFileName(Path.GetDirectoryName(link)) + " - " + Path.GetFileName(link));
        if (!File.Exists(copy)) File.Copy(link, copy);
    }

    public static ShortcutInfo? Read(string file)
    {
        object? link = null;
        try
        {
            link = new Native.ShellLink();
            ((IPersistFile)link).Load(file, 0);
            var shell = (Native.IShellLinkW)link;
            var info = new ShortcutInfo();
            var s = new StringBuilder(4096);
            shell.GetPath(s, s.Capacity, IntPtr.Zero, 4);
            info.Target = Environment.ExpandEnvironmentVariables(s.ToString());
            s.Clear();
            shell.GetArguments(s, s.Capacity);
            info.Arguments = s.ToString();
            s.Clear();
            shell.GetDescription(s, 1024);
            info.Description = s.ToString();
            s.Clear();
            shell.GetIconLocation(s, s.Capacity, out _);
            info.Icon = s.ToString();
            info.AppId = Native.GetString((Native.IPropertyStore)link, Native.PropAppId);
            return info;
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
        finally
        {
            if (link != null) Marshal.FinalReleaseComObject(link);
        }
    }

    public static void Write(string file, ShortcutInfo info)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var link = new Native.ShellLink();
        try
        {
            var shell = (Native.IShellLinkW)link;
            shell.SetPath(info.Target);
            shell.SetArguments(info.Arguments);
            shell.SetDescription(info.Description);
            shell.SetWorkingDirectory(Path.GetDirectoryName(info.Target)!);
            shell.SetIconLocation(info.Icon, 0);
            var store = (Native.IPropertyStore)link;
            Native.SetString(store, Native.PropAppId, info.AppId);
            store.Commit();
            ((IPersistFile)link).Save(file, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
        Native.ItemChanged(file);
    }
}
