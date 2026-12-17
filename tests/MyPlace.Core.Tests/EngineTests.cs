using System.Text.Json;
using MyPlace.Core.Engine;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Tests;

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
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private MediaItem AddPhoto(Place place, Action<MediaItem>? configure = null)
    {
        var item = new MediaItem { Kind = MediaKind.Photo, RelativePath = "t/" + Guid.NewGuid() + ".jpg" };
        item.PlaceIds.Add(place.Id);
        configure?.Invoke(item);
        string full = _library.FullPath(item)!;
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "x");
        _library.Data.Items.Add(item);
        return item;
    }

    private WallpaperEngine CreateEngine() =>
        new(_folder, _settings, _library, _location, _weather, _surface, () => _now, new Random(7));

    [Fact]
    public async Task ShowsFileOfCurrentPlaceOnly()
    {
        var mine = AddPhoto(_a);
        AddPhoto(_b);
        _location.Point = new GeoPoint(47.001, 40.001);

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal("A", engine.State.Place?.Name);
        Assert.Equal(LocationSource.Device, engine.State.Source);
        Assert.Equal(_library.FullPath(mine), _surface.Shown.Single());
    }

    [Fact]
    public async Task WithoutGpsUsesLastKnownLocation()
    {
        AddPhoto(_a);
        _settings.LastLocation = new LastKnownLocation { Latitude = 47.0, Longitude = 40.0, At = _now.AddDays(-1) };
        _location.Point = null;

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal(LocationSource.LastKnown, engine.State.Source);
        Assert.Equal("A", engine.State.Place?.Name);
        Assert.NotNull(engine.State.LocationNote);
    }

    [Fact]
    public async Task ManualPlaceOverridesGps()
    {
        AddPhoto(_a);
        var inB = AddPhoto(_b);
        _location.Point = new GeoPoint(47.0, 40.0);

        var engine = CreateEngine();
        await engine.StartAsync();
        await engine.SetManualPlaceAsync(_b.Id);

        Assert.Equal(LocationSource.Manual, engine.State.Source);
        Assert.Equal(_library.FullPath(inB), _surface.Shown.Last());
    }

    [Fact]
    public async Task OfflineWeatherDoesNotBreakAnything()
    {
        AddPhoto(_a);
        _location.Point = new GeoPoint(47.0, 40.0);
        _weather.Fail = true;

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Single(_surface.Shown);
        Assert.NotNull(engine.State.WeatherNote);
    }

    [Fact]
    public async Task WeatherIsFetchedOnceAndNotAgainWithinInterval()
    {
        AddPhoto(_a);
        _location.Point = new GeoPoint(47.0, 40.0);
        _weather.Result = new WeatherSnapshot { Conditions = { WeatherIds.Rain }, ObtainedAt = _now };

        var engine = CreateEngine();
        await engine.StartAsync();
        _now = _now.AddHours(5);
        await engine.TickAsync();
        await engine.RefreshAsync(); // кнопка «Обновить» — принудительно

        Assert.Equal(2, _weather.Calls);
        Assert.Contains(WeatherIds.Rain, engine.State.Weather!.Conditions);
    }

    [Fact]
    public async Task RainyFileIsChosenWhenItRains()
    {
        var dry = AddPhoto(_a, i => i.Weather.Add(WeatherIds.Clear));
        var rainy = AddPhoto(_a, i => i.Weather.Add(WeatherIds.Rain));
        _location.Point = new GeoPoint(47.0, 40.0);
        _weather.Result = new WeatherSnapshot { Conditions = { WeatherIds.Rain }, ObtainedAt = _now };

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal(_library.FullPath(rainy), _surface.Shown.Single());
        Assert.NotEqual(_library.FullPath(dry), _surface.Shown.Single());
    }

    [Fact]
    public async Task MovingToAnotherPlaceChangesWallpaperAfterLocationInterval()
    {
        AddPhoto(_a);
        var inB = AddPhoto(_b);
        _location.Point = new GeoPoint(47.0, 40.0);

        var engine = CreateEngine();
        await engine.StartAsync();
        Assert.Single(_surface.Shown);

        _location.Point = new GeoPoint(48.0, 41.0);
        _now = _now.AddMinutes(10);
        await engine.TickAsync();                       // интервал проверки (60 мин) ещё не прошёл
        Assert.Single(_surface.Shown);

        _now = _now.AddMinutes(60);
        await engine.TickAsync();
        Assert.Equal(2, _surface.Shown.Count);
        Assert.Equal(_library.FullPath(inB), _surface.Shown.Last());
    }

    [Fact]
    public async Task NoMatchingFilesKeepsCurrentWallpaper()
    {
        AddPhoto(_a);
        _location.Point = new GeoPoint(47.0, 40.0);

        var engine = CreateEngine();
        await engine.StartAsync();

        _location.Point = new GeoPoint(48.0, 41.0); // пункт B — файлов нет
        _now = _now.AddMinutes(61);
        await engine.TickAsync();

        Assert.Single(_surface.Shown);
        Assert.Equal(SelectionOutcome.NothingFound, engine.State.Outcome);
    }

    [Fact]
    public async Task PausedAndPinnedStopAutomaticChange()
    {
        AddPhoto(_a); AddPhoto(_a); AddPhoto(_a);
        _location.Point = new GeoPoint(47.0, 40.0);
        _settings.WallpaperChangeMinutes = 10;

        var engine = CreateEngine();
        await engine.StartAsync();
        _now = _now.AddMinutes(11);
        await engine.TickAsync();
        Assert.Equal(2, _surface.Shown.Count);          // смена по таймеру работает

        await engine.SetPausedAsync(true);
        _now = _now.AddMinutes(30);
        await engine.TickAsync();
        Assert.Equal(2, _surface.Shown.Count);          // на паузе — не меняется

        await engine.SetPausedAsync(false);
        await engine.PinAsync(engine.State.Current!.Id);
        int before = _surface.Shown.Count;
        _now = _now.AddMinutes(30);
        await engine.TickAsync();
        Assert.Equal(before, _surface.Shown.Count);     // закреплено — не меняется
    }

    [Fact]
    public async Task BrokenFileIsSkipped()
    {
        var broken = AddPhoto(_a);
        var good = AddPhoto(_a);
        _surface.FailPaths.Add(_library.FullPath(broken)!);
        _location.Point = new GeoPoint(47.0, 40.0);

        var engine = CreateEngine();
        await engine.StartAsync();

        Assert.Equal(good.Id, engine.State.Current?.Id);
    }

    private sealed class FakeLocation : ILocationProvider
    {
        public GeoPoint? Point { get; set; }
        public Task<GeoPoint?> GetLocationAsync(CancellationToken ct) => Task.FromResult(Point);
    }

    private sealed class FakeWeather : IWeatherProvider
    {
        public bool Fail { get; set; }
        public int Calls { get; private set; }
        public WeatherSnapshot? Result { get; set; } =
            new WeatherSnapshot { Conditions = { WeatherIds.Clear }, ObtainedAt = DateTimeOffset.Now };

        public Task<WeatherSnapshot?> GetWeatherAsync(double lat, double lon, CancellationToken ct)
        {
            Calls++;
            if (Fail) throw new HttpRequestException("offline");
            return Task.FromResult(Result == null ? null : new WeatherSnapshot
            {
                Conditions = Result.Conditions.ToList(),
                ObtainedAt = Result.ObtainedAt,
                Source = "test",
            });
        }
    }

    private sealed class FakeSurface : IWallpaperSurface
    {
        public List<string> Shown { get; } = new();
        public HashSet<string> FailPaths { get; } = new();
        public string ModeDescription => "test";
        public void Maintain() { }

        public Task<bool> ShowAsync(string fullPath, MediaKind kind)
        {
            if (FailPaths.Contains(fullPath)) return Task.FromResult(false);
            Shown.Add(fullPath);
            return Task.FromResult(true);
        }
    }
}

public class WeatherAndLibraryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "myplace-lib-" + Guid.NewGuid());

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void OpenMeteoMappingCoversMainCases()
    {
        Assert.Equal(new[] { WeatherIds.Clear }, OpenMeteoMapper.Map(0, 10, 2, 0, 0, 0));
        Assert.Contains(WeatherIds.Rain, OpenMeteoMapper.Map(63, 90, 3, 1.2, 0, 0));
        Assert.Contains(WeatherIds.Snow, OpenMeteoMapper.Map(73, 90, 3, 0, 0, 0.5));
        Assert.Contains(WeatherIds.Fog, OpenMeteoMapper.Map(45, 100, 1, 0, 0, 0));
        Assert.Contains(WeatherIds.Cloudy, OpenMeteoMapper.Map(3, 100, 1, 0, 0, 0));
        Assert.DoesNotContain(WeatherIds.Clear, OpenMeteoMapper.Map(3, 100, 1, 0, 0, 0));
        Assert.Contains(WeatherIds.Wind, OpenMeteoMapper.Map(1, 20, 12, 0, 0, 0));
    }

    [Fact]
    public void OpenMeteoResponseIsParsed()
    {
        const string json = """
            {"latitude":47.0,"current":{"time":"2026-12-17T12:00","temperature_2m":-3.5,
             "weather_code":71,"cloud_cover":100,"wind_speed_10m":4.2,"rain":0.0,"showers":0.0,"snowfall":0.3}}
            """;
        using var doc = JsonDocument.Parse(json);
        var snapshot = OpenMeteoWeatherProvider.Parse(doc, DateTimeOffset.Now)!;

        Assert.Equal(-3.5, snapshot.TemperatureC);
        Assert.Contains(WeatherIds.Snow, snapshot.Conditions);
        Assert.Contains(WeatherIds.Cloudy, snapshot.Conditions);
    }

    [Fact]
    public async Task FilesAreCopiedAndTaggedAndRemoved()
    {
        var folder = new DataFolder(Path.Combine(_dir, "data"));
        folder.EnsureCreated();
        var library = new LibraryService(folder);
        var place = library.AddPlace("Тест", 47, 40, 10);

        string source = Path.Combine(_dir, "photo.JPG");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(source, "data");
        string unsupported = Path.Combine(_dir, "notes.txt");
        File.WriteAllText(unsupported, "x");

        var tags = new MediaTags();
        tags.PlaceIds.Add(place.Id);
        tags.Seasons.Add(Season.Winter);
        var result = await library.AddFilesAsync(new[] { source, unsupported }, tags);

        Assert.Single(result.Added);
        Assert.Single(result.Skipped);
        var item = result.Added[0];
        Assert.Equal(MediaKind.Photo, item.Kind);
        Assert.True(File.Exists(library.FullPath(item)));
        Assert.True(File.Exists(source)); // оригинал не тронут
        Assert.Equal(place.Id, item.PlaceIds.Single());

        // Данные пережили перезапуск
        Assert.Single(new LibraryService(folder).Items);

        library.RemovePlace(place.Id);
        Assert.Empty(library.Items[0].PlaceIds);

        string stored = library.FullPath(item)!;
        library.Remove(new[] { item.Id });
        Assert.Empty(library.Items);
        Assert.False(File.Exists(stored));
    }

    [Fact]
    public void PathOutsideMediaFolderIsRejected()
    {
        var folder = new DataFolder(Path.Combine(_dir, "data2"));
        folder.EnsureCreated();
        var library = new LibraryService(folder);
        var evil = new MediaItem { RelativePath = "../settings.json" };
        Assert.Null(library.FullPath(evil));
    }

    [Fact]
    public void BackupContainsDataButNotOtherBackups()
    {
        var folder = new DataFolder(Path.Combine(_dir, "data3"));
        folder.EnsureCreated();
        folder.SaveSettings(new AppSettings());
        File.WriteAllText(Path.Combine(folder.MediaDir, "a.jpg"), "x");

        string first = BackupService.CreateBackup(folder);
        Thread.Sleep(1100);
        string second = BackupService.CreateBackup(folder);

        using var zip = System.IO.Compression.ZipFile.OpenRead(second);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("settings.json", names);
        Assert.Contains("media/a.jpg", names);
        Assert.DoesNotContain(names, n => n.StartsWith("backups/"));
        Assert.True(File.Exists(first));
    }
}
