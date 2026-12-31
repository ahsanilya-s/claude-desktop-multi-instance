using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>The installed Claude Desktop. Looked up each time, because its folder changes with every update.</summary>
public sealed class ClaudeInstall
{
    public string Exe { get; }
    public string? Alias { get; }
    public Version Version { get; }
    public bool Packaged { get; }

    public ClaudeInstall(string exe, string? alias, Version version, bool packaged)
    {
        Exe = exe;
        Alias = alias;
        Version = version;
        Packaged = packaged;
    }

    /// <summary>Versions 2.42304 up to 3.1623 ignored --user-data-dir (anthropics/claude-code#103068).</summary>
    public bool IgnoresDataFolder => Version >= new Version(2, 42304) && Version < new Version(3, 1623);

    public static ClaudeInstall? Find(AppEnv env)
    {
        var packages = Native.PackagesInFamily(AppEnv.ClaudeFamily)
            .Select(full => (Path: Native.PackagePath(full), Version: PackageVersion(full)))
            .Where(p => p.Path != null)
            .OrderByDescending(p => p.Version);
        foreach (var p in packages)
        {
            var exe = Path.Combine(p.Path!, @"app\Claude.exe");
            if (File.Exists(exe))
                return new ClaudeInstall(exe, File.Exists(env.Alias) ? env.Alias : null, p.Version, true);
        }

        // The older per-user installer keeps versioned copies.
        var root = Path.Combine(env.Local, "AnthropicClaude");
        if (!Directory.Exists(root)) return null;
        return Directory.GetDirectories(root, "app-*")
            .Select(d => (
                Exe: Path.Combine(d, "claude.exe"),
                Version: System.Version.TryParse(Path.GetFileName(d).Substring(4), out var v) ? v : new Version(0, 0)))
            .Where(c => File.Exists(c.Exe))
            .OrderByDescending(c => c.Version)
            .Select(c => new ClaudeInstall(c.Exe, null, c.Version, false))
            .FirstOrDefault();
    }

    /// <summary>
    /// Version in a package name or program path such as
    /// ...\Claude_20.3155.1.0_x64__pzs8sxrjxfjjc\app\Claude.exe.
    /// </summary>
    public static Version PackageVersion(string text) =>
        Regex.Match(text, @"(?:Claude_|\\app-)(\d+(?:\.\d+){1,3})", RegexOptions.IgnoreCase) is { Success: true } m
            && System.Version.TryParse(m.Groups[1].Value, out var v)
            ? v
            : new Version(0, 0);

    /// <summary>True for Claude Desktop's program, false for Claude Code, which is also called claude.exe.</summary>
    public static bool IsDesktopExe(string path) => Regex.IsMatch(
        path,
        @"\\WindowsApps\\Claude_[^\\]+__pzs8sxrjxfjjc\\app\\claude\.exe$|\\AnthropicClaude\\(app-[^\\]+\\)?claude\.exe$",
        RegexOptions.IgnoreCase);
}
