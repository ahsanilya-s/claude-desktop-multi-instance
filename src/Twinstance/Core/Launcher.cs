using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Twinstance.Core;

public enum QuitResult { Closed, NotOpen, StillOpen }

/// <summary>Opens and quits instances. Always starts the installed, unmodified Claude.</summary>
public sealed class Launcher
{
    private readonly AppEnv env;
    private readonly ProcessMonitor monitor;

    public Launcher(AppEnv env, ProcessMonitor monitor)
    {
        this.env = env;
        this.monitor = monitor;
    }

    /// <summary>
    /// The command line that opens an instance. The folder comes first and a link last: Electron refuses any argument
    /// after a link.
    /// </summary>
    internal static string Arguments(Instance instance, string? link = null, bool quiet = false)
    {
        var parts = new List<string>();
        if (!instance.IsMain)
        {
            var dir = DataFolders.Normal(instance.DataDir);
            if (dir.Length == 0 || dir.Contains("\""))
                throw new InvalidOperationException($"{instance.Title} has no valid data folder.");
            parts.Add($"--user-data-dir=\"{dir}\"");
        }
        if (quiet) parts.Add("--startup");
        if (link != null) parts.Add($"\"{link}\"");
        return string.Join(" ", parts);
    }

    /// <summary>Opens an instance, or brings it forward if it is already open.</summary>
    /// <param name="quiet">Starts it in the background, as Claude's own start-with-Windows does.</param>
    public void Open(Instance instance, string? link = null, bool quiet = false)
    {
        var claude = ClaudeInstall.Find(env)
            ?? throw new InvalidOperationException("Claude Desktop is not installed for this Windows account.");
        if (!instance.IsMain)
        {
            if (claude.IgnoresDataFolder)
            {
                throw new InvalidOperationException(
                    $"Claude {claude.Version} has a fault that would open your normal account instead. "
                        + "Update Claude, then try again.");
            }
            Directory.CreateDirectory(instance.DataDir);
            if (instance.CodeDir.Length > 0) Directory.CreateDirectory(instance.CodeDir);
        }
        var arguments = Arguments(instance, link, quiet);
        Native.AllowSetForegroundWindow(-1);
        if (instance.IsMain && link == null && claude.Packaged)
        {
            Process.Start(new ProcessStartInfo(Explorer, $"shell:AppsFolder\\{AppEnv.ClaudeFamily}!Claude")
            {
                UseShellExecute = false
            })
                ?.Dispose();
            return;
        }
        var programs = new[] { claude.Alias, claude.Exe }.Where(p => p != null).Select(p => p!).ToList();
        for (var i = 0; i < programs.Count; i++)
        {
            try
            {
                Process.Start(StartInfo(programs[i], arguments, instance))?.Dispose();
                Log.Write(
                    $"Opened Claude {instance.Number}"
                        + (quiet ? " in the background" : "")
                        + (link != null ? " with a link" : ""));
                return;
            }
            // Some PCs refuse one of the two ways to start a packaged program; try the other before giving up.
            catch (Win32Exception e) when (i < programs.Count - 1)
            {
                Log.Write($"Start through the alias failed ({e.NativeErrorCode}); using the program itself");
            }
        }
    }

    /// <summary>Full path, so a file of the same name next to the app is never started instead.</summary>
    internal static string Explorer =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    internal static ProcessStartInfo StartInfo(string program, string arguments, Instance instance)
    {
        var info = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        // Variables left by a Claude Code or Electron program that started us would confuse the new Claude.
        foreach (var name in info.EnvironmentVariables.Keys.Cast<string>().ToList())
        {
            if (name.Equals("ELECTRON_RUN_AS_NODE", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("CLAUDECODE", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("CLAUDE_CODE_", StringComparison.OrdinalIgnoreCase))
            {
                info.EnvironmentVariables.Remove(name);
            }
        }

        // Without a folder of its own, it gets what the user saved in Windows, not what a terminal happened
        // to pass to us.
        var code = instance.CodeDir.Length > 0
            ? instance.CodeDir
            : Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.User);
        if (string.IsNullOrEmpty(code))
            info.EnvironmentVariables.Remove("CLAUDE_CONFIG_DIR");
        else
            info.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = code;
        return info;
    }

    /// <summary>
    /// Asks an extra instance to quit the way Windows does at sign-out. Claude then saves and closes itself.
    /// Never forced.
    /// </summary>
    public async Task<QuitResult> QuitAsync(Instance instance, int timeoutMs = 15000)
    {
        if (instance.IsMain)
            throw new InvalidOperationException("The normal Claude is never quit by this app.");
        var running = ProcessMonitor.Of(instance, monitor.Snapshot());
        if (running == null) return QuitResult.NotOpen;
        return await Task.Run(() =>
        {
            Process process;
            try
            {
                process = Process.GetProcessById(running.Pid);
            }
            catch (ArgumentException)
            {
                return QuitResult.Closed;
            }
            using (process)
            {
                foreach (var window in Native.AppWindows(running.Pid))
                {
                    Native.SendMessageTimeout(
                        window,
                        Native.WmQueryEndSession,
                        IntPtr.Zero,
                        (IntPtr)1,
                        Native.AbortIfHung,
                        5000,
                        out _);
                    Native.SendMessageTimeout(
                        window,
                        Native.WmEndSession,
                        (IntPtr)1,
                        (IntPtr)1,
                        Native.AbortIfHung,
                        5000,
                        out _);
                }
                return process.WaitForExit(timeoutMs) ? QuitResult.Closed : QuitResult.StillOpen;
            }
        })
            .ConfigureAwait(false);
    }
}
