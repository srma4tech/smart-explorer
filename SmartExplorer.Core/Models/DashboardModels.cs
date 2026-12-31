namespace SmartExplorer.Core.Models;

public sealed record CategorySummary(
    FileCategory Category,
    long TotalBytes,
    long FileCount
);

public sealed record DriveSummary(
    string Name,
    string VolumeLabel,
    long TotalBytes,
    long FreeBytes,
    long UsedBytes
)
{
    public double UsedPercentage => TotalBytes > 0
        ? Math.Round((double)UsedBytes / TotalBytes * 100, 1)
        : 0;
}

public sealed record ScanProgress(
    string CurrentDrive,
    long FilesScanned,
    long BytesScanned,
    bool IsCompleted = false
);
