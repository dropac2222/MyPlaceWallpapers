using MyPlace.Core.Context;
using MyPlace.Core.Models;

namespace MyPlace.Core.Selection;

/// <summary>Внутри категории — «ИЛИ», между активными категориями — «И». Никаких «3 из 4».</summary>
public static class ConditionMatcher
{
    public static bool Matches(Conditions conditions, WallpaperContext context, SelectionOptions options) =>
        Failed(conditions, context, options).Count == 0;

    /// <summary>Какие категории сейчас не совпадают (чтобы объяснить пользователю, почему файл не показан).</summary>
    public static List<Category> Failed(Conditions conditions, WallpaperContext context, SelectionOptions options)
    {
        var failed = new List<Category>();
        foreach (var category in Enum.GetValues<Category>())
        {
            if (!options.Uses(category) || !conditions.IsActive(category)) continue;
            if (!MatchesCategory(category, conditions, context)) failed.Add(category);
        }
        return failed;
    }

    private static bool MatchesCategory(Category category, Conditions c, WallpaperContext context)
    {
        switch (category)
        {
            case Category.Location:
                return c.Places.Any(p => MatchesPlace(p, context));
            case Category.Weather:
                // Погода неизвестна — файл с условием погоды использовать нельзя.
                return c.Weather.Any(w => Contains(context.Weather, w));
            case Category.Time:
                int minute = context.Now.Hour * 60 + context.Now.Minute;
                return c.TimesOfDay.Contains(context.TimeOfDay) || c.TimeRanges.Any(r => r.Contains(minute));
            case Category.Season:
                var date = DateOnly.FromDateTime(context.Now.DateTime);
                return c.Seasons.Contains(context.Season) || c.SeasonDates.Any(r => r.Contains(date));
            case Category.Holiday:
                var today = DateOnly.FromDateTime(context.Now.DateTime);
                return c.Holidays.Any(h => Contains(context.Holidays, h) ||
                                           (DateRange.TryParse(h, out var range) && range.Contains(today)));
            default:
                return true;
        }
    }

    public static bool MatchesPlace(PlaceSpec spec, WallpaperContext context)
    {
        if (context.CurrentPlace != null && SameName(context.CurrentPlace.Name, spec.Name)) return true;
        if (context.Latitude is not double lat || context.Longitude is not double lon) return false;

        var own = context.UserPlaces.FirstOrDefault(p => SameName(p.Name, spec.Name));
        double? la = own?.Latitude ?? spec.Latitude;
        double? lo = own?.Longitude ?? spec.Longitude;
        if (la is not double plat || lo is not double plon) return false;

        double radius = Math.Max(own?.RadiusKm ?? spec.RadiusKm ?? 10, 0.1);
        return PlaceResolver.DistanceKm(lat, lon, plat, plon) <= radius;
    }

    private static bool SameName(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool Contains(IReadOnlyCollection<string> values, string wanted) =>
        values.Any(v => SameName(v, wanted));
}
