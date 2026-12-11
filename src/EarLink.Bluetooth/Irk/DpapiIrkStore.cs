using System.Security.Cryptography;
using System.Text.Json;
using EarLink.Core.Contracts;

namespace EarLink.Bluetooth.Irk;

/// <summary>
/// Защищённое локальное хранилище IRK-ключей поверх Windows DPAPI (CurrentUser).
/// Ключи привязаны к текущему пользователю Windows и не хранятся в открытом виде.
/// </summary>
public sealed class DpapiIrkStore : IIrkStore
{
    private static readonly byte[] Entropy = "EarLink.IrkStore.v1"u8.ToArray();
    private readonly string _storePath;

    public DpapiIrkStore(string? customDirectory = null)
    {
        var dir = customDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarLink");
        Directory.CreateDirectory(dir);
        _storePath = Path.Combine(dir, "irk.dpapi");
    }

    public byte[]? LoadIrk(string deviceKey)
    {
        var map = ReadAll();
        if (map.TryGetValue(NormalizeKey(deviceKey), out var base64))
        {
            var raw = Convert.FromBase64String(base64);
            return raw.Length == 16 ? raw : null;
        }

        return null;
    }

    public void SaveIrk(string deviceKey, byte[] irk16Bytes)
    {
        if (irk16Bytes.Length != 16)
            throw new ArgumentException("IRK must be exactly 16 bytes.", nameof(irk16Bytes));

        var map = ReadAll();
        map[NormalizeKey(deviceKey)] = Convert.ToBase64String(irk16Bytes);
        WriteAll(map);
    }

    public void DeleteIrk(string deviceKey)
    {
        var map = ReadAll();
        if (map.Remove(NormalizeKey(deviceKey)))
            WriteAll(map);
    }

    private Dictionary<string, string> ReadAll()
    {
        if (!File.Exists(_storePath))
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var encrypted = File.ReadAllBytes(_storePath);
            var decrypted = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(decrypted)
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void WriteAll(Dictionary<string, string> map)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(map);
        var encrypted = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_storePath, encrypted);
    }

    private static string NormalizeKey(string key) =>
        key.Replace(":", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
}
