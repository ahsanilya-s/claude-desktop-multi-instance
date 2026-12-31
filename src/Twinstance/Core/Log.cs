using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

/// <summary>A small local log for troubleshooting. Links are cut to their type; e-mail addresses are masked.</summary>
public static class Log
{
    private static readonly object Gate = new();
    public static string? File { get; set; }

    public static void Write(string message)
    {
        if (File == null) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File)!);
                if (System.IO.File.Exists(File) && new FileInfo(File).Length > 512 * 1024)
                {
                    System.IO.File.Copy(File, File + ".old", true);
                    System.IO.File.Delete(File);
                }
                System.IO.File.AppendAllText(
                    File,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {Clean(message)}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal static string Clean(string message)
    {
        message = Regex.Replace(message, @"claude:[^\s""']*", "claude:<link hidden>", RegexOptions.IgnoreCase);
        return Regex.Replace(message, @"[^\s@""'<>]+@[^\s@""'<>]+\.[^\s@""'<>]+", "<email hidden>");
    }
}
