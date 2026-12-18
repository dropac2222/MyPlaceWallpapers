using System;
using System.IO;
using System.Windows.Threading;
using MyPlace.Core.Engine;
using MyPlace.Core.Models;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;
using MyPlace.Win.Platform;
using WinForms = System.Windows.Forms;

namespace MyPlace.Win;

/// <summary>Собирает все части программы вместе и хранит их.</summary>
public sealed class AppHost
{
    public DataFolder Folder { get; }
    public AppSettings Settings { get; }
    public LibraryService Library { get; }
    public WindowsWallpaperSurface Surface { get; }
    public WallpaperEngine Engine { get; }

    private AppHost(DataFolder folder, AppSettings settings, LibraryService library,
        WindowsWallpaperSurface surface, WallpaperEngine engine)
    {
        Folder = folder;
        Settings = settings;
        Library = library;
        Surface = surface;
        Engine = engine;
    }

    public static AppHost Create(string? root = null, bool liveSurface = true, bool weather = true)
    {
        var folder = new DataFolder(root ?? DataFolder.DefaultRoot());
        folder.EnsureCreated();

        var settings = folder.LoadSettings();
        if (!weather) settings.WeatherEnabled = false;
        var library = new LibraryService(folder);
        var surface = new WindowsWallpaperSurface(liveSurface);
        var engine = new WallpaperEngine(folder, settings, library,
            new WindowsLocationProvider(), new OpenMeteoWeatherProvider(), surface);

        // Видео только от сети (настройка): на батарее показываем фотографии.
        engine.VideoAllowedNow = () =>
            !settings.VideoOnlyOnMains ||
            WinForms.SystemInformation.PowerStatus.PowerLineStatus != WinForms.PowerLineStatus.Offline;

        return new AppHost(folder, settings, library, surface, engine);
    }

    public void Shutdown()
    {
        try { Surface.Dispose(); } catch (Exception) { }
    }

    /// <summary>Записывает ошибку в crash.log в папке данных (чтобы её можно было прислать разработчику).</summary>
    public static void LogCrash(Exception ex)
    {
        try
        {
            string dir = DataFolder.DefaultRoot();
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex + Environment.NewLine + Environment.NewLine);
        }
        catch (Exception) { }
    }
}
