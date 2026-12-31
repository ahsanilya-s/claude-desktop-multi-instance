using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Twinstance.Core;

/// <summary>A value inside a JSON text, known by its position. It is decoded only when asked for.</summary>
internal readonly struct JsonSlice
{
    private readonly byte[]? data;
    private readonly int start, end;

    public JsonSlice(byte[] data, int start, int end)
    {
        this.data = data;
        this.start = start;
        this.end = end;
    }

    public bool Exists => data != null;
    public int Start => start;
    public int End => end;
    public bool IsString => data != null && data[start] == '"';
    public bool IsList => data != null && data[start] == '[';
    public bool IsTrue => data != null && data[start] == 't';
    public bool IsNull => data != null && data[start] == 'n';

    /// <summary>Whether it is exactly this plain text.</summary>
    public bool Is(string text)
    {
        if (!IsString || end - start != text.Length + 2) return false;
        for (var i = 0; i < text.Length; i++)
            if (data![start + 1 + i] != text[i]) return false;
        return true;
    }

    public JsonCursor Fields => data == null ? default : new JsonCursor(data, start, end);

    public JsonSlice this[string key]
    {
        get
        {
            var c = Fields;
            while (c.Next())
                if (c.Is(key)) return c.Value;
            return default;
        }
    }

    public IEnumerable<JsonSlice> Items()
    {
        if (!IsList) yield break;
        var at = JsonCursor.White(data!, start + 1, end);
        while (at < end && data![at] != ']')
        {
            var to = JsonCursor.AfterValue(data, at, end);
            if (to < 0) yield break;
            yield return new JsonSlice(data, at, to);
            at = JsonCursor.White(data, to, end);
            if (at < end && data[at] == ',') at = JsonCursor.White(data, at + 1, end);
        }
    }

    public double? Number =>
        data != null
            && double.TryParse(
                Encoding.ASCII.GetString(data, start, Math.Min(40, end - start)),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var n)
            ? n
            : null;

    /// <summary>The decoded text, or at most its beginning. Empty if this is not a text.</summary>
    public string Text(int most = int.MaxValue)
    {
        if (!IsString) return "";
        int i = start + 1, stop = end - 1;

        // No character takes more than six bytes, so this much is enough whatever the text holds.
        if (stop - i > most * 6L) stop = i + most * 6;
        return Decode(i, stop, most);
    }

    /// <summary>The last lines of a long text.</summary>
    public string Tail(int bytes)
    {
        if (!IsString) return "";
        if (end - start <= bytes) return Text();

        // Start after a line break, so no character or escape is cut in two.
        for (var i = end - bytes; i < end - 2; i++)
        {
            if (data![i] == '\\' && data[i + 1] == 'n' && data[i - 1] != '\\')
                return Decode(i + 2, end - 1, bytes);
        }

        // a text without lines
        for (var i = end - bytes; i < end - 2; i++)
            if (data![i] == ' ') return Decode(i + 1, end - 1, bytes);
        return "";
    }

    private string Decode(int i, int stop, int most)
    {
        var s = new StringBuilder(Math.Min(stop - i, 1 << 16));
        while (i < stop)
        {
            var b = Array.IndexOf(data!, (byte)'\\', i, stop - i);
            if (b < 0)
            {
                s.Append(Encoding.UTF8.GetString(data!, i, stop - i));
                break;
            }
            if (b > i) s.Append(Encoding.UTF8.GetString(data!, i, b - i));
            if (b + 1 >= stop) break;
            i = b + 2;
            switch (data![b + 1])
            {
                case (byte)'n':
                    s.Append('\n');
                    break;
                case (byte)'t':
                    s.Append('\t');
                    break;
                case (byte)'r':
                    s.Append('\r');
                    break;
                case (byte)'b':
                case (byte)'f':
                    break;
                case (byte)'u':
                    if (b + 6 > stop) return s.ToString();
                    if (int.TryParse(
                        Encoding.ASCII.GetString(data, b + 2, 4),
                        System.Globalization.NumberStyles.HexNumber,
                        null,
                        out var code))
                    {
                        s.Append((char)code);
                    }
                    i = b + 6;
                    break;
                default:
                    s.Append((char)data[b + 1]);
                    break;
            }
        }
        if (s.Length > most) s.Length = most;
        if (s.Length > 0 && char.IsHighSurrogate(s[s.Length - 1])) s.Length--;
        return s.ToString();
    }
}

/// <summary>
/// Steps through the fields of one JSON object without building it. Conversation files reach gigabytes and most of each
/// line is not needed, so values are passed over at the speed of a search and only the wanted ones are decoded.
/// </summary>
internal struct JsonCursor
{
    private readonly byte[] data;
    private readonly int end;
    private int at, keyStart, keyEnd;
    public JsonSlice Value { get; private set; }

    /// <summary>True once the closing bracket was reached, so a half-written line can be told apart.</summary>
    public bool Complete { get; private set; }

    public JsonCursor(byte[] data, int start, int end)
    {
        this.data = data;
        this.end = end;
        keyStart = keyEnd = 0;
        Value = default;
        Complete = false;
        at = White(data, start, end);
        at = at < end && data[at] == '{' ? at + 1 : end;
    }

    public bool Next()
    {
        if (data == null) return false;
        at = White(data, at, end);
        if (at < end && data[at] == ',') at = White(data, at + 1, end);
        if (at >= end || data[at] != '"')
        {
            Complete = at < end && data[at] == '}';
            return false;
        }
        var afterKey = AfterString(data, at, end);
        if (afterKey < 0)
        {
            at = end;
            return false;
        }
        keyStart = at + 1;
        keyEnd = afterKey - 1;
        at = White(data, afterKey, end);
        if (at >= end || data[at] != ':')
        {
            at = end;
            return false;
        }
        var from = White(data, at + 1, end);
        var to = AfterValue(data, from, end);
        if (to < 0)
        {
            at = end;
            return false;
        }
        Value = new JsonSlice(data, from, to);
        at = to;
        return true;
    }

    public bool Is(string key)
    {
        if (keyEnd - keyStart != key.Length) return false;
        for (var i = 0; i < key.Length; i++)
            if (data[keyStart + i] != key[i]) return false;
        return true;
    }

    public string Key => new JsonSlice(data, keyStart - 1, keyEnd + 1).Text();

    internal static int White(byte[] data, int i, int end)
    {
        while (i < end && data[i] <= 32) i++;
        return i;
    }

    /// <summary>The position after the text that starts here, or -1 if it does not end.</summary>
    private static int AfterString(byte[] data, int i, int end)
    {
        i++;
        while (i < end)
        {
            var quote = Array.IndexOf(data, (byte)'"', i, end - i);
            if (quote < 0) return -1;
            var slashes = 0;
            while (quote - 1 - slashes >= i && data[quote - 1 - slashes] == '\\') slashes++;
            if ((slashes & 1) == 0) return quote + 1;
            i = quote + 1;
        }
        return -1;
    }

    internal static int AfterValue(byte[] data, int i, int end)
    {
        if (i >= end) return -1;
        if (data[i] == '"') return AfterString(data, i, end);
        if (data[i] is not ((byte)'{' or (byte)'['))
        {
            var from = i;
            while (i < end && data[i] > 32 && data[i] is not ((byte)',' or (byte)'}' or (byte)']')) i++;
            return i > from ? i : -1;
        }
        for (var depth = 0; i < end;)
        {
            switch (data[i])
            {
                case (byte)'"':
                    i = AfterString(data, i, end);
                    if (i < 0) return -1;
                    break;
                case (byte)'{':
                case (byte)'[':
                    depth++;
                    i++;
                    break;
                case (byte)'}':
                case (byte)']':
                    i++;
                    if (--depth == 0) return i;
                    break;
                default:
                    i++;
                    break;
            }
        }
        return -1;
    }
}

/// <summary>Reads the lines of a file that another program is still writing to.</summary>
internal static class Lines
{
    /// <summary>
    /// Claude names conversation folders after the project's whole path, so theirs can pass the usual 260
    /// characters.
    /// </summary>
    public static string Long(string path) => path.Length < 240 || path.StartsWith(@"\\", StringComparison.Ordinal)
        ? path
        : @"\\?\" + path;

    /// <summary>Gets one line and its place in the file. Return false to stop.</summary>
    public delegate bool Taker(byte[] data, int start, int end, long offset);

    /// <summary>Goes through the whole lines in a part of a file. Returns the place after the last one.</summary>
    /// <param name="middle">The start is somewhere in a line; that line is passed over.</param>
    public static long Read(string path, long from, long to, bool middle, Taker take)
    {
        using var stream = new FileStream(
            Long(path),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            1,
            FileOptions.SequentialScan);
        stream.Seek(from, SeekOrigin.Begin);
        var data = new byte[1 << 20];
        int used = 0, scanned = 0;
        long place = from; // the place of data[0]
        while (true)
        {
            if (used == data.Length)
            {
                if (data.Length >= 1 << 29) return place;
                Array.Resize(ref data, data.Length * 2);
            }
            var want = (int)Math.Min(data.Length - used, to - place - used);
            var n = want > 0 ? stream.Read(data, used, want) : 0;
            if (n == 0) return place;
            used += n;
            var start = 0;
            while (true)
            {
                var stop = Array.IndexOf(data, (byte)'\n', scanned, used - scanned);
                if (stop < 0)
                {
                    scanned = used;
                    break;
                }
                if (middle)
                    middle = false;
                else if (stop > start && !take(data, start, stop, place + start))
                    return place + stop + 1;
                start = scanned = stop + 1;
            }
            if (start == 0) continue;
            Buffer.BlockCopy(data, start, data, 0, used - start);
            used -= start;
            scanned -= start;
            place += start;
        }
    }
}
