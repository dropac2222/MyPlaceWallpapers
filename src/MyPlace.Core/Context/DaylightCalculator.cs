namespace MyPlace.Core.Context;

/// <summary>Восход и закат за день. Если солнце не восходит/не заходит — флаги полярного дня/ночи.</summary>
public readonly record struct DaylightInfo(
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset,
    bool IsPolarDay,
    bool IsPolarNight)
{
    public bool HasSunEvents => Sunrise.HasValue && Sunset.HasValue;

    /// <summary>Продолжительность светового дня.</summary>
    public TimeSpan DayLength
    {
        get
        {
            if (Sunrise.HasValue && Sunset.HasValue)
                return Sunset.Value - Sunrise.Value;
            return IsPolarDay ? TimeSpan.FromHours(24) : TimeSpan.Zero;
        }
    }
}

/// <summary>
/// Расчёт восхода и заката по широте и долготе. Работает полностью без интернета.
/// Алгоритм — «sunrise equation» (точность около 1–2 минут, для обоев более чем достаточно).
/// </summary>
public static class DaylightCalculator
{
    private const double UnixEpochJulianDay = 2440587.5;

    public static DaylightInfo Calculate(DateOnly date, double latitude, double longitude, TimeSpan utcOffset)
    {
        latitude = Math.Clamp(latitude, -89.9, 89.9);

        var localNoon = new DateTimeOffset(date.Year, date.Month, date.Day, 12, 0, 0, utcOffset);
        double jd = (localNoon.UtcDateTime - DateTime.UnixEpoch).TotalDays + UnixEpochJulianDay;

        double n = Math.Ceiling(jd - 2451545.0 + 0.0008);
        double jStar = n - longitude / 360.0; // долгота: восток «+»
        double m = Mod(357.5291 + 0.98560028 * jStar, 360.0);
        double mr = ToRad(m);
        double c = 1.9148 * Math.Sin(mr) + 0.02 * Math.Sin(2 * mr) + 0.0003 * Math.Sin(3 * mr);
        double lambda = Mod(m + c + 180.0 + 102.9372, 360.0);
        double lr = ToRad(lambda);
        double jTransit = 2451545.0 + jStar + 0.0053 * Math.Sin(mr) - 0.0069 * Math.Sin(2 * lr);

        double sinDec = Math.Sin(lr) * Math.Sin(ToRad(23.4397));
        double dec = Math.Asin(sinDec);
        double phi = ToRad(latitude);

        double cosW = (Math.Sin(ToRad(-0.833)) - Math.Sin(phi) * sinDec) / (Math.Cos(phi) * Math.Cos(dec));
        if (cosW > 1.0)
            return new DaylightInfo(null, null, false, true);   // полярная ночь
        if (cosW < -1.0)
            return new DaylightInfo(null, null, true, false);   // полярный день

        double w = ToDeg(Math.Acos(cosW));
        return new DaylightInfo(
            FromJulian(jTransit - w / 360.0, utcOffset),
            FromJulian(jTransit + w / 360.0, utcOffset),
            false,
            false);
    }

    private static DateTimeOffset FromJulian(double jd, TimeSpan offset)
    {
        var utc = DateTime.UnixEpoch.AddDays(jd - UnixEpochJulianDay);
        return new DateTimeOffset(utc, TimeSpan.Zero).ToOffset(offset);
    }

    private static double Mod(double x, double m) => ((x % m) + m) % m;
    private static double ToRad(double deg) => deg * Math.PI / 180.0;
    private static double ToDeg(double rad) => rad * 180.0 / Math.PI;
}
