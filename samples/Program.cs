using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Samples;

/// <summary>
/// Checks the samples. Use: dotnet run --project samples [-- part of a name ...]
/// Nothing appears on the screen, and what is written goes into a temporary folder that is deleted again.
/// </summary>
public static class Program
{
    /// <summary>This program, to start it a second time. Assembly.Location would be a .dll in newer .NET.</summary>
    public static string Exe { get; } = Process.GetCurrentProcess().MainModule!.FileName;

    /// <summary>A folder for the sample that is being checked.</summary>
    public static string Folder { get; private set; } = "";

    [STAThread]
    public static int Main(string[] args)
    {
        // Two samples need a second process; it is this program again.
        if (args.Length == 1 && args[0] == "--window") return TaskbarButton.ShowWindow();
        if (args.Length == 2 && args[0] == "--where") return OutsidePackage.SayWhere(args[1]);

        var samples = new (string Name, Action Check)[]
        {
            ("TaskbarButton", TaskbarButton.Check),
            ("OutsidePackage", OutsidePackage.Check),
            ("OffscreenWindow", OffscreenWindow.Check),
            ("BigLines", BigLines.Check),
            ("SafeFile", SafeFile.Check),
            ("WholeSentence", WholeSentence.Check),
            ("SecondModel", SecondModel.Check)
        };
        var wanted = samples
            .Where(s => args.Length == 0 || args.Any(a => s.Name.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0))
            .ToList();
        if (wanted.Count == 0)
        {
            Console.WriteLine("No sample has such a name. There are: " + string.Join(", ", samples.Select(s => s.Name)));
            return 1;
        }
        var failed = 0;
        foreach (var (name, check) in wanted)
        {
            Folder = Path.Combine(Path.GetTempPath(), "samples-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            try
            {
                check();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine($"FAIL {name}: {e.Message}");
            }
            finally
            {
                Directory.Delete(Folder, true);
            }
        }
        return failed;
    }

    public static void Expect(bool value, string what)
    {
        if (!value) throw new Exception("expected " + what);
    }
}
