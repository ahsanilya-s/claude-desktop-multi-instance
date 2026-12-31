using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Twinstance.Core;

/// <summary>One running Claude Desktop. DataDir is null for the normal Claude.</summary>
public sealed class ClaudeProcess
{
    public int Pid { get; }
    public DateTime Started { get; }
    public string? DataDir { get; }
    public Version Version { get; }

    public ClaudeProcess(int pid, DateTime started, string? dataDir, Version version)
    {
        Pid = pid;
        Started = started;
        DataDir = dataDir;
        Version = version;
    }
}

/// <summary>
/// Lists running Claude Desktop programs. What it learns about a process is kept, so repeated calls are
/// cheap.
/// </summary>
public sealed class ProcessMonitor
{
    private readonly Dictionary<(int, DateTime), ClaudeProcess?> known = new();

    /// <summary>Safe to call from the refresh thread and the window at the same time.</summary>
    public List<ClaudeProcess> Snapshot()
    {
        lock (known) return Read();
    }

    private List<ClaudeProcess> Read()
    {
        var seen = new Dictionary<(int, DateTime), ClaudeProcess?>();
        foreach (var process in Process.GetProcessesByName("claude"))
        {
            using (process)
            {
                DateTime started;
                try
                {
                    started = process.StartTime;
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    continue;
                }
                var key = (process.Id, started);
                if (!known.TryGetValue(key, out var info))
                {
                    if (Native.ProcessInfo(process.Id) is not { } raw) continue;
                    info = Read(process.Id, started, raw.Path, raw.CommandLine);
                }
                seen[key] = info;
            }
        }
        known.Clear();
        foreach (var pair in seen) known[pair.Key] = pair.Value;

        // Oldest first: a second start that only hands over to the running one is newer.
        return seen.Values.Where(p => p != null).Select(p => p!).OrderBy(p => p.Started).ToList();
    }

    /// <summary>Null for helper processes and for programs that are not Claude Desktop.</summary>
    internal static ClaudeProcess? Read(int pid, DateTime started, string path, string commandLine)
    {
        if (!ClaudeInstall.IsDesktopExe(path)) return null;
        var args = Native.SplitCommandLine(commandLine);
        string? dir = null;
        foreach (var arg in args.Skip(1))
        {
            // Everything after "--" or a link is text for Claude, not a switch.
            if (arg == "--" || arg.StartsWith("claude:", StringComparison.OrdinalIgnoreCase)) break;
            if (arg.StartsWith("--type=", StringComparison.Ordinal)) return null;
            if (arg.StartsWith("--user-data-dir=", StringComparison.OrdinalIgnoreCase))
                dir = DataFolders.Normal(arg.Substring(16));
        }
        return new ClaudeProcess(pid, started, dir, ClaudeInstall.PackageVersion(path));
    }

    public static ClaudeProcess? Of(Instance instance, IEnumerable<ClaudeProcess> running) => running.FirstOrDefault(
        p => instance.IsMain ? p.DataDir == null : DataFolders.Same(p.DataDir, instance.DataDir));
}
