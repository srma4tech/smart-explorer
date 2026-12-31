using CommunityToolkit.Mvvm.ComponentModel;
using SmartExplorer.Core.Models;
using SmartExplorer.Core.Services;

namespace SmartExplorer.App.ViewModels;

public sealed partial class CategoryCardItem : ObservableObject
{
    public required FileCategory Category { get; init; }
    public required string Title { get; init; }
    public required string IconData { get; init; }
    public required string StartColor { get; init; }
    public required string EndColor { get; init; }
    public required string AccentColor { get; init; }

    [ObservableProperty] private string _sizeText = "0 B";
    [ObservableProperty] private string _countText = "0 files";
    public long TotalBytes { get; set; }
}
public sealed class RecentFileItem
{
    public required string FullPath { get; init; }
    public required string FileName { get; init; }
    public required string ExtensionBadge { get; init; }
    public required string BadgeColor { get; init; }
    public required string ModifiedText { get; init; }
    public required string SizeText { get; init; }
    public required string DirectoryPath { get; init; }

    public static RecentFileItem FromIndexedFile(IndexedFile file)
    {
        var ext = string.IsNullOrWhiteSpace(file.Extension)
            ? "FILE"
            : file.Extension.TrimStart('.').ToUpperInvariant();

        if (ext.Length > 5) ext = ext[..5];

        var localTime = file.LastModifiedUtc.ToLocalTime();
        var modifiedText = localTime.Date == DateTime.Today
            ? $"Today, {localTime:hh:mm tt}"
            : localTime.Date == DateTime.Today.AddDays(-1)
                ? $"Yesterday, {localTime:hh:mm tt}"
                : localTime.ToString("MMM dd, hh:mm tt");

        var badgeColor = file.Category switch
        {
            FileCategory.Documents => "#2E7CF6",
            FileCategory.Archives => "#8B5CF6",
            FileCategory.Videos => "#10B981",
            FileCategory.Audios => "#F59E0B",
            FileCategory.Photos => "#EC4899",
            _ => "#64748B"
        };

        return new RecentFileItem
        {
            FullPath = file.FullPath,
            FileName = file.FileName,
            ExtensionBadge = ext,
            BadgeColor = badgeColor,
            ModifiedText = modifiedText,
            SizeText = ByteSizeFormatter.Format(file.SizeBytes),
            DirectoryPath = file.DirectoryPath
        };
    }
}

public sealed class StorageLegendItem
{
    public required string Label { get; init; }
    public required string ColorHex { get; init; }
    public required string SizeText { get; init; }
    public required double Value { get; init; }
}

public sealed class DriveNavItem
{
    public required string DisplayName { get; init; }
    public required string DriveRoot { get; init; }
    public required string UsageText { get; init; }
}