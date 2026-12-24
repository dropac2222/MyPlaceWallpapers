using MyPlace.Core.Models;

namespace MyPlace.Core.Context;

public static class TimeOfDayCalculator
{
    /// <summary>Время суток по выбранному пользователем способу.</summary>
    public static TimeOfDay Current(DateTimeOffset now, double? latitude, double? longitude, TimeOfDayOptions options) =>
        options.UseSun && latitude.HasValue && longitude.HasValue
            ? Get(now, latitude.Value, longitude.Value, options)
            : ByClock(now, options);

    /// <summary>
    /// По солнцу. Утро — от рассвета до конца первой четверти дня; вечер — последняя четверть дня плюс сумерки;
    /// между ними день; всё остальное ночь.
    /// </summary>
    public static TimeOfDay Get(DateTimeOffset now, double latitude, double longitude, TimeOfDayOptions options)
    {
        var info = DaylightCalculator.Calculate(DateOnly.FromDateTime(now.DateTime), latitude, longitude, now.Offset);
        if (!info.HasSunEvents)
            return ByClock(now, options); // полярный день или ночь — живём по часам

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

    /// <summary>По часам компьютера и интервалам пользователя (по умолчанию 6–11 утро, 11–17 день, 17–22 вечер).</summary>
    public static TimeOfDay ByClock(DateTimeOffset now, TimeOfDayOptions? options = null)
    {
        options ??= new TimeOfDayOptions();
        int minute = now.Hour * 60 + now.Minute;
        bool In(int from, int to) => new TimeRange { StartMinute = from, EndMinute = to }.Contains(minute);

        if (In(options.MorningStart, options.DayStart)) return TimeOfDay.Morning;
        if (In(options.DayStart, options.EveningStart)) return TimeOfDay.Day;
        if (In(options.EveningStart, options.NightStart)) return TimeOfDay.Evening;
        return TimeOfDay.Night;
    }
}
