using SmartExplorer.Core.Models;

namespace SmartExplorer.Core.Services;

public static class CategoryClassifier
{
    private static readonly Dictionary<string, FileCategory> ExtensionMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Documents
            [".pdf"] = FileCategory.Documents,
            [".doc"] = FileCategory.Documents,
            [".docx"] = FileCategory.Documents,
            [".xls"] = FileCategory.Documents,
            [".xlsx"] = FileCategory.Documents,
            [".ppt"] = FileCategory.Documents,
            [".pptx"] = FileCategory.Documents,
            [".txt"] = FileCategory.Documents,
            [".md"] = FileCategory.Documents,
            [".csv"] = FileCategory.Documents,
            [".rtf"] = FileCategory.Documents,
            [".odt"] = FileCategory.Documents,
            [".json"] = FileCategory.Documents,
            [".xml"] = FileCategory.Documents,

            // Archives
            [".zip"] = FileCategory.Archives,
            [".rar"] = FileCategory.Archives,
            [".7z"] = FileCategory.Archives,
            [".tar"] = FileCategory.Archives,
            [".gz"] = FileCategory.Archives,
            [".bz2"] = FileCategory.Archives,
            [".xz"] = FileCategory.Archives,
            [".iso"] = FileCategory.Archives,

            // Videos
            [".mp4"] = FileCategory.Videos,
            [".mkv"] = FileCategory.Videos,
            [".avi"] = FileCategory.Videos,
            [".mov"] = FileCategory.Videos,
            [".wmv"] = FileCategory.Videos,
            [".flv"] = FileCategory.Videos,
            [".webm"] = FileCategory.Videos,
            [".m4v"] = FileCategory.Videos,

            // Audios
            [".mp3"] = FileCategory.Audios,
            [".wav"] = FileCategory.Audios,
            [".flac"] = FileCategory.Audios,
            [".aac"] = FileCategory.Audios,
            [".ogg"] = FileCategory.Audios,
            [".m4a"] = FileCategory.Audios,
            [".wma"] = FileCategory.Audios,

            // Photos
            [".jpg"] = FileCategory.Photos,
            [".jpeg"] = FileCategory.Photos,
            [".png"] = FileCategory.Photos,
            [".gif"] = FileCategory.Photos,
            [".bmp"] = FileCategory.Photos,
            [".webp"] = FileCategory.Photos,
            [".heic"] = FileCategory.Photos,
            [".tiff"] = FileCategory.Photos,
            [".svg"] = FileCategory.Photos,
            [".raw"] = FileCategory.Photos,
            [".dng"] = FileCategory.Photos
        };

    public static FileCategory Classify(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return FileCategory.Other;

        return ExtensionMap.TryGetValue(extension, out var category)
            ? category
            : FileCategory.Other;
    }
}
