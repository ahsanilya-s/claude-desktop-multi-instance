using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Twinstance.Core;

namespace Twinstance;

public static class Program
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static readonly string Version = typeof(Program).Assembly.GetName().Version.ToString(3);

    [STAThread]
    public static int Main(string[] args)
    {
        // A conversation asks for shared work. This side only passes words on, so it may run inside Claude's package.
        if (args.Length > 0 && args[0] == "work") return WorkClient.Run(args.Skip(1).ToArray());

        // Started from inside Claude (for example from a Claude Code session), Windows would hide the folders and
        // settings this app writes inside Claude's own package. Start again as an ordinary program.
        var outside = args.Length > 0 && args[0] == "--outside";
        if (outside) args = args.Skip(1).ToArray();
        if (!outside && Native.CurrentPackageFamily() != null) return StartOutside(args);

        Native.SetCurrentProcessExplicitAppUserModelID("Twinstance.Dashboard");
        var env = Env();
        Log.File = Path.Combine(env.OwnDir, "log.txt");
        var quiet = args.Contains("--quiet");
        var command = args.FirstOrDefault();
        var setup = new Setup(env);
        if (command == "install") return Install(env, setup, quiet);
        if (command == "uninstall") return Uninstall(env, setup, quiet);
        if (command == "remove-files" && !setup.RunsInstalled)
        {
            setup.Uninstall();
            return 0;
        }
        if (args.Length == 0 && !setup.RunsInstalled && !Debugging)
        {
            // Opened from the Downloads folder: offer to install, or start the installed copy if this is the
            // same version.
            var choice = UI.SetupDialog.Ask(setup.IsInstalled);
            if (choice == null) return 0;

            // Only one WPF application can exist in a process, and the question used it.
            if (choice == false)
            {
                Process.Start(new ProcessStartInfo(env.ExePath, "--portable") { UseShellExecute = false })?.Dispose();
                return 0;
            }
            return Install(env, setup, false);
        }
        var message = ToMessage(args);
        if (message == null)
        {
            System.Windows.Forms.MessageBox.Show(
                "Use: Twinstance.exe [open <number>] [quit <number>] [--tray] [install|uninstall] [--quiet]",
                "Twinstance");
            return 2;
        }

        using var mutex = new Mutex(true, @"Local\" + PipeName(env), out var first);
        if (!first)
        {
            if (Pipe.Send(PipeName(env), message, 1500)) return 0;

            // The other copy may be closing just now; then this one takes over.
            try { first = mutex.WaitOne(4000); } catch (AbandonedMutexException) { first = true; }
        }
        if (!first)
        {
            if (!quiet)
            {
                System.Windows.Forms.MessageBox.Show(
                    "Twinstance is running but does not answer. Close it with Task Manager and try again.",
                    "Twinstance");
            }
            return 1;
        }
        Hub hub;
        try
        {
            hub = new Hub(env);
        }
        catch (IOException e)
        {
            Log.Write("Not started: " + e.Message);
            if (!quiet) System.Windows.Forms.MessageBox.Show(e.Message, "Twinstance");
            return 1;
        }
        var app = new App(hub, PipeName(env), message);
        var code = app.Run();
        GC.KeepAlive(mutex);
        return code;
    }

    internal static AppEnv Env()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("TWINSTANCE_TEST_ROOT") is { Length: > 0 } root)
            return AppEnv.Sandbox(root);

#endif
        return AppEnv.Current();
    }

    /// <summary>
    /// One line for the running copy: a command, a tab and its value. Null if the arguments make no sense.
    /// </summary>
    internal static string? ToMessage(string[] args) => args.Length switch
    {
        0 => "show",
        1 when args[0] == "--portable" => "show",
        1 when args[0] == "--tray" => "tray",
        1 when args[0] == "exit" => "exit",
        2 when args[0] is "open" or "quit" && InstanceStore.ValidId(args[1]) => args[0] + "\t" + args[1],
        2 when args[0] == "link" && LinkRouter.IsSafe(args[1]) => "link\t" + args[1],
        _ => null,
    };

    internal static string PipeName(AppEnv env)
    {
        // One copy per user and per settings folder.
        uint hash = 2166136261;
        foreach (var c in env.OwnDir.ToLowerInvariant()) hash = (hash ^ c) * 16777619;
        return $"Twinstance-{WindowsIdentity.GetCurrent().User}-{Process.GetCurrentProcess().SessionId}-{hash:x8}";
    }

    internal static int StartOutside(string[] args)
    {
        using var starter = new System.Management.ManagementClass("Win32_Process");
        using var input = starter.GetMethodParameters("Create");
        input["CommandLine"] = $"\"{AppEnv.Current().ExePath}\" --outside "
            + string.Join(" ", args.Select(a => $"\"{a.Replace("\"", "")}\""));
        using var result = starter.InvokeMethod("Create", input, null);
        return Convert.ToInt32(result["ReturnValue"]);
    }

#if DEBUG
    // Debug builds start straight away, unless the first-run question itself is being tested.
    private static bool Debugging => Environment.GetEnvironmentVariable("TWINSTANCE_TEST_SETUP") == null;

#else
    private static bool Debugging => false;
#endif

    private static int Install(AppEnv env, Setup setup, bool quiet)
    {
        try
        {
            Pipe.Send(PipeName(env), "exit", 1000);
            setup.Install(Version);
            Process.Start(new ProcessStartInfo(setup.Exe, quiet ? "--tray" : "") { UseShellExecute = false })
                ?.Dispose();
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("Install failed: " + e.Message);
            if (!quiet) System.Windows.Forms.MessageBox.Show("Could not install: " + e.Message, "Twinstance");
            return 1;
        }
    }

    private static int Uninstall(AppEnv env, Setup setup, bool quiet)
    {
        if (!quiet
            && System.Windows.Forms.MessageBox.Show(
                "Remove Twinstance and its shortcuts?\n\n"
                    + "The data of your other Claudes stays on this PC. "
                    + "To delete it, use Remove in Twinstance first.",
                "Twinstance",
                System.Windows.Forms.MessageBoxButtons.OKCancel) != System.Windows.Forms.DialogResult.OK)
        {
            return 1;
        }
        try
        {
            // A running program cannot delete itself, so a copy in a new temporary folder does it.
            var folder = Path.Combine(Path.GetTempPath(), "Twinstance-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var helper = Path.Combine(folder, "Twinstance-uninstall.exe");
            File.Copy(env.ExePath, helper);
            Undo(env);
            Process.Start(new ProcessStartInfo(helper, "remove-files") { UseShellExecute = false })?.Dispose();
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception)
        {
            if (!quiet)
                System.Windows.Forms.MessageBox.Show("Could not uninstall: " + e.Message, "Twinstance");
            return 1;
        }
    }

    /// <summary>Undoes every change outside the app's own folders. Claude's data is not touched.</summary>
    private static void Undo(AppEnv env)
    {
        Pipe.Send(PipeName(env), "exit", 1000);
        new LinkRouter().Unregister();
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey, true)) run?.DeleteValue("Twinstance", false);
        var store = new InstanceStore(env);
        store.Load();
        var shortcuts = new Shortcuts(env, new Icons(env));
        foreach (var instance in store.Instances.Where(i => !i.IsMain)) shortcuts.Remove(instance, true);
        new ClaudePlugin(env, store).Remove();
    }
}

/// <summary>Passes a command to the copy that is already running. Only the same Windows user can talk to it.</summary>
internal static class Pipe
{
    public static bool Send(string name, string message, int timeoutMs = 5000)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(
                ".",
                name,
                PipeDirection.InOut,
                PipeOptions.None,
                TokenImpersonationLevel.Identification);
            pipe.Connect(timeoutMs);

            // A link can hold a sign-in code: make sure the listener is this user's, not someone else's of
            // the same name.
            if (!pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)).Equals(WindowsIdentity.GetCurrent().User))
                return false;
            Native.AllowSetForegroundWindow(-1);
            var bytes = Encoding.UTF8.GetBytes(message + "\n");
            pipe.Write(bytes, 0, bytes.Length);
            pipe.Flush();
            return pipe.ReadByte() == 1;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Sends a question and waits for the whole answer. Null if nobody is listening.</summary>
    public static string? Request(string name, string message, int timeoutMs)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(
                ".",
                name,
                PipeDirection.InOut,
                PipeOptions.None,
                TokenImpersonationLevel.Identification);
            pipe.Connect(timeoutMs);
            if (!pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)).Equals(WindowsIdentity.GetCurrent().User))
                return null;
            Native.AllowSetForegroundWindow(-1); // the permission window belongs to the other side
            var bytes = Encoding.UTF8.GetBytes(message + "\n");
            pipe.Write(bytes, 0, bytes.Length);
            pipe.Flush();
            if (pipe.ReadByte() != 1) return null;
            using var answer = new MemoryStream();
            pipe.CopyTo(answer);
            return Encoding.UTF8.GetString(answer.ToArray());
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <param name="answer">Answers questions. They can take minutes, so each connection is served on its own.</param>
    public static async Task ListenAsync(
        string name,
        Action<string> received,
        CancellationToken stop,
        Func<string, Task<string>>? answer = null)
    {
        var user = WindowsIdentity.GetCurrent().User!;
        var security = new PipeSecurity();
        security.SetOwner(user);
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(
            new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                PipeAccessRights.FullControl,
                AccessControlType.Deny));
        while (!stop.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    name,
                    PipeDirection.InOut,
                    16,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    0,
                    0,
                    security);
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                _ = ServeAsync(pipe, received, answer);
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                return;
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException
                or UnauthorizedAccessException)
            {
                pipe?.Dispose();
                await Task.Delay(200).ConfigureAwait(false);
            }
        }
    }

    private static async Task ServeAsync(
        NamedPipeServerStream pipe,
        Action<string> received,
        Func<string, Task<string>>? answer)
    {
        using (pipe)
        {
            try
            {
                var buffer = new byte[65536];
                var used = 0;

                // A client that connects and says nothing must not hold a place for long.
                using (var patience = new CancellationTokenSource(3000))
                using (patience.Token.Register(() => pipe.Dispose()))
                {
                    while (used < buffer.Length)
                    {
                        var n = await pipe.ReadAsync(buffer, used, buffer.Length - used).ConfigureAwait(false);
                        if (n == 0) break;
                        used += n;
                        if (buffer[used - 1] == (byte)'\n') break;
                    }
                    if (used == 0 || buffer[used - 1] != (byte)'\n') return;
                    pipe.WriteByte(1);
                    pipe.Flush();
                }
                var message = Encoding.UTF8.GetString(buffer, 0, used - 1);
                if (answer == null || !message.StartsWith("work\t", StringComparison.Ordinal))
                {
                    received(message);
                    return;
                }
                var text = Encoding.UTF8.GetBytes(await answer(message.Substring(5)).ConfigureAwait(false));
                using (var patience = new CancellationTokenSource(20000))
                using (patience.Token.Register(() => pipe.Dispose()))
                {
                    await pipe.WriteAsync(text, 0, text.Length).ConfigureAwait(false);
                    pipe.Flush();
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException
                or UnauthorizedAccessException)
            { }
        }
    }
}
