using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Xml.Linq;

namespace Parallox;

public sealed record SavedWindowRect(int X, int Y, int Width, int Height);

internal sealed class Preferences
{
    public int DefaultFps { get; set; } = 60;
    public int DefaultGraphics { get; set; }
    public int DelaySeconds { get; set; } = 4;
    public bool AlwaysOnTop { get; set; }
    public bool MinimizeToTray { get; set; }
    public bool LowerCpuExtra { get; set; }
    public bool AutoRelaunch { get; set; }
    public bool AutoRelaunchSkipMain { get; set; }
    public bool HideUsernames { get; set; }
    public bool TinySmallWindow { get; set; }
    public double WindowHeight { get; set; }
    public string[] LastSelected { get; set; } = [];
    public List<AccountItem> Accounts { get; set; } = [];
    public Dictionary<Guid, SavedWindowRect> SavedLayout { get; set; } = [];
}

internal sealed class SettingsManager
{
    internal static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string Roblox = Path.Combine(Local, "Roblox");
    internal static readonly string[] Bootstrappers = ["Fishstrap", "Bloxstrap", "Voidstrap"];
    internal readonly string Root;
    internal readonly Preferences Options;
    internal readonly Dictionary<string,string> Servers;
    private readonly string gameRoot;
    private readonly string localRoot;
    private readonly object logLock = new();
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IgnoreReadOnlyProperties = true };

    internal SettingsManager(string root = null, string game = null, string local = null)
    {
        Root = root ?? Path.Combine(Local, "Parallox");
        gameRoot = game ?? Roblox;
        localRoot = local ?? Local;
        Directory.CreateDirectory(Root);
        Options = Read<Preferences>("config.json");
        Servers = Read<Dictionary<string,string>>("servers.json");
        foreach (var a in Options.Accounts) a.IsRunning = false;
        SyncAccountMasks();
    }

    internal static string MaskUsername(string realName, int oneBasedIndex, bool hide) =>
        hide ? $"Account {Math.Max(1, oneBasedIndex)}" : (realName ?? "");

    internal string DisplayName(AccountItem account)
    {
        if (account == null) return "Instance";
        int idx = Options.Accounts.IndexOf(account);
        return MaskUsername(account.Name, idx >= 0 ? idx + 1 : 1, Options.HideUsernames);
    }

    internal void SyncAccountMasks()
    {
        for (int i = 0; i < Options.Accounts.Count; i++)
            Options.Accounts[i].SetMask(Options.HideUsernames, i + 1);
    }

    private T Read<T>(string name) where T : class, new()
    {
        string path = Path.Combine(Root, name);
        if (!File.Exists(path)) return new T();
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new T();
        }
        catch (JsonException)
        {
            try { File.Copy(path, path + ".corrupt", true); } catch { }
            Log($"Recovered corrupt {name}");
            return new T();
        }
    }

    internal void Save() => Write(Path.Combine(Root, "config.json"), JsonSerializer.Serialize(Options, Json));
    internal void SaveServers() => Write(Path.Combine(Root, "servers.json"), JsonSerializer.Serialize(Servers, Json));

    internal static void Retry(Action action)
    {
        for (int i = 0; ; i++)
        {
            try { action(); return; }
            catch (IOException) when (i < 5) { Thread.Sleep(150); }
        }
    }

    internal static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, text);
            Retry(() => File.Move(tmp, path, true));
        }
        finally { File.Delete(tmp); }
    }

    internal void Log(string message)
    {
        lock (logLock)
        {
            try
            {
                string path = Path.Combine(Root, "debug.log");
                File.AppendAllText(path, $"[{DateTime.Now:HH:mm:ss.fff}] {message}\r\n");
                var lines = File.ReadAllLines(path);
                if (lines.Length > 200) File.WriteAllLines(path, lines[^150..]);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.GetType().Name); }
        }
    }

    internal static string ActiveVersionExe(string localRoot, string bootstrapper)
    {
        string baseDir = Path.Combine(localRoot, bootstrapper);
        foreach (string stateName in new[] { "RobloxState.json", "PlayerState.json", "State.json" })
        {
            try
            {
                string statePath = Path.Combine(baseDir, stateName);
                if (!File.Exists(statePath)) continue;
                using var document = JsonDocument.Parse(File.ReadAllText(statePath));
                string guid = VersionGuid(document.RootElement);
                if (string.IsNullOrWhiteSpace(guid)) continue;
                string folder = guid.StartsWith("version-", StringComparison.OrdinalIgnoreCase) ? guid : "version-" + guid;
                string exe = Path.Combine(baseDir, "Versions", folder, "RobloxPlayerBeta.exe");
                if (File.Exists(exe)) return exe;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                or NotSupportedException or ArgumentException) { }
        }
        string staticExe = Path.Combine(baseDir, "Versions", "WindowsPlayer", "RobloxPlayerBeta.exe");
        return File.Exists(staticExe) ? staticExe : null;
    }

    private static string VersionGuid(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("Player", out var player) && player.ValueKind == JsonValueKind.Object &&
            player.TryGetProperty("VersionGuid", out var nested) && nested.ValueKind == JsonValueKind.String)
            return nested.GetString();
        return root.TryGetProperty("VersionGuid", out var direct) && direct.ValueKind == JsonValueKind.String
            ? direct.GetString() : null;
    }

    internal static void ClearReadOnly(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal void Apply(string player, AccountItem account = null)
    {
        int limit = account?.FpsLimit ?? 0;
        int fps = limit > 0 ? limit : Options.DefaultFps;
        int gfx = account?.GraphicsLevel is >= 0 and <= 10 ? account.GraphicsLevel : Options.DefaultGraphics;
        string path = Path.Combine(gameRoot, "GlobalBasicSettings_13.xml");
        var xml = File.Exists(path) ? XDocument.Load(path, LoadOptions.PreserveWhitespace) :
            XDocument.Parse("<roblox version=\"4\"><Item class=\"UserGameSettings\" referent=\"RBX0\"><Properties/></Item></roblox>");
        var props = xml.Descendants("Item").FirstOrDefault(x => (string)x.Attribute("class") == "UserGameSettings")
            ?.Element("Properties") ?? throw new InvalidDataException("Missing user settings");
        void Set(string name, string type, int value)
        {
            var entries = props.Elements().Where(x => (string)x.Attribute("name") == name).ToArray();
            var tag = new XElement(type, new XAttribute("name", name), value);
            if (entries.Length == 0) props.AddFirst(tag);
            else entries[0].ReplaceWith(tag);
            foreach (var extra in entries.Skip(1)) extra.Remove();
        }
        Set("FramerateCap", "int", fps);
        Set("SavedQualityLevel", "token", gfx);
        ClearReadOnly(path);
        Write(path, xml.ToString(SaveOptions.DisableFormatting));

        var roots = new List<string>();
        foreach (string bootstrapper in Bootstrappers)
        {
            string mods = Path.Combine(localRoot, bootstrapper, "Modifications");
            if (Directory.Exists(mods)) roots.Add(mods);
            string active = ActiveVersionExe(localRoot, bootstrapper);
            if (active != null) roots.Add(Path.GetDirectoryName(active));
        }
        if (player != null) roots.Add(Path.GetDirectoryName(player));
        foreach (var folder in roots.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string file = Path.Combine(folder, "ClientSettings", "ClientAppSettings.json");
            if (limit == 0 && !File.Exists(file)) continue;
            var docOpts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var flags = File.Exists(file)
                ? JsonNode.Parse(File.ReadAllText(file), documentOptions: docOpts)?.AsObject()
                    ?? throw new InvalidDataException("Invalid client settings")
                : new JsonObject();
            const string key = "DFIntTaskSchedulerTargetFps";
            if (limit > 0) flags[key] = limit;
            else if (!flags.Remove(key)) continue;
            ClearReadOnly(file);
            if (flags.Count == 0) Retry(() => File.Delete(file));
            else Write(file, flags.ToJsonString(Json));
        }
        Log($"Settings fps={fps} gfx={gfx} override={limit}");
    }
}
