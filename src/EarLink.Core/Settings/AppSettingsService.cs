using System.Text.Json;

namespace EarLink.Core.Settings;

public sealed record EarLinkSettings(
    bool IsDarkTheme = true,
    bool AutoPauseEnabled = false,
    bool CasePopupEnabled = true,
    bool SoftHfpGuardEnabled = true,
    string? PreferredCaptureEndpointId = null);

/// <summary>
/// Сохранение и загрузка пользовательских настроек EarLink в JSON (%LocalAppData%\EarLink\settings.json).
/// </summary>
public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public AppSettingsService(string? customDirectory = null)
    {
        var dir = customDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarLink");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "settings.json");
    }

    public EarLinkSettings Load()
    {
        if (!File.Exists(_filePath))
            return new EarLinkSettings();

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<EarLinkSettings>(json) ?? new EarLinkSettings();
        }
        catch
        {
            return new EarLinkSettings();
        }
    }

    public void Save(EarLinkSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_filePath, json);
        }
        catch
        {
            // Не роняем UI при ошибке записи настроек.
        }
    }
}
