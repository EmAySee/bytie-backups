using PeytonVault.Core.Configuration;

namespace PeytonVault.Tests;

public sealed class VaultConfigServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "PeytonVaultTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void LoadOrCreate_CreatesDefaultsAndAutoCreatesMockFolders()
    {
        var service = new VaultConfigService(_tempRoot);

        var config = service.LoadOrCreate();

        Assert.True(File.Exists(service.ConfigFilePath));
        Assert.True(config.UseMockDrives);
        Assert.Equal(7, config.ReminderIntervalDays);
        Assert.Null(config.SourceVolumeSerial);
        Assert.Null(config.DestinationVolumeSerial);
        Assert.Null(config.LastBackupUtc);
        Assert.Null(config.SnoozedUntilUtc);
        Assert.Equal(0, config.TotalProtectedFiles);
        Assert.Equal(VaultThemeId.MidnightEmerald, config.ThemeId);
        Assert.True(Directory.Exists(config.MockSourcePath));
        Assert.True(Directory.Exists(config.MockDestinationPath));
    }

    [Fact]
    public void SaveAndReload_PreservesAllFields()
    {
        var service = new VaultConfigService(_tempRoot);
        var config = service.LoadOrCreate();

        var lastBackup = new DateTime(2026, 12, 12, 5, 0, 0, DateTimeKind.Utc);
        var snoozedUntil = lastBackup.AddHours(24);

        config.UseMockDrives = false;
        config.SourceVolumeSerial = "ABCD-1234";
        config.DestinationVolumeSerial = "EFGH-5678";
        config.ReminderIntervalDays = 14;
        config.LastBackupUtc = lastBackup;
        config.SnoozedUntilUtc = snoozedUntil;
        config.TotalProtectedFiles = 42;
        config.ThemeId = VaultThemeId.AuroraPride;
        service.Save(config);

        var reloaded = service.LoadOrCreate();

        Assert.False(reloaded.UseMockDrives);
        Assert.Equal("ABCD-1234", reloaded.SourceVolumeSerial);
        Assert.Equal("EFGH-5678", reloaded.DestinationVolumeSerial);
        Assert.Equal(14, reloaded.ReminderIntervalDays);
        Assert.Equal(lastBackup, reloaded.LastBackupUtc);
        Assert.Equal(snoozedUntil, reloaded.SnoozedUntilUtc);
        Assert.Equal(42, reloaded.TotalProtectedFiles);
        Assert.Equal(VaultThemeId.AuroraPride, reloaded.ThemeId);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
