using MyPlace.Core.Models;

namespace MyPlace.Core.Services;

public readonly record struct GeoPoint(double Latitude, double Longitude);

/// <summary>Как показать файл.</summary>
public readonly record struct DisplayOptions(FitMode Fit, double PosX, double PosY, int TransitionMs);

/// <summary>Источник координат (в Windows — службы геолокации). Возвращает null, если определить не удалось.</summary>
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
    /// <summary>Показывает файл. Возвращает false, если открыть его не удалось.</summary>
    Task<bool> ShowAsync(string fullPath, MediaKind kind, DisplayOptions display);

    /// <summary>Убирает свои обои: становятся видны обычные обои Windows.</summary>
    void Clear();

    /// <summary>Вызывается периодически: проверка, что окно обоев не «отвалилось».</summary>
    void Maintain();
}

/// <summary>События от дополнений (названия, которые можно использовать как «праздники»).</summary>
public interface IEventSource
{
    Task<IReadOnlyCollection<string>> GetEventsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
