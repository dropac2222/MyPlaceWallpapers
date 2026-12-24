using MyPlace.Core.Models;

namespace MyPlace.Core.Storage;

/// <summary>
/// Папка данных пользователя. Всё, что нужно для переноса на другой компьютер, лежит внутри неё:
///   settings.json — настройки
///   library.json  — населённые пункты, коллекции и параметры файлов
///   media\        — сами фотографии и видео
///   Packs\        — MPW Packs (обычные папки с файлами и .Text)
///   Addons\       — дополнения
///   addons-data\  — настройки дополнений
///   backups\      — резервные копии
/// </summary>
public sealed class DataFolder
{
    public const string MarkerName = ".mpw-data";

    public string Root { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LibraryFile => Path.Combine(Root, "library.json");
    public string MediaDir => Path.Combine(Root, "media");
    public string PacksDir => Path.Combine(Root, "Packs");
    public string AddonsDir => Path.Combine(Root, "Addons");
    public string AddonsDataDir => Path.Combine(Root, "addons-data");
    public string BackupsDir => Path.Combine(Root, "backups");
    public string LogFile => Path.Combine(Root, "crash.log");
    public string NoteFile => Path.Combine(Root, "READ ME - MyPlace Wallpapers.txt");

    public DataFolder(string root)
    {
        Root = Path.GetFullPath(root);
    }

    public void EnsureCreated()
    {
        foreach (var dir in new[] { Root, MediaDir, PacksDir, AddonsDir, AddonsDataDir, BackupsDir })
            Directory.CreateDirectory(dir);

        var marker = Path.Combine(Root, MarkerName);
        if (!File.Exists(marker)) File.WriteAllText(marker, "MyPlace Wallpapers data folder\n");
        if (!File.Exists(NoteFile))
            File.WriteAllText(NoteFile,
                "Здесь хранится ваша коллекция MyPlace Wallpapers. Не удаляйте эту папку, если она вам нужна.\r\n" +
                "Тут зберігається ваша колекція MyPlace Wallpapers. Не видаляйте цю теку, якщо вона вам потрібна.\r\n" +
                "Your MyPlace Wallpapers collection lives here. Do not delete this folder if you need it.\r\n");
    }

    public AppSettings LoadSettings()
    {
        bool existed = File.Exists(SettingsFile);
        var settings = JsonStore.LoadOrCreate<AppSettings>(SettingsFile);
        if (existed && !SettingsHasSchema()) settings.SchemaVersion = 1;
        settings.Normalize();
        return settings;
    }

    private bool SettingsHasSchema()
    {
        try { return File.ReadAllText(SettingsFile).Contains("\"schemaVersion\""); }
        catch (IOException) { return true; }
    }

    public void SaveSettings(AppSettings settings) => JsonStore.SaveAtomic(SettingsFile, settings);
}
