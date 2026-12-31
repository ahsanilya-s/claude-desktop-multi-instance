using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Samples;

/// <summary>
/// Keeps one small text file, such as settings, so that it survives a crash, a power cut, another program that holds it
/// and a damaged version. One program writes it; others may read. The note: notes/settings-file.md
/// </summary>
public static class SafeFile
{
    /// <summary>
    /// Writes the whole text or nothing. The version before stays as "file.bak". If another program holds the file, this
    /// waits and then throws, and the old text is still there.
    /// </summary>
    public static void Write(string path, string text, int tries = 40)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var fresh = path + ".new";
        var bytes = new UTF8Encoding(false).GetBytes(text);
        Patiently(tries, () =>
        {
            using (var stream = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true); // onto the disk, before the old file goes
            }
            if (File.Exists(path)) File.Replace(fresh, path, path + ".bak", true);
            else File.Move(fresh, path);
            return true;
        });
    }

    /// <summary>
    /// The text, or null if there has never been one. If another program holds the file, this waits and then throws: a
    /// program that takes a held file for an empty one writes over it with its next change.
    /// </summary>
    /// <param name="valid">Whether a text is whole. If it is not, the version before is used.</param>
    /// <param name="older">True if this is the version before, because the last one is damaged or gone. Tell the person.</param>
    public static string? Read(string path, Func<string, bool> valid, out bool older, int tries = 40)
    {
        older = false;
        var backup = path + ".bak";
        var text = ReadOne(path, tries);
        if (text == null && File.Exists(backup))
        {
            // While another program saves, there is no file for a moment.
            Thread.Sleep(50);
            text = ReadOne(path, tries);
        }
        if (text != null && valid(text)) return text;
        var before = ReadOne(backup, tries);
        if (text == null && before == null) return null;
        if (before == null || !valid(before)) throw new InvalidDataException($"{path} is damaged, and there is no good version before it.");
        if (text != null)
        {
            // Out of the way, or the next save would put it in the place of the good version before.
            File.Delete(path + ".damaged");
            File.Move(path, path + ".damaged");
        }
        older = true;
        return before;
    }

    private static string? ReadOne(string path, int tries)
    {
        try
        {
            return Patiently(tries, () =>
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return reader.ReadToEnd();
            });
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Tries again every 50 milliseconds: a virus scanner or a backup lets go of a file soon.</summary>
    private static T Patiently<T>(int tries, Func<T> work)
    {
        for (var n = 1; ; n++)
        {
            try
            {
                return work();
            }
            catch (Exception e) when (n < tries
                && e is (IOException or UnauthorizedAccessException) and not (FileNotFoundException or DirectoryNotFoundException))
            {
                Thread.Sleep(50);
            }
        }
    }

    public static void Check()
    {
        var file = Path.Combine(Program.Folder, "a new folder", "settings.json");
        static bool Whole(string s) => s.StartsWith("{") && s.EndsWith("}");
        static bool Fails(Action work)
        {
            try { work(); } catch (IOException) { return true; }
            return false;
        }
        Program.Expect(Read(file, Whole, out _) == null, "nothing before the first save");
        Write(file, "{1}");
        Write(file, "{2}");
        Program.Expect(Read(file, Whole, out var older) == "{2}" && !older, "the last version");

        File.WriteAllText(file, "{3");
        Program.Expect(Read(file, Whole, out older) == "{1}" && older, "the version before the damaged one, and word of it");
        Program.Expect(File.ReadAllText(file + ".damaged") == "{3", "the damaged one to be kept");
        Write(file, "{4}");
        Program.Expect(File.ReadAllText(file + ".bak") == "{1}", "the good version before to be there still");

        // Another program reads the file, lets nobody replace it, and is done after a moment.
        var other = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(300); other.Dispose(); });
        Write(file, "{5}");
        Program.Expect(Read(file, Whole, out _) == "{5}", "the save to wait for a program that reads");

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Program.Expect(Fails(() => Read(file, Whole, out _, 3)), "a held file not to be taken for an empty one");
            Program.Expect(Fails(() => Write(file, "{6}", 3)), "word of a save that did not work");
        }
        File.WriteAllText(file + ".new", "{half");
        Program.Expect(Read(file, Whole, out _) == "{5}", "the old text after that, and a half-written new file to be no matter");
    }
}
