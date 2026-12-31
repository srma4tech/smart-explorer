namespace SmartExplorer.Core.Models;

public sealed record IndexedFile(
    string FullPath,
    string FileName,
    string Extension,
    string DirectoryPath,
    string DriveRoot,
    FileCategory Category,
    long SizeBytes,
    DateTime LastModifiedUtc
);
