namespace MyPlace.Core.Storage;

/// <summary>Где лежит папка данных. По умолчанию — «Документы\MyPlaceWallpapers»; можно перенести на другой диск.</summary>
public sealed class DataLocation
{
    private readonly string _pointerFile;
    public string DefaultRoot { get; }

    public DataLocation(string? configDir = null, string? defaultRoot = null)
    {
        configDir ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MyPlaceWallpapers");
        _pointerFile = Path.Combine(configDir, "location.txt");
        DefaultRoot = defaultRoot ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MyPlaceWallpapers");
    }

    public string Current
    {
        get
        {
            try
            {
                if (File.Exists(_pointerFile))
                {
                    var path = File.ReadAllText(_pointerFile).Trim();
                    if (path.Length > 0) return path;
                }
            }
            catch (IOException) { }
            return DefaultRoot;
        }
    }

    public bool IsCustom => File.Exists(_pointerFile);

    public void Set(string root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_pointerFile)!);
        File.WriteAllText(_pointerFile, Path.GetFullPath(root));
    }

    public void Reset()
    {
        if (File.Exists(_pointerFile)) File.Delete(_pointerFile);
        var dir = Path.GetDirectoryName(_pointerFile)!;
        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    /// <summary>
    /// Копирует библиотеку в новое место и переключает программу на него. Старая папка не удаляется.
    /// Новое место должно быть пустым (или не существовать) — чтобы не смешаться с чужими файлами.
    /// </summary>
    public DataFolder Move(DataFolder source, string targetRoot)
    {
        var target = Path.GetFullPath(targetRoot);
        var from = source.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var to = target.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (to.StartsWith(from, StringComparison.OrdinalIgnoreCase) || from.StartsWith(to, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Новая папка не должна находиться внутри старой и наоборот.");
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            throw new InvalidOperationException("Выберите пустую папку.");

        Directory.CreateDirectory(target);
        foreach (var dir in Directory.EnumerateDirectories(source.Root, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source.Root, dir)));
        foreach (var file in Directory.EnumerateFiles(source.Root, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source.Root, file)));

        var moved = new DataFolder(target);
        moved.EnsureCreated();
        Set(target);
        return moved;
    }
}
