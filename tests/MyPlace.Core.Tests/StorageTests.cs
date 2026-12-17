using MyPlace.Core.Models;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Tests;

public class StorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "myplace-tests-" + Guid.NewGuid());

    public StorageTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void DefaultSettingsMatchTheSpecification()
    {
        var s = new AppSettings();
        Assert.Equal("dark", s.Theme);
        Assert.Equal(60, s.LocationCheckMinutes);      // проверка местоположения раз в час
        Assert.Equal(24 * 60, s.WeatherCheckMinutes);  // погода — раз в день
        Assert.Null(s.Seasons.Validate());
    }

    [Fact]
    public void SettingsRoundTrip()
    {
        var folder = new DataFolder(_dir);
        folder.EnsureCreated();

        var settings = new AppSettings { Theme = "light", WallpaperChangeMinutes = 7 };
        settings.FallbackMediaIds.Add(Guid.NewGuid());
        folder.SaveSettings(settings);

        var loaded = folder.LoadSettings();
        Assert.Equal("light", loaded.Theme);
        Assert.Equal(7, loaded.WallpaperChangeMinutes);
        Assert.Equal(settings.FallbackMediaIds, loaded.FallbackMediaIds);
    }

    [Fact]
    public void LibraryRoundTripKeepsEnumsAndLists()
    {
        var folder = new DataFolder(_dir);
        folder.EnsureCreated();

        var place = new Place { Name = "Тест", Latitude = 47.1, Longitude = 40.2 };
        var item = new MediaItem { RelativePath = "a/b.mp4", Kind = MediaKind.Video };
        item.PlaceIds.Add(place.Id);
        item.Seasons.Add(Season.Autumn);
        item.TimesOfDay.Add(TimeOfDay.Evening);
        item.Weather.Add(WeatherIds.Fog);

        folder.SaveLibrary(new LibraryData { Places = { place }, Items = { item } });
        var loaded = folder.LoadLibrary();

        Assert.Equal("Тест", loaded.Places.Single().Name);
        var back = loaded.Items.Single();
        Assert.Equal(MediaKind.Video, back.Kind);
        Assert.Equal(new[] { Season.Autumn }, back.Seasons);
        Assert.Equal(new[] { TimeOfDay.Evening }, back.TimesOfDay);
        Assert.Equal(new[] { WeatherIds.Fog }, back.Weather);
        Assert.Equal(place.Id, back.PlaceIds.Single());
    }

    [Fact]
    public void CorruptFileFallsBackToBackupAndIsKept()
    {
        var folder = new DataFolder(_dir);
        folder.EnsureCreated();

        folder.SaveSettings(new AppSettings { Theme = "one" });
        folder.SaveSettings(new AppSettings { Theme = "two" }); // «one» уходит в .bak
        File.WriteAllText(folder.SettingsFile, "{ это не json");

        var loaded = folder.LoadSettings();

        Assert.Equal("one", loaded.Theme);
        Assert.True(File.Exists(folder.SettingsFile + ".corrupt"));
    }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        var folder = new DataFolder(_dir);
        Assert.Equal("dark", folder.LoadSettings().Theme);
        Assert.Empty(folder.LoadLibrary().Items);
    }
}
