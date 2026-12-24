namespace MyPlace.Core.Models;

/// <summary>Тип файла в библиотеке.</summary>
public enum MediaKind { Photo, Video }

/// <summary>Время года.</summary>
public enum Season { Winter, Spring, Summer, Autumn }

/// <summary>Период суток.</summary>
public enum TimeOfDay { Night, Morning, Day, Evening }

/// <summary>Категории условий. Внутри категории значения объединяются по «ИЛИ», между категориями — по «И».</summary>
public enum Category { Season, Location, Weather, Time, Holiday }

/// <summary>Как вписывать картинку в экран.</summary>
public enum FitMode { Fill, Fit, Stretch }

/// <summary>Что делать, когда под текущие условия ничего не подходит и резервных обоев нет.</summary>
public enum NoMatchBehavior { ShowWindowsWallpaper, KeepPrevious }

/// <summary>По какому календарю считать Пасху.</summary>
public enum EasterKind { Orthodox, Western }

/// <summary>Идентификаторы погодных условий.</summary>
public static class WeatherIds
{
    public const string Clear = "clear";
    public const string Cloudy = "cloudy";
    public const string Rain = "rain";
    public const string Snow = "snow";
    public const string Fog = "fog";
    public const string Wind = "wind";
    public const string Storm = "storm";

    public static readonly IReadOnlyList<string> BuiltIn =
        new[] { Clear, Cloudy, Rain, Snow, Fog, Wind, Storm };
}
