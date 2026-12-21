namespace PeytonVault.Core.Backup;

public enum BackupRunStatus
{
    Completed,
    Cancelled,
    Failed
}

public sealed record BackupProgress
{
    public string Stage { get; init; } = "Preparing";

    public string CurrentFile { get; init; } = string.Empty;

    public int FilesCompleted { get; init; }

    public int TotalFiles { get; init; }

    public double BytesPerSecond { get; init; }

    public TimeSpan? EstimatedRemaining { get; init; }

    public int VerifiedCount { get; init; }

    public long BytesProcessed { get; init; }

    public long TotalBytes { get; init; }

    public double PercentComplete =>
        TotalBytes > 0
            ? Math.Clamp((double)BytesProcessed / TotalBytes * 100.0, 0.0, 100.0)
            : (TotalFiles > 0 ? Math.Clamp((double)FilesCompleted / TotalFiles * 100.0, 0.0, 100.0) : 100.0);
}

public sealed class BackupRunSummary
{
    public Guid RunId { get; set; } = Guid.NewGuid();

    public DateTime StartedUtc { get; set; }

    public DateTime CompletedUtc { get; set; }

    public BackupRunStatus Status { get; set; }

    public int FilesCopied { get; set; }

    public int FilesSkippedUnchanged { get; set; }

    public int FilesArchived { get; set; }

    public int VerifiedCount { get; set; }

    public int TotalProtectedFiles { get; set; }

    public long TotalProtectedBytes { get; set; }

    public long ProtectedBytesDelta { get; set; }

    public long BytesTransferred { get; set; }

    public double DurationSeconds { get; set; }

    public string? ArchiveSubfolder { get; set; }

    public string? MachineName { get; set; }

    public string? Platform { get; set; }

    public string? ErrorMessage { get; set; }
}
