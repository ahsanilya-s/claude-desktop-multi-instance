using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Twinstance.Core;

/// <summary>Windows functions the app needs. Nothing here writes into another program's memory.</summary>
internal static class Native
{
    internal delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    internal delegate void WinEventProc(
        IntPtr hook,
        uint evt,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint thread,
        uint time);

    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);

    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool AllowSetForegroundWindow(int pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern IntPtr SendMessageTimeout(
        IntPtr hwnd,
        uint msg,
        IntPtr w,
        IntPtr l,
        uint flags,
        uint timeoutMs,
        out IntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
    internal static extern IntPtr SendTextTimeout(
        IntPtr hwnd,
        uint msg,
        IntPtr w,
        string l,
        uint flags,
        uint timeoutMs,
        out IntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int cx, int cy, uint flags);

    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    internal static extern IntPtr SetWinEventHook(
        uint min,
        uint max,
        IntPtr module,
        WinEventProc callback,
        uint pid,
        uint thread,
        uint flags);

    [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);

    internal const uint WmSetText = 0x000C, WmQueryEndSession = 0x0011, WmEndSession = 0x0016, WmSetIcon = 0x0080;
    internal const uint AbortIfHung = 0x0002;
    internal const uint EventForeground = 0x0003, EventShow = 0x8002, EventNameChange = 0x800C;

    internal static string WindowText(IntPtr hwnd)
    {
        var s = new StringBuilder(512);
        GetWindowText(hwnd, s, s.Capacity);
        return s.ToString();
    }

    internal static string WindowClass(IntPtr hwnd)
    {
        var s = new StringBuilder(128);
        GetClassName(hwnd, s, s.Capacity);
        return s.ToString();
    }

    /// <summary>Claude's own top-level windows (Chromium's window class) that belong to one process.</summary>
    internal static List<IntPtr> AppWindows(int pid)
    {
        var found = new List<IntPtr>();
        EnumWindows(
            (h, _) =>
            {
                GetWindowThreadProcessId(h, out var owner);
                if (owner == (uint)pid && WindowClass(h) == "Chrome_WidgetWin_1" && WindowText(h).Length > 0)
                    found.Add(h);
                return true;
            },
            IntPtr.Zero);
        return found;
    }

    // ---- processes

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(
        IntPtr process,
        int infoClass,
        IntPtr buffer,
        int length,
        out int needed);

    /// <summary>Program path and command line of a process of this user, or null if it cannot be read.</summary>
    internal static (string Path, string CommandLine)? ProcessInfo(int pid)
    {
        var handle = OpenProcess(0x1000 /* query limited information */, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var name = new StringBuilder(1024);
            uint size = 1024;
            if (!QueryFullProcessImageName(handle, 0, name, ref size)) return null;
            NtQueryInformationProcess(handle, 60, IntPtr.Zero, 0, out var needed);
            if (needed <= 0) return null;
            var buffer = Marshal.AllocHGlobal(needed);
            try
            {
                if (NtQueryInformationProcess(handle, 60, buffer, needed, out _) != 0) return null;
                int bytes = (ushort)Marshal.ReadInt16(buffer);
                var text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                return (name.ToString(), text == IntPtr.Zero ? "" : Marshal.PtrToStringUni(text, bytes / 2));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CommandLineToArgvW(string commandLine, out int count);

    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);

    internal static string[] SplitCommandLine(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return Array.Empty<string>();
        var list = CommandLineToArgvW(commandLine, out var count);
        if (list == IntPtr.Zero) return Array.Empty<string>();
        try
        {
            var args = new string[count];
            for (var i = 0; i < count; i++)
                args[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, i * IntPtr.Size)) ?? "";
            return args;
        }
        finally
        {
            LocalFree(list);
        }
    }

    // ---- packages

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackagesByPackageFamily(
        string family,
        ref uint count,
        [Out] IntPtr[]? names,
        ref uint length,
        IntPtr buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackagePathByFullName(string fullName, ref uint length, StringBuilder? path);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder? family);

    internal static List<string> PackagesInFamily(string family)
    {
        var result = new List<string>();
        uint count = 0, length = 0;
        if (GetPackagesByPackageFamily(family, ref count, null, ref length, IntPtr.Zero) != 122 || count == 0)
            return result;
        var names = new IntPtr[count];
        var buffer = Marshal.AllocHGlobal((int)length * 2);
        try
        {
            if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0) return result;
            foreach (var n in names)
                if (n != IntPtr.Zero) result.Add(Marshal.PtrToStringUni(n)!);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return result;
    }

    internal static string? PackagePath(string fullName)
    {
        uint length = 0;
        if (GetPackagePathByFullName(fullName, ref length, null) != 122) return null;
        var path = new StringBuilder((int)length);
        return GetPackagePathByFullName(fullName, ref length, path) == 0 ? path.ToString() : null;
    }

    /// <summary>The package this process runs inside, or null. Not null when started from within Claude.</summary>
    internal static string? CurrentPackageFamily()
    {
        uint length = 0;
        if (GetCurrentPackageFamilyName(ref length, null) != 122) return null;
        var family = new StringBuilder((int)length);
        return GetCurrentPackageFamilyName(ref length, family) == 0 ? family.ToString() : null;
    }

    // ---- shell properties: taskbar identity of windows and shortcuts

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct PropertyKey
    {
        public Guid Format;
        public uint Id;

        public PropertyKey(uint id)
        {
            Format = AppUserModel;
            Id = id;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropVariant
    {
        public ushort Type;
        public ushort R1, R2, R3;
        public IntPtr Value;
        public IntPtr Value2;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(
        IntPtr hwnd,
        ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")]
    private static extern void SHChangeNotifyPath(int eventId, uint flags, string item1, IntPtr item2);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    private static readonly Guid AppUserModel = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    internal const uint PropRelaunchCommand = 2, PropRelaunchIcon = 3, PropRelaunchName = 4, PropAppId = 5;

    internal static void AssociationsChanged() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    internal static void ItemChanged(string path) => SHChangeNotifyPath(0x00002000, 0x0005, path, IntPtr.Zero);

    internal static string? GetString(IPropertyStore store, uint id)
    {
        var key = new PropertyKey(id);
        if (store.GetValue(ref key, out var value) != 0) return null;
        try
        {
            return value.Type == 31 ? Marshal.PtrToStringUni(value.Value) : null;
        }
        finally
        {
            PropVariantClear(ref value);
        }
    }

    internal static bool SetString(IPropertyStore store, uint id, string? text)
    {
        var key = new PropertyKey(id);
        var value = new PropVariant();
        if (text != null)
        {
            value.Type = 31;
            value.Value = Marshal.StringToCoTaskMemUni(text);
        }
        try
        {
            return store.SetValue(ref key, ref value) == 0;
        }
        finally
        {
            PropVariantClear(ref value);
        }
    }

    internal static IPropertyStore? WindowProperties(IntPtr hwnd)
    {
        var iid = typeof(IPropertyStore).GUID;
        return SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) == 0 ? store : null;
    }

    // ---- shortcuts

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr data, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    // ---- default apps

    [ComImport, Guid("591209C7-767B-42B2-9FBA-44EE4615F2C7")]
    private class AssociationRegistration { }

    [ComImport, Guid("4E530B0A-E611-4C77-A3AC-9031D022281B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAssociationRegistration
    {
        [PreserveSig]
        int QueryCurrentDefault(
            [MarshalAs(UnmanagedType.LPWStr)] string query,
            int type,
            int level,
            [MarshalAs(UnmanagedType.LPWStr)] out string? progId);
    }

    internal static string? DefaultHandler(string scheme)
    {
        try
        {
            return ((IAssociationRegistration)new AssociationRegistration()).QueryCurrentDefault(
                scheme,
                1,
                1,
                out var id) == 0
                ? id
                : null;
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return null;
        }
    }

    [DllImport("kernel32.dll")] internal static extern bool AttachConsole(int pid);
}
