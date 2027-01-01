using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static Parallox.SettingsManager;

namespace Parallox;

internal sealed class LaunchService(SettingsManager settings, ProfileStore profiles,
    MultiInstanceManager instances, HandleHelper handles)
{
    private readonly Queue<Request> pending = new();
    private readonly LaunchSettingsGuard settingsGuard = new();
    private CancellationTokenSource current;
    private string lastPlayer;
    internal bool Busy => current != null;
    internal event Action<string> Status;
    internal event Action MissingHandle;
    internal event Action Finished;

    internal static string Target(string text)
    {
        string s = text.Trim();
        if (s.Length == 0) return null;
        if (Regex.IsMatch(s, @"^roblox://[^\s""<>]+$", RegexOptions.IgnoreCase)) return s;
        var game = Regex.Match(s, @"games/(\d+)", RegexOptions.IgnoreCase);
        var vip = Regex.Match(s, @"[?&]privateServerLinkCode=([\w-]+)", RegexOptions.IgnoreCase);
        if (game.Success && vip.Success) return $"roblox://placeId={game.Groups[1]}&linkCode={vip.Groups[1]}";
        var share = Regex.Match(s, @"[?&]code=([\w-]+)", RegexOptions.IgnoreCase);
        if (share.Success) return $"roblox://navigation/share_links?code={share.Groups[1]}&type=Server";
        if (game.Success) return "roblox://placeId=" + game.Groups[1];
        var id = Regex.Match(s, @"^(\d{5,})(?:\s*[:/\s]\s*([A-Za-z0-9-]{8,}))?$");
        if (!id.Success) throw new FormatException("Invalid game link, Place ID or Job ID.");
        return "roblox://placeId=" + id.Groups[1] +
            (id.Groups[2].Success ? "&gameInstanceId=" + id.Groups[2] : "");
    }

    internal static string GetFishstrapExe() => Bootstrappers.Take(2)
        .Select(x => Path.Combine(Local, x, x + ".exe")).FirstOrDefault(File.Exists);

    private static string Newest(IEnumerable<string> roots)
    {
        var candidates = new List<FileInfo>();
        foreach (string root in roots)
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                candidates.AddRange(Directory.GetDirectories(root, "version-*")
                    .Select(d => new FileInfo(Path.Combine(d, "RobloxPlayerBeta.exe"))).Where(f => f.Exists));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { }
        }
        return candidates.OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault()?.FullName;
    }

    internal static string GetRobloxExe()
    {
        foreach (int pid in MultiInstanceManager.Ids())
        {
            try
            {
                using var process = MultiInstanceManager.Player(pid);
                var path = process?.MainModule?.FileName;
                if (File.Exists(path)) return path;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        }
        foreach (var bs in Bootstrappers)
        {
            var path = SettingsManager.ActiveVersionExe(Local, bs)
                ?? Newest([Path.Combine(Local, bs, "Versions")]);
            if (path != null) return path;
        }
        var roots = new List<string>();
        foreach (var root in new[] { Local, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
        {
            try { roots.AddRange(Directory.GetDirectories(root, "Roblox*").Select(x => Path.Combine(x, "Versions"))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        var standard = Newest(roots);
        if (standard != null) return standard;
        foreach (string root in new[] { @"HKEY_CURRENT_USER\Software\Classes", "HKEY_CLASSES_ROOT" })
        {
            var command = Registry.GetValue(root + @"\roblox-player\shell\open\command", "", "") as string;
            var m = Regex.Match(command ?? "", @"^\s*""?([^""]*?RobloxPlayerBeta\.exe)(?:""|\s|$)", RegexOptions.IgnoreCase);
            if (m.Success && File.Exists(m.Groups[1].Value)) return m.Groups[1].Value;
        }
        return null;
    }

    internal bool CanLaunch(int count)
    {
        if (HandleHelper.Available || (count == 1 && !Busy && MultiInstanceManager.Ids().Length == 0)) return true;
        MissingHandle?.Invoke();
        return false;
    }

    internal void Stop()
    {
        pending.Clear();
        current?.Cancel();
    }

    internal async Task Enqueue(IEnumerable<Request> requests)
    {
        var batch = requests.Where(r => r.Account == null || (!r.Account.IsRunning &&
            !pending.Any(x => x.Account == r.Account))).ToArray();
        if (batch.Length == 0 || !CanLaunch(batch.Length)) return;
        foreach (var request in batch) pending.Enqueue(request);
        if (Busy) return;
        current = new CancellationTokenSource();
        var token = current.Token;
        bool keepLogin = false;
        string error = null;
        try
        {
            while (pending.TryDequeue(out var request))
            {
                token.ThrowIfCancellationRequested();
                if (request.Account?.IsRunning == true) continue;
                keepLogin = request.NewLogin;
                try { await Launch(request, token); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    settings.Log("Launch failed: " + ex.GetType().Name);
                    error = ex is TimeoutException or InvalidOperationException ? ex.Message :
                        ex is System.Security.Cryptography.CryptographicException ? "Saved login cannot be decrypted. Sign in again and click Save." :
                        "Launch failed: " + ex.GetType().Name;
                    Status?.Invoke(error);
                }
            }
        }
        catch (OperationCanceledException) { error = "Queue stopped"; }
        finally
        {
            try
            {
                if (!keepLogin && settings.Options.Accounts.FirstOrDefault(a => a.IsMain) is { } main)
                    profiles.Restore(main);
            }
            catch (Exception ex) { settings.Log("Main profile restore failed: " + ex.GetType().Name); error = "Could not restore main profile"; }
            if (!RestoreDefaults()) error = "Could not restore default settings";
            current.Dispose();
            current = null;
            Status?.Invoke(error ?? "Ready");
            Finished?.Invoke();
        }
    }

    internal bool RestoreDefaults()
    {
        try
        {
            var pendingHome = settingsGuard.PendingAccount();
            if (pendingHome == null) return ResetDefaults();
            if (ReferenceEquals(settingsGuard.AppliedAccount, pendingHome)) return true;
            ApplyProfileSettings(settings, lastPlayer ?? GetRobloxExe(), pendingHome);
            settingsGuard.Applied(pendingHome);
            return true;
        }
        catch (Exception ex) { settings.Log("Settings restore failed: " + ex.GetType().Name); return false; }
    }

    internal bool ResetDefaults()
    {
        try
        {
            if (lastPlayer != null || File.Exists(Path.Combine(Roblox, "GlobalBasicSettings_13.xml")))
                ApplyProfileSettings(settings, lastPlayer ?? GetRobloxExe(), null);
            settingsGuard.Applied(null);
            return true;
        }
        catch (Exception ex) { settings.Log("Reset failed: " + ex.GetType().Name); return false; }
    }

    // Home-screen windows read the shared settings when the user later joins a game, so keep
    // the last blank launch's profile settings applied until those windows close.
    internal void Tick()
    {
        if (settingsGuard.ShouldRestore(Busy)) RestoreDefaults();
    }

    // Settings are independent of whether the request has a Place ID; both paths use this.
    internal static void ApplyProfileSettings(SettingsManager settings, string player, AccountItem account)
        => settings.Apply(player, account);

    internal static bool UseFish(int running, string fish) => running == 0 && fish != null;

    private async Task Launch(Request request, CancellationToken token)
    {
        var account = request.Account;
        if (MultiInstanceManager.Ids().Length > 0)
        {
            if (!HandleHelper.Available) throw new InvalidOperationException("Missing handle64.exe");
            Status?.Invoke("Preparing next instance...");
            await handles.Unlock("LaunchCurrent", token);
        }
        token.ThrowIfCancellationRequested();
        var known = MultiInstanceManager.Ids().ToHashSet();
        var fish = GetFishstrapExe();
        var player = GetRobloxExe();
        bool useFish = UseFish(known.Count, fish);
        string exe = (useFish ? fish : player) ?? throw new InvalidOperationException("Roblox desktop player not found.");
        if (request.NewLogin) profiles.NewLogin();
        else if (account != null) profiles.Restore(account);
        lastPlayer = player;
        ApplyProfileSettings(settings, player, account);
        settingsGuard.Applied(account);

        var tags = new List<string>();
        if (account?.FpsLimit > 0) tags.Add(account.FpsLimit + " FPS");
        if (account?.GraphicsLevel >= 0) tags.Add(account.GraphicsLevel == 0 ? "Gfx Auto" : "Gfx " + account.GraphicsLevel);
        var label = account != null ? settings.DisplayName(account) : "Instance";
        Status?.Invoke((request.Target == null ? "Launching " : "Joining: ") + label +
            (tags.Count == 0 ? "" : " [" + string.Join(" \u00b7 ", tags) + "]"));
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        start.ArgumentList.Add(request.Target ?? (useFish ? "-player" : "--app"));
        settings.Log($"Launching mode={(useFish ? "Fishstrap" : "DirectRoblox")} existing={known.Count} join={request.Target != null}");
        using var started = Process.Start(start);
        int id = await WaitForWindow(known, request.Target != null, token);
        if (request.Target == null) settingsGuard.HomeLaunched(id, account);
        instances.Track(id, request);
        settings.Log($"Spawned PID={id}");
        await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(settings.Options.DelaySeconds, 1, 30)), token);
        if (HandleHelper.Available) await handles.Unlock("FinishStep", token);
    }

    private static async Task<int> WaitForWindow(HashSet<int> known, bool join, CancellationToken token)
    {
        var time = Stopwatch.StartNew();
        var seen = new Dictionary<int, TimeSpan>();
        TimeSpan? disappeared = null;
        while (time.Elapsed.TotalSeconds < 45)
        {
            await Task.Delay(250, token);
            var live = MultiInstanceManager.Ids().Where(id => !known.Contains(id)).ToArray();
            foreach (int id in seen.Keys.Except(live).ToArray())
            {
                seen.Remove(id);
                disappeared ??= time.Elapsed;
            }
            foreach (int id in live)
            {
                seen.TryAdd(id, time.Elapsed);
                using var p = MultiInstanceManager.Player(id);
                if (p == null || p.MainWindowHandle == IntPtr.Zero) continue;
                disappeared = null;
                if (!join || (time.Elapsed - seen[id]).TotalSeconds >= 18 ||
                    RamHelper.GetPrivateWorkingSet(id) >= 220L * 1024 * 1024) return id;
            }
            if (disappeared.HasValue && (time.Elapsed - disappeared.Value).TotalSeconds >= 3)
                throw new TimeoutException("Tab closed early. Try increasing the launch delay.");
        }
        throw new TimeoutException("Timed out waiting for a Roblox window.");
    }
}

internal sealed class LaunchSettingsGuard
{
    private readonly List<(int Pid, AccountItem Account)> homes = [];
    internal AccountItem AppliedAccount { get; private set; }
    internal bool HasPendingHome => homes.Count > 0;
    internal bool ShouldRestore(bool busy) => !busy && HasPendingHome;

    internal void Applied(AccountItem account) => AppliedAccount = account;

    internal void HomeLaunched(int pid, AccountItem account)
    {
        if (account == null) return;
        homes.RemoveAll(x => x.Pid == pid);
        homes.Add((pid, account));
    }

    internal AccountItem PendingAccount(Func<int, bool> alive)
    {
        homes.RemoveAll(x => !alive(x.Pid));
        return homes.Count == 0 ? null : homes[^1].Account;
    }

    internal AccountItem PendingAccount() => PendingAccount(MultiInstanceManager.IsPlayer);
}
