# Read JSON Lines files of gigabytes while they are still being written

Logs with one JSON object per line can have lines of many megabytes. If you need two fields of each line, do not build the other
hundred: find the end of each value and go on. In C# that was about 15 times as fast here, with little memory.

| | |
| --- | --- |
| What it solves | A log viewer or tool that needs minutes and gigabytes of memory for one file |
| Works with | Any language with a fast search in bytes; the sample is C# without packages |
| Code | [BigLines.cs](../samples/BigLines.cs) |
| Tested | The reader in Twinstance with 131 real files of 9.8 GB, the largest 1.7 GB; the sample, a shorter version of it, with made-up files |
| Updated | 31 December 2026 |

## The problem

AI tools, build tools and servers write logs as JSON Lines. A single line can hold a whole file that was read, or a picture. The
usual way is: read a line as text, let a library build the objects, take two fields, throw the rest away. For a file of 1.7 GB that
means many gigabytes of short-lived texts.

## What works

**1. Work with bytes.** In UTF-8 the characters `"`, `\`, `{` and the line break never appear inside another character. So nothing
has to be decoded to find them.

**2. Jump over what you do not need.** `Array.IndexOf` looks at many bytes at once. To pass over a text of 5 MB, search for the next
quote and look whether it is escaped:

```csharp
var quote = Array.IndexOf(data, (byte)'"', from, end - from);
var slashes = 0;
while (data[quote - 1 - slashes] == '\\') slashes++;
if (slashes % 2 == 0) return quote + 1;  // \" goes on, \\" ends
```

**3. Decode only what you use.** A value is known by its start and end until somebody asks for the text.

**4. Take only whole lines.** The other program may be in the middle of one. A line counts when its line break is there. Remember
that place and go on from it next time, instead of reading everything again.

**5. Let the other program work.** Open with `FileShare.ReadWrite | FileShare.Delete`. Without `Delete` it cannot rename or replace
its own file while you read. If the file is shorter than your place, the other program has started it again: begin at the start.

## Measured

A made-up file of 66 MB: 4,000 lines, 40 of them with 1.5 MB. One field was read from each line. .NET Framework 4.8, on a laptop.

| Way | Speed |
| --- | --- |
| Only the field, as above | 200 to 260 MB/s |
| Split into lines, nothing more (`File.ReadLines`) | about 105 MB/s |
| Build every line as objects (`JavaScriptSerializer`) | 13 to 15 MB/s |

A modern library such as `System.Text.Json` would do better than the last line; its `Utf8JsonReader` can skip values too. It is not
part of .NET Framework. For parsing whole files at the highest speed look at [simdjson](https://github.com/simdjson/simdjson).

In Twinstance this reads every conversation of a PC: 131 files with 9.8 GB, the slowest in 3 seconds with 95 MB of memory. Of a very long
one it reads the first 16 MB and the last 192 MB; that left out a part in the middle of six.

## Details that cost time

- **The buffer has to hold one line.** It starts with 1 MB and doubles. Set an upper end; here it is 512 MB.
- **A path can be longer than 260 characters.** Put `\\?\` in front of it.
- **The same line can be there twice.** Programs that resume write parts again. Look at an ID, not at the text.
- **Read very long files from both ends.** What is needed is mostly at the start and at the end. If you leave out the middle, say so.
- **Test with a file that grows.** Read it once at the end and once in random pieces while it is written: both must give the same.

## Limits

- It trusts the file to be JSON. A broken line is passed over, not reported.
- Fields with the same name in inner objects are not mixed up, but a name written with escapes (`"t\u0079pe"`) is not found.

## Take along

Before you make something faster, ask what you do not need. Most of the time went into building objects that nobody looked at.

In Twinstance: [JsonLines.cs](../src/Twinstance/Core/Work/JsonLines.cs).
