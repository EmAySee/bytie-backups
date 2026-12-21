using System.Text.Json;
using System.Text.Json.Serialization;

namespace PeytonVault.Core.Configuration;

/// <summary>
/// Manages loading, initializing, and persisting <see cref="VaultConfig"/> in %AppData%\PeytonVault\.
/// </summary>
public sealed class VaultConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lock _syncLock = new();

    public VaultConfigService(string? appDataDirectory = null)
    {
        AppDataDirectory = string.IsNullOrWhiteSpace(appDataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "PeytonVault")
            : appDataDirectory;

        ConfigFilePath = Path.Combine(AppDataDirectory, "vault_config.json");
        HistoryFilePath = Path.Combine(AppDataDirectory, "backup_history.json");
    }

    public string AppDataDirectory { get; }

    public string ConfigFilePath { get; }

    public string HistoryFilePath { get; }

    /// <summary>
    /// Loads vault_config.json or creates defaults, auto-creating mock folders when UseMockDrives is true.
    /// </summary>
    public VaultConfig LoadOrCreate()
    {
        lock (_syncLock)
        {
            Directory.CreateDirectory(AppDataDirectory);

            VaultConfig? config = null;
            var needsSave = false;

            if (File.Exists(ConfigFilePath))
            {
                try
                {
                    var json = File.ReadAllText(ConfigFilePath);
                    config = JsonSerializer.Deserialize<VaultConfig>(json, JsonOptions);
                }
                catch (JsonException)
                {
                    config = null;
                }
            }

            if (config is null)
            {
                config = new VaultConfig();
                needsSave = true;
            }

            if (string.IsNullOrWhiteSpace(config.MockSourcePath))
            {
                config.MockSourcePath = Path.Combine(AppDataDirectory, "MockSource");
                needsSave = true;
            }

            if (string.IsNullOrWhiteSpace(config.MockDestinationPath))
            {
                config.MockDestinationPath = Path.Combine(AppDataDirectory, "MockDestination");
                needsSave = true;
            }

            if (config.ReminderIntervalDays <= 0)
            {
                config.ReminderIntervalDays = 7;
                needsSave = true;
            }

            if (config.UseMockDrives)
            {
                Directory.CreateDirectory(config.MockSourcePath);
                Directory.CreateDirectory(config.MockDestinationPath);
            }

            if (needsSave)
            {
                SaveInternal(config);
            }

            return config;
        }
    }

    /// <summary>
    /// Atomically persists the configuration to vault_config.json.
    /// </summary>
    public void Save(VaultConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        lock (_syncLock)
        {
            Directory.CreateDirectory(AppDataDirectory);
            SaveInternal(config);
        }
    }

    private void SaveInternal(VaultConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        var tempPath = ConfigFilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, ConfigFilePath, overwrite: true);
    }
}
