using SmartExplorer.Core.Models;

namespace SmartExplorer.Core.Services;

public interface IDriveScanner
{
    IReadOnlyList<DriveSummary> GetReadyDrives();

    Task ScanAllDrivesAsync(
        Func<IReadOnlyList<IndexedFile>, CancellationToken, Task> onBatchReady,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
