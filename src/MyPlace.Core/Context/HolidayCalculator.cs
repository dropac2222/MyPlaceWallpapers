using MyPlace.Core.Localization;
using MyPlace.Core.Models;

namespace MyPlace.Core.Context;

public static class HolidayCalculator
{
    /// <summary>Западная (григорианская) Пасха.</summary>
    public static DateOnly WesternEaster(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
        int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31;
        int day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }

    /// <summary>Православная Пасха (по юлианскому календарю, дата в нашем календаре). Верно для 1900–2099.</summary>
    public static DateOnly OrthodoxEaster(int year)
    {
        int a = year % 4, b = year % 7, c = year % 19;
        int d = (19 * c + 15) % 30;
        int e = (2 * a + 4 * b - d + 34) % 7;
        int month = (d + e + 114) / 31;
        int day = (d + e + 114) % 31 + 1;
        return new DateOnly(year, month, day).AddDays(13);
    }

    public static bool IsActive(Holiday holiday, DateOnly date, EasterKind easter)
    {
        if (holiday.Year.HasValue)
        {
            // Разовое событие; диапазон через Новый год заканчивается в следующем году.
            var r = holiday.Range;
            if (r == null || !r.Contains(date)) return false;
            bool wraps = r.FromMonth * 100 + r.FromDay > r.ToMonth * 100 + r.ToDay;
            int startYear = wraps && date.Month * 100 + date.Day <= r.ToMonth * 100 + r.ToDay ? date.Year - 1 : date.Year;
            return startYear == holiday.Year.Value;
        }
        if (holiday.Id == Holiday.Easter && holiday.Range == null)
            return date == (easter == EasterKind.Orthodox ? OrthodoxEaster(date.Year) : WesternEaster(date.Year));
        return holiday.Range?.Contains(date) == true;
    }

    /// <summary>
    /// Всё, чем можно назвать сегодняшние праздники: идентификаторы и названия
    /// (названия встроенных — на всех трёх языках, чтобы Pack понимал любой из них).
    /// </summary>
    public static List<string> Active(DateOnly date, IEnumerable<Holiday> holidays, EasterKind easter)
    {
        var result = new List<string>();
        foreach (var holiday in holidays)
        {
            if (!IsActive(holiday, date, easter)) continue;
            result.Add(holiday.Id);
            if (!string.IsNullOrWhiteSpace(holiday.Name)) result.Add(holiday.Name.Trim());
            if (holiday.IsBuiltIn) result.AddRange(Names.AllHolidayNames(holiday.Id));
        }
        return result;
    }
}
