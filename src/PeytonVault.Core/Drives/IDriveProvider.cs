namespace PeytonVault.Core.Drives;

/// <summary>
/// Abstraction over physical or mock source and destination storage locations.
/// Designed so hardware volume-serial binding can replace mock folders without changing BackupEngine.
/// </summary>
public interface IDriveProvider
{
    string ProviderName { get; }

    string? SourceRootPath { get; }

    string? DestinationRootPath { get; }

    bool IsSourceConnected { get; }

    bool IsDestinationConnected { get; }

    long DestinationFreeBytes { get; }

    event EventHandler? StateChanged;

    bool EjectDestination();

    void Refresh() { }
}
