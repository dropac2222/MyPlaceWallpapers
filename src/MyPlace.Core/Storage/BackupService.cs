using System.IO.Compression;

namespace MyPlace.Core.Storage;

/// <summary>Резервная копия: один ZIP-файл с настройками и библиотекой.</summary>
public static class BackupService
{
    public static string CreateBackup(DataFolder folder)
    {
        folder.EnsureCreated();
        string zipPath = Path.Combine(folder.BackupsDir, "MyPlace-backup-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + ".zip");

        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var file in Directory.EnumerateFiles(folder.Root, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder.Root, file).Replace('\\', '/');
            if (!Restorable(relative)) continue;

            // Фото и видео уже сжаты — пакуем без сжатия (быстро).
            bool isMedia = LibraryService.DetectKind(relative) != null;
            zip.CreateEntryFromFile(file, relative, isMedia ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
        }
        return zipPath;
    }

    /// <summary>Только настройки, библиотека, фото, видео и .Text. Программы из копии не восстанавливаются.</summary>
    public static bool Restorable(string relative)
    {
        if (relative is "settings.json" or "library.json") return true;
        if (relative.Split('/').Any(part => part is "" or "." or "..") || relative.Contains(':') || relative.Contains('\\'))
            return false;
        bool media = LibraryService.DetectKind(relative) != null;
        if (relative.StartsWith("media/", StringComparison.Ordinal)) return media;
        if (relative.StartsWith("Packs/", StringComparison.Ordinal))
            return media || relative.EndsWith(".Text", StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public static int Restore(DataFolder folder, string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        if (zip.GetEntry("library.json") == null && zip.GetEntry("settings.json") == null)
            throw new InvalidDataException("Это не резервная копия MyPlace Wallpapers.");

        folder.EnsureCreated();
        int count = 0;
        string root = folder.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var entry in zip.Entries)
        {
            if (!Restorable(entry.FullName)) continue;
            var target = Path.GetFullPath(Path.Combine(folder.Root, entry.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
            count++;
        }
        return count;
    }
}
