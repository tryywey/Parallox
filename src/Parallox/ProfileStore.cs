using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Parallox;

// Profiles are opaque snapshots. No ticket or cookie is parsed or sent over the network.
internal sealed class ProfileStore(SettingsManager settings)
{
    internal const int MaxProfileNameLength = 100;
    private sealed record Snapshot(byte[] Session, byte[] Storage);
    private readonly string cookie = Path.Combine(SettingsManager.Roblox, "LocalStorage", "RobloxCookies.dat");
    private readonly string storage = Path.Combine(SettingsManager.Roblox, "LocalStorage", "appStorage.json");
    private string FileFor(AccountItem item) => Path.Combine(settings.Root, "Profiles", item.Id.ToString("N") + ".dat");

    private static byte[] Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
    private Snapshot Current() => new(Read(cookie), Read(storage));

    // Reads only the display name from local app storage. Never reads login cookies or uses the network.
    internal string TryGetActiveRobloxUsername() => TryGetUsername(storage);

    internal static string TryGetUsername(string storagePath)
    {
        try
        {
            if (!File.Exists(storagePath)) return null;
            using var stream = new FileStream(storagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!property.Name.Equals("Username", StringComparison.OrdinalIgnoreCase)) continue;
                return property.Value.ValueKind == JsonValueKind.String
                    ? SanitizeProfileName(property.Value.GetString())
                    : null;
            }
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or NotSupportedException or ArgumentException or System.Security.SecurityException)
        {
            return null;
        }
    }

    internal static string SanitizeProfileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var cleaned = new string(value.Trim().Where(c => !IsDisallowedProfileNameCharacter(c)).ToArray()).Trim();
        if (cleaned.Length == 0) return null;
        if (cleaned.Length > MaxProfileNameLength) cleaned = cleaned[..MaxProfileNameLength].TrimEnd();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static bool IsDisallowedProfileNameCharacter(char c) =>
        char.IsControl(c) || c is '\u2028' or '\u2029';

    internal static string SuggestProfileName(string username, IEnumerable<string> existingNames, int fallbackNumber)
    {
        username = SanitizeProfileName(username);
        return username == null ? $"Account_{fallbackNumber}" : UniqueProfileName(username, existingNames);
    }

    internal static string UniqueProfileName(string preferred, IEnumerable<string> existingNames)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in existingNames ?? [])
            if (!string.IsNullOrWhiteSpace(name)) names.Add(name.Trim());
        if (!names.Contains(preferred)) return preferred;
        for (int number = 2; ; number++)
        {
            string suffix = $" ({number})";
            int maxBase = MaxProfileNameLength - suffix.Length;
            string baseName = preferred.Length <= maxBase ? preferred : preferred[..maxBase].TrimEnd();
            string candidate = baseName + suffix;
            if (!names.Contains(candidate)) return candidate;
        }
    }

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
