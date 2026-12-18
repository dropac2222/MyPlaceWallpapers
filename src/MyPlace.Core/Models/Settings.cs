namespace MyPlace.Core.Models;

/// <summary>Последнее известное местоположение (используется, когда GPS недоступен).</summary>
public sealed class LastKnownLocation
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>Результат проверки погоды. Условий может быть несколько (например rain + wind).</summary>
public sealed class WeatherSnapshot
{
    public List<string> Conditions { get; set; } = new();
    public double? TemperatureC { get; set; }
    public DateTimeOffset ObtainedAt { get; set; }

    /// <summary>Для какой точки получена погода (нужно, чтобы понять, что человек уехал далеко).</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Source { get; set; } = "";
}

/// <summary>Начало времени года. Конец сезона = начало следующего по календарю.</summary>
public sealed class SeasonStart
{
    public Season Season { get; set; }
    public int Month { get; set; }
    public int Day { get; set; }

    public SeasonStart() { }
    public SeasonStart(Season season, int month, int day)
    {
        Season = season;
        Month = month;
        Day = day;
    }
}

/// <summary>Интервалы сезонов, которые задаёт пользователь. По умолчанию зима начинается 1 декабря.</summary>
public sealed class SeasonSettings
{
    public List<SeasonStart> Starts { get; set; } = CreateDefault();

    public static List<SeasonStart> CreateDefault() => new()
    {
        new SeasonStart(Season.Winter, 12, 1),
        new SeasonStart(Season.Spring, 3, 1),
        new SeasonStart(Season.Summer, 6, 1),
        new SeasonStart(Season.Autumn, 9, 1),
    };

    /// <summary>Возвращает текст ошибки на русском или null, если настройки корректны.</summary>
    public string? Validate()
    {
        if (Starts.Count != 4)
            return "Нужно задать начало для всех четырёх времён года.";

        foreach (var season in Enum.GetValues<Season>())
        {
            if (Starts.Count(s => s.Season == season) != 1)
                return "Каждое время года должно быть задано ровно один раз.";
        }

        foreach (var s in Starts)
        {
            if (s.Month < 1 || s.Month > 12)
                return "Месяц должен быть от 1 до 12.";
            // 2024 — високосный год, поэтому 29 февраля допустимо.
            if (s.Day < 1 || s.Day > DateTime.DaysInMonth(2024, s.Month))
                return "Указан несуществующий день месяца.";
        }

        if (Starts.Select(s => s.Month * 100 + s.Day).Distinct().Count() != 4)
            return "Начала времён года не должны совпадать.";

        return null;
    }
}

/// <summary>Параметры определения времени суток (в минутах — так проще редактировать).</summary>
public sealed class TimeOfDayOptions
{
    /// <summary>Утро начинается за столько минут до восхода.</summary>
    public int DawnMinutesBeforeSunrise { get; set; } = 30;

    /// <summary>Вечер заканчивается через столько минут после заката (сумерки).</summary>
    public int DuskMinutesAfterSunset { get; set; } = 60;

    /// <summary>Какая доля светового дня отдаётся утру и вечеру (каждому).</summary>
    public double PartShare { get; set; } = 0.25;

    public int PartMinMinutes { get; set; } = 90;
    public int PartMaxMinutes { get; set; } = 180;
}

/// <summary>Как выбирать обои из подходящих.</summary>
public sealed class SelectionOptions
{
    /// <summary>Разрешено ли показывать видео вообще.</summary>
    public bool VideoEnabled { get; set; } = true;

    /// <summary>Режим экономии: только фотографии (например при проблемах с производительностью).</summary>
    public bool PhotosOnly { get; set; }

    /// <summary>
    /// Если среди одинаково подходящих есть и фото, и видео — вероятность (0..1) выбрать фотографию.
    /// </summary>
    public double PhotoPriority { get; set; } = 0.8;

    /// <summary>
    /// «Строго»: файлы с другим значением параметра не показываются вообще.
    /// Если выключено — они лишь менее приоритетны. Населённый пункт всегда строгий.
    /// </summary>
    public bool StrictSeason { get; set; }
    public bool StrictWeather { get; set; }
    public bool StrictTimeOfDay { get; set; }
}

/// <summary>Все настройки программы. Хранятся в settings.json.</summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>"dark" (по умолчанию) или "light".</summary>
    public string Theme { get; set; } = "dark";
    public bool AutoStart { get; set; }

    public int LocationCheckMinutes { get; set; } = 60;
    public int WeatherCheckMinutes { get; set; } = 24 * 60;
    public int WallpaperChangeMinutes { get; set; } = 30;
    public bool WeatherEnabled { get; set; } = true;

    /// <summary>Видео только при питании от сети (на батарее показываются фотографии — экономия заряда).</summary>
    public bool VideoOnlyOnMains { get; set; } = true;

    /// <summary>Вручную выбранный населённый пункт; null — определять автоматически.</summary>
    public Guid? ManualPlaceId { get; set; }

    /// <summary>Автоматическая смена выключена.</summary>
    public bool AutoChangePaused { get; set; }

    /// <summary>Закреплённые обои (если задано, смена не происходит).</summary>
    public Guid? PinnedMediaId { get; set; }

    public SeasonSettings Seasons { get; set; } = new();
    public TimeOfDayOptions TimeOfDayRules { get; set; } = new();
    public SelectionOptions Selection { get; set; } = new();

    /// <summary>Резервные обои — когда для текущих условий ничего не нашлось.</summary>
    public List<Guid> FallbackMediaIds { get; set; } = new();

    public LastKnownLocation? LastLocation { get; set; }
    public WeatherSnapshot? LastWeather { get; set; }
}
