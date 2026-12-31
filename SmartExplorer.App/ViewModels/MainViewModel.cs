using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartExplorer.Core.Models;
using SmartExplorer.Core.Services;
using SmartExplorer.Data.Repositories;
using SmartExplorer.Data.Services;
using SmartExplorer.Shell.Services;

namespace SmartExplorer.App.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IShellService _shellService;
    private readonly IDriveScanner _scanner;
    private readonly IFileIndexRepository _repository;
    private readonly DriveWatcherService _watcher;
    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _searchCts;
    private bool _isRefreshing;
    private bool _disposed;

    public ObservableCollection<CategoryCardItem> CategoryCards { get; } = [];
    public ObservableCollection<RecentFileItem> DisplayedFiles { get; } = [];
    public ObservableCollection<StorageLegendItem> StorageSegments { get; } = [];
    public ObservableCollection<DriveNavItem> Drives { get; } = [];

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _scanStatusTitle = "Ready to Scan";
    [ObservableProperty] private string _lastScanSubtitle = "Last Scan: Never";
    [ObservableProperty] private string _filesSectionTitle = "Recent Files";
    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private double _usedPercentage;
    [ObservableProperty] private string _usedPercentText = "0%";
    [ObservableProperty] private string _totalStorageText = "Total: 0 B";
    [ObservableProperty] private string _freeStorageText = "Free: 0 B";
    [ObservableProperty] private string _activeView = "Home";

    public MainViewModel(
        IDriveScanner scanner,
        IFileIndexRepository repository,
        DriveWatcherService watcher,
        IShellService shellService)
    {
        _scanner = scanner;
        _repository = repository;
        _watcher = watcher;
        _shellService = shellService;

        SeedCategoryCards();
        _watcher.IndexChanged += OnWatcherIndexChanged;
    }

    public async Task InitializeAsync()
    {
        await Task.Run(() => _repository.InitializeAsync());

        await LoadDrivesAsync();
        await RefreshDashboardAsync();

        var lastScan = await Task.Run(() => _repository.GetLastScanTimeUtcAsync());
        if (lastScan.HasValue)
        {
            UpdateLastScanText(lastScan.Value);
        }
        else
        {
            // Run first scan purely in the background after the window is rendered
            _ = StartScanAsync();
        }

        var driveRoots = Drives.Select(d => d.DriveRoot).ToList();
        _ = Task.Run(() => _watcher.StartWatching(driveRoots));
    }

private void SeedCategoryCards()
{
    CategoryCards.Clear();
    CategoryCards.Add(new CategoryCardItem
    {
        Category = FileCategory.Documents,
        Title = "Documents",
        IconData = "M14,2H6C4.9,2 4,2.9 4,4V20C4,21.1 4.9,22 6,22H18C19.1,22 20,21.1 20,20V8L14,2M18,20H6V4H13V9H18V20M16,11H8V13H16V11M16,15H8V17H16V15Z",
        StartColor = "#1D63D8",
        EndColor = "#0C2D6E",
        AccentColor = "#3B82F6"
    });
    CategoryCards.Add(new CategoryCardItem
    {
        Category = FileCategory.Archives,
        Title = "Archives",
        IconData = "M20,6H12L10,4H4C2.9,4 2,4.9 2,6V18C2,19.1 2.9,20 4,20H20C21.1,20 22,19.1 22,18V8C22,6.9 21.1,6 20,6M14,10H12V12H14V14H12V16H14V18H12V16H10V14H12V12H10V10H12V8H14V10Z",
        StartColor = "#7C3AED",
        EndColor = "#2E1065",
        AccentColor = "#8B5CF6"
    });
    CategoryCards.Add(new CategoryCardItem
    {
        Category = FileCategory.Videos,
        Title = "Videos",
        IconData = "M8,5.14V19.14L19,12.14L8,5.14Z",
        StartColor = "#059669",
        EndColor = "#064E3B",
        AccentColor = "#10B981"
    });
    CategoryCards.Add(new CategoryCardItem
    {
        Category = FileCategory.Audios,
        Title = "Audios",
        IconData = "M12,3V13.55C11.41,13.21 10.73,13 10,13C7.79,13 6,14.79 6,17C6,19.21 7.79,21 10,21C12.21,21 14,19.21 14,17V7H18V3H12Z",
        StartColor = "#D97706",
        EndColor = "#5C2A05",
        AccentColor = "#F59E0B"
    });
    CategoryCards.Add(new CategoryCardItem
    {
        Category = FileCategory.Photos,
        Title = "Photos",
        IconData = "M21,19V5C21,3.9 20.1,3 19,3H5C3.9,3 3,3.9 3,5V19C3,20.1 3.9,21 5,21H19C20.1,21 21,20.1 21,19M8.5,13.5L11,16.51L14.5,12L19,18H5L8.5,13.5Z",
        StartColor = "#BE185D",
        EndColor = "#500724",
        AccentColor = "#EC4899"
    });
}

    private async Task LoadDrivesAsync()
    {
        var readyDrives = await Task.Run(() => _scanner.GetReadyDrives());
        Drives.Clear();

        long totalBytes = 0;
        long freeBytes = 0;

        foreach (var drive in readyDrives)
        {
            totalBytes += drive.TotalBytes;
            freeBytes += drive.FreeBytes;

            Drives.Add(new DriveNavItem
            {
                DisplayName = $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})",
                DriveRoot = drive.Name,
                UsageText = $"{drive.UsedPercentage}% used"
            });
        }

        var usedBytes = Math.Max(0, totalBytes - freeBytes);
        UsedPercentage = totalBytes > 0 ? Math.Round((double)usedBytes / totalBytes * 100, 0) : 0;
        UsedPercentText = $"{UsedPercentage:0}%";
        TotalStorageText = $"Total: {ByteSizeFormatter.Format(totalBytes)}";
        FreeStorageText = $"Free: {ByteSizeFormatter.Format(freeBytes)}";
    }

    [RelayCommand]
    public async Task StartScanAsync()
    {
        if (IsScanning)
        {
            _scanCts?.Cancel();
            return;
        }

        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;
        IsScanning = true;
        ScanStatusTitle = "Scanning Drives...";

        var lastRefresh = DateTime.UtcNow;
        var progress = new Progress<ScanProgress>(p =>
        {
            if (p.IsCompleted) return;
            LastScanSubtitle = $"Scanning {p.CurrentDrive} • {p.FilesScanned:N0} files";

            if ((DateTime.UtcNow - lastRefresh).TotalSeconds >= 3)
            {
                lastRefresh = DateTime.UtcNow;
                _ = RefreshDashboardAsync();
            }
        });

        try
        {
            // Force the entire scan loop onto a background thread pool thread
            await Task.Run(async () =>
            {
                await _scanner.ScanAllDrivesAsync(
                    onBatchReady: (batch, ct) => _repository.UpsertBatchAsync(batch, ct),
                    progress: progress,
                    cancellationToken: token).ConfigureAwait(false);
            }, token);

            var now = DateTime.UtcNow;
            await Task.Run(() => _repository.SetLastScanTimeUtcAsync(now));
            ScanStatusTitle = "Auto Scan Complete";
            UpdateLastScanText(now);
        }
        catch (OperationCanceledException)
        {
            ScanStatusTitle = "Scan Paused";
        }
        catch (Exception ex)
        {
            ScanStatusTitle = "Scan Error";
            LastScanSubtitle = ex.Message;
        }
        finally
        {
            IsScanning = false;
            await LoadDrivesAsync();
            await RefreshDashboardAsync();
        }
    }

    [RelayCommand]
    public async Task RefreshDashboardAsync()
    {
        if (_isRefreshing) return;
        _isRefreshing = true;

        try
        {
            var summaries = await Task.Run(() => _repository.GetCategorySummariesAsync());
            var summaryMap = summaries.ToDictionary(s => s.Category);

            StorageSegments.Clear();

            foreach (var card in CategoryCards)
            {
                if (summaryMap.TryGetValue(card.Category, out var summary))
                {
                    card.TotalBytes = summary.TotalBytes;
                    card.SizeText = ByteSizeFormatter.Format(summary.TotalBytes);
                    card.CountText = $"~ {summary.FileCount:N0} files";
                }

                StorageSegments.Add(new StorageLegendItem
                {
                    Label = card.Title,
                    ColorHex = card.AccentColor,
                    SizeText = card.SizeText,
                    Value = Math.Max(0, card.TotalBytes)
                });
            }

            if (string.IsNullOrWhiteSpace(SearchQuery) && ActiveView == "Home")
            {
                FilesSectionTitle = "Recent Files";
                var recent = await Task.Run(() => _repository.GetRecentFilesAsync(12));
                ReplaceDisplayedFiles(recent);
            }
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    [RelayCommand]
    public async Task ShowHomeAsync()
    {
        ActiveView = "Home";
        SearchQuery = string.Empty;
        FilesSectionTitle = "Recent Files";
        var recent = await Task.Run(() => _repository.GetRecentFilesAsync(12));
        ReplaceDisplayedFiles(recent);
    }

    [RelayCommand]
    public async Task FilterByCategoryAsync(FileCategory category)
    {
        ActiveView = category.ToString();
        FilesSectionTitle = $"{category} Files";
        var files = await Task.Run(() => _repository.GetFilesByCategoryAsync(category, 150));
        ReplaceDisplayedFiles(files);
    }

    [RelayCommand]
    public void OpenFile(RecentFileItem? item)
    {
        if (item is null || !File.Exists(item.FullPath)) return;

        try
        {
            _shellService.OpenFile(item.FullPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open file:\n{ex.Message}", "Smart Explorer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    public void RevealInExplorer(RecentFileItem? item)
    {
        if (item is null) return;

        try
        {
            _shellService.RevealInExplorer(item.FullPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open File Explorer:\n{ex.Message}", "Smart Explorer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    public void CopyPath(RecentFileItem? item)
    {
        if (item is null) return;
        Clipboard.SetText(item.FullPath);
    }

    [RelayCommand]
    public async Task MoveToRecycleBinAsync(RecentFileItem? item)
    {
        if (item is null || !File.Exists(item.FullPath)) return;

        var confirm = MessageBox.Show(
            $"Move \"{item.FileName}\" to the Recycle Bin?",
            "Smart Explorer",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        bool deleted = await Task.Run(() => _shellService.MoveToRecycleBin(item.FullPath));
        if (!deleted)
        {
            MessageBox.Show($"Could not move \"{item.FileName}\" to the Recycle Bin.", "Smart Explorer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await Task.Run(() => _repository.DeleteByPathAsync(item.FullPath));
        DisplayedFiles.Remove(item);
        await RefreshDashboardAsync();
    }

    [RelayCommand]
    public void OpenSpecialFolder(string folderName)
    {
        var path = folderName switch
        {
            "Desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Downloads" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            "Pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "Music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "Videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            "ThisPC" => "explorer.exe",
            _ => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", path == "explorer.exe" ? "" : $"\"{path}\"")
            {
                UseShellExecute = true
            });
        }
        catch { }
    }

    [RelayCommand]
    public void OpenDrive(DriveNavItem? drive)
    {
        if (drive is null) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{drive.DriveRoot}\"")
            {
                UseShellExecute = true
            });
        }
        catch { }
    }

    partial void OnSearchQueryChanged(string value)
    {
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(180, token);
                if (string.IsNullOrWhiteSpace(value))
                {
                    var recent = await _repository.GetRecentFilesAsync(12, token);
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        FilesSectionTitle = "Recent Files";
                        ReplaceDisplayedFiles(recent);
                    });
                    return;
                }

                var results = await _repository.SearchFilesAsync(value, 100, token);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    FilesSectionTitle = $"Search Results ({results.Count})";
                    ReplaceDisplayedFiles(results);
                });
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private void ReplaceDisplayedFiles(IReadOnlyList<IndexedFile> files)
    {
        DisplayedFiles.Clear();
        foreach (var file in files)
            DisplayedFiles.Add(RecentFileItem.FromIndexedFile(file));
    }

    private void UpdateLastScanText(DateTime utcTime)
    {
        var local = utcTime.ToLocalTime();
        var label = local.Date == DateTime.Today
            ? $"Today, {local:hh:mm tt}"
            : local.ToString("MMM dd, hh:mm tt");

        LastScanSubtitle = $"Last Scan: {label}";
    }

    private void OnWatcherIndexChanged(object? sender, EventArgs e)
    {
        if (IsScanning || _isRefreshing) return;
        Application.Current.Dispatcher.InvokeAsync(async () => await RefreshDashboardAsync());
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _scanCts?.Cancel();
        _searchCts?.Cancel();
        _watcher.IndexChanged -= OnWatcherIndexChanged;
        _watcher.Dispose();
    }
}