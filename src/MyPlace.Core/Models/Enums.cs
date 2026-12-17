namespace MyPlace.Core.Models;

/// <summary>Тип файла в библиотеке.</summary>
public enum MediaKind { Photo, Video }

/// <summary>Время года.</summary>
public enum Season { Winter, Spring, Summer, Autumn }

/// <summary>Период суток.</summary>
public enum TimeOfDay { Night, Morning, Day, Evening }

/// <summary>
/// Идентификаторы погодных условий. Это обычные строки, чтобы аддоны могли добавлять свои
/// (например "hail"). Встроенные перечислены здесь.
/// </summary>
public static class WeatherIds
{
    public const string Clear = "clear";
    public const string Cloudy = "cloudy";
    public const string Rain = "rain";
    public const string Snow = "snow";
    public const string Fog = "fog";
    public const string Wind = "wind";

    public static readonly IReadOnlyList<string> BuiltIn =
        new[] { Clear, Cloudy, Rain, Snow, Fog, Wind };
}
