using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Twinstance.Core;

/// <summary>Everything the screen shows about one instance.</summary>
public sealed class InstanceState
{
    public Instance Instance = null!;
    public int? Pid;
    public Account? Account;
    public string Email = "";
    public UsageReport Usage = new();
    public string Folder = "";

    /// <summary>Another instance signed in to the same account.</summary>
    public Instance? SameAs;
    public bool Open => Pid != null;
    public bool SignedIn => Account?.SignedIn == true;
}

/// <summary>
/// Joins the parts. RefreshAsync is called every few seconds from the user-interface thread; slow reading happens in
/// the background, windows are labelled on the calling thread.
/// </summary>
public sealed class Hub : IDisposable
{
    public AppEnv Env { get; }
    public InstanceStore Store { get; }
    public Icons Icons { get; }
    public Shortcuts Shortcuts { get; }
    public ProcessMonitor Monitor { get; } = new();
    public Launcher Launcher { get; }
    public LinkRouter Links { get; }
    public UsageReader Usage { get; }
    public WindowIdentity Identity { get; }
    internal WorkDesk Work { get; }
    internal ClaudePlugin Plugin { get; }
    public List<InstanceState> States { get; private set; } = new();
    public event Action? Changed;
    public event Action<List<Notice>>? Notify;

    private readonly UpdateWatch updates = new();
    private DateTime usageReadUtc;
    private bool busy, disposed;
    private string? armedId;
    private DateTime armedUtc;
    private string? lastUsedId;
    private readonly Dictionary<string, DateTime> emailTried = new();

    public Hub(AppEnv env)
    {
        Env = env;
        Store = new InstanceStore(env);
        Icons = new Icons(env);
        Shortcuts = new Shortcuts(env, Icons);
        Launcher = new Launcher(env, Monitor);
        Links = new LinkRouter();
        Usage = new UsageReader(env);
        Identity = new WindowIdentity(env, Icons);
        Store.Load();
        Work = new WorkDesk(env, Store, Usage, () => States);
        Plugin = new ClaudePlugin(env, Store);
    }

    public async Task RefreshAsync(bool everything = false)
    {
        if (busy) return;
        busy = true;
        try
        {
            var now = DateTime.UtcNow;
            var readUsage = everything || now - usageReadUtc > TimeSpan.FromSeconds(60);
            var instances = Store.Instances.ToList();
            var previous = States.ToDictionary(s => s.Instance.Id);
            var accounts = new Dictionary<string, string>(Store.Accounts);
            var (states, running) = await Task.Run(() =>
            {
                var processes = Monitor.Snapshot();
                return (
                    instances.Select(i => Inspect(i, processes, previous, accounts, readUsage, now)).ToList(),
                    processes);
            });
            if (disposed) return; // the app is closing; do not label windows again
            if (readUsage)
            {
                usageReadUtc = now;
                foreach (var group in states.Where(s => s.Account is { SignedIn: true, Id.Length: > 0 })
                        .GroupBy(s => s.Account!.Key)
                        .Where(g => g.Count() > 1))
                {
                    var merged = UsageReader.Merge(group.Select(s => s.Usage));
                    foreach (var s in group) s.Usage = merged;
                }
            }
            foreach (var s in states.Where(s => s.Account is { SignedIn: true }))
            {
                var key = s.Account!.Key;
                var exact = s.Usage.Hits
                    .Where(h => h.Kind == LimitKind.Weekly)
                    .Select(h => (DateTime?)h.ResetUtc)
                    .Max();
                if (exact != null && (!Store.WeeklyResets.TryGetValue(key, out var stored) || stored < exact))
                {
                    Store.WeeklyResets[key] = exact.Value;
                    TrySave();
                }
                s.Usage.WeeklyResetUtc = Store.WeeklyResets.TryGetValue(key, out var known) ? known : null;
                s.SameAs = states.FirstOrDefault(o =>
                    o != s
                    && o.Account is { SignedIn: true, Id.Length: > 0 }
                    && o.Account.Id == s.Account.Id)?.Instance;
            }

            // An instance removed or added while reading would otherwise come back or be lost for a moment.
            States = states.Where(s => Store.Instances.Contains(s.Instance)).ToList();
            Identity.Update(States.Where(s => s.Pid != null).Select(s => (s.Instance, s.Pid!.Value)));
            RememberForeground();
            ReopenAfterUpdate(running, now);
            RaiseNotices(now, accounts);
            Changed?.Invoke();
        }
        finally
        {
            busy = false;
        }
    }

    private InstanceState Inspect(
        Instance instance,
        List<ClaudeProcess> processes,
        Dictionary<string, InstanceState> previous,
        Dictionary<string, string> accounts,
        bool readUsage,
        DateTime now)
    {
        previous.TryGetValue(instance.Id, out var old);
        var state = new InstanceState
        {
            Instance = instance,
            Pid = ProcessMonitor.Of(instance, processes)?.Pid,
            Folder = DataFolders.Resolve(Env, instance)
        };
        state.Account = Usage.ReadAccount(state.Folder);

        // Claude replaces this file when saving; a missed read must not flash "signed out".
        if (state.Account == null && old?.Account != null && File.Exists(Path.Combine(state.Folder, "config.json")))
            state.Account = old.Account;
        if (state.Account is { SignedIn: true } account)
        {
            if (accounts.TryGetValue(account.Id, out var mail))
            {
                state.Email = mail;
            }
            else if (account.Id.Length > 0
                && (!emailTried.TryGetValue(account.Id, out var tried) || now - tried > TimeSpan.FromMinutes(10)))
            {
                emailTried[account.Id] = now;
                if (Usage.FindEmail(state.Folder, account) is { } found)
                    accounts[account.Id] = state.Email = found;
            }
            state.Usage = readUsage || old == null || old.Account?.Key != account.Key
                ? Usage.Read(state.Folder, instance.CodeDir, account, now)
                : old.Usage;
        }
        return state;
    }

    private void RaiseNotices(DateTime now, Dictionary<string, string> accounts)
    {
        var save = false;
        foreach (var pair in accounts)
        {
            if (!Store.Accounts.ContainsKey(pair.Key))
            {
                Store.Accounts[pair.Key] = pair.Value;
                save = true;
            }
        }
        var before = Store.Notified.Count;
        var due = Reminders.Due(States, Store.Settings, Store.Notified, now);
        if (due.Count > 0) Notify?.Invoke(due);
        foreach (var i in Store.Instances.Where(i => i.ReminderUtc <= now))
        {
            i.ReminderUtc = null;
            save = true;
        }
        if (save || Store.Notified.Count != before) TrySave();
    }

    private void TrySave()
    {
        try
        {
            Store.Save();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Settings not saved: {e.Message}");
        }
    }

    private void RememberForeground()
    {
        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var pid);
        if (States.FirstOrDefault(s => s.Pid == (int)pid) is { } front) lastUsedId = front.Instance.Id;
    }

    private void ReopenAfterUpdate(List<ClaudeProcess> running, DateTime now)
    {
        var versions = running.Select(p => p.Version).ToList();
        var installed = updates.Waiting ? ClaudeInstall.Find(Env)?.Version : null;
        foreach (var state in States.Where(s => !s.Instance.IsMain))
        {
            if (!updates.Check(
                state.Instance.Id,
                ProcessMonitor.Of(state.Instance, running)?.Version,
                installed,
                versions,
                now)
                || !Store.Settings.ReopenAfterUpdate)
            {
                continue;
            }
            Log.Write($"Claude was updated to {installed}; opening Claude {state.Instance.Number} again");
            try
            {
                Launcher.Open(state.Instance);
            }
            catch (Exception e) when (e is InvalidOperationException or IOException
                or System.ComponentModel.Win32Exception)
            {
                Log.Write($"Reopening failed: {e.Message}");
            }
        }
    }

    // ---- actions

    public void Open(Instance instance, string? link = null)
    {
        // An instance that is signed out is about to be signed in to; its link will come back within minutes.
        if (States.FirstOrDefault(s => s.Instance == instance) is not { SignedIn: true }) Arm(instance);
        Launcher.Open(instance, link);
        lastUsedId = instance.Id;
    }

    public void Arm(Instance instance)
    {
        armedId = instance.Id;
        armedUtc = DateTime.UtcNow;
    }

    public async Task<QuitResult> QuitAsync(Instance instance)
    {
        updates.AskedToQuit(instance.Id);
        var result = await Launcher.QuitAsync(instance);
        if (result != QuitResult.Closed) updates.StillOpen(instance.Id);
        Log.Write($"Quit Claude {instance.Number}: {result}");
        return result;
    }

    public LinkDecision Route(string link)
    {
        var decision = LinkRouter.Decide(
            LinkRouter.Kind(link),
            Store.Instances,
            States.Where(s => s.Open).Select(s => s.Instance.Id).ToList(),
            States.Where(s => !s.SignedIn).Select(s => s.Instance.Id).ToList(),
            armedId,
            armedUtc,
            lastUsedId,
            DateTime.UtcNow);
        Log.Write(
            $"{LinkRouter.Kind(link)} link: "
                + (decision.Target != null ? "Claude " + decision.Target.Number : "asking")
                + $" ({decision.Reason})");
        return decision;
    }

    public void Deliver(Instance instance, string link)
    {
        if (!LinkRouter.IsSafe(link))
            throw new InvalidOperationException("That is not a link Claude can open.");
        if (LinkRouter.Kind(link) == LinkKind.SignIn) armedId = null; // used once
        Launcher.Open(instance, link);
        lastUsedId = instance.Id;
    }

    /// <summary>
    /// Opens a new conversation in an instance through Claude's own link. Claude fills the text in; the
    /// person sends it.
    /// </summary>
    internal void Hand(Instance instance, string link)
    {
        if (!LinkRouter.IsSafe(link, LinkRouter.Longest))
            throw new InvalidOperationException("That is not a link Claude can open.");
        Launcher.Open(instance, link);
        lastUsedId = instance.Id;
    }

    public Instance Add(string label, bool separateCode)
    {
        var instance = Store.Add(label, separateCode);
        MakeShortcuts(instance);
        Plugin.Refresh();
        return instance;
    }

    public void Rename(Instance instance, string label, string color)
    {
        instance.Label = InstanceStore.CleanLabel(label);
        if (!instance.IsMain) instance.Color = color;
        Store.Save();
        MakeShortcuts(instance);
    }

    /// <summary>A desktop that cannot be written to must not stop an instance from being added.</summary>
    private void MakeShortcuts(Instance instance)
    {
        try
        {
            Shortcuts.Create(instance, Store.Settings.DesktopShortcuts);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
            or System.Runtime.InteropServices.COMException)
        {
            Log.Write($"No shortcut for Claude {instance.Number}: {e.Message}");
        }
    }

    /// <summary>
    /// Removes an instance. Its files go only if asked for, only if it is closed, and only folders that are
    /// its own.
    /// </summary>
    public void Remove(Instance instance, bool deleteData)
    {
        if (ProcessMonitor.Of(instance, Monitor.Snapshot()) != null)
            throw new InvalidOperationException($"{instance.Title} is still open. Quit it first.");
        var folders = deleteData ? DataFolders.All(Env, instance) : new string[0];

        // Everything is checked before anything is deleted.
        foreach (var dir in folders)
        {
            if (!DataFolders.MayDelete(Env, instance, dir)
                || Store.Instances.Any(o =>
                    o != instance && (DataFolders.Same(o.DataDir, dir) || DataFolders.Same(o.CodeDir, dir))))
            {
                throw new InvalidOperationException(
                    $"Nothing was deleted, because this folder is not only {instance.Title}'s: {dir}");
            }
        }
        var account = deleteData ? Usage.ReadAccount(DataFolders.Resolve(Env, instance))?.Id : null;
        foreach (var dir in folders) DeleteTree(dir);
        Shortcuts.Remove(instance, true);
        Plugin.Remove(instance);
        if (account != null && !States.Any(s => s.Instance != instance && s.Account?.Id == account))
        {
            Store.Forget(account);
            Work.Sharing.Forget(account);
        }
        Store.Remove(instance);

        // a second time, so the previous version of the file has no trace either
        if (deleteData) Store.Save();
        Log.Write($"Removed Claude {instance.Number}{(deleteData ? " and its data" : "; its data was kept")}");
    }

    /// <summary>
    /// Deletes a folder without following links out of it. The long form of the path is used because Claude's
    /// go beyond 260 characters.
    /// </summary>
    internal static void DeleteTree(string dir)
    {
        if (!dir.StartsWith(@"\\?\", StringComparison.Ordinal)) dir = @"\\?\" + DataFolders.Normal(dir);

        // a link: only the link itself goes
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
        {
            Directory.Delete(dir, false);
            return;
        }
        foreach (var sub in Directory.GetDirectories(dir))
        {
            if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0)
                Directory.Delete(sub, false);
            else
                DeleteTree(sub);
        }
        foreach (var file in Directory.GetFiles(dir))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }
        Directory.Delete(dir, false);
    }

    public void Dispose()
    {
        disposed = true;
        Identity.Dispose();
    }
}
