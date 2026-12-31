using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// Tests against real Windows features, with our own windows, a private registry key and temporary shortcuts.
/// </summary>
public static class SystemTests
{
    public static void A_window_gets_its_own_taskbar_identity()
    {
        var w = new Window
        {
            Left = -9000,
            Top = -9000,
            Width = 50,
            Height = 50,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None
        };
        w.Show();
        try
        {
            var h = new WindowInteropHelper(w).Handle;
            var store = Native.WindowProperties(h)!;
            Check.True(
                Native.SetString(store, Native.PropRelaunchCommand, "x.exe open A")
                    && Native.SetString(store, Native.PropRelaunchName, "Claude 2")
                    && Native.SetString(store, Native.PropAppId, "Twinstance.A"),
                "set");
            var again = Native.WindowProperties(h)!;
            Check.Equal("Twinstance.A", Native.GetString(again, Native.PropAppId));
            Check.Equal("Claude 2", Native.GetString(again, Native.PropRelaunchName));
        }
        finally
        {
            w.Close();
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        int ex,
        string cls,
        string name,
        int style,
        int x,
        int y,
        int w,
        int h,
        IntPtr parent,
        IntPtr menu,
        IntPtr inst,
        IntPtr p);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClass(ref WndClass c);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    private delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClass
    {
        public uint style;
        public WndProc proc;
        public int a, b;
        public IntPtr inst, icon, cursor, back;
        public string? menu;
        public string name;
    }

    private static readonly WndProc Proc = DefWindowProc;

    public static void Windows_of_an_extra_instance_are_labelled_and_the_normal_ones_are_not()
    {
        // A window of our own with the class Claude's windows have.
        var c = new WndClass { proc = Proc, name = "Chrome_WidgetWin_1" };
        RegisterClass(ref c);
        var h = CreateWindowEx(
            0,
            c.name,
            "Claude",
            0,
            -9000,
            -9000,
            10,
            10,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);
        Check.True(h != IntPtr.Zero, "test window");
        try
        {
            var env = AppEnv.Sandbox(Runner.Root);
            var pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            string? Id() => Native.GetString(Native.WindowProperties(h)!, Native.PropAppId);
            var two = new Instance { Id = "Claude2", Number = 2, Label = "Work", Color = "#2563EB" };
            using (var w = new WindowIdentity(env, new Icons(env)))
            {
                w.Update(new[] { (new Instance { Id = "main", Number = 1 }, pid) });
                Check.Equal(null, Id(), "normal Claude untouched");
                Check.Equal("Claude", Native.WindowText(h));
                w.Update(new[] { (two, pid) });
                Check.Equal("Twinstance.Claude2", Id());
                Check.Equal("Claude 2 - Work", Native.WindowText(h));
                Check.True(SendMessage(h, 0x7F, (IntPtr)1, IntPtr.Zero) != IntPtr.Zero, "icon set");
                two.Label = "Home";
                w.Update(new[] { (two, pid) });
                Check.Equal("Claude 2 - Home", Native.WindowText(h), "renamed while open");
            }
            Check.True(SendMessage(h, 0x7F, (IntPtr)1, IntPtr.Zero) == IntPtr.Zero, "own icon given back at the end");
        }
        finally
        {
            DestroyWindow(h);
        }
    }

    public static void Shortcuts_carry_the_same_identity_as_the_window()
    {
        var env = AppEnv.Sandbox(Runner.Root);
        var s = new Shortcuts(env, new Icons(env));
        var i = new Instance { Id = "Claude2", Number = 2, Label = "Work", Color = "#2563EB" };
        s.Create(i, true);
        var file = Path.Combine(env.StartMenuDir, "Claude 2 - Work.lnk");
        var info = Shortcuts.Read(file)!;
        Check.Equal(i.AppId, info.AppId);
        Check.Equal("open Claude2", info.Arguments);
        Check.True(
            File.Exists(info.Icon) && File.Exists(Path.Combine(env.Desktop, "Claude 2 - Work.lnk")),
            "icon and desktop shortcut");
        i.Label = "Home";
        s.Create(i, false);
        Check.True(
            !File.Exists(file)
                && File.Exists(Path.Combine(env.StartMenuDir, "Claude 2 - Home.lnk"))
                && File.Exists(Path.Combine(env.Desktop, "Claude 2 - Home.lnk")),
            "renamed in both places");
        File.Delete(Path.Combine(env.Desktop, "Claude 2 - Home.lnk"));
        s.Repair(i);
        Check.True(!File.Exists(Path.Combine(env.Desktop, "Claude 2 - Home.lnk")), "a deleted shortcut stays deleted");
        s.Remove(i, true);
        Check.Equal(0, Directory.GetFiles(env.StartMenuDir, "*.lnk").Length);
    }

    public static void An_old_taskbar_pin_is_repaired_and_backed_up()
    {
        var env = AppEnv.Sandbox(Runner.Root);
        var s = new Shortcuts(env, new Icons(env));
        var i = new Instance { Id = "Instance2", Number = 2, Color = "#2563EB" };
        var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

        ShortcutInfo Old(string name) => new()
        {
            Target = ps,
            Arguments =
                "-NoProfile -WindowStyle Hidden -File \"C:\\Users\\x\\ClaudeInstances\\Open-ClaudeInstance.ps1\" "
                    + $"-Name {name}",
            Icon = ps
        };

        var pin = Path.Combine(env.PinnedDir, "Claude 2.lnk");
        var other = Path.Combine(env.PinnedDir, "Claude 3.lnk");
        var foreign = Path.Combine(env.PinnedDir, "Notes.lnk");
        Shortcuts.Write(pin, Old("Instance2"));
        Shortcuts.Write(other, Old("Instance22"));
        Shortcuts.Write(foreign, new ShortcutInfo
        {
            Target = Path.Combine(Environment.SystemDirectory, "notepad.exe"),
            Icon = ps
        });
        s.Repair(i);
        Check.Equal(i.AppId, Shortcuts.Read(pin)!.AppId);
        Check.Equal(null, Shortcuts.Read(other)!.AppId, "another instance's pin");
        Check.Equal(null, Shortcuts.Read(foreign)!.AppId, "another program's pin");
        Check.Equal(1, Directory.GetFiles(env.BackupDir, "*.lnk").Length);
    }

    public static void Icons_have_every_size_and_differ_by_number_and_colour()
    {
        using var plain = Icons.Plain();
        var a = Icons.Build(plain, "2", "#2563EB");
        var b = Icons.Build(plain, "3", "#2563EB");
        var c = Icons.Build(plain, "2", "#DC2626");
        Check.True(!a.SequenceEqual(b) && !a.SequenceEqual(c), "different");
        Check.Equal(8, BitConverter.ToUInt16(a, 4));
        using var icon = new System.Drawing.Icon(new MemoryStream(a), 32, 32);
        Check.Equal(32, icon.Width);
    }

    public static void Registering_for_links_adds_a_choice_and_can_be_undone()
    {
        const string path = @"Software\TwinstanceTests";
        using var root = Registry.CurrentUser.CreateSubKey(path);
        try
        {
            var r = new LinkRouter(root);
            r.Register(@"C:\a b\Twinstance.exe");
            Check.True(r.IsRegistered, "registered");
            using (var k = root.OpenSubKey(@"Software\Classes\Twinstance.Link\shell\open\command"))
                Check.Equal("\"C:\\a b\\Twinstance.exe\" link \"%1\"", (string)k!.GetValue("")!);
            Check.True(
                root.OpenSubKey(@"Software\Classes\claude") == null,
                "Claude's own registration is never touched");
            r.Unregister();
            Check.True(
                !r.IsRegistered
                    && root.OpenSubKey(@"Software\Classes\Twinstance.Link") == null
                    && root.OpenSubKey(@"Software\Twinstance") == null,
                "clean");
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, false);
        }
    }

    public static void Installs_updates_and_uninstalls_without_touching_Claude_data()
    {
        const string path = @"Software\TwinstanceTestsSetup";
        using var root = Registry.CurrentUser.CreateSubKey(path);
        try
        {
            var env = AppEnv.Sandbox(Runner.Root);
            File.WriteAllText(env.ExePath, "v1");
            var s = new Setup(env, root);
            using (var run = root.CreateSubKey(Program.RunKey))
                run.SetValue("Twinstance", "\"C:\\Downloads\\Twinstance.exe\" --tray");
            new LinkRouter(root).Register(@"C:\Downloads\Twinstance.exe");
            s.Install("1.0.0");
            Check.Equal("v1", File.ReadAllText(s.Exe));
            Check.True(File.Exists(Path.Combine(env.StartMenuDir, "Twinstance.lnk")), "Start menu");
            using (var k = root.OpenSubKey(Setup.UninstallKey))
                Check.Equal("\"" + s.Exe + "\" uninstall", (string)k!.GetValue("UninstallString")!);
            using (var run = root.OpenSubKey(Program.RunKey))
            {
                Check.Equal(
                    "\"" + s.Exe + "\" --tray",
                    (string)run!.GetValue("Twinstance")!,
                    "start with Windows follows");
            }
            using (var k = root.OpenSubKey(@"Software\Classes\Twinstance.Link\shell\open\command"))
                Check.True(((string)k!.GetValue("")!).StartsWith("\"" + s.Exe), "links follow");
            File.WriteAllText(env.ExePath, "v2");
            s.Install("1.0.1");
            Check.Equal("v2", File.ReadAllText(s.Exe), "updated");
            var data = Check.Write(Path.Combine(env.ClaudeDataRoot, @"twinstance-2\config.json"), "{}");
            Check.Write(env.SettingsFile, "{}");
            s.Uninstall();
            Check.True(
                !Directory.Exists(s.Dir)
                    && !Directory.Exists(env.OwnDir)
                    && !Directory.Exists(env.StartMenuDir)
                    && root.OpenSubKey(Setup.UninstallKey) == null,
                "all gone");
            Check.True(File.Exists(data), "Claude data stays");
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, false);
        }
    }

    public static void Commands_reach_the_running_copy()
    {
        var name = "TwinstanceTest-" + Guid.NewGuid().ToString("N");
        string got = "";
        using var arrived = new AutoResetEvent(false);
        using var stop = new CancellationTokenSource();
        var listen = Pipe.ListenAsync(
            name,
            m =>
            {
                got = m;
                arrived.Set();
            },
            stop.Token);
        Check.True(Pipe.Send(name, "link\tclaude://claude.ai/new?q=日本"), "sent");
        Check.True(arrived.WaitOne(3000), "received");
        Check.Equal("link\tclaude://claude.ai/new?q=日本", got);
        Check.True(Pipe.Send(name, "show"), "second one works too");
        stop.Cancel();
        Check.True(!Pipe.Send("TwinstanceTest-nobody", "show", 200), "nobody listening");
    }

    public static void Command_lines_of_other_programs_can_be_read()
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe",
            "/c \"ping -n 4 127.0.0.1 >nul\" & rem --user-data-dir=\"C:\\a b\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        })!;
        var info = Native.ProcessInfo(p.Id);
        p.Kill();
        Check.True(
            info is { } i
                && i.Path.EndsWith("cmd.exe", StringComparison.OrdinalIgnoreCase)
                && i.CommandLine.Contains("C:\\a b"),
            "path and command line");
        Check.True(Native.ProcessInfo(4) == null, "a protected process gives nothing");
        Check.Equal("--x=a b", Native.SplitCommandLine("p.exe --x=\"a b\"")[1]);
    }
}
