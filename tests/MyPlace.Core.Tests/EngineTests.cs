using System.Text.Json;
using MyPlace.Core.Engine;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Tests;

internal sealed class FakeLocation : ILocationProvider
{
    public GeoPoint? Point;
    public int Calls;
    public Task<GeoPoint?> GetLocationAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Point);
    }
}

internal sealed class FakeWeather : IWeatherProvider
{
    public List<string> Conditions = new() { "clear" };
    public bool Fail;
    public Task<WeatherSnapshot?> GetWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        if (Fail) throw new HttpRequestException("offline");
        return Task.FromResult<WeatherSnapshot?>(new WeatherSnapshot { Conditions = Conditions.ToList(), ObtainedAt = Now() });
    }
    public Func<DateTimeOffset> Now = () => DateTimeOffset.Now;
}

internal sealed class FakeSurface : IWallpaperSurface
{
    public readonly List<string> Shown = new();
    public int Cleared;
    public Task<bool> ShowAsync(string fullPath, MediaKind kind, DisplayOptions display)
    {
        Shown.Add(fullPath);
        return Task.FromResult(true);
    }
    public void Clear() => Cleared++;
    public void Maintain() { }
}

public class EngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "myplace-engine-" + Guid.NewGuid());
    private readonly DataFolder _folder;
    private readonly LibraryService _library;
    private readonly AppSettings _settings = new();
    private readonly FakeLocation _location = new();
    private readonly FakeWeather _weather = new();
    private readonly FakeSurface _surface = new();
    private DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.FromHours(2));

    private readonly Place _a = new() { Name = "A", Latitude = 47.000, Longitude = 40.000, RadiusKm = 10 };
    private readonly Place _b = new() { Name = "B", Latitude = 48.000, Longitude = 41.000, RadiusKm = 10 };

    public EngineTests()
    {
        _folder = new DataFolder(_dir);
        _folder.EnsureCreated();
        _library = new LibraryService(_folder);
        _library.Data.Places.Add(_a);
        _library.Data.Places.Add(_b);
        _weather.Now = () => _now;
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private MediaItem Add(Action<Conditions>? configure = null)
    {
        string id = _library.NewId();
        var item = new MediaItem { Id = id, Kind = MediaKind.Photo, RelativePath = id + ".jpg" };
        configure?.Invoke(item.Conditions);
        File.WriteAllText(_library.FullPath(item)!, "x");
        _library.Data.Items.Add(item);
        _library.Save();
        _library.ClearHistory(); // сбрасывает кеш списка
        return item;
    }

    private MediaItem AddAt(Place place) => Add(c => c.Places.Add(PlaceSpec.From(place)));

    private WallpaperEngine CreateEngine() =>
        new(_folder, _settings, _library, _location, _weather, _surface, () => _now, new Random(7));

    [Fact]
    public async Task ShowsFileOfCurrentPlaceOnly()
    {
        var mine = AddAt(_a);
        AddAt(_b);
        _location.Point = new GeoPoint(47.001, 40.001);

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal("A", engine.State.Place?.Name);
        Assert.Equal(LocationSource.Device, engine.State.Source);
        Assert.Equal(_library.FullPath(mine), _surface.Shown.Single());
        Assert.Equal(1, mine.ShowCount);
    }

    [Fact]
    public async Task DisabledGpsIsNeverAsked()
    {
        _settings.LocationEnabled = false;
        var engine = CreateEngine();
        await engine.StartAsync();
        Assert.Equal(0, _location.Calls);
        Assert.Equal(LocationSource.None, engine.State.Source);
    }

    [Fact]
    public async Task WithoutGpsUsesLastKnownLocation()
    {
        AddAt(_a);
        _settings.LastLocation = new LastKnownLocation { Latitude = 47.0, Longitude = 40.0, At = _now.AddDays(-1) };

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal(LocationSource.LastKnown, engine.State.Source);
        Assert.Equal("A", engine.State.Place?.Name);
        Assert.NotNull(engine.State.LocationNote);
    }

    [Fact]
    public async Task NothingMatchesShowsWindowsWallpaper()
    {
        AddAt(_b);
        _location.Point = new GeoPoint(47.0, 40.0);
        var engine = CreateEngine();
        var notices = new List<Notice>();
        engine.Notified += (n, _) => notices.Add(n);

        await engine.StartAsync();
        await engine.TickAsync();

        Assert.Empty(_surface.Shown);
        Assert.Null(engine.State.Current);
        Assert.Equal(SelectionOutcome.NothingFound, engine.State.Outcome);
        Assert.Single(notices, Notice.NothingMatches);
    }

    [Fact]
    public async Task FallbackIsUsedWhenNothingMatches()
    {
        var other = AddAt(_b);
        _settings.FallbackMediaIds.Add(other.Id);
        _location.Point = new GeoPoint(47.0, 40.0);
        var engine = CreateEngine();
        await engine.StartAsync();
        Assert.Equal(SelectionOutcome.Fallback, engine.State.Outcome);
        Assert.Equal(other.Id, engine.State.Current?.Id);
    }

    [Fact]
    public async Task WeatherChangeSwitchesImmediately()
    {
        var snow = Add(c => c.Weather.Add("snow"));
        var clear = Add(c => c.Weather.Add("clear"));
        _location.Point = new GeoPoint(47.0, 40.0);
        var engine = CreateEngine();

        await engine.StartAsync();
        Assert.Equal(clear.Id, engine.State.Current?.Id);

        _weather.Conditions = new() { "snow" };
        _settings.WallpaperChangeMinutes = 600;
        _now = _now.AddMinutes(61);
        await engine.TickAsync();
        Assert.Equal(snow.Id, engine.State.Current?.Id);
    }

    [Fact]
    public async Task OfflineKeepsWorkingAndNotifiesOnce()
    {
        var plain = Add();
        Add(c => c.Weather.Add("rain"));
        _weather.Fail = true;
        _location.Point = new GeoPoint(47.0, 40.0);
        var engine = CreateEngine();
        var notices = new List<Notice>();
        engine.Notified += (n, _) => notices.Add(n);

        await engine.StartAsync();
        _now = _now.AddHours(1);
        await engine.TickAsync();

        Assert.Equal(plain.Id, engine.State.Current?.Id);
        Assert.NotNull(engine.State.WeatherNote);
        Assert.Single(notices, Notice.WeatherUnavailable);
    }

    [Fact]
    public async Task TimerRotatesAndPauseStops()
    {
        Add();
        Add();
        var engine = CreateEngine();
        await engine.StartAsync();
        var first = engine.State.Current!.Id;

        _now = _now.AddMinutes(31);
        await engine.TickAsync();
        Assert.NotEqual(first, engine.State.Current!.Id);

        await engine.SetPausedAsync(true);
        var paused = engine.State.Current.Id;
        _now = _now.AddHours(5);
        await engine.TickAsync();
        Assert.Equal(paused, engine.State.Current!.Id);

        await engine.NextAsync();
        Assert.NotEqual(paused, engine.State.Current!.Id);
    }

    [Fact]
    public async Task PinnedStaysAndDeletedPinIsReleased()
    {
        Add();
        var pinned = Add(c => c.Seasons.Add(Season.Summer));
        var engine = CreateEngine();
        await engine.StartAsync();
        await engine.PinAsync(pinned.Id);
        _now = _now.AddHours(3);
        await engine.TickAsync();
        Assert.Equal(pinned.Id, engine.State.Current?.Id);

        _library.MoveToTrash(new[] { pinned.Id });
        await engine.LibraryChangedAsync();
        Assert.Null(_settings.PinnedMediaId);
        Assert.NotEqual(pinned.Id, engine.State.Current?.Id);
    }

    [Fact]
    public async Task HolidayFileAppearsOnlyOnHoliday()
    {
        var holiday = Add(c => c.Holidays.Add(Holiday.Christmas));
        var plain = Add();
        var engine = CreateEngine();
        await engine.StartAsync();
        Assert.Equal(plain.Id, engine.State.Current?.Id);

        _now = new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.FromHours(2));
        await engine.TickAsync();
        Assert.Equal(holiday.Id, engine.State.Current?.Id);
    }
}

public class SettingsTests
{
    [Fact]
    public void OldSettingsAreUpgraded()
    {
        var old = JsonSerializer.Deserialize<AppSettings>(
            "{\"theme\":\"light\",\"weatherCheckMinutes\":1440}", JsonStore.Options)!;
        old.SchemaVersion = 1;
        old.Normalize();
        Assert.Equal("white", old.Theme);
        Assert.Equal(60, old.WeatherCheckMinutes);
        Assert.Equal(4, old.Holidays.Count);
    }
}

public class HolidayTests
{
    [Theory]
    [InlineData(2025, 4, 20, 4, 20)]
    [InlineData(2026, 4, 12, 4, 5)]
    [InlineData(2027, 5, 2, 3, 28)]
    public void EasterDates(int year, int om, int od, int wm, int wd)
    {
        Assert.Equal(new DateOnly(year, om, od), Context.HolidayCalculator.OrthodoxEaster(year));
        Assert.Equal(new DateOnly(year, wm, wd), Context.HolidayCalculator.WesternEaster(year));
    }

    [Fact]
    public void NewYearRangeAndOneTimeEvent()
    {
        var newYear = Holiday.CreateDefault()[0];
        Assert.True(Context.HolidayCalculator.IsActive(newYear, new DateOnly(2027, 1, 1), EasterKind.Orthodox));
        Assert.False(Context.HolidayCalculator.IsActive(newYear, new DateOnly(2027, 1, 3), EasterKind.Orthodox));

        var once = new Holiday { Id = "x", Name = "X", Range = new DateRange(30, 12, 2, 1), Year = 2026 };
        Assert.True(Context.HolidayCalculator.IsActive(once, new DateOnly(2027, 1, 1), EasterKind.Orthodox));
        Assert.False(Context.HolidayCalculator.IsActive(once, new DateOnly(2028, 1, 1), EasterKind.Orthodox));
    }
}

public class OpenMeteoTests
{
    [Fact]
    public void ThunderstormIsRecognized()
    {
        var list = OpenMeteoMapper.Map(95, 90, 3, 1, 0, 0);
        Assert.Contains(WeatherIds.Storm, list);
        Assert.Contains(WeatherIds.Rain, list);
        Assert.DoesNotContain(WeatherIds.Clear, list);
    }

    [Fact]
    public void ClearSky() => Assert.Equal(new[] { WeatherIds.Clear }, OpenMeteoMapper.Map(0, 10, 2, 0, 0, 0));
}
