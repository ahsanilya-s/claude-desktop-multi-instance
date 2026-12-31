using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Samples;

/// <summary>
/// Keeps one small text file, such as settings, so that it survives a crash, a power cut, another program that holds it
/// and a damaged version. The note: notes/settings-file.md
/// </summary>
public static class SafeFile
{
    /// <summary>Writes the whole text or nothing. The version before stays as "file.bak".</summary>
    public static void Write(string path, string text)
    {
        var fresh = path + ".new";
        using (var stream = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var bytes = new UTF8Encoding(false).GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true); // onto the disk, before the old file goes
        }
        if (File.Exists(path)) File.Replace(fresh, path, path + ".bak", true);
        else File.Move(fresh, path);
    }

    /// <summary>
    /// The text, or null if there has never been one. If another program holds the file, this waits and then throws: a
    /// program that takes a held file for an empty one writes over it with its next change.
    /// </summary>
    /// <param name="valid">Whether a text is whole. If it is not, the version before is used.</param>
    public static string? Read(string path, Func<string, bool> valid, int tries = 40)
    {
        var text = ReadOne(path, tries);
        if (text != null && valid(text)) return text;
        var before = ReadOne(path + ".bak", tries);
        if (before != null && valid(before))
        {
            // Out of the way, or the next save would put it in the place of the good version before.
            if (text != null)
            {
                File.Delete(path + ".damaged");
                File.Move(path, path + ".damaged");
            }
            return before;
        }
        return text == null ? null : throw new InvalidDataException($"{path} is damaged and has no version before it.");
    }

    private static string? ReadOne(string path, int tries)
    {
        for (var n = 1; ; n++)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return reader.ReadToEnd();
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception e) when (n < tries && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }
    }

    public static void Check()
    {
        var file = Path.Combine(Program.Folder, "settings.json");
        static bool Whole(string s) => s.StartsWith("{") && s.EndsWith("}");
        Program.Expect(Read(file, Whole) == null, "nothing before the first save");
        Write(file, "{1}");
        Write(file, "{2}");
        Program.Expect(Read(file, Whole) == "{2}", "the last version");

        File.WriteAllText(file, "{3");
        Program.Expect(Read(file, Whole) == "{1}", "the version before the damaged one");
        Program.Expect(File.ReadAllText(file + ".damaged") == "{3", "the damaged one to be kept");

        Write(file, "{4}");
        Program.Expect(File.ReadAllText(file + ".bak") == "{1}", "the good version before to be there still");
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var thrown = false;
            try { Read(file, Whole, 3); } catch (IOException) { thrown = true; }
            Program.Expect(thrown, "a held file not to be taken for an empty one");
        }
        File.WriteAllText(file + ".new", "{half");
        Program.Expect(Read(file, Whole) == "{4}", "a half-written new file to be no matter");
    }
}
