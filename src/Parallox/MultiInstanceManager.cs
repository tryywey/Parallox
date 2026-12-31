using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Parallox;

internal sealed record Request(AccountItem Account, string Target, bool NewLogin = false);

internal sealed class MultiInstanceManager : IDisposable
{
    private const string Client = "RobloxPlayerBeta";
    private readonly SettingsManager settings;
    private readonly List<Mutex> held = [];
    private readonly Dictionary<int, Request> active = [];
    private readonly HashSet<int> synced = [];
    private readonly Dictionary<Guid, Queue<DateTime>> crashes = [];
    internal event Action<Request> Restart;
    internal IReadOnlyDictionary<int, Request> Active => active;

    internal MultiInstanceManager(SettingsManager settings)
    {
        this.settings = settings;
        foreach (string name in new[] { "ROBLOX_singletonMutex", "ROBLOX_singletonEvent" })
        {
            try
            {
                held.Add(new Mutex(false, name, out bool created));
                settings.Log($"Pre-acquired {name}: {(created ? "created" : "opened")}");
            }
            catch (Exception ex) { settings.Log($"Mutex {name}: {ex.GetType().Name}"); }
        }
        foreach (int id in Ids())
        {
            using var p = Player(id);
            var match = settings.Options.Accounts.FirstOrDefault(a => p?.MainWindowTitle == "Roblox - " + a.Name);
            if (match != null) Track(id, new Request(match, null));
        }
    }

    internal static int[] Ids()
    {
        var ids = new List<int>();
        foreach (var p in Process.GetProcessesByName(Client))
            using (p) ids.Add(p.Id);
        return ids.ToArray();
    }

    internal static Process Player(int id)
    {
        try
        {
            var p = Process.GetProcessById(id);
            if (p.ProcessName.Equals(Client, StringComparison.OrdinalIgnoreCase)) return p;
            p.Dispose();
        }
        catch (Exception ex) when (ex is ArgumentException or Win32Exception or InvalidOperationException) { }
        return null;
    }

    internal static bool IsPlayer(int id) { using var p = Player(id); return p != null; }

    internal void Track(int id, Request request)
    {
        if (request.Account == null) return;
        active[id] = request;
        request.Account.IsRunning = true;
        synced.Remove(id);
    }

    internal void RefreshMute() => synced.Clear();

    internal int Tick(int second)
    {
        var ids = Ids();
        foreach (var (id, request) in active.ToArray())
        {
            var account = request.Account;
            if (!ids.Contains(id))
            {
                active.Remove(id);
                synced.Remove(id);
                account.IsRunning = false;
                if (settings.Options.AutoRelaunch)
                {
                    if (!crashes.TryGetValue(account.Id, out var history)) crashes[account.Id] = history = new();
                    var now = DateTime.UtcNow;
                    while (history.Count > 0 && history.Peek() < now.AddMinutes(-5)) history.Dequeue();
                    if (history.Count < 3) { history.Enqueue(now); Restart?.Invoke(request); }
                    else settings.Log("Auto-relaunch paused after three retries in five minutes.");
                }
                continue;
            }
            using var p = Player(id);
            if (p == null) continue;
            try
            {
                string title = "Roblox - " + account.Name;
                if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != title)
                    NativeWin32.SetWindowText(p.MainWindowHandle, title);
                if (!synced.Contains(id) || (account.IsMuted && second % 5 == 0))
                {
                    if (AudioHelper.SetProcessMute(id, account.IsMuted)) synced.Add(id);
                    else synced.Remove(id);
                }
            }
            catch (InvalidOperationException) { }
        }
        if (settings.Options.LowerCpuExtra) Priorities(ids);
        return ids.Length;
    }

    internal void Priorities(int[] ids)
    {
        var entries = new List<(int Id, DateTime Start)>();
        foreach (int id in ids)
        {
            using var p = Player(id);
            try { if (p != null) entries.Add((id, p.StartTime)); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
        }
        int primary = active.FirstOrDefault(x => x.Value.Account.IsMain).Key;
        if (primary == 0) primary = entries.OrderBy(x => x.Start).FirstOrDefault().Id;
        foreach (var entry in entries)
        {
            using var p = Player(entry.Id);
            var priority = settings.Options.LowerCpuExtra && primary != entry.Id
                ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;
            try { if (p != null && p.PriorityClass != priority) p.PriorityClass = priority; }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
        }
    }

    internal void Close(int id)
    {
        using var p = Player(id);
        p?.Kill();
        if (active.Remove(id, out var request)) request.Account.IsRunning = false;
        synced.Remove(id);
    }

    public void Dispose()
    {
        foreach (var mutex in held) mutex.Dispose();
    }
}
