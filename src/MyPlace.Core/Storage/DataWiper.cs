using System.Security.Cryptography;

namespace MyPlace.Core.Storage;

/// <summary>
/// «Удалить все данные MPW». Удаляются только папки и файлы самой программы внутри папки данных.
/// Фотографии и видео, лежащие в других местах, не трогаются.
/// </summary>
public static class DataWiper
{
    /// <summary>10 случайных цифр — новые при каждой попытке.</summary>
    public static string NewCode() =>
        string.Concat(Enumerable.Range(0, 10).Select(_ => RandomNumberGenerator.GetInt32(10).ToString()));

    public static List<string> Wipe(DataFolder folder)
    {
        var errors = new List<string>();
        // Без метки это не наша папка — ничего не удаляем.
        if (!File.Exists(Path.Combine(folder.Root, DataFolder.MarkerName)))
        {
            errors.Add(folder.Root);
            return errors;
        }

        foreach (var dir in new[] { folder.MediaDir, folder.PacksDir, folder.AddonsDir,
                     folder.AddonsDataDir, folder.BackupsDir })
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add(dir); }
        }

        var files = new List<string> { folder.LogFile, folder.NoteFile };
        foreach (var file in new[] { folder.SettingsFile, folder.LibraryFile })
            files.AddRange(new[] { file, file + ".bak", file + ".tmp", file + ".corrupt" });
        if (errors.Count == 0) files.Add(Path.Combine(folder.Root, DataFolder.MarkerName));

        foreach (var file in files)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add(file); }
        }

        try
        {
            if (Directory.Exists(folder.Root) && !Directory.EnumerateFileSystemEntries(folder.Root).Any())
                Directory.Delete(folder.Root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add(folder.Root); }
        return errors;
    }
}
