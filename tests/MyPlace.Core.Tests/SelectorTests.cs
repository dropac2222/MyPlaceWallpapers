using MyPlace.Core.Models;
using MyPlace.Core.Selection;

namespace MyPlace.Core.Tests;

public class MatcherTests
{
    private static readonly Place Samar = new() { Name = "Самар", Latitude = 48.63, Longitude = 35.22, RadiusKm = 10 };
    private static readonly Place Dnipro = new() { Name = "Днепр", Latitude = 48.46, Longitude = 35.04, RadiusKm = 12 };

    private static Conditions Example() => new()
    {
        Places = { PlaceSpec.From(Samar), PlaceSpec.From(Dnipro) },
        Weather = { WeatherIds.Snow, WeatherIds.Fog },
        TimesOfDay = { TimeOfDay.Evening },
    };

    private static WallpaperContext Context(Place? place, string weather, TimeOfDay time) => new()
    {
        Now = new DateTimeOffset(2026, 12, 24, 19, 0, 0, TimeSpan.FromHours(2)),
        CurrentPlace = place,
        Latitude = place?.Latitude,
        Longitude = place?.Longitude,
        UserPlaces = new[] { Samar, Dnipro },
        Season = Season.Winter,
        TimeOfDay = time,
        Weather = weather.Length == 0 ? Array.Empty<string>() : new[] { weather },
    };

    private static bool Matches(Conditions c, WallpaperContext context, SelectionOptions? options = null) =>
        ConditionMatcher.Matches(c, context, options ?? new SelectionOptions());

    [Fact]
    public void AllActiveCategoriesMustMatch()
    {
        Assert.True(Matches(Example(), Context(Samar, "snow", TimeOfDay.Evening)));
        Assert.True(Matches(Example(), Context(Dnipro, "fog", TimeOfDay.Evening)));
        Assert.False(Matches(Example(), Context(Samar, "rain", TimeOfDay.Evening)));
        Assert.False(Matches(Example(), Context(Samar, "snow", TimeOfDay.Day)));
        Assert.False(Matches(Example(), Context(null, "snow", TimeOfDay.Evening)));
    }

    [Fact]
    public void UnknownWeatherDoesNotMatchWeatherCondition() =>
        Assert.False(Matches(Example(), Context(Samar, "", TimeOfDay.Evening)));

    [Fact]
    public void DisabledCategoryIsIgnored()
    {
        var c = Example();
        c.Disabled.Add(Category.Weather);
        Assert.True(Matches(c, Context(Samar, "rain", TimeOfDay.Evening)));
        Assert.True(Matches(Example(), Context(Samar, "rain", TimeOfDay.Evening), new SelectionOptions { UseWeather = false }));
    }

    [Fact]
    public void CustomTimeRangeAndDates()
    {
        var c = new Conditions
        {
            TimeRanges = { new TimeRange { StartMinute = 18 * 60, EndMinute = 2 * 60 } },
            SeasonDates = { new DateRange(20, 12, 10, 1) },
        };
        Assert.True(Matches(c, Context(null, "", TimeOfDay.Night)));
        Assert.False(Matches(c, Context(null, "", TimeOfDay.Night) with
        {
            Now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.FromHours(2)),
        }));
    }

    [Fact]
    public void HolidayMatchesByIdNameOrDate()
    {
        var context = Context(null, "", TimeOfDay.Evening) with { Holidays = new[] { "christmas", "Рождество" } };
        Assert.True(Matches(new Conditions { Holidays = { "christmas" } }, context));
        Assert.True(Matches(new Conditions { Holidays = { "24.12" } }, context));
        Assert.False(Matches(new Conditions { Holidays = { "newyear" } }, context));
    }

    [Fact]
    public void PlaceWorksByCoordinatesFromAnotherComputer()
    {
        var c = new Conditions { Places = { new PlaceSpec { Name = "Samar city", Latitude = 48.63, Longitude = 35.22, RadiusKm = 5 } } };
        Assert.True(Matches(c, Context(Samar, "", TimeOfDay.Day)));
    }
}

public class SelectorTests
{
    private static MediaItem Item(string id, Conditions? c = null, MediaKind kind = MediaKind.Photo) =>
        new() { Id = id, Kind = kind, Conditions = c ?? new Conditions() };

    [Fact]
    public void TopTierPrefersMoreSpecific()
    {
        var any = Item("any");
        var winter = Item("winter", new Conditions { Seasons = { Season.Winter } });
        var holiday = Item("holiday", new Conditions { Holidays = { "newyear" } });
        var top = WallpaperSelector.TopTier(new[] { any, winter, holiday }, new SelectionOptions());
        Assert.Equal("holiday", Assert.Single(top).Id);
        Assert.Equal(3, WallpaperSelector.TopTier(new[] { any, winter, holiday }, new SelectionOptions { PreferSpecific = false }).Count);
    }

    [Fact]
    public void DisabledDeletedAndVideoOptions()
    {
        var off = Item("off");
        off.Enabled = false;
        var deleted = Item("deleted");
        deleted.DeletedAt = DateTimeOffset.Now;
        var video = Item("video", kind: MediaKind.Video);

        Assert.False(WallpaperSelector.Usable(off, new SelectionOptions()));
        Assert.False(WallpaperSelector.Usable(deleted, new SelectionOptions()));
        Assert.True(WallpaperSelector.Usable(video, new SelectionOptions()));
        Assert.False(WallpaperSelector.Usable(video, new SelectionOptions { PhotosOnly = true }));
    }

    [Fact]
    public void PickAvoidsCurrentWhenPossible()
    {
        var pool = new[] { Item("a"), Item("b") };
        for (int i = 0; i < 20; i++)
            Assert.Equal("b", WallpaperSelector.Pick(pool, new SelectionOptions(), new Random(i), "a")!.Id);
        Assert.Equal("a", WallpaperSelector.Pick(new[] { pool[0] }, new SelectionOptions(), new Random(1), "a")!.Id);
    }
}
