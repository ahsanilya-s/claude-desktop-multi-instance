using System;
using System.IO;

namespace Twinstance.Core;

/// <summary>Every folder the app touches, in one place, so tests can point all of them at a temporary folder.</summary>
public sealed class AppEnv
{
    public const string ClaudeFamily = "Claude_pzs8sxrjxfjjc";

    public string Roaming { get; }
    public string Local { get; }
    public string Profile { get; }
    public string Desktop { get; }
    public string Programs { get; }
    public string ExePath { get; }

    public AppEnv(string roaming, string local, string profile, string desktop, string programs, string exePath)
    {
        Roaming = roaming;
        Local = local;
        Profile = profile;
        Desktop = desktop;
        Programs = programs;
        ExePath = exePath;
    }

    public static AppEnv Current() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        System.Reflection.Assembly.GetExecutingAssembly().Location);

    /// <summary>A sandbox below one folder, for tests.</summary>
    public static AppEnv Sandbox(string root) => new(
        Path.Combine(root, "Roaming"),
        Path.Combine(root, "Local"),
        root,
        Path.Combine(root, "Desktop"),
        Path.Combine(root, "Programs"),
        Path.Combine(root, "Twinstance.exe"));

    /// <summary>The app's own settings, icons and log. Never inside a Claude folder.</summary>
    public string OwnDir => Path.Combine(Local, "Twinstance");
    public string SettingsFile => Path.Combine(OwnDir, "settings.json");
    public string IconDir => Path.Combine(OwnDir, "icons");
    public string BackupDir => Path.Combine(OwnDir, "backup");
    public string StartMenuDir => Path.Combine(Programs, "Twinstance");
    public string PinnedDir => Path.Combine(Roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    public string ClaudeDataRoot => Path.Combine(Local, "Claude-Data");
    public string PackageCache => Path.Combine(Local, "Packages", ClaudeFamily, "LocalCache");
    public string Alias => Path.Combine(Local, @"Microsoft\WindowsApps\claude-desktop.exe");
    public string SharedCodeDir => Path.Combine(Profile, ".claude");
}
