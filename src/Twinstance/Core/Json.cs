using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Twinstance.Core;

/// <summary>
/// Small, forgiving JSON helpers. Files written by other programs may be locked, half-written or changed.
/// </summary>
internal static class Json
{
    internal static Dictionary<string, object?>? ParseObject(string text)
    {
        try
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(
                text) as Dictionary<string, object?>;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException
            or OverflowException or IndexOutOfRangeException)
        {
            // FormatException: a broken \u sign
            return null;
        }
    }

    /// <summary>
    /// Reads one of Twinstance's own files. Null only if it is not there. If another program holds it, this tries again
    /// for a while and then throws: taken for an empty one, it would be written over with the next change.
    /// </summary>
    internal static string? ReadOwn(string path, int tries)
    {
        for (var n = 1; ; n++)
        {
            try
            {
                using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return reader.ReadToEnd();
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (n >= tries) throw new IOException(e.Message, e);
                System.Threading.Thread.Sleep(50);
            }
        }
    }

    /// <summary>
    /// Puts one of these files aside that cannot be understood. If it stayed where it is, the next save would make it the
    /// .bak, in the place of the last good version.
    /// </summary>
    internal static void KeepDamaged(string path)
    {
        Log.Write($"{Path.GetFileName(path)} is damaged; it is kept as .damaged");
        try
        {
            File.Copy(path, path + ".damaged", true);
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Reads a file another program may have open. Null if it is missing, locked or too large.</summary>
    internal static string? ReadShared(string path, long maxBytes = 64L << 20)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > maxBytes) return null;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException)
        {
            return null;
        }
    }

    internal static object? Get(this IDictionary<string, object?>? map, string key) =>
        map != null && map.TryGetValue(key, out var value) ? value : null;

    internal static Dictionary<string, object?>? Map(this IDictionary<string, object?>? map, string key) =>
        map.Get(key) as Dictionary<string, object?>;

    internal static IEnumerable<Dictionary<string, object?>> Items(
        this IDictionary<string, object?>? map,
        string key) =>
        (map.Get(key) as IEnumerable)?.OfType<Dictionary<string, object?>>()
        ?? Enumerable.Empty<Dictionary<string, object?>>();

    internal static string Text(this IDictionary<string, object?>? map, string key, string fallback = "") =>
        map.Get(key) as string ?? fallback;

    internal static bool Flag(this IDictionary<string, object?>? map, string key, bool fallback) =>
        map.Get(key) is bool b ? b : fallback;

    internal static double? Number(this IDictionary<string, object?>? map, string key) => map.Get(key) switch
    {
        int i => i,
        long l => l,
        decimal d => (double)d,
        double x when !double.IsNaN(x) && !double.IsInfinity(x) => x,
        _ => null,
    };

    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    internal static DateTime? FromUnix(double? value, bool milliseconds)
    {
        // 2001 to 2100, so a value in the wrong unit is rejected instead of shown.
        var seconds = milliseconds ? value / 1000 : value;
        return seconds is > 978307200 and < 4102444800 ? Epoch.AddSeconds(seconds.Value) : null;
    }

    internal static double ToUnix(DateTime utc) => Math.Floor((utc - Epoch).TotalSeconds);

    internal static string Write(object? value)
    {
        var s = new StringBuilder();
        Write(s, value, 0);
        return s.Append('\n').ToString();
    }

    private static void Write(StringBuilder s, object? value, int depth)
    {
        string pad = new(' ', (depth + 1) * 2), end = new(' ', depth * 2);
        switch (value)
        {
            case null:
                s.Append("null");
                break;
            case string text:
                s.Append(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(text));
                break;
            case bool b:
                s.Append(b ? "true" : "false");
                break;
            case IDictionary<string, object?> map:
                if (map.Count == 0)
                {
                    s.Append("{}");
                    break;
                }
                s.Append("{\n");
                var n = 0;
                foreach (var pair in map)
                {
                    s.Append(n++ > 0 ? ",\n" : "").Append(pad);
                    Write(s, pair.Key, 0);
                    s.Append(": ");
                    Write(s, pair.Value, depth + 1);
                }
                s.Append('\n').Append(end).Append('}');
                break;
            case IEnumerable list:
                var items = list.Cast<object?>().ToList();
                if (items.Count == 0)
                {
                    s.Append("[]");
                    break;
                }
                s.Append("[\n");
                for (var i = 0; i < items.Count; i++)
                {
                    s.Append(i > 0 ? ",\n" : "").Append(pad);
                    Write(s, items[i], depth + 1);
                }
                s.Append('\n').Append(end).Append(']');
                break;
            default:
                s.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }

    /// <summary>
    /// Writes a whole file or nothing, keeping the previous version as .bak. A virus scanner or a backup can hold the
    /// file for a moment, so this tries again before it gives up.
    /// </summary>
    internal static void WriteFile(string path, object value, int tries = 4)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".new";
        var bytes = new UTF8Encoding(false).GetBytes(Write(value));
        for (var n = 1; ; n++)
        {
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);

                    // The text has to be on the disk before the old file goes: Windows can write the new name first, and
                    // a power cut in between would leave a file of the right length without its text.
                    stream.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temp, path, path + ".bak", true);
                else
                    File.Move(temp, path);
                return;
            }
            catch (Exception e) when (n < tries && e is IOException or UnauthorizedAccessException)
            {
                System.Threading.Thread.Sleep(30 * n);
            }
        }
    }
}
