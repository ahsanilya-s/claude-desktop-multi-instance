using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Twinstance.Tests;

/// <summary>
/// A tiny runner: every public static method of the test classes is a test. It needs no packages, no network and no
/// Claude Desktop, and works only in a temporary folder. Use: Twinstance.Tests.exe [part of a test name] [--part 2/6]
/// [--shots folder] [--plain-icons] With --part, several copies can share the tests and run at the same time. For
/// --random see RandomTests.
/// </summary>
public static class Runner
{
    public static string Root = "";
    public static string? Shots;
    public static bool PlainIcons;

    [STAThread]
    public static int Main(string[] args)
    {
        var at = Array.IndexOf(args, "--shots");
        if (at >= 0)
        {
            Shots = Path.GetFullPath(args[at + 1]);
            Directory.CreateDirectory(Shots);
        }
        at = Array.IndexOf(args, "--random");
        if (at >= 0)
        {
            return RandomTests.Many(
                args[at + 1],
                int.Parse(args[at + 2]),
                int.Parse(args[at + 3]),
                args.Contains("--long") || args.Contains("--slips"),
                args.Contains("--only") ? int.Parse(args[Array.IndexOf(args, "--only") + 1]) : -1);
        }

        // for pictures in the repository, which must not show Anthropic artwork
        PlainIcons = args.Contains("--plain-icons");
        at = Array.IndexOf(args, "--part");
        var part = at >= 0 ? args[at + 1].Split('/').Select(int.Parse).ToArray() : new[] { 1, 1 };
        var turn = 0;
        var filter = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "";
        var failed = 0;
        var passed = 0;
        foreach (var type in new[]
        {
            typeof(CoreTests),
            typeof(UsageTests),
            typeof(SystemTests),
            typeof(WorkTests),
            typeof(RequestTests),
            typeof(RandomTests),
            typeof(ScreenTests)
        })
        {
            foreach (var test in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if ((type.Name + "." + test.Name).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                    || turn++ % part[1] != part[0] - 1)
                {
                    continue;
                }
                var root = Path.Combine(Path.GetTempPath(), "TwinstanceTests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root = root);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    test.Invoke(null, null);
                    passed++;
                    Console.WriteLine(
                        $"PASS {test.Name.Replace('_', ' ')}"
                            + (watch.ElapsedMilliseconds > 700
                                ? $" ({watch.ElapsedMilliseconds / 1000.0:0.0} s)"
                                : ""));
                }
                catch (TargetInvocationException e)
                {
                    failed++;
                    Console.WriteLine($"FAIL {test.Name.Replace('_', ' ')}\n     {e.InnerException}");
                }
                finally
                {
                    try
                    {
                        Directory.Delete(root, true);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
        Console.WriteLine($"\n{passed} passed, {failed} failed");
        return failed == 0 && passed > 0 ? 0 : 1;
    }

    /// <summary>An empty place inside the test's folder, for a test that starts again several times.</summary>
    public static void Fresh()
    {
        Root = Path.Combine(Root, "x" + Guid.NewGuid().ToString("N").Substring(0, 4));
        Directory.CreateDirectory(Root);
    }
}

internal static class Check
{
    public static void True(bool value, string what)
    {
        if (!value) throw new Exception("Expected: " + what);
    }

    public static void Equal<T>(T expected, T actual, string what = "")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{what}: expected <{expected}>, got <{actual}>");
    }

    public static void Throws<T>(Action action, string what) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception("Expected an error: " + what);
    }

    /// <summary>Makes a folder that leads to another one.</summary>
    public static void Link(string from, string to)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "cmd.exe",
            $"/c mklink /J \"{from}\" \"{to}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!;
        p.WaitForExit();
        True(Directory.Exists(from), "a link to " + to);
    }

    public static string Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
