using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Twinstance.Tests;

/// <summary>
/// A tiny runner: every public static method of the test classes is a test. It needs no packages, no network and no
/// Claude Desktop, and works only in a temporary folder. Use: Twinstance.Tests.exe [part of a test name] [--shots folder] [--plain-icons]
/// </summary>
public static class Runner
{
    public static string Root = ""; public static string? Shots; public static bool PlainIcons;

    [STAThread]
    public static int Main(string[] args)
    {
        var at = Array.IndexOf(args, "--shots"); if (at >= 0) { Shots = Path.GetFullPath(args[at + 1]); Directory.CreateDirectory(Shots); }
        PlainIcons = args.Contains("--plain-icons"); // for pictures in the repository, which must not show Anthropic artwork
        var filter = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : ""; var failed = 0; var passed = 0;
        foreach (var type in new[] { typeof(CoreTests), typeof(UsageTests), typeof(SystemTests), typeof(ScreenTests) })
            foreach (var test in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if ((type.Name + "." + test.Name).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Root = Path.Combine(Path.GetTempPath(), "TwinstanceTests", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Root);
                try { test.Invoke(null, null); passed++; Console.WriteLine("PASS " + test.Name.Replace('_', ' ')); }
                catch (TargetInvocationException e) { failed++; Console.WriteLine($"FAIL {test.Name.Replace('_', ' ')}\n     {e.InnerException}"); }
                finally { try { Directory.Delete(Root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
        Console.WriteLine($"\n{passed} passed, {failed} failed"); return failed == 0 && passed > 0 ? 0 : 1;
    }
}

internal static class Check
{
    public static void True(bool value, string what) { if (!value) throw new Exception("Expected: " + what); }
    public static void Equal<T>(T expected, T actual, string what = "") { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{what}: expected <{expected}>, got <{actual}>"); }
    public static void Throws<T>(Action action, string what) where T : Exception { try { action(); } catch (T) { return; } throw new Exception("Expected an error: " + what); }
    public static string Write(string path, string text) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); return path; }
}
