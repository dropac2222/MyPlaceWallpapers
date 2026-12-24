using System.Globalization;

namespace MyPlace.Core.Models;

/// <summary>
/// Населённый пункт внутри условий файла. Хранится вместе с координатами, чтобы Pack
/// работал на другом компьютере. Если у пользователя есть пункт с таким же названием,
/// используются его координаты и радиус.
/// </summary>
public sealed class PlaceSpec
{
    public string Name { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? RadiusKm { get; set; }

    public static PlaceSpec From(Place place) => new()
    {
        Name = place.Name,
        Latitude = place.Latitude,
        Longitude = place.Longitude,
        RadiusKm = place.RadiusKm,
    };

    public PlaceSpec Clone() => (PlaceSpec)MemberwiseClone();
}

/// <summary>Свой интервал времени суток, в минутах от полуночи. Может переходить через полночь.</summary>
public sealed class TimeRange
{
    public int StartMinute { get; set; }
    public int EndMinute { get; set; }

    public bool Contains(int minute) =>
        StartMinute <= EndMinute
            ? minute >= StartMinute && minute < EndMinute
            : minute >= StartMinute || minute < EndMinute;

    public static bool TryParseTime(string? text, out int minute)
    {
        minute = 0;
        var parts = (text ?? "").Trim().Split(':', '.');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h)) return false;
        if (parts[1].Length != 2) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int m)) return false;
        if (h > 23 || m > 59) return false;
        minute = h * 60 + m;
        return true;
    }

    public static bool TryParse(string? text, out TimeRange range)
    {
        range = new TimeRange();
        var parts = (text ?? "").Split('-', '–', '—');
        if (parts.Length != 2) return false;
        if (!TryParseTime(parts[0], out int a) || !TryParseTime(parts[1], out int b) || a == b) return false;
        range = new TimeRange { StartMinute = a, EndMinute = b };
        return true;
    }

    public static string FormatTime(int minute) => (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");

    public override string ToString() => FormatTime(StartMinute) + "-" + FormatTime(EndMinute);
}

/// <summary>Ежегодный диапазон дат в формате ДД.ММ (включительно). Может переходить через Новый год.</summary>
public sealed class DateRange
{
    public int FromMonth { get; set; } = 1;
    public int FromDay { get; set; } = 1;
    public int ToMonth { get; set; } = 1;
    public int ToDay { get; set; } = 1;

    public DateRange() { }

    public DateRange(int fromDay, int fromMonth, int toDay, int toMonth)
    {
        FromDay = fromDay;
        FromMonth = fromMonth;
        ToDay = toDay;
        ToMonth = toMonth;
    }

    public bool Contains(DateOnly date)
    {
        int key = date.Month * 100 + date.Day;
        int from = FromMonth * 100 + FromDay;
        int to = ToMonth * 100 + ToDay;
        return from <= to ? key >= from && key <= to : key >= from || key <= to;
    }

    public static bool TryParseDay(string? text, out int day, out int month)
    {
        day = month = 0;
        var parts = (text ?? "").Trim().Split('.');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out day)) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out month)) return false;
        // 2024 — високосный год, поэтому 29.02 допустимо.
        return month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(2024, month);
    }

    /// <summary>«ДД.ММ» (один день) или «ДД.ММ-ДД.ММ».</summary>
    public static bool TryParse(string? text, out DateRange range)
    {
        range = new DateRange();
        var parts = (text ?? "").Split('-', '–', '—');
        if (parts.Length is < 1 or > 2) return false;
        if (!TryParseDay(parts[0], out int d1, out int m1)) return false;
        int d2 = d1, m2 = m1;
        if (parts.Length == 2 && !TryParseDay(parts[1], out d2, out m2)) return false;
        range = new DateRange(d1, m1, d2, m2);
        return true;
    }

    public static string FormatDay(int day, int month) => day.ToString("00") + "." + month.ToString("00");

    public override string ToString()
    {
        string from = FormatDay(FromDay, FromMonth), to = FormatDay(ToDay, ToMonth);
        return from == to ? from : from + "-" + to;
    }
}

/// <summary>
/// Условия показа одного файла. Правило: внутри категории — «ИЛИ», между активными категориями — «И».
/// Категория без значений или выключенная пользователем не мешает подбору.
/// </summary>
public sealed class Conditions
{
    public List<PlaceSpec> Places { get; set; } = new();
    public List<string> Weather { get; set; } = new();
    public List<TimeOfDay> TimesOfDay { get; set; } = new();
    public List<TimeRange> TimeRanges { get; set; } = new();
    public List<Season> Seasons { get; set; } = new();
    public List<DateRange> SeasonDates { get; set; } = new();

    /// <summary>Идентификатор праздника, его название или дата «ДД.ММ».</summary>
    public List<string> Holidays { get; set; } = new();

    /// <summary>Категории, отключённые пользователем (значения сохраняются).</summary>
    public List<Category> Disabled { get; set; } = new();

    /// <summary>Категории, где в .Text написано что-то непонятное. Такой файл не показывается, пока не исправят.</summary>
    public List<Category> Invalid { get; set; } = new();

    public bool HasValues(Category category) => category switch
    {
        Category.Location => Places.Count > 0,
        Category.Weather => Weather.Count > 0,
        Category.Time => TimesOfDay.Count > 0 || TimeRanges.Count > 0,
        Category.Season => Seasons.Count > 0 || SeasonDates.Count > 0,
        Category.Holiday => Holidays.Count > 0,
        _ => false,
    };

    public bool IsActive(Category category) =>
        !Disabled.Contains(category) && (HasValues(category) || Invalid.Contains(category));

    public bool IsEmpty => Enum.GetValues<Category>().All(c => !IsActive(c));

    public Conditions Clone() => new()
    {
        Places = Places.Select(p => p.Clone()).ToList(),
        Weather = Weather.ToList(),
        TimesOfDay = TimesOfDay.ToList(),
        TimeRanges = TimeRanges.Select(r => new TimeRange { StartMinute = r.StartMinute, EndMinute = r.EndMinute }).ToList(),
        Seasons = Seasons.ToList(),
        SeasonDates = SeasonDates.Select(r => new DateRange(r.FromDay, r.FromMonth, r.ToDay, r.ToMonth)).ToList(),
        Holidays = Holidays.ToList(),
        Disabled = Disabled.ToList(),
        Invalid = Invalid.ToList(),
    };
}
