using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Samples;

/// <summary>
/// Gives a window its own taskbar button, name and icon. It works for windows of other programs of the same user too.
/// The note: notes/taskbar-button.md
/// </summary>
public static class TaskbarButton
{
    /// <param name="appId">Windows with the same ID share a button: "Company.Product.Second".</param>
    /// <param name="command">What a pinned button starts. Without it Windows pins the program itself.</param>
    /// <param name="name">The name on the button's menu. Command and name count only together.</param>
    /// <param name="icon">"C:\path\file.ico,0"</param>
    public static bool Give(IntPtr window, string appId, string? command = null, string? name = null, string? icon = null)
    {
        if (Store(window) is not { } store) return false;

        // The ID last: Windows reads the others when it arrives.
        Set(store, 2, command);
        Set(store, 4, name);
        Set(store, 3, icon);
        var done = Set(store, 5, appId);
        Marshal.ReleaseComObject(store);
        return done;
    }

    /// <summary>Takes it back. The documentation asks for this before a window closes, for the ones you own.</summary>
    public static bool Take(IntPtr window) => Give(window, null!);

    public static string? Read(IntPtr window)
    {
        if (Store(window) is not { } store) return null;
        var key = new Key { Format = AppUserModel, Id = 5 };
        store.GetValue(ref key, out var value);
        var text = value.Type == 31 ? Marshal.PtrToStringUni(value.Text) : null;
        PropVariantClear(ref value);
        Marshal.ReleaseComObject(store);
        return text;
    }

    private static readonly Guid AppUserModel = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

    private static IPropertyStore? Store(IntPtr window)
    {
        var iid = typeof(IPropertyStore).GUID;
        return SHGetPropertyStoreForWindow(window, ref iid, out var store) == 0 ? store : null;
    }

    private static bool Set(IPropertyStore store, uint id, string? text)
    {
        var key = new Key { Format = AppUserModel, Id = id };

        // Type 31 is a text; type 0 takes the property away.
        var value = text == null ? new Value() : new Value { Type = 31, Text = Marshal.StringToCoTaskMemUni(text) };
        var result = store.SetValue(ref key, ref value);
        PropVariantClear(ref value);
        return result == 0;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Key
    {
        public Guid Format;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Value
    {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public IntPtr Text, Rest;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out Key key);
        [PreserveSig] int GetValue(ref Key key, out Value value);
        [PreserveSig] int SetValue(ref Key key, ref Value value);
        [PreserveSig] int Commit();
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr window, ref Guid iid, out IPropertyStore? store);

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref Value value);

    /// <summary>A second process shows a window far outside the screen; this one gives it an ID.</summary>
    public static void Check()
    {
        using var other = Process.Start(new ProcessStartInfo(typeof(TaskbarButton).Assembly.Location, "--window")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        })!;
        try
        {
            var window = new IntPtr(long.Parse(other.StandardOutput.ReadLine()!));
            Program.Expect(Read(window) == null, "a window without an ID");
            Program.Expect(Give(window, "Samples.Second", "notepad.exe", "Second"), "the ID to be taken");
            Program.Expect(Read(window) == "Samples.Second", "the new ID, read back from the other process's window");
            Program.Expect(Take(window) && Read(window) == null, "the ID to be gone again");
        }
        finally
        {
            other.StandardInput.Close();
            other.WaitForExit(5000);
        }
    }

    public static int ShowWindow()
    {
        var window = new Window { Left = -9000, Top = -9000, Width = 200, Height = 100, ShowActivated = false };
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.ShowInTaskbar = false;
        window.Show();
        Console.WriteLine(new WindowInteropHelper(window).Handle.ToInt64());
        System.Threading.Tasks.Task.Run(() =>
        {
            Console.In.ReadToEnd();
            window.Dispatcher.Invoke(window.Close);
        });
        new Application().Run(window);
        return 0;
    }
}
