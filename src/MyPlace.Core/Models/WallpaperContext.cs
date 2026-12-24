namespace MyPlace.Core.Models;

/// <summary>«Что происходит прямо сейчас». По этим данным выбираются обои.</summary>
public sealed record WallpaperContext
{
    public DateTimeOffset Now { get; init; }
    public Place? CurrentPlace { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public IReadOnlyList<Place> UserPlaces { get; init; } = Array.Empty<Place>();
    public Season Season { get; init; }
    public TimeOfDay TimeOfDay { get; init; }
    public IReadOnlyCollection<string> Weather { get; init; } = Array.Empty<string>();
    /// <summary>Идентификаторы и названия активных сегодня праздников, а также события дополнений.</summary>
    public IReadOnlyCollection<string> Holidays { get; init; } = Array.Empty<string>();
}
