using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Twinstance.Core;

/// <summary>
/// The small side that a conversation starts: "Twinstance.exe work continue". It passes the words and Claude's own
/// variables to the running app and prints the answer. If the app is not running, it is started.
/// </summary>
internal static class WorkClient
{
    public static int Run(string[] args)
    {
        static string V(string name) => Environment.GetEnvironmentVariable(name) ?? "";
        var r = new WorkRequest
        {
            Folder = Environment.CurrentDirectory,
            Conversation = V("CLAUDE_CODE_HOST_SESSION_ID"),
            File = V("CLAUDE_CODE_SESSION_ID"),
            Account = V("CLAUDE_CODE_ACCOUNT_UUID"),
            Org = V("CLAUDE_CODE_ORGANIZATION_UUID")
        };
        var start = true;
        while (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal))
        {
            var skip = 1;
            if (args[0] == "--panel")
            {
                r.Kind = "panel";
            }
            else if (args[0] == "--if-running")
            {
                start = false;
            }
            else if (args[0] == "--wait" && args.Length > 1 && int.TryParse(args[1], out var n))
            {
                r.Patience = n;
                skip = 2;
            }
            args = args.Skip(skip).ToArray();
        }

        // The plugin sends the person's words on standard input, so that no shell ever reads them.
        r.Say = args.Length == 1 && args[0] == "-"
            ? new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)).ReadToEnd()
            : string.Join(" ", args);
        if (r.Say.Length > 6000) r.Say = r.Say.Substring(0, 6000);
        var answer = Ask(r, start);
        var bytes = new UTF8Encoding(false).GetBytes(
            (answer
                ?? "Twinstance does not answer. Ask the person to open Twinstance from the Start menu, then try again.")
                + "\n");
        using var output = Console.OpenStandardOutput();
        output.Write(bytes, 0, bytes.Length);
        output.Flush();
        return answer != null ? 0 : 1;
    }

    private static string? Ask(WorkRequest r, bool start)
    {
        var name = Program.PipeName(Program.Env());
        var message = "work\t" + r.Write();
        var at = Pipe.Request(name, message, 700);
        if (at != null || !start) return at;
        try
        {
            if (Program.StartOutside(new[] { "--tray" }) != 0) return null;
        }
        catch (Exception e) when (e is System.Management.ManagementException
            or System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            return null;
        }
        for (var n = 0; n < 60; n++)
        {
            Thread.Sleep(300);
            if (Pipe.Request(name, message, 200) is { } answer) return answer;
        }
        return null;
    }
}
