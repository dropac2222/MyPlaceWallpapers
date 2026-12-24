using System.Text.Json;
using MyPlace.Core.Models;

namespace MyPlace.Core.Storage;

/// <summary>Перенос настроек обычным файлом. Местоположение и погода в файл не попадают.</summary>
public static class SettingsTransfer
{
    public sealed class Bundle
    {
        public string App { get; set; } = "";
        public string Version { get; set; } = AppInfo.Version;
        public AppSettings? Settings { get; set; }
        public List<Place> Places { get; set; } = new();
    }

    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonStore.Options), JsonStore.Options)!;

    public static void Export(string path, AppSettings settings, IEnumerable<Place> places)
    {
        var copy = Copy(settings);
        copy.LastLocation = null;
        copy.LastWeather = null;
        copy.PinnedMediaId = null;
        copy.FallbackMediaIds = new();
        copy.ManualPlaceId = null;
        copy.InstallStamp = null;
        copy.OriginalWallpaper = null;
        File.WriteAllText(path, JsonSerializer.Serialize(
            new Bundle { App = AppInfo.Name, Settings = copy, Places = places.ToList() }, JsonStore.Options));
    }

    /// <summary>Переносит настройки из файла в <paramref name="target"/>; пункты добавляются по названию.</summary>
    public static void Import(string path, AppSettings target, LibraryService library)
    {
        Bundle? bundle;
        try { bundle = JsonSerializer.Deserialize<Bundle>(File.ReadAllText(path), JsonStore.Options); }
        catch (JsonException) { bundle = null; }
        if (bundle?.Settings == null || bundle.App != AppInfo.Name)
            throw new InvalidDataException("Это не файл настроек MyPlace Wallpapers.");

        var source = bundle.Settings;
        source.Normalize();
        // Всё, что относится к этому компьютеру, сохраняем.
        source.LastLocation = target.LastLocation;
        source.LastWeather = target.LastWeather;
        source.PinnedMediaId = target.PinnedMediaId;
        source.FallbackMediaIds = target.FallbackMediaIds;
        source.ManualPlaceId = target.ManualPlaceId;
        source.InstallStamp = target.InstallStamp;
        source.OriginalWallpaper = target.OriginalWallpaper;
        source.AutoStart = target.AutoStart;
        source.WelcomeDone = target.WelcomeDone;

        foreach (var property in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
            property.SetValue(target, property.GetValue(source));

        foreach (var place in bundle.Places)
        {
            if (library.Places.All(p => !string.Equals(p.Name, place.Name, StringComparison.OrdinalIgnoreCase)))
                library.AddPlace(place.Name, place.Latitude, place.Longitude, place.RadiusKm);
        }
    }
}
