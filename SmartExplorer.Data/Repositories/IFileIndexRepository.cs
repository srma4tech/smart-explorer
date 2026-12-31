using SmartExplorer.Core.Models;

namespace SmartExplorer.Data.Repositories;

public interface IFileIndexRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task UpsertBatchAsync(IReadOnlyList<IndexedFile> files, CancellationToken cancellationToken = default);
    Task DeleteByPathAsync(string fullPath, CancellationToken cancellationToken = default);
    Task RenamePathAsync(string oldPath, IndexedFile updatedFile, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategorySummary>> GetCategorySummariesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IndexedFile>> GetRecentFilesAsync(int limit = 20, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IndexedFile>> GetFilesByCategoryAsync(FileCategory category, int limit = 200, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IndexedFile>> SearchFilesAsync(string query, int limit = 100, CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastScanTimeUtcAsync(CancellationToken cancellationToken = default);
    Task SetLastScanTimeUtcAsync(DateTime utcNow, CancellationToken cancellationToken = default);
}