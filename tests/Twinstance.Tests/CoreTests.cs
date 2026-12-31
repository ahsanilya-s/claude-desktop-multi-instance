using System;
using System.IO;
using Twinstance.Core;

namespace Twinstance.Tests;

public static class CoreTests
{
    private static AppEnv Env => AppEnv.Sandbox(Runner.Root);
    private const string Exe = @"C:\Program Files\WindowsApps\Claude_20.3155.1.0_x64__pzs8sxrjxfjjc\app\Claude.exe";

    private static InstanceStore Loaded()
    {
        var s = new InstanceStore(Env);
        s.Load();
        return s;
    }

    public static void First_start_shows_only_the_normal_Claude()
    {
        var s = Loaded();
        Check.Equal(1, s.Instances.Count);
        Check.True(s.Main.IsMain, "number 1 is the normal Claude");
        Check.Equal("", s.Main.DataDir);
    }

    public static void Added_instances_get_their_own_folders_and_survive_a_restart()
    {
        var s = Loaded();
        var a = s.Add("Work");
        var b = s.Add();
        Check.True(a.DataDir != b.DataDir && a.CodeDir != b.CodeDir && a.AppId != b.AppId, "nothing is shared");
        Check.Equal("Claude 2 - Work", a.Title);
        Check.Equal("Claude 3", b.Title);
        var again = Loaded();
        Check.Equal(3, again.Instances.Count);
        Check.Equal(a.DataDir, again.Find("2")!.DataDir);
        Check.Equal("Work", again.Find("Claude2")!.Label);
    }

    public static void A_new_instance_never_reuses_a_folder_that_was_kept()
    {
        var s = Loaded();
        var a = s.Add();
        Directory.CreateDirectory(a.DataDir);
        s.Remove(a);
        var b = s.Add();
        Check.True(a.DataDir != b.DataDir, "old data is not picked up by a new instance");
        Check.True(Directory.Exists(a.DataDir), "removed instance keeps its data");
    }

    public static void Instances_of_the_earlier_version_are_adopted_in_place()
    {
        var env = Env;
        Check.Write(
            Path.Combine(env.Profile, @"ClaudeInstances\instances.json"),
            "{\"mainLabel\":\"Main\",\"instances\":[{\"name\":\"Instance2\",\"number\":2,\"label\":\"Work\"}]}");
        Check.Write(Path.Combine(env.PackageCache, @"Roaming\Claude-Instance2\Local State"), "{}");
        Check.Write(Path.Combine(env.Roaming, @"Claude-Instance7\Local State"), "{}");
        var s = Loaded();
        var two = s.Find("Instance2")!;
        Check.Equal(2, two.Number);
        Check.Equal("Work", two.Label);
        Check.Equal(Path.Combine(env.Roaming, "Claude-Instance2"), two.DataDir);
        Check.Equal("", two.CodeDir, "Claude Code settings stay shared");
        Check.Equal(7, s.Find("Instance7")!.Number);
        Check.Equal("", s.Main.Label);
        Check.Write(Path.Combine(env.PackageCache, @"Roaming\Claude-Instance2\config.json"), "{}");
        Check.Equal(
            Path.Combine(env.PackageCache, @"Roaming\Claude-Instance2"),
            DataFolders.Resolve(env, two),
            "redirected folder is found");
    }

    public static void A_damaged_settings_file_falls_back_to_the_previous_one()
    {
        var s = Loaded();
        s.Add("Work");
        s.Add("Home");
        File.WriteAllText(Env.SettingsFile, "{ broken");
        var again = Loaded();
        Check.True(again.Find("Claude2")?.Label == "Work", "previous version is used");
        Check.True(File.Exists(Env.SettingsFile + ".damaged"), "damaged file is kept");
        Check.True(Loaded().Find("Claude2")?.Label == "Work", "also when nothing was saved in between");
        again.Save();
        File.WriteAllText(Env.SettingsFile, "{ broken again");
        Check.True(Loaded().Find("Claude2")?.Label == "Work", "the next save leaves the last good version alone");
    }

    public static void Settings_that_another_program_holds_are_never_taken_for_none()
    {
        var s = Loaded();
        s.Add("Work");
        s.Add("Home");
        var before = File.ReadAllText(Env.SettingsFile);
        using (new FileStream(Env.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var held = new InstanceStore(Env);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Check.Throws<IOException>(() => held.Load(3), "it does not start with an empty list");
            Check.True(watch.ElapsedMilliseconds < 2000, "nor wait for ever");
        }
        Check.Equal(before, File.ReadAllText(Env.SettingsFile), "the file is left as it was");
        Check.Equal(3, Loaded().Instances.Count);

        // One that is let go in time is read.
        var hold = new FileStream(Env.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None);
        System.Threading.Tasks.Task.Delay(300).ContinueWith(_ => hold.Dispose());
        Check.Equal(3, Loaded().Instances.Count, "after a moment");

        // Many programs read in a way that lets nobody replace the file. A save waits for that.
        var reads = new FileStream(Env.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read);
        System.Threading.Tasks.Task.Delay(100).ContinueWith(_ => reads.Dispose());
        Json.WriteFile(Env.SettingsFile, new System.Collections.Generic.Dictionary<string, object?> { ["a"] = 1 }, 40);
        Check.True(File.ReadAllText(Env.SettingsFile).Contains("\"a\": 1"), "a save waits for a program that reads");
        using (new FileStream(Env.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Check.Throws<IOException>(() => s.Save(), "but it says so when it does not work");
            Check.True(watch.ElapsedMilliseconds < 5000, "and does not wait for long");
        }
        Check.True(File.ReadAllText(Env.SettingsFile).Contains("\"a\": 1"), "and the file is left as it was");
    }

    public static void One_damaged_sign_does_not_stop_the_program()
    {
        var s = Loaded();
        s.Add("Work");
        s.Add("O'Neil");
        var good = File.ReadAllText(Env.SettingsFile);
        Check.True(good.Contains("\\u0027"), "written as a sign");
        foreach (var bad in new[]
        {
            good.Replace("\\u0027", "\\u00z7"),
            good.Replace("\\u0027", "\\u00\0\0"),
            good.Substring(0, good.IndexOf("\\u0027") + 4),
            good.Substring(0, good.IndexOf("\\u0027") + 1)
        })
        {
            File.WriteAllText(Env.SettingsFile, bad);
            Check.True(Loaded().Find("Claude2")?.Label == "Work", "the version before is used");
        }
    }

    public static void Odd_settings_values_are_ignored()
    {
        Check.Write(
            Env.SettingsFile,
            "{\"instances\":["
                + "{\"id\":\"..\\\\evil\",\"number\":2,\"dataDir\":\"C:\\\\x\"},"
                + "{\"id\":\"A\",\"number\":-1,\"dataDir\":\"C:\\\\x\"},"
                + "{\"id\":\"B\",\"number\":3},"
                + "{\"id\":\"C\",\"number\":4,\"dataDir\":\"C:\\\\c\",\"color\":\"red\"},"
                + "7]}");
        var s = Loaded();
        Check.Equal(2, s.Instances.Count);
        Check.Equal(InstanceStore.DefaultColor(4), s.Find("C")!.Color);
    }

    public static void Labels_are_made_safe()
    {
        Check.Equal("ab c", InstanceStore.CleanLabel(" a\\/:*?\"<>|b \t c. "));
        Check.Equal(40, InstanceStore.CleanLabel(new string('x', 90)).Length);
        Check.Equal("", InstanceStore.CleanLabel(null));
        Check.Equal("職場", InstanceStore.CleanLabel("職場"));
    }

    public static void Processes_are_matched_to_their_instance()
    {
        var now = DateTime.Now;
        var s = Loaded();
        var two = s.Add();
        var dir = two.DataDir;
        ClaudeProcess? P(string cmd, string exe = Exe) => ProcessMonitor.Read(1, now, exe, cmd);
        Check.True(P($"\"{Exe}\"") is { DataDir: null }, "normal Claude");
        Check.True(P($"\"{Exe}\" --type=gpu-process --user-data-dir=\"{dir}\"") == null, "helper process");
        Check.True(
            P("claude.exe --foo", @"C:\Users\x\.local\bin\claude.exe") == null,
            "Claude Code is not Claude Desktop");
        var p = P($"\"C:\\alias\\claude-desktop.exe\" --user-data-dir=\"{dir.ToUpperInvariant()}\" \"claude://x\"")!;
        Check.True(
            ProcessMonitor.Of(two, new[] { p }) == p && ProcessMonitor.Of(s.Main, new[] { p }) == null,
            "matched by folder");
        Check.True(
            P($"\"{Exe}\" -- \"claude://x --user-data-dir={dir}\"") is { DataDir: null },
            "text after -- is not a switch");
        Check.Equal(new Version(20, 3155, 1, 0), p.Version);
    }

    public static void Start_arguments_put_the_folder_first_and_the_link_last()
    {
        var i = new Instance { Id = "A", Number = 2, DataDir = @"C:\My data\a\" };
        Check.Equal(
            "--user-data-dir=\"C:\\My data\\a\" \"claude://claude.ai/new\"",
            Launcher.Arguments(i, "claude://claude.ai/new"));
        Check.Equal("", Launcher.Arguments(new Instance { Number = 1 }));
        Check.Throws<InvalidOperationException>(
            () => Launcher.Arguments(new Instance { Number = 2 }),
            "an instance without a folder must never open the normal Claude");
    }

    public static void Claude_Code_variables_are_not_passed_on()
    {
        Environment.SetEnvironmentVariable("CLAUDE_CODE_ENTRYPOINT", "x");
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", @"C:\from-terminal");
        Check.True(
            Launcher.StartInfo("x.exe", "", new Instance
            {
                Number = 3
            }).EnvironmentVariables["CLAUDE_CONFIG_DIR"] != @"C:\from-terminal",
            "a terminal's folder is not passed on");
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", null);
        var info = Launcher.StartInfo("x.exe", "", new Instance { Number = 2, CodeDir = @"C:\c" });
        Check.True(!info.EnvironmentVariables.ContainsKey("CLAUDE_CODE_ENTRYPOINT"), "removed");
        Check.Equal(@"C:\c", info.EnvironmentVariables["CLAUDE_CONFIG_DIR"]);
    }

    public static void The_normal_Claude_is_never_quit_or_removed()
    {
        var s = Loaded();
        var l = new Launcher(Env, new ProcessMonitor());
        Check.Throws<InvalidOperationException>(
            () =>
            {
                try { l.QuitAsync(s.Main).Wait(); } catch (AggregateException e) { throw e.InnerException!; }
            },
            "quit");
        Check.Throws<InvalidOperationException>(() => s.Remove(s.Main), "remove");
        Check.True(
            !DataFolders.MayDelete(Env, s.Main, Path.Combine(Env.ClaudeDataRoot, AppEnv.ClaudeFamily)),
            "its folder is never deleted");
    }

    public static void Only_an_instances_own_folder_may_be_deleted()
    {
        var env = Env;
        var i = new Instance { Id = "Instance2", Number = 2 };
        foreach (var bad in new[]
        {
            env.Roaming,
            env.Profile,
            @"C:\",
            "",
            Path.Combine(env.Roaming, "Claude"),
            Path.Combine(env.Local, "Claude-Data"),
            Path.Combine(env.Roaming, "Claude-Instance3"),
            env.SharedCodeDir,
            Path.Combine(env.ClaudeDataRoot, AppEnv.ClaudeFamily),
            Path.Combine(env.ClaudeDataRoot, @"twinstance-2\..\.."),
            env.PackageCache
        })
        {
            Check.True(!DataFolders.MayDelete(env, i, bad), "refuse " + bad);
        }
        foreach (var good in new[]
        {
            Path.Combine(env.Roaming, "Claude-Instance2"),
            Path.Combine(env.PackageCache, @"Roaming\Claude-Instance2"),
            Path.Combine(env.ClaudeDataRoot, "twinstance-2"),
            Path.Combine(env.Profile, ".claude-twinstance-2")
        })
        {
            Check.True(DataFolders.MayDelete(env, i, good), "allow " + good);
        }
        Check.True(
            !DataFolders.MayDelete(
                env,
                new Instance { Id = "Data", Number = 2 },
                Path.Combine(env.Local, "Claude-Data")),
            "an instance called Data");
    }

    public static void Deleting_does_not_follow_folder_links()
    {
        var keep = Check.Write(Path.Combine(Runner.Root, @"precious\file.txt"), "x");
        var dir = Path.Combine(Runner.Root, "gone");
        Check.Write(Path.Combine(dir, @"sub\a.txt"), "a");
        Check.Link(Path.Combine(dir, "link"), Path.GetDirectoryName(keep)!);
        Hub.DeleteTree(dir);
        Check.True(!Directory.Exists(dir), "deleted");
        Check.True(File.Exists(keep), "target of the link is kept");
        Check.Link(dir, Path.GetDirectoryName(keep)!);
        Hub.DeleteTree(dir);
        Check.True(!Directory.Exists(dir) && File.Exists(keep), "of a link only the link goes");
    }

    public static void Only_plain_Claude_links_are_accepted()
    {
        foreach (var good in new[]
        {
            "claude://claude.ai/magic-link#abc:def==",
            "claude://login/google-auth?code=4%2F0A&state=x_y-z.~",
            "claude://code/new?q=a&folder=C%3A%5Cx",
            "CLAUDE://claude.ai/new"
        })
        {
            Check.True(LinkRouter.IsSafe(good), good);
        }
        foreach (var bad in new[]
        {
            null,
            "",
            "claude:",
            "http://claude.ai",
            "claude://x\" --user-data-dir=C:\\",
            "claude://x y",
            "claude://x\n",
            "claude://x\\",
            "claude://--inspect=1\t",
            "claude:--inspect",
            "claude://" + new string('a', 9000),
            "file:claude://x"
        })
        {
            Check.True(!LinkRouter.IsSafe(bad), "refuse " + bad);
        }
        Check.True(
            Program.ToMessage(new[] { "link", "claude://a b" }) == null
                && Program.ToMessage(new[] { "open", "..\\x" }) == null,
            "command line is checked too");
        Check.Equal("open\t2", Program.ToMessage(new[] { "open", "2" }));
    }

    public static void Links_are_told_apart()
    {
        foreach (var l in new[]
        {
            "claude://claude.ai/magic-link#x",
            "claude://login/google-auth?code=1",
            "claude://claude.ai/sso-callback?x=1"
        })
        {
            Check.Equal(LinkKind.SignIn, LinkRouter.Kind(l), l);
        }
        Check.Equal(LinkKind.Connector, LinkRouter.Kind("claude://claude.ai/mcp-auth-callback/abc?code=1"));
        foreach (var l in new[]
        {
            "claude://claude.ai/new?q=login",
            "claude://code/new",
            "claude://claude.ai/chat/authors"
        })
        {
            Check.Equal(LinkKind.Other, LinkRouter.Kind(l), l);
        }
    }

    public static void Sign_in_links_go_to_the_window_that_asked()
    {
        var s = Loaded();
        var two = s.Add();
        var three = s.Add();
        var now = DateTime.UtcNow;
        string[] none = { }, all = { "main", two.Id, three.Id };

        LinkDecision D(
            LinkKind k,
            string[] open,
            string[] outs,
            string? armed,
            double minutes = 1,
            string? last = null) =>
            LinkRouter.Decide(k, s.Instances, open, outs, armed, now.AddMinutes(-minutes), last, now);

        Check.Equal(two, D(LinkKind.SignIn, all, new[] { two.Id, three.Id }, two.Id).Target, "the one just opened");
        Check.Equal(
            null,
            D(LinkKind.SignIn, all, new[] { two.Id, three.Id }, two.Id, 11).Target,
            "after ten minutes: ask");
        Check.Equal(three, D(LinkKind.SignIn, all, new[] { three.Id }, null).Target, "the only one waiting");
        Check.Equal(
            three,
            D(LinkKind.SignIn, all, new[] { three.Id }, two.Id).Target,
            "the one started earlier is already signed in");
        Check.Equal(null, D(LinkKind.SignIn, all, none, null, last: "main").Target, "nobody waiting: ask, never guess");
        Check.Equal(
            null,
            D(LinkKind.SignIn, new[] { "main" }, new[] { two.Id }, null).Target,
            "a closed one is not guessed");
        Check.Equal(s.Main, D(LinkKind.Other, new[] { "main" }, none, null).Target, "one open");
        var c = D(LinkKind.Connector, all, none, null, last: two.Id);
        Check.True(c.Target == null && c.Suggested == two, "connector: ask, last used first");
    }

    public static void The_log_hides_links_and_addresses()
    {
        var clean = Log.Clean("open claude://claude.ai/magic-link#SECRET for someone@example.com now");
        Check.True(!clean.Contains("SECRET") && !clean.Contains("example.com") && clean.EndsWith("now"), clean);
    }

    public static void Reopens_only_after_a_real_update()
    {
        Version a = new(20, 1), b = new(20, 2);
        var none = new Version[0];
        var t = DateTime.UtcNow;

        UpdateWatch Opened()
        {
            var w = new UpdateWatch();
            w.Check("x", a, null, new[] { a }, t);
            return w;
        }

        var u = Opened();
        Check.True(!u.Check("x", null, null, none, t), "being replaced right now: wait");
        Check.True(u.Check("x", null, b, new[] { b }, t.AddSeconds(40)), "updated: open again");
        Check.True(!u.Check("x", null, b, new[] { b }, t.AddSeconds(41)), "only once");
        u = Opened();
        Check.True(
            !u.Check("x", null, a, none, t) && !u.Check("x", null, b, none, t.AddMinutes(3)),
            "closed by the user, updated later: stays closed");
        u = Opened();
        Check.True(!u.Check("x", null, b, new[] { a }, t), "an old version still runs: not closed by the update");
        u = Opened();
        u.AskedToQuit("x");
        u.Check("x", a, null, new[] { a }, t.AddSeconds(2));
        Check.True(
            !u.Check("x", null, b, none, t.AddSeconds(4)),
            "quit in Twinstance, slow to close, then updated: stays closed");
        Check.True(!new UpdateWatch().Check("x", null, b, none, t), "never seen open");
    }

    public static void Removed_instances_stay_removed()
    {
        var env = Env;
        Check.Write(
            Path.Combine(env.Profile, @"ClaudeInstances\instances.json"),
            "{\"instances\":[{\"name\":\"Instance2\",\"number\":2}]}");
        var data = Path.Combine(env.Roaming, "Claude-Instance2");
        Check.Write(Path.Combine(data, "Local State"), "{}");
        using (var h = new Hub(env)) h.Remove(h.Store.Find("Instance2")!, false);
        Check.True(Directory.Exists(data), "data kept");
        Check.Equal(1, Loaded().Instances.Count, "not taken over again");
    }

    public static void Removing_with_data_deletes_all_of_it_and_nothing_else()
    {
        var env = Env;
        using var h = new Hub(env);
        h.Store.Settings.DesktopShortcuts = false;
        var two = h.Add("Work", true);
        var three = h.Add("Home", true);
        var deep = two.DataDir;
        for (var n = 0; n < 12; n++) deep += @"\a-rather-long-folder-name";
        Directory.CreateDirectory(@"\\?\" + deep);
        File.WriteAllText(@"\\?\" + deep + @"\x.txt", "x");
        Check.Write(
            Path.Combine(two.DataDir, "config.json"),
            "{\"lastKnownAccountUuid\":\"acc\",\"oauth:tokenCache\":\"x\"}");
        Check.Write(Path.Combine(two.CodeDir, "s.json"), "{}");
        Check.Write(Path.Combine(three.DataDir, "config.json"), "{}");
        h.Store.Accounts["acc"] = "someone@example.com";
        h.Store.Save();
        h.Remove(two, true);
        Check.True(
            !Directory.Exists(two.DataDir) && !Directory.Exists(two.CodeDir),
            "both folders, also paths beyond 260 characters");
        Check.True(File.Exists(Path.Combine(three.DataDir, "config.json")), "the other instance");
        foreach (var f in Directory.GetFiles(env.OwnDir, "settings.json*"))
            Check.True(!File.ReadAllText(f).Contains("someone@"), "address forgotten in " + f);
        var four = h.Add("", false);
        four.DataDir = three.DataDir;
        Check.Throws<InvalidOperationException>(() => h.Remove(four, true), "a folder another instance uses");
        Check.True(File.Exists(Path.Combine(three.DataDir, "config.json")), "still there");
    }

    public static void Faulty_Claude_versions_are_recognised()
    {
        bool Bad(string v) => new ClaudeInstall("x", null, new Version(v), true).IgnoresDataFolder;
        Check.True(Bad("2.42304.0.0") && !Bad("3.1623.0.0") && !Bad("20.3155.1.0") && !Bad("1.9999.0.0"), "range");
    }

    public static void Window_titles_are_changed_only_when_plain()
    {
        var i = new Instance { Id = "A", Number = 2, Label = "Work" };
        Check.True(
            WindowIdentity.NeedsTitle("Claude", i) && WindowIdentity.NeedsTitle("Claude 2 - Old", i),
            "plain and old titles");
        Check.True(
            !WindowIdentity.NeedsTitle("Claude 2 - Work", i)
                && !WindowIdentity.NeedsTitle("Fix login bug", i)
                && !WindowIdentity.NeedsTitle("Claude 20", i),
            "others are left alone");
    }
}
