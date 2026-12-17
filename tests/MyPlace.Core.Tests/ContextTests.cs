using MyPlace.Core.Context;
using MyPlace.Core.Models;

namespace MyPlace.Core.Tests;

public class SeasonTests
{
    private static Season Get(int month, int day, SeasonSettings? s = null) =>
        SeasonCalculator.GetSeason(new DateOnly(2026, month, day), s ?? new SeasonSettings());

    [Theory]
    [InlineData(11, 30, Season.Autumn)]
    [InlineData(12, 1, Season.Winter)]   // по умолчанию зима начинается 1 декабря
    [InlineData(1, 15, Season.Winter)]
    [InlineData(2, 28, Season.Winter)]
    [InlineData(3, 1, Season.Spring)]
    [InlineData(5, 31, Season.Spring)]
    [InlineData(6, 1, Season.Summer)]
    [InlineData(8, 31, Season.Summer)]
    [InlineData(9, 1, Season.Autumn)]
    public void DefaultSeasons(int month, int day, Season expected) =>
        Assert.Equal(expected, Get(month, day));

    [Fact]
    public void UserCanMoveWinterStart()
    {
        var settings = new SeasonSettings();
        settings.Starts.First(s => s.Season == Season.Winter).Month = 11;
        settings.Starts.First(s => s.Season == Season.Winter).Day = 15;

        Assert.Equal(Season.Autumn, Get(11, 14, settings));
        Assert.Equal(Season.Winter, Get(11, 15, settings));
    }

    [Fact]
    public void DefaultSettingsAreValid() => Assert.Null(new SeasonSettings().Validate());

    [Fact]
    public void DuplicateSeasonIsInvalid()
    {
        var settings = new SeasonSettings();
        settings.Starts[1].Season = Season.Winter;
        Assert.NotNull(settings.Validate());
    }

    [Fact]
    public void NonexistentDayIsInvalid()
    {
        var settings = new SeasonSettings();
        settings.Starts[0].Month = 2;
        settings.Starts[0].Day = 30;
        Assert.NotNull(settings.Validate());
    }
}

public class DaylightAndTimeOfDayTests
{
    private static readonly TimeSpan Msk = TimeSpan.FromHours(3);
    private const double MoscowLat = 55.75, MoscowLon = 37.62;

    private static TimeOfDay At(int month, int day, int hour, int minute = 0) =>
        TimeOfDayCalculator.Get(
            new DateTimeOffset(2026, month, day, hour, minute, 0, Msk),
            MoscowLat, MoscowLon, new TimeOfDayOptions());

    [Fact]
    public void MoscowWinterSolsticeSunTimes()
    {
        var info = DaylightCalculator.Calculate(new DateOnly(2026, 12, 21), MoscowLat, MoscowLon, Msk);

        Assert.True(info.HasSunEvents);
        // Справочные значения: восход около 08:59, закат около 15:58 (допуск несколько минут).
        Assert.InRange(info.Sunrise!.Value.TimeOfDay.TotalMinutes, 8 * 60 + 50, 9 * 60 + 5);
        Assert.InRange(info.Sunset!.Value.TimeOfDay.TotalMinutes, 15 * 60 + 50, 16 * 60 + 5);
    }

    [Fact]
    public void PolarNightAndPolarDay()
    {
        var winter = DaylightCalculator.Calculate(new DateOnly(2026, 12, 17), 68.97, 33.08, Msk);
        var summer = DaylightCalculator.Calculate(new DateOnly(2026, 6, 21), 68.97, 33.08, Msk);

        Assert.True(winter.IsPolarNight);
        Assert.True(summer.IsPolarDay);
    }

    [Fact]
    public void WinterDay()
    {
        Assert.Equal(TimeOfDay.Night, At(12, 21, 3));
        Assert.Equal(TimeOfDay.Morning, At(12, 21, 9));
        Assert.Equal(TimeOfDay.Day, At(12, 21, 12));
        Assert.Equal(TimeOfDay.Evening, At(12, 21, 16, 30));
        Assert.Equal(TimeOfDay.Night, At(12, 21, 20));
    }

    [Fact]
    public void SummerEveningIsLongerAndLater()
    {
        Assert.Equal(TimeOfDay.Day, At(6, 21, 7));
        Assert.Equal(TimeOfDay.Day, At(6, 21, 17));
        Assert.Equal(TimeOfDay.Evening, At(6, 21, 21));
        Assert.Equal(TimeOfDay.Night, At(6, 21, 23));
    }

    [Fact]
    public void PolarRegionFallsBackToClock()
    {
        var noon = new DateTimeOffset(2026, 12, 17, 12, 0, 0, Msk);
        Assert.Equal(TimeOfDay.Day, TimeOfDayCalculator.Get(noon, 68.97, 33.08, new TimeOfDayOptions()));
    }
}

public class PlaceResolverTests
{
    private static Place MakePlace(string name, double lat, double lon, double radius = 10) =>
        new() { Name = name, Latitude = lat, Longitude = lon, RadiusKm = radius };

    [Fact]
    public void DistanceIsAboutRight()
    {
        // 0.1 градуса широты ≈ 11.1 км
        Assert.InRange(PlaceResolver.DistanceKm(47.0, 40.0, 47.1, 40.0), 11.0, 11.2);
    }

    [Fact]
    public void FindsPlaceInsideRadius()
    {
        var home = MakePlace("Дом", 47.0, 40.0, 5);
        Assert.Same(home, PlaceResolver.Find(new[] { home }, 47.01, 40.01));
    }

    [Fact]
    public void ReturnsNullOutsideRadius_NeighboursAreNotSubstituted()
    {
        var home = MakePlace("Дом", 47.0, 40.0, 5);
        Assert.Null(PlaceResolver.Find(new[] { home }, 47.2, 40.0));
    }

    [Fact]
    public void OverlappingPlacesPickRelativelyCloser()
    {
        var a = MakePlace("A", 47.000, 40.0);
        var b = MakePlace("B", 47.072, 40.0); // примерно в 8 км от A
        Assert.Same(b, PlaceResolver.Find(new[] { a, b }, 47.070, 40.0));
        Assert.Same(a, PlaceResolver.Find(new[] { a, b }, 47.002, 40.0));
    }
}
