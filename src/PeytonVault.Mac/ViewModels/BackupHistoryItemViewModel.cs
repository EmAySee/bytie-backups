using PeytonVault.Core.Backup;

namespace PeytonVault.Mac.ViewModels;

public sealed class BackupHistoryItemViewModel
{
    public BackupHistoryItemViewModel(BackupRunSummary summary)
    {
        Status = summary.Status;
        TimestampText = summary.CompletedUtc.ToLocalTime().ToString("MMM d, yyyy h:mm tt");

        StatusText = summary.Status switch
        {
            BackupRunStatus.Completed => "Verified",
            BackupRunStatus.Cancelled => "Cancelled",
            BackupRunStatus.Failed => "Failed",
            _ => summary.Status.ToString()
        };

        SummaryText = summary.Status switch
        {
            BackupRunStatus.Completed => BuildCompletedSummary(summary),
            BackupRunStatus.Cancelled => $"Cancelled after {summary.VerifiedCount} verified file(s)",
            BackupRunStatus.Failed => string.IsNullOrWhiteSpace(summary.ErrorMessage) ? "Backup failed" : summary.ErrorMessage,
            _ => string.Empty
        };

        DurationText = summary.DurationSeconds < 1.0
            ? $"{summary.DurationSeconds * 1000:0} ms"
            : $"{summary.DurationSeconds:0.0} s";
    }

    public BackupRunStatus Status { get; }

    public bool IsCompleted => Status == BackupRunStatus.Completed;
    public bool IsCancelled => Status == BackupRunStatus.Cancelled;
    public bool IsFailed => Status == BackupRunStatus.Failed;

    public string StatusText { get; }

    public string TimestampText { get; }

    public string SummaryText { get; }

    public string DurationText { get; }

    private static string BuildCompletedSummary(BackupRunSummary summary)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(summary.Platform))
        {
            var host = string.IsNullOrWhiteSpace(summary.MachineName)
                ? summary.Platform
                : $"{summary.Platform}/{summary.MachineName}";
            parts.Add(host);
        }

        parts.Add($"{summary.TotalProtectedFiles} protected");

        if (summary.VerifiedCount > 0)
        {
            parts.Add($"{summary.VerifiedCount} copied & verified");
        }
        else
        {
            parts.Add("all up to date");
        }

        if (summary.FilesArchived > 0)
        {
            parts.Add($"{summary.FilesArchived} archived");
        }

        return string.Join(" • ", parts);
    }
}
