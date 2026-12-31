using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Twinstance.Core;

/// <summary>
/// Gives each extra instance's windows their own taskbar button, icon and title, using the properties Windows documents
/// for this. Call it from one thread that runs a message loop.
/// </summary>
public sealed class WindowIdentity : IDisposable
{
    private sealed class Watch
    {
        public Instance Instance = null!;
        public int Pid;
        public List<IntPtr> Hooks = new();
        public HashSet<IntPtr> Dressed = new();
        public string Look = "";
    }

    private readonly AppEnv env;
    private readonly Icons icons;
    private readonly Dictionary<int, Watch> watches = new();
    private readonly Dictionary<string, (IntPtr Big, IntPtr Small)> handles = new();
    private readonly Native.WinEventProc onEvent; // kept, so it is not collected while Windows still calls it

    public WindowIdentity(AppEnv env, Icons icons)
    {
        this.env = env;
        this.icons = icons;
        onEvent = OnEvent;
    }

    /// <summary>Brings the watched windows in line with what is running now.</summary>
    public void Update(IEnumerable<(Instance Instance, int Pid)> open)
    {
        var wanted = open.Where(o => !o.Instance.IsMain).ToDictionary(o => o.Pid, o => o.Instance);
        foreach (var gone in watches.Keys.Where(pid => !wanted.ContainsKey(pid)).ToList())
        {
            Unhook(watches[gone]);
            watches.Remove(gone);
        }
        foreach (var pair in wanted)
        {
            if (!watches.TryGetValue(pair.Key, out var watch))
            {
                watch = new Watch { Instance = pair.Value, Pid = pair.Key };
                foreach (var e in new[] { Native.EventShow, Native.EventNameChange })
                    watch.Hooks.Add(Native.SetWinEventHook(e, e, IntPtr.Zero, onEvent, (uint)pair.Key, 0, 0));
                watches[pair.Key] = watch;
            }
            watch.Instance = pair.Value;
            foreach (var window in Native.AppWindows(pair.Key)) Dress(watch, window);
        }
    }

    private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero) return; // only whole windows
        Native.GetWindowThreadProcessId(hwnd, out var pid);
        if (watches.TryGetValue((int)pid, out var watch)
            && Native.WindowClass(hwnd) == "Chrome_WidgetWin_1"
            && Native.WindowText(hwnd).Length > 0)
        {
            Dress(watch, hwnd);
        }
    }

    private void Dress(Watch watch, IntPtr hwnd)
    {
        try
        {
            var instance = watch.Instance;
            var icon = icons.PathFor(instance);
            var look = instance.Title + "|" + icon;
            if (watch.Look != look)
            {
                watch.Look = look;
                watch.Dressed.Clear();
            }
            if (watch.Dressed.Add(hwnd))
            {
                if (Native.WindowProperties(hwnd) is { } store)
                {
                    // Relaunch details first: Windows reads them when the ID arrives. They make "Pin to taskbar" work.
                    Native.SetString(
                        store,
                        Native.PropRelaunchCommand,
                        $"\"{env.ExePath}\" {Shortcuts.OpenArguments(instance)}");
                    Native.SetString(store, Native.PropRelaunchName, instance.Title);
                    Native.SetString(store, Native.PropRelaunchIcon, icon + ",0");
                    Native.SetString(store, Native.PropAppId, instance.AppId);
                    Marshal.ReleaseComObject(store);
                }
                var (big, small) = Handles(icon);
                Native.SendMessageTimeout(hwnd, Native.WmSetIcon, (IntPtr)1, big, Native.AbortIfHung, 1000, out _);
                Native.SendMessageTimeout(hwnd, Native.WmSetIcon, IntPtr.Zero, small, Native.AbortIfHung, 1000, out _);
            }
            var title = Native.WindowText(hwnd);
            if (NeedsTitle(title, instance))
            {
                Native.SendTextTimeout(
                    hwnd,
                    Native.WmSetText,
                    IntPtr.Zero,
                    instance.Title,
                    Native.AbortIfHung,
                    1000,
                    out _);
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or System.IO.IOException
            or UnauthorizedAccessException or ExternalException)
        {
            Log.Write($"Could not label a window of Claude {watch.Instance.Number}: {e.Message}");
        }
    }

    /// <summary>
    /// Only the plain "Claude" title, or one this app gave earlier, is replaced. Session windows keep their
    /// own names.
    /// </summary>
    internal static bool NeedsTitle(string title, Instance instance)
    {
        var prefix = $"Claude {instance.Number}";
        return title != instance.Title
            && (title == "Claude" || title == prefix || title.StartsWith(prefix + " - ", StringComparison.Ordinal));
    }

    private (IntPtr, IntPtr) Handles(string icon)
    {
        if (!handles.TryGetValue(icon, out var pair))
        {
            handles[icon] = pair = (
                Native.LoadImage(IntPtr.Zero, icon, 1, 32, 32, 0x10),
                Native.LoadImage(IntPtr.Zero, icon, 1, 16, 16, 0x10));
        }
        return pair;
    }

    private static void Unhook(Watch watch)
    {
        foreach (var hook in watch.Hooks)
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
        watch.Hooks.Clear();
    }

    public void Dispose()
    {
        foreach (var watch in watches.Values)
        {
            Unhook(watch);

            // The pictures belong to this process and vanish with it, so give the windows Claude's own icon back.
            foreach (var window in Native.AppWindows(watch.Pid))
            {
                foreach (var kind in new[] { (IntPtr)1, IntPtr.Zero })
                {
                    Native.SendMessageTimeout(
                        window,
                        Native.WmSetIcon,
                        kind,
                        IntPtr.Zero,
                        Native.AbortIfHung,
                        500,
                        out _);
                }
            }
        }
        watches.Clear();
        foreach (var (big, small) in handles.Values)
        {
            Native.DestroyIcon(big);
            Native.DestroyIcon(small);
        }
        handles.Clear();
    }
}
