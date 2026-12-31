using System.IO.Enumeration;
using SmartExplorer.Core.Models;

namespace SmartExplorer.Core.Services;

public sealed class DriveScanner : IDriveScanner
{
    private const int BatchSize = 2500;
    private const long MinDriveBytes = 1024L * 1024L * 1024L; // 1 GB

    private static readonly HashSet<string> ExcludedDirectories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "$Recycle.Bin",
            "System Volume Information",
            "Recovery",
            "PerfLogs",
            "Windows",
            "ProgramData",
            "Program Files",
            "Program Files (x86)",
            "AppData",
            "Config.Msi",
            "MSOCache",
            "Intel",
            "AMD",
            "NVIDIA",
            // Dev & browser caches
            "node_modules",
            ".git",
            ".vs",
            ".nuget",
            "Cache",
            "Code Cache",
            "GPUCache",
            "Service Worker",
            "Crashpad",
            "Temp",
            "tmp"
        };

    private static readonly EnumerationOptions EnumOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = true,
        ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden
    };

    public IReadOnlyList<DriveSummary> GetReadyDrives()
    {
        var drives = new List<DriveSummary>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable))
                continue;

            var label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Local Disk" : drive.VolumeLabel;

            // Hide boot/EFI/System Reserved partitions
            if (drive.TotalSize < MinDriveBytes ||
                label.Contains("System Reserved", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("Recovery", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var total = drive.TotalSize;
            var free = drive.AvailableFreeSpace;
            drives.Add(new DriveSummary(
                Name: drive.Name,
                VolumeLabel: label,
                TotalBytes: total,
                FreeBytes: free,
                UsedBytes: Math.Max(0, total - free)
            ));
        }

        return drives;
    }

    public async Task ScanAllDrivesAsync(
        Func<IReadOnlyList<IndexedFile>, CancellationToken, Task> onBatchReady,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var drives = GetReadyDrives();
        long totalFiles = 0;
        long totalBytes = 0;

        foreach (var drive in drives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ScanDriveAsync(drive.Name, onBatchReady, batchCount =>
            {
                totalFiles += batchCount.files;
                totalBytes += batchCount.bytes;
                progress?.Report(new ScanProgress(drive.Name, totalFiles, totalBytes));
            }, cancellationToken).ConfigureAwait(false);
        }

        progress?.Report(new ScanProgress(string.Empty, totalFiles, totalBytes, IsCompleted: true));
    }

    private static async Task ScanDriveAsync(
        string driveRoot,
        Func<IReadOnlyList<IndexedFile>, CancellationToken, Task> onBatchReady,
        Action<(long files, long bytes)> onBatchStats,
        CancellationToken cancellationToken)
    {
        var batch = new List<IndexedFile>(BatchSize);
        long batchBytes = 0;

        var enumerable = new FileSystemEnumerable<IndexedFile?>(
            directory: driveRoot,
            transform: (ref FileSystemEntry entry) =>
            {
                if (entry.IsDirectory) return null;

                string fileName = entry.FileName.ToString();
                string ext = Path.GetExtension(fileName);

                // Skip extensionless junk/cache files during indexing
                if (string.IsNullOrEmpty(ext)) return null;

                string fullPath = entry.ToFullPath();
                string dir = entry.Directory.ToString();

                return new IndexedFile(
                    FullPath: fullPath,
                    FileName: fileName,
                    Extension: ext.ToLowerInvariant(),
                    DirectoryPath: dir,
                    DriveRoot: driveRoot,
                    Category: CategoryClassifier.Classify(ext),
                    SizeBytes: entry.Length,
                    LastModifiedUtc: entry.LastWriteTimeUtc.UtcDateTime
                );
            },
            options: EnumOptions)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry) =>
            {
                string dirName = entry.FileName.ToString();
                return !dirName.StartsWith('.') && !ExcludedDirectories.Contains(dirName);
            }
        };

        foreach (var item in enumerable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item is null) continue;

            batch.Add(item);
            batchBytes += item.SizeBytes;

            if (batch.Count >= BatchSize)
            {
                await onBatchReady(batch, cancellationToken).ConfigureAwait(false);
                onBatchStats((batch.Count, batchBytes));
                batch = new List<IndexedFile>(BatchSize);
                batchBytes = 0;

                // Keep CPU/disk I/O responsive for other apps
                await Task.Delay(15, cancellationToken).ConfigureAwait(false);
            }
        }

        if (batch.Count > 0)
        {
            await onBatchReady(batch, cancellationToken).ConfigureAwait(false);
            onBatchStats((batch.Count, batchBytes));
        }
    }
}