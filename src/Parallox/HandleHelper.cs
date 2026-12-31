using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Parallox;

internal sealed class HandleHelper(SettingsManager settings)
{
    internal const string DownloadUrl = "https://learn.microsoft.com/en-us/sysinternals/downloads/handle";
    private static readonly string Tool = Path.Combine(AppContext.BaseDirectory, "handle64.exe");
    internal static bool Available => File.Exists(Tool);
    private static readonly string[] Queries =
        ["ROBLOX_singleton", "RBXMAINWND", "RobloxPlayerBeta.exe.mtx", "RobloxPlayerBeta.exe.shm"];
    private readonly SemaphoreSlim gate = new(1, 1);
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    internal static (int Pid, string Hex)? Parse(string line)
    {
        var m = Regex.Match(line,
            @"^\s*RobloxPlayerBeta\.exe\s+pid:\s*(\d+)\s+type:\s*(\S+)\s+([0-9A-F]+):\s*(?:\\Sessions\\\d+)?\\BaseNamedObjects\\([^\\]+?)\s*$", Flags);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int pid) || pid <= 0) return null;
        string type = m.Groups[2].Value.ToLowerInvariant();
        string name = m.Groups[4].Value;
        bool allowed = type switch
        {
            "event" => name.Equals("ROBLOX_singletonEvent", StringComparison.OrdinalIgnoreCase),
            "mutant" => name.Equals("ROBLOX_singletonMutex", StringComparison.OrdinalIgnoreCase)
                || Regex.IsMatch(name, @"(?:^|_)RobloxPlayerBeta\.exe\.mtx$", Flags),
            "section" => Regex.IsMatch(name, @"^RBXMAINWND-[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$", Flags)
                || Regex.IsMatch(name, @"(?:^|_)RobloxPlayerBeta\.exe\.shm$", Flags),
            _ => false
        };
        string hex = m.Groups[3].Value.TrimStart('0').ToUpperInvariant();
        return allowed && hex.Length != 0 ? (pid, hex) : null;
    }

    private static async Task<string> Run(string args, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(new ProcessStartInfo(Tool, "-accepteula " + args)
        {
            RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
        });
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("Handle timed out.");
        }
        return await stdout + "\n" + await stderr;
    }

    internal async Task<int> Unlock(string action, CancellationToken token)
    {
        await gate.WaitAsync(token);
        int closed = 0;
        var found = new List<string>();
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1)
                {
                    if (closed == 0) break;
                    await Task.Delay(400, token);
                }
                var pairs = new HashSet<(int Pid, string Hex)>();
                foreach (string query in Queries)
                {
                    string result = await Run("-a -p RobloxPlayerBeta " + query, token);
                    foreach (string line in result.Split('\n'))
                        if (Parse(line) is { } pair) pairs.Add(pair);
                }
                foreach (var pair in pairs)
                {
                    found.Add($"{pair.Pid}:{pair.Hex}");
                    if (!MultiInstanceManager.IsPlayer(pair.Pid)) continue;
                    var result = await Run($"-c {pair.Hex} -p {pair.Pid} -y", token);
                    if (result.Contains("Handle closed", StringComparison.OrdinalIgnoreCase)) closed++;
                }
            }
            return closed;
        }
        finally
        {
            gate.Release();
            settings.Log($"Unlock action={action} closed={closed} found=[{string.Join(",", found)}]");
        }
    }
}
