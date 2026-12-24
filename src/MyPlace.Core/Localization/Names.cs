using MyPlace.Core.Models;

namespace MyPlace.Core.Localization;

/// <summary>Названия значений на трёх языках (ru, uk, en). Используются и в интерфейсе, и в файлах .Text.</summary>
public static class Names
{
    private static readonly string[][] Seasons =
    {
        new[] { "Зима", "Зима", "Winter" },
        new[] { "Весна", "Весна", "Spring" },
        new[] { "Лето", "Літо", "Summer" },
        new[] { "Осень", "Осінь", "Autumn" },
    };

    private static readonly string[][] Times =
    {
        new[] { "Ночь", "Ніч", "Night" },
        new[] { "Утро", "Ранок", "Morning" },
        new[] { "День", "День", "Day" },
        new[] { "Вечер", "Вечір", "Evening" },
    };

    private static readonly Dictionary<string, string[]> WeatherNames = new()
    {
        [WeatherIds.Clear] = new[] { "Ясно", "Ясно", "Clear" },
        [WeatherIds.Cloudy] = new[] { "Облачно", "Хмарно", "Cloudy" },
        [WeatherIds.Rain] = new[] { "Дождь", "Дощ", "Rain" },
        [WeatherIds.Snow] = new[] { "Снег", "Сніг", "Snow" },
        [WeatherIds.Fog] = new[] { "Туман", "Туман", "Fog" },
        [WeatherIds.Wind] = new[] { "Ветер", "Вітер", "Wind" },
        [WeatherIds.Storm] = new[] { "Гроза", "Гроза", "Thunderstorm" },
    };

    private static readonly string[][] Categories =
    {
        new[] { "Время года", "Пора року", "Season" },
        new[] { "Местоположение", "Місцеположення", "Location" },
        new[] { "Погода", "Погода", "Weather" },
        new[] { "Время суток", "Час доби", "Time of day" },
        new[] { "Праздники", "Свята", "Holidays" },
    };

    private static readonly Dictionary<string, string[]> Holidays = new()
    {
        [Holiday.NewYear] = new[] { "Новый год", "Новий рік", "New Year" },
        [Holiday.Christmas] = new[] { "Рождество", "Різдво", "Christmas" },
        [Holiday.Easter] = new[] { "Пасха", "Великдень", "Easter" },
        [Holiday.Birthday] = new[] { "День рождения", "День народження", "Birthday" },
    };

    private static readonly string[][] Fits =
    {
        new[] { "Заполнение", "Заповнення", "Fill" },
        new[] { "Вписывание", "Вписування", "Fit" },
        new[] { "Растягивание", "Розтягування", "Stretch" },
    };

    private static int Index => L.Language switch { "uk" => 1, "en" => 2, _ => 0 };
    private static string Pick(string[] names) => names[Index];

    public static string Of(Season s) => Pick(Seasons[(int)s]);
    public static string Of(TimeOfDay t) => Pick(Times[(int)t]);
    public static string Of(Category c) => Pick(Categories[(int)c]);
    public static string Of(FitMode f) => Pick(Fits[(int)f]);
    public static string Weather(string id) => WeatherNames.TryGetValue(id, out var n) ? Pick(n) : id;

    public static string HolidayName(Holiday h) =>
        h.IsBuiltIn ? Pick(Holidays[h.Id]) : h.Name;

    /// <summary>Название по сохранённому в условиях значению (идентификатор, название или дата).</summary>
    public static string HolidayValue(string value, IEnumerable<Holiday> known)
    {
        if (Holidays.TryGetValue(value.ToLowerInvariant(), out var n)) return Pick(n);
        var own = known.FirstOrDefault(h => h.Id == value);
        return own != null ? own.Name : value;
    }

    public static IReadOnlyList<string> AllHolidayNames(string id) =>
        Holidays.TryGetValue(id, out var n) ? n : Array.Empty<string>();

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public static bool TryParseSeason(string text, out Season season) => TryParseIndexed(Seasons, text, out season);
    public static bool TryParseTime(string text, out TimeOfDay time) => TryParseIndexed(Times, text, out time);
    public static bool TryParseCategory(string text, out Category category) => TryParseIndexed(Categories, text, out category);
    public static bool TryParseFit(string text, out FitMode fit) => TryParseIndexed(Fits, text, out fit);

    private static bool TryParseIndexed<T>(string[][] table, string text, out T value) where T : struct, Enum
    {
        for (int i = 0; i < table.Length; i++)
        {
            if (table[i].Any(n => Same(n, text)) || Same(Enum.GetName(typeof(T), i)!, text))
            {
                value = (T)Enum.ToObject(typeof(T), i);
                return true;
            }
        }
        value = default;
        return false;
    }

    public static bool TryParseWeather(string text, out string id)
    {
        foreach (var pair in WeatherNames)
        {
            if (Same(pair.Key, text) || pair.Value.Any(n => Same(n, text)))
            {
                id = pair.Key;
                return true;
            }
        }
        id = "";
        return false;
    }

    public static bool TryParseHoliday(string text, out string id)
    {
        foreach (var pair in Holidays)
        {
            if (Same(pair.Key, text) || pair.Value.Any(n => Same(n, text)))
            {
                id = pair.Key;
                return true;
            }
        }
        id = "";
        return false;
    }
}
