using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace Twinstance.Core;

/// <summary>
/// Installs the app for this Windows user: one file, a Start menu entry and an entry in Settings > Apps. No admin
/// rights. The downloaded file is the installer, so there is nothing else to trust.
/// </summary>
public sealed class Setup
{
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Twinstance";
    private readonly AppEnv env;
    private readonly RegistryKey root;
    public Setup(AppEnv env) : this(env, Registry.CurrentUser) { }

    internal Setup(AppEnv env, RegistryKey root)
    {
        this.env = env;
        this.root = root;
    }

    public string Dir => Path.Combine(env.Local, @"Programs\Twinstance");
    public string Exe => Path.Combine(Dir, "Twinstance.exe");
    public bool RunsInstalled => DataFolders.Same(env.ExePath, Exe);
    public bool IsInstalled => File.Exists(Exe);

    public void Install(string version)
    {
        if (!RunsInstalled)
        {
            Directory.CreateDirectory(Dir);
            var fresh = Exe + ".new";
            File.Copy(env.ExePath, fresh, true);

            // The copy that was running may need a moment to let go of its file.
            for (var i = 0; ; i++)
            {
                try
                {
                    if (File.Exists(Exe)) File.Delete(Exe);
                    File.Move(fresh, Exe);
                    break;
                }
                catch (Exception e) when (i < 25 && e is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(200);
                }
            }
        }

        // If these were switched on while the app ran from the Downloads folder, they must follow it here.
        var links = new LinkRouter(root);
        if (links.IsRegistered) links.Register(Exe);
        using (var run = root.OpenSubKey(Program.RunKey, true))
            if (run?.GetValue("Twinstance") != null) run.SetValue("Twinstance", $"\"{Exe}\" --tray");
        Shortcuts.Write(Path.Combine(env.StartMenuDir, "Twinstance.lnk"), new ShortcutInfo
        {
            Target = Exe,
            Icon = Exe,
            Description = "Run several Claude accounts side by side",
            AppId = "Twinstance.Dashboard"
        });
        using var key = root.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", "Twinstance");
        key.SetValue("DisplayVersion", version);
        key.SetValue("Publisher", "Ahsan Ilyas");
        key.SetValue("DisplayIcon", Exe);
        key.SetValue("InstallLocation", Dir);
        key.SetValue("UninstallString", $"\"{Exe}\" uninstall");
        key.SetValue("QuietUninstallString", $"\"{Exe}\" uninstall --quiet");
        key.SetValue("URLInfoAbout", "https://github.com/ahsanilya-s/claude-desktop-multi-instance");
        key.SetValue("NoModify", 1);
        key.SetValue("NoRepair", 1);
        key.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024));
    }

    /// <summary>
    /// Removes the program and its settings. Claude's own data folders stay, so nothing a user made is lost.
    /// </summary>
    public void Uninstall()
    {
        root.DeleteSubKeyTree(UninstallKey, false);
        foreach (var file in new[] { Path.Combine(env.StartMenuDir, "Twinstance.lnk") })
            if (File.Exists(file)) File.Delete(file);
        if (Directory.Exists(env.StartMenuDir) && !Directory.EnumerateFileSystemEntries(env.StartMenuDir).Any())
            Directory.Delete(env.StartMenuDir);
        foreach (var dir in new[] { env.OwnDir, Dir })
        {
            for (var i = 0; Directory.Exists(dir); i++)
            {
                try
                {
                    Hub.DeleteTree(dir);
                }
                catch (Exception e) when (i < 25 && e is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(200);
                }
            }
        }
    }
}
