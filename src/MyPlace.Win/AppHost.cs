using System;
using System.IO;
using System.Text.Json;
using MyPlace.Core;
using MyPlace.Core.Addons;
using MyPlace.Core.Engine;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;
using MyPlace.Win.Platform;
using WinForms = System.Windows.Forms;

namespace MyPlace.Win;

/// <summary>Собирает все части программы вместе и хранит их.</summary>
public sealed class AppHost
{
    public DataLocation Location { get; }
    public DataFolder Folder { get; }
    public AppSettings Settings { get; }
    public LibraryService Library { get; }
    public WindowsWallpaperSurface Surface { get; }
    public WallpaperEngine Engine { get; }
    public AddonManager Addons { get; }

    private AppHost(DataLocation location, DataFolder folder, AppSettings settings, LibraryService library,
        WindowsWallpaperSurface surface, WallpaperEngine engine, AddonManager addons)
    {
        Location = location;
        Folder = folder;
        Settings = settings;
        Library = library;
        Surface = surface;
        Engine = engine;
        Addons = addons;
    }

    /// <summary>Папка, выбранная установщиком или пользователем.</summary>
    private static string? _logDirectory;

    public static AppHost Create(string? root = null, bool online = true)
    {
        var location = new DataLocation();
        var folder = new DataFolder(root ?? location.Current);
        folder.EnsureCreated();
        _logDirectory = folder.Root;

        var settings = folder.LoadSettings();
        if (root == null) ApplyInstallDefaults(settings);
        if (!online)
        {
            settings.WeatherEnabled = false;
            settings.LocationEnabled = false;
        }
        L.Language = settings.Language;

        var library = new LibraryService(folder);
        var surface = new WindowsWallpaperSurface(settings);
        var engine = new WallpaperEngine(folder, settings, library,
            new WindowsLocationProvider(), new OpenMeteoWeatherProvider(), surface);
        var addons = new AddonManager(folder);
        engine.Events = addons;
        addons.Failed += (name, reason) => engine.ReportAddonFailure(L.F("Дополнение «{0}» отключено: {1}", name, reason));

        // Видео только от сети (настройка): на батарее показываем фотографии.
        engine.VideoAllowedNow = () =>
            !settings.VideoOnlyOnMains ||
            WinForms.SystemInformation.PowerStatus.PowerLineStatus != WinForms.PowerLineStatus.Offline;

        return new AppHost(location, folder, settings, library, surface, engine, addons);
    }

    private sealed class InstallDefaults
    {
        public string? Stamp { get; set; }
        public string? Language { get; set; }
        public string? Theme { get; set; }
        public string? Color { get; set; }
    }

    /// <summary>Язык и цвет, выбранные в установщике (применяются один раз после установки).</summary>
    private static void ApplyInstallDefaults(AppSettings settings)
    {
        try
        {
            var file = Path.Combine(AppContext.BaseDirectory, "install-defaults.json");
            if (!File.Exists(file)) return;
            var defaults = JsonSerializer.Deserialize<InstallDefaults>(File.ReadAllText(file), JsonStore.Options);
            if (defaults?.Stamp == null || defaults.Stamp == settings.InstallStamp) return;
            settings.InstallStamp = defaults.Stamp;
            settings.Language = defaults.Language ?? settings.Language;
            settings.Theme = defaults.Theme ?? settings.Theme;
            if (Theme.TryParseColor(defaults.Color, out _)) settings.CustomColor = defaults.Color!;
            settings.Normalize();
        }
        catch (Exception ex) { LogCrash(ex); }
    }

    public void Save()
    {
        try { Folder.SaveSettings(Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { LogCrash(ex); }
    }

    public void Shutdown()
    {
        try
        {
            Engine.Flush();
            Surface.RestoreSystemWallpaper();
            Surface.Dispose();
        }
        catch (Exception) { }
    }

    /// <summary>Записывает ошибку в crash.log в папке данных. Никуда не отправляется.</summary>
    public static void LogCrash(Exception ex)
    {
        try
        {
            if (_logDirectory == null || !Directory.Exists(_logDirectory)) return;
            var file = Path.Combine(_logDirectory, "crash.log");
            if (File.Exists(file) && new FileInfo(file).Length > 1_000_000) File.Delete(file);
            File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " v" + AppInfo.Version +
                                     Environment.NewLine + ex + Environment.NewLine + Environment.NewLine);
        }
        catch (Exception) { }
    }

    public static void StopLogging() => _logDirectory = null;
}
