using System.IO.Compression;

namespace MyPlace.Core.Storage;

/// <summary>Резервная копия: один ZIP-файл со всей папкой данных (кроме самих резервных копий).</summary>
public static class BackupService
{
    public static string CreateBackup(DataFolder folder)
    {
        folder.EnsureCreated();
        string zipPath = Path.Combine(folder.BackupsDir, "MyPlace-backup-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip");

        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var file in Directory.EnumerateFiles(folder.Root, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(folder.Root, file);
            if (relative.StartsWith("backups" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            if (relative.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;

            // Фото и видео уже сжаты — пакуем без сжатия (быстро); служебные файлы сжимаем.
            bool isMedia = relative.StartsWith("media" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            zip.CreateEntryFromFile(file, relative.Replace('\\', '/'),
                isMedia ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
        }
        return zipPath;
    }
}
