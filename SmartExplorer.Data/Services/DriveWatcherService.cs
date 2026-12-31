using SmartExplorer.Core.Models;
using SmartExplorer.Core.Services;
using SmartExplorer.Data.Repositories;

namespace SmartExplorer.Data.Services;

public sealed class DriveWatcherService : IDisposable
{
    private readonly IFileIndexRepository _repository;
    private readonly List<FileSystemWatcher> _watchers = [];

    private static readonly string[] IgnoredFragments =
    [
        "\\$Recycle.Bin\\",
        "\\System Volume Information\\",
        "\\Recovery\\",
        "\\Windows\\",
        "\\ProgramData\\",
        "\\Program Files\\",
        "\\Program Files (x86)\\",
        "\\AppData\\",
        "\\node_modules\\",
        "\\.git\\",
        "\\Cache\\",
        "\\Code Cache\\",
        "\\GPUCache\\",
        "\\Service Worker\\",
        "\\Crashpad\\",
        "\\SmartExplorer\\index.db"
    ];

    public event EventHandler? IndexChanged;

    public DriveWatcherService(IFileIndexRepository repository)
    {
        _repository = repository;
    }

    public void StartWatching(IEnumerable<string> driveRoots)
    {
        StopWatching();

        foreach (var root in driveRoots)
        {
            try
            {
                var watcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                    InternalBufferSize = 64 * 1024,
                    EnableRaisingEvents = true
                };

                watcher.Created += OnCreatedOrChanged;
                watcher.Changed += OnCreatedOrChanged;
                watcher.Deleted += OnDeleted;
                watcher.Renamed += OnRenamed;
                watcher.Error += (_, _) => { /* Ignore transient overflow errors */ };

                _watchers.Add(watcher);
            }
            catch
            {
                // Skip drives that don't support watching (e.g., locked/disconnected)
            }
        }
    }

    public void StopWatching()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }
        _watchers.Clear();
    }

    private static bool ShouldIgnore(string path) =>
        IgnoredFragments.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase));

    private async void OnCreatedOrChanged(object sender, FileSystemEventArgs e)
    {
        if (ShouldIgnore(e.FullPath)) return;

        var record = TryBuildRecord(e.FullPath);
        if (record is null) return;

        try
        {
            await _repository.UpsertBatchAsync([record]).ConfigureAwait(false);
            IndexChanged?.Invoke(this, EventArgs.Empty);
        }
        catch { /* Ignore locked-file/transient SQLite errors */ }
    }

    private async void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (ShouldIgnore(e.FullPath)) return;

        try
        {
            await _repository.DeleteByPathAsync(e.FullPath).ConfigureAwait(false);
            IndexChanged?.Invoke(this, EventArgs.Empty);
        }
        catch { }
    }

    private async void OnRenamed(object sender, RenamedEventArgs e)
    {
        if (ShouldIgnore(e.FullPath) && ShouldIgnore(e.OldFullPath)) return;

        var record = TryBuildRecord(e.FullPath);
        if (record is null) return;

        try
        {
            await _repository.RenamePathAsync(e.OldFullPath, record).ConfigureAwait(false);
            IndexChanged?.Invoke(this, EventArgs.Empty);
        }
        catch { }
    }

    private static IndexedFile? TryBuildRecord(string fullPath)
    {
        try
        {
            var info = new FileInfo(fullPath);
            if (!info.Exists) return null;

            return new IndexedFile(
                FullPath: info.FullName,
                FileName: info.Name,
                Extension: info.Extension.ToLowerInvariant(),
                DirectoryPath: info.DirectoryName ?? string.Empty,
                DriveRoot: Path.GetPathRoot(info.FullName) ?? string.Empty,
                Category: CategoryClassifier.Classify(info.Extension),
                SizeBytes: info.Length,
                LastModifiedUtc: info.LastWriteTimeUtc
            );
        }
        catch
        {
            return null;
        }
    }

    public void Dispose() => StopWatching();
}