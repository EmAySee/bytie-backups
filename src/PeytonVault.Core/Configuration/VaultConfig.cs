namespace PeytonVault.Core.Configuration;

/// <summary>
/// Persisted configuration and state for PeytonVault, stored in %AppData%\PeytonVault\vault_config.json.
/// </summary>
public sealed class VaultConfig
{
    public string MockSourcePath { get; set; } = string.Empty;

    public string MockDestinationPath { get; set; } = string.Empty;

    public bool UseMockDrives { get; set; } = true;

    public bool AutoOpenOnDrivePlugIn { get; set; } = true;

    public string? SourceVolumeSerial { get; set; }

    public string? DestinationVolumeSerial { get; set; }

    public string? MacSourcePath { get; set; }

    public int ReminderIntervalDays { get; set; } = 7;

    public DateTime? LastBackupUtc { get; set; }

    public DateTime? SnoozedUntilUtc { get; set; }

    public int TotalProtectedFiles { get; set; }

    public long TotalProtectedBytes { get; set; }

    public int LongestWeeklyStreak { get; set; }

    public int LongestRunStreak { get; set; }

    public int GraceShields { get; set; } = 1;

    public List<string> UnlockedBadges { get; set; } = [];

    public VaultThemeId ThemeId { get; set; } = VaultThemeId.MidnightEmerald;
}
