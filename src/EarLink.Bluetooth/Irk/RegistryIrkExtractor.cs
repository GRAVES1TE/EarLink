using System.Security;
using Microsoft.Win32;

namespace EarLink.Bluetooth.Irk;

public sealed record IrkExtractionResult(
    bool Success,
    byte[]? IrkBytes,
    string? AdapterMac,
    string? DeviceMac,
    string Message,
    bool RequiresElevation);

/// <summary>
/// Чтение Bluetooth IRK из ветки реестра Windows BTHPORT\Parameters\Keys.
/// Требует повышенных прав (Admin / SYSTEM ACL на ветку BTHPORT).
/// </summary>
public static class RegistryIrkExtractor
{
    private const string BthPortKeysPath = @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Keys";

    public static IrkExtractionResult TryExtract(string? targetDeviceMac = null)
    {
        string? normalizedTarget = targetDeviceMac?
            .Replace(":", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal)
            .ToLowerInvariant();

        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(BthPortKeysPath, writable: false);
            if (root is null)
            {
                return new IrkExtractionResult(
                    false, null, null, null,
                    "Ветка реестра BTHPORT\\Parameters\\Keys не найдена.",
                    RequiresElevation: false);
            }

            foreach (var adapterSubKeyName in root.GetSubKeyNames())
            {
                using var adapterKey = root.OpenSubKey(adapterSubKeyName, writable: false);
                if (adapterKey is null)
                    continue;

                foreach (var deviceSubKeyName in adapterKey.GetSubKeyNames())
                {
                    if (normalizedTarget is not null &&
                        !string.Equals(deviceSubKeyName, normalizedTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using var devKey = adapterKey.OpenSubKey(deviceSubKeyName, writable: false);
                    if (devKey?.GetValue("IRK") is byte[] irk && irk.Length == 16)
                    {
                        return new IrkExtractionResult(
                            true,
                            irk,
                            adapterSubKeyName,
                            deviceSubKeyName,
                            $"IRK найден для устройства {deviceSubKeyName} (адаптер {adapterSubKeyName}).",
                            RequiresElevation: false);
                    }
                }
            }

            return new IrkExtractionResult(
                false, null, null, normalizedTarget,
                "IRK не найден в BTHPORT\\Parameters\\Keys. Возможно, наушники спарены только по Classic BT без BLE bonding (будет использован fallback-фильтр).",
                RequiresElevation: false);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException)
        {
            return new IrkExtractionResult(
                false, null, null, normalizedTarget,
                "Нет доступа к HKLM\\SYSTEM\\CurrentControlSet\\Services\\BTHPORT\\Parameters\\Keys — требуются права администратора/SYSTEM.",
                RequiresElevation: true);
        }
    }
}
