using System;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Samples;

/// <summary>
/// A program that is started from inside a packaged (MSIX) app runs inside that package too, and Windows puts what it
/// writes below AppData into the package's folder. This finds out, starts the program again outside, and tells where
/// such files are. The note: notes/packaged-app-files.md
/// </summary>
public static class OutsidePackage
{
    /// <summary>The package this process runs in, such as "Claude_pzs8sxrjxfjjc", or null.</summary>
    public static string? Family()
    {
        uint length = 0;
        if (GetCurrentPackageFamilyName(ref length, null) != InsufficientBuffer) return null;
        var family = new StringBuilder((int)length);
        return GetCurrentPackageFamilyName(ref length, family) == 0 ? family.ToString() : null;
    }

    /// <summary>
    /// Starts a program as a child of the Windows Management service, which is in no package. A program started with
    /// Process.Start would be in the same package as this one.
    /// </summary>
    /// <param name="hidden">For a program without a window of its own, whose console nobody needs to see.</param>
    public static bool Start(string exe, string arguments, bool hidden = false)
    {
        using var type = new ManagementClass("Win32_Process");
        using var input = type.GetMethodParameters("Create");
        input["CommandLine"] = $"\"{exe}\" {arguments}";
        using var look = new ManagementClass("Win32_ProcessStartup").CreateInstance();
        if (hidden)
        {
            look["ShowWindow"] = (ushort)0;
            input["ProcessStartupInformation"] = look;
        }
        using var result = type.InvokeMethod("Create", input, null);
        return Convert.ToInt32(result["ReturnValue"]) == 0;
    }

    /// <summary>Where a packaged app's file really is, if Windows redirected it. Null outside AppData.</summary>
    public static string? Redirected(string path, string family)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var cache = Path.Combine(local, "Packages", family, "LocalCache");
        foreach (var (root, name) in new[] { (roaming, "Roaming"), (local, "Local") })
            if (path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(cache, name, path.Substring(root.Length + 1));
        return null;
    }

    private const int InsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder? family);

    public static void Check()
    {
        var answer = Path.Combine(Program.Folder, "where.txt");
        Program.Expect(Start(Program.Exe, $"--where \"{answer}\"", true), "the start to work");
        for (var n = 0; n < 100 && !File.Exists(answer); n++) Thread.Sleep(100);
        Program.Expect(File.ReadAllText(answer) == "no package", "the new process to be in no package");

        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"App\a.json");
        Program.Expect(
            Redirected(file, "App_123")!.EndsWith(@"\Packages\App_123\LocalCache\Roaming\App\a.json"),
            "the redirected place");
        Program.Expect(Redirected(@"C:\Windows\a.txt", "App_123") == null, "no redirected place outside AppData");
    }

    public static int SayWhere(string file)
    {
        File.WriteAllText(file + ".new", Family() ?? "no package");
        File.Move(file + ".new", file);
        return 0;
    }
}
