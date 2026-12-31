using Microsoft.Data.Sqlite;
using SmartExplorer.Core.Models;

namespace SmartExplorer.Data.Repositories;

public sealed class SqliteFileIndexRepository : IFileIndexRepository
{
    private readonly string _connectionString;

    public SqliteFileIndexRepository(string? databasePath = null)
    {
        var dbPath = databasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartExplorer",
            "index.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        const string sql = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = 5000;
            PRAGMA temp_store = MEMORY;

            CREATE TABLE IF NOT EXISTS files (
                full_path         TEXT PRIMARY KEY,
                file_name         TEXT NOT NULL,
                extension         TEXT NOT NULL,
                directory_path    TEXT NOT NULL,
                drive_root        TEXT NOT NULL,
                category          INTEGER NOT NULL,
                size_bytes        INTEGER NOT NULL,
                last_modified_utc TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_files_category ON files(category);
            CREATE INDEX IF NOT EXISTS idx_files_modified ON files(last_modified_utc DESC);
            CREATE INDEX IF NOT EXISTS idx_files_drive ON files(drive_root);

            CREATE VIRTUAL TABLE IF NOT EXISTS files_fts USING fts5(
                full_path UNINDEXED,
                file_name,
                extension,
                directory_path,
                content='files',
                content_rowid='rowid'
            );

            CREATE TRIGGER IF NOT EXISTS files_ai AFTER INSERT ON files BEGIN
                INSERT INTO files_fts(rowid, full_path, file_name, extension, directory_path)
                VALUES (new.rowid, new.full_path, new.file_name, new.extension, new.directory_path);
            END;

            CREATE TRIGGER IF NOT EXISTS files_ad AFTER DELETE ON files BEGIN
                INSERT INTO files_fts(files_fts, rowid, full_path, file_name, extension, directory_path)
                VALUES ('delete', old.rowid, old.full_path, old.file_name, old.extension, old.directory_path);
            END;

            CREATE TRIGGER IF NOT EXISTS files_au AFTER UPDATE ON files BEGIN
                INSERT INTO files_fts(files_fts, rowid, full_path, file_name, extension, directory_path)
                VALUES ('delete', old.rowid, old.full_path, old.file_name, old.extension, old.directory_path);
                INSERT INTO files_fts(rowid, full_path, file_name, extension, directory_path)
                VALUES (new.rowid, new.full_path, new.file_name, new.extension, new.directory_path);
            END;

            CREATE TABLE IF NOT EXISTS metadata (
                key   TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpsertBatchAsync(IReadOnlyList<IndexedFile> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0) return;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string sql = """
            INSERT INTO files (full_path, file_name, extension, directory_path, drive_root, category, size_bytes, last_modified_utc)
            VALUES ($fullPath, $fileName, $extension, $dirPath, $driveRoot, $category, $sizeBytes, $lastModified)
            ON CONFLICT(full_path) DO UPDATE SET
                file_name         = excluded.file_name,
                extension         = excluded.extension,
                directory_path    = excluded.directory_path,
                drive_root        = excluded.drive_root,
                category          = excluded.category,
                size_bytes        = excluded.size_bytes,
                last_modified_utc = excluded.last_modified_utc;
            """;

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;

        var pFullPath = cmd.Parameters.Add("$fullPath", SqliteType.Text);
        var pFileName = cmd.Parameters.Add("$fileName", SqliteType.Text);
        var pExt = cmd.Parameters.Add("$extension", SqliteType.Text);
        var pDir = cmd.Parameters.Add("$dirPath", SqliteType.Text);
        var pDrive = cmd.Parameters.Add("$driveRoot", SqliteType.Text);
        var pCat = cmd.Parameters.Add("$category", SqliteType.Integer);
        var pSize = cmd.Parameters.Add("$sizeBytes", SqliteType.Integer);
        var pMod = cmd.Parameters.Add("$lastModified", SqliteType.Text);

        foreach (var file in files)
        {
            pFullPath.Value = file.FullPath;
            pFileName.Value = file.FileName;
            pExt.Value = file.Extension;
            pDir.Value = file.DirectoryPath;
            pDrive.Value = file.DriveRoot;
            pCat.Value = (int)file.Category;
            pSize.Value = file.SizeBytes;
            pMod.Value = file.LastModifiedUtc.ToString("O");
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteByPathAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM files WHERE full_path = $fullPath;";
        cmd.Parameters.AddWithValue("$fullPath", fullPath);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RenamePathAsync(string oldPath, IndexedFile updatedFile, CancellationToken cancellationToken = default)
    {
        await DeleteByPathAsync(oldPath, cancellationToken).ConfigureAwait(false);
        await UpsertBatchAsync([updatedFile], cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CategorySummary>> GetCategorySummariesAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT category, COALESCE(SUM(size_bytes), 0), COUNT(*)
            FROM files
            GROUP BY category;
            """;

        var map = new Dictionary<FileCategory, CategorySummary>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var cat = (FileCategory)reader.GetInt32(0);
            map[cat] = new CategorySummary(cat, reader.GetInt64(1), reader.GetInt64(2));
        }

        return Enum.GetValues<FileCategory>()
            .Select(c => map.TryGetValue(c, out var s) ? s : new CategorySummary(c, 0, 0))
            .ToList();
    }

    public async Task<IReadOnlyList<IndexedFile>> GetRecentFilesAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT full_path, file_name, extension, directory_path, drive_root, category, size_bytes, last_modified_utc
        FROM files
        WHERE category != $otherCategory
          AND extension NOT IN ('', '.json', '.xml', '.ini', '.log', '.tmp', '.cfg', '.cache')
        ORDER BY last_modified_utc DESC
        LIMIT $limit;
        """;
        cmd.Parameters.AddWithValue("$otherCategory", (int)FileCategory.Other);
        cmd.Parameters.AddWithValue("$limit", limit);

        return await ReadFilesAsync(cmd, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IndexedFile>> GetFilesByCategoryAsync(
        FileCategory category,
        int limit = 200,
        CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT full_path, file_name, extension, directory_path, drive_root, category, size_bytes, last_modified_utc
            FROM files
            WHERE category = $category
            ORDER BY last_modified_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$category", (int)category);
        cmd.Parameters.AddWithValue("$limit", limit);

        return await ReadFilesAsync(cmd, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IndexedFile>> SearchFilesAsync(
        string query,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        // Escape FTS5 special characters and append prefix wildcard
        var sanitized = string.Join(' ',
            query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                 .Select(token => $"\"{token.Replace("\"", "\"\"")}\"*"));

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT f.full_path, f.file_name, f.extension, f.directory_path, f.drive_root, f.category, f.size_bytes, f.last_modified_utc
            FROM files_fts fts
            JOIN files f ON f.rowid = fts.rowid
            WHERE files_fts MATCH $match
            ORDER BY f.last_modified_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$match", sanitized);
        cmd.Parameters.AddWithValue("$limit", limit);

        return await ReadFilesAsync(cmd, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DateTime?> GetLastScanTimeUtcAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM metadata WHERE key = 'last_scan_utc';";
        var result = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;

        return DateTime.TryParse(result, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
            ? dt
            : null;
    }

    public async Task SetLastScanTimeUtcAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO metadata (key, value) VALUES ('last_scan_utc', $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        cmd.Parameters.AddWithValue("$value", utcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<IndexedFile>> ReadFilesAsync(
        SqliteCommand cmd,
        CancellationToken cancellationToken)
    {
        var results = new List<IndexedFile>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var dt = DateTime.TryParse(reader.GetString(7), null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsed)
                ? parsed
                : DateTime.UtcNow;

            results.Add(new IndexedFile(
                FullPath: reader.GetString(0),
                FileName: reader.GetString(1),
                Extension: reader.GetString(2),
                DirectoryPath: reader.GetString(3),
                DriveRoot: reader.GetString(4),
                Category: (FileCategory)reader.GetInt32(5),
                SizeBytes: reader.GetInt64(6),
                LastModifiedUtc: dt
            ));
        }

        return results;
    }
}