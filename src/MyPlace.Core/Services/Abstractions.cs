using MyPlace.Core.Models;

namespace MyPlace.Core.Services;

public readonly record struct GeoPoint(double Latitude, double Longitude);

/// <summary>Источник координат (в Windows — службы геолокации системы). Возвращает null, если определить не удалось.</summary>
public interface ILocationProvider
{
    Task<GeoPoint?> GetLocationAsync(CancellationToken cancellationToken);
}

/// <summary>Источник погоды. Исключения при отсутствии связи допустимы — движок их перехватывает.</summary>
public interface IWeatherProvider
{
    Task<WeatherSnapshot?> GetWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken);
}

/// <summary>Куда выводятся обои (в Windows — окно за значками рабочего стола).</summary>
public interface IWallpaperSurface
{
    /// <summary>Человекочитаемое описание режима работы (показывается в интерфейсе).</summary>
    string ModeDescription { get; }

    /// <summary>Показывает файл. Возвращает false, если открыть его не удалось.</summary>
    Task<bool> ShowAsync(string fullPath, MediaKind kind);

    /// <summary>Вызывается периодически: поверхность может проверить, что она не «отвалилась» (например после перезапуска проводника).</summary>
    void Maintain();
}
