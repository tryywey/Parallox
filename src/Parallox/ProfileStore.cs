using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Parallox;

// Profiles are opaque snapshots. No ticket or cookie is parsed or sent over the network.
internal sealed class ProfileStore(SettingsManager settings)
{
    private sealed record Snapshot(byte[] Session, byte[] Storage);
    private readonly string cookie = Path.Combine(SettingsManager.Roblox, "LocalStorage", "RobloxCookies.dat");
    private readonly string storage = Path.Combine(SettingsManager.Roblox, "LocalStorage", "appStorage.json");
    private string FileFor(AccountItem item) => Path.Combine(settings.Root, "Profiles", item.Id.ToString("N") + ".dat");

    private static byte[] Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
    private Snapshot Current() => new(Read(cookie), Read(storage));

    internal void Save(AccountItem item)
    {
        var state = Current();
        if (state.Session is not { Length: > 0 }) throw new InvalidOperationException("Sign in to Roblox first.");
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(state);
        try
        {
            var encrypted = ProtectedData.Protect(data, item.Id.ToByteArray(), DataProtectionScope.CurrentUser);
            SettingsManager.Write(FileFor(item), Convert.ToBase64String(encrypted));
            item.SavedText = $"Saved {DateTime.Now:yyyy-MM-dd HH:mm}";
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    internal void Remove(AccountItem item) => File.Delete(FileFor(item));

    internal void Restore(AccountItem item)
    {
        byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(FileFor(item))),
            item.Id.ToByteArray(), DataProtectionScope.CurrentUser);
        try
        {
            var state = JsonSerializer.Deserialize<Snapshot>(data);
            if (state?.Session is not { Length: > 0 }) throw new InvalidDataException();
            Switch(state);
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    internal void NewLogin() => Switch(new Snapshot(null, null));

    private void Switch(Snapshot next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(cookie));
        var previous = Current();
        static void Put(string path, byte[] value) => SettingsManager.Retry(() =>
        {
            if (value == null) File.Delete(path);
            else File.WriteAllBytes(path, value);
        });
        try { Put(storage, next.Storage); Put(cookie, next.Session); }
        catch
        {
            Put(storage, previous.Storage);
            Put(cookie, previous.Session);
            throw;
        }
    }
}
