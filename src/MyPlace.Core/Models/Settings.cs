namespace MyPlace.Core.Models;

/// <summary>Последнее известное местоположение (используется, когда GPS недоступен). Округлено до ~1 км.</summary>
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

    /// <summary>Возвращает текст ошибки (по-русски, ключ перевода) или null, если настройки корректны.</summary>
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

/// <summary>Параметры времени суток. Все значения — в минутах.</summary>
public sealed class TimeOfDayOptions
{
    /// <summary>true — считать по восходу и закату; false — по интервалам пользователя.</summary>
    public bool UseSun { get; set; }

    public int MorningStart { get; set; } = 6 * 60;
    public int DayStart { get; set; } = 11 * 60;
    public int EveningStart { get; set; } = 17 * 60;
    public int NightStart { get; set; } = 22 * 60;

    /// <summary>Утро начинается за столько минут до восхода (режим «по солнцу»).</summary>
    public int DawnMinutesBeforeSunrise { get; set; } = 30;

    /// <summary>Вечер заканчивается через столько минут после заката.</summary>
    public int DuskMinutesAfterSunset { get; set; } = 60;

    /// <summary>Какая доля светового дня отдаётся утру и вечеру (каждому).</summary>
    public double PartShare { get; set; } = 0.25;

    public int PartMinMinutes { get; set; } = 90;
    public int PartMaxMinutes { get; set; } = 180;

    /// <summary>Интервалы должны идти по кругу: утро → день → вечер → ночь.</summary>
    public bool IntervalsValid()
    {
        int[] starts = { MorningStart, DayStart, EveningStart, NightStart };
        if (starts.Any(s => s < 0 || s >= 24 * 60) || starts.Distinct().Count() != 4) return false;
        int total = 0;
        for (int i = 0; i < 4; i++)
            total += (starts[(i + 1) % 4] - starts[i] + 24 * 60) % (24 * 60);
        return total == 24 * 60;
    }
}

/// <summary>Праздник или особая дата.</summary>
public sealed class Holiday
{
    public const string NewYear = "newyear";
    public const string Christmas = "christmas";
    public const string Easter = "easter";
    public const string Birthday = "birthday";

    public string Id { get; set; } = "";
    /// <summary>Название своего праздника (у встроенных пусто — название берётся из перевода).</summary>
    public string Name { get; set; } = "";
    /// <summary>Даты; null — не задано (Пасха вычисляется сама).</summary>
    public DateRange? Range { get; set; }
    /// <summary>Год для разового события; null — повторяется каждый год.</summary>
    public int? Year { get; set; }

    public bool IsBuiltIn => Id is NewYear or Christmas or Easter or Birthday;

    public static List<Holiday> CreateDefault() => new()
    {
        new Holiday { Id = NewYear, Range = new DateRange(31, 12, 2, 1) },
        new Holiday { Id = Christmas, Range = new DateRange(24, 12, 25, 12) },
        new Holiday { Id = Easter },
        new Holiday { Id = Birthday },
    };
}

/// <summary>Как выбирать обои из подходящих.</summary>
public sealed class SelectionOptions
{
    public bool VideoEnabled { get; set; } = true;

    /// <summary>Режим экономии: только фотографии.</summary>
    public bool PhotosOnly { get; set; }

    /// <summary>Вероятность (0..1) выбрать фотографию, если подходят и фото, и видео.</summary>
    public double PhotoPriority { get; set; } = 0.8;

    /// <summary>Среди подходящих сначала те, у которых задано больше условий (праздник, сезон…).</summary>
    public bool PreferSpecific { get; set; } = true;

    /// <summary>Избранные выпадают в 3 раза чаще.</summary>
    public bool FavoritesMoreOften { get; set; } = true;

    // Общие выключатели категорий: выключенная категория не учитывается ни у одного файла.
    public bool UseSeason { get; set; } = true;
    public bool UseLocation { get; set; } = true;
    public bool UseWeather { get; set; } = true;
    public bool UseTime { get; set; } = true;
    public bool UseHoliday { get; set; } = true;

    public bool Uses(Category category) => category switch
    {
        Category.Season => UseSeason,
        Category.Location => UseLocation,
        Category.Weather => UseWeather,
        Category.Time => UseTime,
        Category.Holiday => UseHoliday,
        _ => true,
    };

    public SelectionOptions Clone() => (SelectionOptions)MemberwiseClone();
}

public sealed class NotificationSettings
{
    public bool WallpaperChanged { get; set; }
    public bool WeatherUnavailable { get; set; } = true;
    public bool LocationUnavailable { get; set; } = true;
    public bool UnsupportedFile { get; set; } = true;
    public bool NothingMatches { get; set; } = true;
    public bool AddonFailed { get; set; } = true;
}

/// <summary>Все настройки программы. Хранятся в settings.json.</summary>
public sealed class AppSettings
{
    public const int CurrentSchema = 2;

    public int SchemaVersion { get; set; } = CurrentSchema;

    /// <summary>"ru", "uk" или "en".</summary>
    public string Language { get; set; } = "ru";

    /// <summary>black, white, blue, lilac, fullblack, custom.</summary>
    public string Theme { get; set; } = "black";
    public string CustomColor { get; set; } = "#2F6F5E";
    public bool LightningFrame { get; set; }

    public bool AutoStart { get; set; }
    public bool WelcomeDone { get; set; }
    /// <summary>Обои Windows до запуска программы (только для запасного режима).</summary>
    public string? OriginalWallpaper { get; set; }
    public string? InstallStamp { get; set; }

    public bool LocationEnabled { get; set; } = true;
    public int LocationCheckMinutes { get; set; } = 60;
    public bool WeatherEnabled { get; set; } = true;
    public int WeatherCheckMinutes { get; set; } = 60;

    public int WallpaperChangeMinutes { get; set; } = 30;
    public bool Crossfade { get; set; } = true;
    public FitMode Fit { get; set; } = FitMode.Fill;
    public double PosX { get; set; } = 0.5;
    public double PosY { get; set; } = 0.5;
    public NoMatchBehavior NoMatch { get; set; } = NoMatchBehavior.ShowWindowsWallpaper;

    public bool VideoOnlyOnMains { get; set; } = true;
    public bool PauseVideoOnFullscreen { get; set; } = true;

    public Guid? ManualPlaceId { get; set; }
    public bool AutoChangePaused { get; set; }
    public string? PinnedMediaId { get; set; }
    public List<string> FallbackMediaIds { get; set; } = new();

    public SeasonSettings Seasons { get; set; } = new();
    public TimeOfDayOptions TimeOfDayRules { get; set; } = new();
    public SelectionOptions Selection { get; set; } = new();
    public List<Holiday> Holidays { get; set; } = Holiday.CreateDefault();
    public EasterKind Easter { get; set; } = EasterKind.Orthodox;
    public NotificationSettings Notifications { get; set; } = new();

    public LastKnownLocation? LastLocation { get; set; }
    public WeatherSnapshot? LastWeather { get; set; }

    /// <summary>Приводит настройки старой версии и испорченные значения к рабочему виду.</summary>
    public void Normalize()
    {
        if (SchemaVersion < 2)
        {
            if (WeatherCheckMinutes == 24 * 60) WeatherCheckMinutes = 60;
            Theme = Theme == "light" ? "white" : "black";
            SchemaVersion = CurrentSchema;
        }
        if (Language is not ("ru" or "uk" or "en")) Language = "ru";
        if (Theme is not ("black" or "white" or "blue" or "lilac" or "fullblack" or "custom")) Theme = "black";
        CustomColor ??= "#2F6F5E";
        FallbackMediaIds ??= new();
        Seasons ??= new();
        if (Seasons.Validate() != null) Seasons = new();
        TimeOfDayRules ??= new();
        if (!TimeOfDayRules.IntervalsValid()) TimeOfDayRules = new();
        Selection ??= new();
        Notifications ??= new();
        Holidays ??= Holiday.CreateDefault();
        foreach (var builtIn in Holiday.CreateDefault())
            if (Holidays.All(h => h.Id != builtIn.Id)) Holidays.Add(builtIn);
        WallpaperChangeMinutes = Math.Clamp(WallpaperChangeMinutes, 1, 7 * 24 * 60);
        LocationCheckMinutes = Math.Clamp(LocationCheckMinutes, 5, 7 * 24 * 60);
        WeatherCheckMinutes = Math.Clamp(WeatherCheckMinutes, 15, 7 * 24 * 60);
        PosX = Math.Clamp(PosX, 0, 1);
        PosY = Math.Clamp(PosY, 0, 1);
    }
}
