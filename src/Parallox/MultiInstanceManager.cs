using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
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
    private readonly HashSet<int> throttled = [];
    private readonly Dictionary<int, DateTime> smallSince = [];
    private readonly Dictionary<int, Rectangle> normalRects = [];
    private readonly Dictionary<Guid, Queue<DateTime>> crashes = [];
    internal event Action<Request> Restart;
    internal IReadOnlyDictionary<int, Request> Active => active;
    internal Func<(Rectangle Area, double DpiScale)> MonitorProvider { get; set; }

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
            var accounts = settings.Options.Accounts;
            AccountItem match = null;
            for (int i = 0; i < accounts.Count; i++)
            {
                var a = accounts[i];
                if (p?.MainWindowTitle == "Roblox - " + a.Name ||
                    p?.MainWindowTitle == "Roblox - " + SettingsManager.MaskUsername(a.Name, i + 1, true))
                {
                    match = a;
                    break;
                }
            }
            if (match != null) Track(id, new Request(match, null));
        }
    }

    internal static bool ShouldAutoRelaunch(Preferences options, AccountItem account) =>
        options.AutoRelaunch && account != null && !(options.AutoRelaunchSkipMain && account.IsMain);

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
        if (request.Account.IsSmallWindow)
        {
            smallSince[id] = DateTime.UtcNow;
            StackSmallWindows();
        }
    }

    internal void RefreshMute() => synced.Clear();

    internal void ReapplySmallWindows() => StackSmallWindows();

    private (int Width, int Height) SmallWindowLogicalSize() =>
        settings.Options.TinySmallWindow
            ? (SmallWindowLayout.TinyLogicalWidth, SmallWindowLayout.TinyLogicalHeight)
            : (SmallWindowLayout.LogicalWidth, SmallWindowLayout.LogicalHeight);

    internal void SetSmallWindow(IEnumerable<AccountItem> accounts, bool enabled)
    {
        var targets = accounts.Where(a => a != null).Distinct().ToArray();
        if (targets.Length == 0) return;
        var targetSet = targets.ToHashSet();
        var changing = active
            .Where(x => targetSet.Contains(x.Value.Account) && x.Value.Account.IsSmallWindow != enabled)
            .Select(x => x.Key)
            .ToArray();
        if (enabled)
        {
            foreach (int id in changing)
            {
                normalRects.Remove(id);
                CaptureNormalRect(id);
            }
        }
        foreach (var account in targets) account.IsSmallWindow = enabled;
        foreach (int id in changing)
        {
            if (enabled) smallSince[id] = DateTime.UtcNow;
            else
            {
                smallSince.Remove(id);
                RestoreNormal(id);
            }
        }
        StackSmallWindows();
    }

    private void CaptureNormalRect(int id)
    {
        using var p = Player(id);
        if (p == null) return;
        IntPtr hwnd = p.MainWindowHandle;
        if (hwnd == IntPtr.Zero || NativeWin32.IsIconic(hwnd) || NativeWin32.IsZoomed(hwnd)) return;
        if (!NativeWin32.GetWindowRect(hwnd, out var r)) return;
        int width = r.Right - r.Left, height = r.Bottom - r.Top;
        if (width > 0 && height > 0) normalRects[id] = new Rectangle(r.Left, r.Top, width, height);
    }

    private (Rectangle Area, double DpiScale) CurrentMonitor() =>
        MonitorProvider?.Invoke() ?? (SmallWindowLayout.PrimaryWorkArea(), SmallWindowLayout.PrimaryDpiScale());

    private void RestoreNormal(int id)
    {
        normalRects.TryGetValue(id, out var saved);
        normalRects.Remove(id);
        using var p = Player(id);
        if (p == null || p.MainWindowHandle == IntPtr.Zero) return;
        var area = CurrentMonitor().Area;
        PlaceWindow(p.MainWindowHandle, SmallWindowLayout.RestoreRect(saved, area));
    }

    private KeyValuePair<int, Request>[] OrderedSmallActive()
    {
        var accounts = settings.Options.Accounts;
        return active
            .Where(x => x.Value.Account?.IsSmallWindow == true)
            .OrderBy(x =>
            {
                int index = accounts.IndexOf(x.Value.Account);
                return index < 0 ? int.MaxValue : index;
            })
            .ThenBy(x => x.Key)
            .ToArray();
    }

    private void StackSmallWindows()
    {
        var ordered = OrderedSmallActive();
        if (ordered.Length == 0) return;
        var monitor = CurrentMonitor();
        var (logicalWidth, logicalHeight) = SmallWindowLogicalSize();
        var slots = SmallWindowLayout.StackSlots(monitor.Area, ordered.Length, monitor.DpiScale, logicalWidth, logicalHeight);
        for (int i = 0; i < ordered.Length; i++)
        {
            using var p = Player(ordered[i].Key);
            if (p != null && p.MainWindowHandle != IntPtr.Zero) PlaceWindow(p.MainWindowHandle, slots[i]);
        }
    }

    private void EnforceSmallWindow(int id, IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !smallSince.TryGetValue(id, out var since)) return;
        TimeSpan elapsed = DateTime.UtcNow - since;
        if (elapsed >= SmallWindowLayout.LaunchGrace)
        {
            smallSince.Remove(id);
            return;
        }
        if (!NativeWin32.GetWindowRect(hwnd, out var r)) return;
        int width = r.Right - r.Left, height = r.Bottom - r.Top;
        if (!SmallWindowLayout.ShouldReapply(width, height, elapsed)) return;
        var ordered = OrderedSmallActive();
        int index = Array.FindIndex(ordered, x => x.Key == id);
        if (index < 0) return;
        var monitor = CurrentMonitor();
        var (logicalWidth, logicalHeight) = SmallWindowLogicalSize();
        var slots = SmallWindowLayout.StackSlots(monitor.Area, ordered.Length, monitor.DpiScale, logicalWidth, logicalHeight);
        var slot = slots[index];
        if (r.Left == slot.X && r.Top == slot.Y && width == slot.Width && height == slot.Height) return;
        PlaceWindow(hwnd, slot);
    }

    private static void PlaceWindow(IntPtr hwnd, Rectangle rect)
    {
        if (NativeWin32.IsIconic(hwnd) || NativeWin32.IsZoomed(hwnd)) NativeWin32.ShowWindow(hwnd, 9);
        NativeWin32.SetWindowPos(hwnd, IntPtr.Zero, rect.X, rect.Y, rect.Width, rect.Height,
            NativeWin32.SWP_NOSENDCHANGING | NativeWin32.SWP_NOZORDER | NativeWin32.SWP_NOACTIVATE);
    }

    internal int Tick(int second)
    {
        var ids = Ids();
        throttled.RemoveWhere(id => !ids.Contains(id));
        foreach (var (id, request) in active.ToArray())
        {
            var account = request.Account;
            if (!ids.Contains(id))
            {
                active.Remove(id);
                synced.Remove(id);
                smallSince.Remove(id);
                normalRects.Remove(id);
                account.IsRunning = false;
                if (ShouldAutoRelaunch(settings.Options, account))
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
                IntPtr hwnd = p.MainWindowHandle;
                string title = "Roblox - " + settings.DisplayName(account);
                if (hwnd != IntPtr.Zero && p.MainWindowTitle != title)
                    NativeWin32.SetWindowText(hwnd, title);
                if (!synced.Contains(id) || (account.IsMuted && second % 5 == 0))
                {
                    if (AudioHelper.SetProcessMute(id, account.IsMuted)) synced.Add(id);
                    else synced.Remove(id);
                }
                if (account.IsSmallWindow) EnforceSmallWindow(id, hwnd);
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
            bool throttle = settings.Options.LowerCpuExtra && primary != entry.Id;
            var priority = throttle ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;
            try { if (p != null && p.PriorityClass != priority) p.PriorityClass = priority; }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            if (throttle)
            {
                if (!throttled.Contains(entry.Id))
                {
                    NativeWin32.SetEfficiencyMode(entry.Id, true);
                    throttled.Add(entry.Id);
                }
            }
            else if (throttled.Remove(entry.Id))
            {
                NativeWin32.SetEfficiencyMode(entry.Id, false);
            }
        }
    }

    internal void Close(int id)
    {
        using var p = Player(id);
        p?.Kill();
        if (active.Remove(id, out var request)) request.Account.IsRunning = false;
        synced.Remove(id);
        smallSince.Remove(id);
        normalRects.Remove(id);
        throttled.Remove(id);
    }

    public void Dispose()
    {
        foreach (var mutex in held) mutex.Dispose();
    }
}
