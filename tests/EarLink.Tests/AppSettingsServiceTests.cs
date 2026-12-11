using EarLink.Core.Settings;

namespace EarLink.Tests;

public sealed class AppSettingsServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"EarLinkTests_{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoad_RoundTrip_PreservesAllFields()
    {
        var svc = new AppSettingsService(_tempDir);
        var original = new EarLinkSettings(
            IsDarkTheme: false,
            AutoPauseEnabled: false,
            CasePopupEnabled: true,
            SoftHfpGuardEnabled: true,
            PreferredCaptureEndpointId: "{0.0.1.00000000}.{test-mic}");

        svc.Save(original);
        var loaded = svc.Load();

        Assert.Equal(original, loaded);
    }

    [Fact]
    public void Load_CorruptedJson_ReturnsDefaultSettingsWithoutThrowing()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "settings.json"), "{ invalid json !!!");

        var svc = new AppSettingsService(_tempDir);
        var loaded = svc.Load();

        Assert.True(loaded.IsDarkTheme);
        Assert.False(loaded.AutoPauseEnabled);
        Assert.True(loaded.CasePopupEnabled);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
