using MyPlace.Core.Models;

namespace MyPlace.Core.Context;

public static class TimeOfDayCalculator
{
    /// <summary>
    /// Период суток по времени и световому дню в данной точке.
    /// Утро — от рассвета до конца первой четверти дня; вечер — последняя четверть дня плюс сумерки;
    /// между ними день; всё остальное ночь. Чем длиннее день, тем длиннее утро и вечер
    /// (в пределах, заданных в настройках).
    /// </summary>
    public static TimeOfDay Get(DateTimeOffset now, double latitude, double longitude, TimeOfDayOptions options)
    {
        var info = DaylightCalculator.Calculate(DateOnly.FromDateTime(now.DateTime), latitude, longitude, now.Offset);
        if (!info.HasSunEvents)
            return ByClock(now); // полярный день или ночь — живём по часам

        var sunrise = info.Sunrise!.Value;
        var sunset = info.Sunset!.Value;
        var dayLength = sunset - sunrise;

        var part = TimeSpan.FromTicks((long)(dayLength.Ticks * options.PartShare));
        var min = TimeSpan.FromMinutes(options.PartMinMinutes);
        var max = TimeSpan.FromMinutes(options.PartMaxMinutes);
        if (part < min) part = min;
        if (part > max) part = max;
        if (part > dayLength / 2) part = dayLength / 2; // очень короткий день

        var morningStart = sunrise - TimeSpan.FromMinutes(options.DawnMinutesBeforeSunrise);
        var morningEnd = sunrise + part;
        var eveningStart = sunset - part;
        var eveningEnd = sunset + TimeSpan.FromMinutes(options.DuskMinutesAfterSunset);

        if (now >= morningStart && now < morningEnd) return TimeOfDay.Morning;
        if (now >= morningEnd && now < eveningStart) return TimeOfDay.Day;
        if (now >= eveningStart && now < eveningEnd) return TimeOfDay.Evening;
        return TimeOfDay.Night;
    }

    /// <summary>Запасной вариант без солнца: 6–11 утро, 11–17 день, 17–22 вечер, иначе ночь.</summary>
    private static TimeOfDay ByClock(DateTimeOffset now)
    {
        int hour = now.Hour;
        if (hour >= 6 && hour < 11) return TimeOfDay.Morning;
        if (hour >= 11 && hour < 17) return TimeOfDay.Day;
        if (hour >= 17 && hour < 22) return TimeOfDay.Evening;
        return TimeOfDay.Night;
    }
}
