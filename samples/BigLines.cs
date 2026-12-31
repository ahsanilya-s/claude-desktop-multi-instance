using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Samples;

/// <summary>
/// Reads a log of JSON lines that another program is still writing, also with lines of many megabytes, and picks single
/// fields out of a line without building the rest. The note: notes/very-long-json-lines.md
/// </summary>
public static class BigLines
{
    public delegate void Taker(byte[] data, int start, int end);

    /// <summary>
    /// Goes through the whole lines from a place in the file on, and returns the place after the last one: start there
    /// next time. A line that is still being written has no line break yet, so it waits for the next time. If the file is
    /// shorter than that place, the other program has started it again, and this reads it from its beginning.
    /// </summary>
    /// <param name="longest">The longest line in bytes. The whole line has to be in memory, so there has to be an end.</param>
    public static long Read(string path, long from, Taker take, int longest = 1 << 29)
    {
        // The other program must be able to write, rename and delete while this reads.
        using var file = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
        if (from > file.Length) from = 0;
        file.Seek(from, SeekOrigin.Begin);
        var data = new byte[Math.Min(1 << 20, longest)];
        int used = 0, searched = 0;
        while (true)
        {
            if (used == data.Length)
            {
                if (used >= longest) throw new InvalidDataException($"The line at {from} in {path} has more than {longest} bytes.");
                Array.Resize(ref data, (int)Math.Min(data.Length * 2L, longest));
            }
            var n = file.Read(data, used, data.Length - used);
            if (n == 0) return from;
            used += n;
            var start = 0;
            for (int stop; (stop = Array.IndexOf(data, (byte)'\n', searched, used - searched)) >= 0; start = searched = stop + 1)
                take(data, start, stop);
            searched = used - start;
            if (start == 0) continue;
            Buffer.BlockCopy(data, start, data, 0, used - start);
            used -= start;
            from += start;
        }
    }

    /// <summary>
    /// The place of a field of the object that starts at <paramref name="start"/>, or null. Only the outer level counts.
    /// The value is still JSON: a text has its quotes. The name has to be in plain ASCII letters.
    /// </summary>
    public static (int Start, int End)? Find(byte[] data, int start, int end, string name)
    {
        var at = White(data, start, end);
        if (at >= end || data[at] != '{') return null;
        at = White(data, at + 1, end);
        while (at < end && data[at] == '"')
        {
            var key = at + 1;
            at = AfterText(data, at, end);
            if (at < 0) return null;
            var found = at - 1 - key == name.Length;
            for (var i = 0; found && i < name.Length; i++) found = data[key + i] == name[i];
            at = White(data, at, end);
            if (at >= end || data[at] != ':') return null;
            var value = White(data, at + 1, end);
            at = AfterValue(data, value, end);
            if (at < 0) return null;
            if (found) return (value, at);
            at = White(data, at, end);
            if (at < end && data[at] == ',') at = White(data, at + 1, end);
        }
        return null;
    }

    private static int White(byte[] data, int i, int end)
    {
        while (i < end && data[i] <= ' ') i++;
        return i;
    }

    /// <summary>
    /// The place after a text. Array.IndexOf does the work: it looks at many bytes at once, so millions of characters
    /// that nobody asked for cost next to nothing.
    /// </summary>
    private static int AfterText(byte[] data, int i, int end)
    {
        var from = i + 1;
        while (true)
        {
            var quote = Array.IndexOf(data, (byte)'"', from, end - from);
            if (quote < 0) return -1;

            // \" is a quote inside the text, \\" is a backslash and then the end.
            var slashes = 0;
            while (quote - 1 - slashes > i && data[quote - 1 - slashes] == '\\') slashes++;
            if (slashes % 2 == 0) return quote + 1;
            from = quote + 1;
        }
    }

    private static int AfterValue(byte[] data, int i, int end)
    {
        var depth = 0;
        while (i < end)
        {
            switch ((char)data[i])
            {
                case '"':
                    i = AfterText(data, i, end);
                    if (i < 0) return -1;
                    break;
                case '{':
                case '[':
                    depth++;
                    i++;
                    break;
                case '}':
                case ']':
                    depth--;
                    i++;
                    break;
                default: // a number, true, false, null, or what stands between values
                    var from = i;
                    while (i < end && data[i] is not ((byte)'"' or (byte)'{' or (byte)'[' or (byte)'}' or (byte)']' or (byte)',')) i++;
                    if (i == from) i++;
                    break;
            }
            if (depth == 0) return i;
        }
        return -1;
    }

    public static void Check()
    {
        var file = Path.Combine(Program.Folder, "log.jsonl");
        var text = string.Concat(Enumerable.Repeat(@"a \""quote\"", a brace } and a path C:\\", 1_000_000));
        File.WriteAllText(
            file,
            "{\"type\":\"small\",\"size\":1}\n" +
            "{\"output\":\"" + text + "\",\"more\":{\"type\":\"inner\"},\"type\":\"big\"}\n" +
            "{\"type\":\"half wri");

        var types = new List<string>();
        void Take(byte[] data, int start, int end)
        {
            var (from, to) = Find(data, start, end, "type")!.Value;
            types.Add(Encoding.UTF8.GetString(data, from, to - from));
        }
        var clock = Stopwatch.StartNew();
        var place = Read(file, 0, Take);
        Console.WriteLine($"     {place / 1_000_000} MB in {clock.ElapsedMilliseconds} ms");
        Program.Expect(types.SequenceEqual(new[] { "\"small\"", "\"big\"" }), "two whole lines, not: " + string.Join(", ", types));

        // The other program goes on writing while this one has the file open for reading.
        using (var reader = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            File.AppendAllText(file, "tten\"}\n");
        types.Clear();
        place = Read(file, place, Take);
        Program.Expect(types.SequenceEqual(new[] { "\"half written\"" }), "the last line, now that it is whole");
        Program.Expect(place == new FileInfo(file).Length, "the place to be the end of the file");
        var refused = false;
        try { Read(file, 0, Take, 1 << 20); } catch (InvalidDataException) { refused = true; }
        Program.Expect(refused, "a line that is longer than allowed to be refused, and not to fill the memory");

        // The other program starts its log again. It is shorter now than the place that was kept.
        File.WriteAllText(file, "{\"type\":\"new start\"}\n");
        types.Clear();
        Read(file, place, Take);
        Program.Expect(types.SequenceEqual(new[] { "\"new start\"" }), "the line of the log that was started again");
    }
}
