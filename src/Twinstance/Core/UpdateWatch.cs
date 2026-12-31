using System;
using System.Collections.Generic;
using System.Linq;

namespace Twinstance.Core;

/// <summary>
/// Notices when a Claude update closed an extra instance. Windows closes every Claude for an update and
/// restarts only the
/// normal one. An instance is reopened only if it ended without being asked to through this app, and within
/// two minutes a
/// newer version is installed and no old one runs. If the user closed it in those same two minutes, it is
/// opened once too often.
/// </summary>
public sealed class UpdateWatch
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);
    private readonly Dictionary<string, Version> open = new();
    private readonly Dictionary<string, (Version Version, DateTime GoneUtc)> gone = new();
    private readonly HashSet<string> asked = new();

    public void AskedToQuit(string id) => asked.Add(id);
    public void StillOpen(string id) => asked.Remove(id);
    public bool Waiting => gone.Count > 0;

    /// <summary>True once, when the instance should be opened again.</summary>
    public bool Check(string id, Version? running, Version? installed, IEnumerable<Version> all, DateTime nowUtc)
    {
        if (running != null)
        {
            open[id] = running;
            gone.Remove(id);
            return false;
        }
        if (open.TryGetValue(id, out var last))
        {
            open.Remove(id);
            if (!asked.Remove(id)) gone[id] = (last, nowUtc);
        }
        if (!gone.TryGetValue(id, out var was)) return false;
        if (nowUtc - was.GoneUtc > Window)
        {
            gone.Remove(id);
            return false;
        }
        if (installed == null
            || was.Version <= new Version(0, 0)
            || installed <= was.Version
            || all.Contains(was.Version))
        {
            return false;
        }
        gone.Remove(id);
        return true;
    }
}
