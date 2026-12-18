using MyPlace.Core.Models;

namespace MyPlace.Core.Storage;

/// <summary>Содержимое library.json: места и описание файлов (сами файлы лежат в папке media).</summary>
public sealed class LibraryData
{
    public int SchemaVersion { get; set; } = 1;
    public List<Place> Places { get; set; } = new();
    public List<MediaItem> Items { get; set; } = new();
}

/// <summary>
/// Папка данных пользователя. Всё, что нужно для переноса на другой компьютер, лежит внутри неё:
///   settings.json — настройки
///   library.json  — населённые пункты и параметры файлов
///   media\        — сами фотографии и видео
///   Addons\       — аддоны (папку с аддоном можно просто положить сюда)
///   addons-data\  — данные аддонов
///   backups\      — резервные копии
/// Перенос = копирование этой папки целиком.
/// </summary>
public sealed class DataFolder
{
    public string Root { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LibraryFile => Path.Combine(Root, "library.json");
    public string MediaDir => Path.Combine(Root, "media");
    public string AddonsDir => Path.Combine(Root, "Addons");
    public string AddonsDataDir => Path.Combine(Root, "addons-data");
    public string BackupsDir => Path.Combine(Root, "backups");

    public DataFolder(string root)
    {
        Root = Path.GetFullPath(root);
    }

    /// <summary>Папка по умолчанию: «Документы\MyPlaceWallpapers» — её легко найти и скопировать.</summary>
    public static string DefaultRoot() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MyPlaceWallpapers");

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(MediaDir);
        Directory.CreateDirectory(AddonsDir);
        Directory.CreateDirectory(AddonsDataDir);
        Directory.CreateDirectory(BackupsDir);
    }

    public AppSettings LoadSettings() => JsonStore.LoadOrCreate<AppSettings>(SettingsFile);
    public void SaveSettings(AppSettings settings) => JsonStore.SaveAtomic(SettingsFile, settings);

    public LibraryData LoadLibrary() => JsonStore.LoadOrCreate<LibraryData>(LibraryFile);
    public void SaveLibrary(LibraryData library) => JsonStore.SaveAtomic(LibraryFile, library);
}
