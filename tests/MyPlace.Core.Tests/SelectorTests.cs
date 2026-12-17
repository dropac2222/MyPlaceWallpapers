using MyPlace.Core.Models;
using MyPlace.Core.Selection;

namespace MyPlace.Core.Tests;

public class SelectorTests
{
    private static readonly Guid Home = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static MediaItem Item(
        MediaKind kind = MediaKind.Photo,
        Guid? place = null,
        Season? season = null,
        string? weather = null,
        TimeOfDay? time = null,
        string? tag = null)
    {
        var item = new MediaItem { Kind = kind, RelativePath = Guid.NewGuid() + ".jpg" };
        if (place.HasValue) item.PlaceIds.Add(place.Value);
        if (season.HasValue) item.Seasons.Add(season.Value);
        if (weather != null) item.Weather.Add(weather);
        if (time.HasValue) item.TimesOfDay.Add(time.Value);
        if (tag != null) item.Tags.Add(tag);
        return item;
    }

    private static WallpaperContext Context(
        Guid? place = null,
        Season season = Season.Winter,
        TimeOfDay time = TimeOfDay.Day,
        string[]? weather = null,
        string[]? tags = null) =>
        new(place ?? Home, season, time, weather ?? Array.Empty<string>(), tags ?? Array.Empty<string>());

    private static SelectionResult Run(
        IReadOnlyCollection<MediaItem> library,
        WallpaperContext context,
        SelectionOptions? options = null,
        IReadOnlyCollection<Guid>? fallback = null,
        Guid? exclude = null) =>
        WallpaperSelector.Select(library, context, options ?? new SelectionOptions(),
            fallback ?? Array.Empty<Guid>(), new Random(1), exclude);

    [Fact]
    public void OtherPlaceIsNeverUsed()
    {
        var result = Run(new[] { Item(place: Other) }, Context());
        Assert.Equal(SelectionOutcome.NothingFound, result.Outcome);
        Assert.Null(result.Item);
    }

    [Fact]
    public void UnknownCurrentPlaceUsesOnlyUnboundFiles()
    {
        var bound = Item(place: Home);
        var unbound = Item();
        var ctx = new WallpaperContext(null, Season.Winter, TimeOfDay.Day, Array.Empty<string>(), Array.Empty<string>());
        Assert.Same(unbound, Run(new[] { bound, unbound }, ctx).Item);
    }

    [Fact]
    public void FileCanBelongToSeveralPlaces()
    {
        var item = Item(place: Other);
        item.PlaceIds.Add(Home);
        Assert.Same(item, Run(new[] { item }, Context()).Item);
    }

    [Fact]
    public void SeasonBeatsWeather()
    {
        var winterDry = Item(place: Home, season: Season.Winter, weather: WeatherIds.Clear);
        var summerRain = Item(place: Home, season: Season.Summer, weather: WeatherIds.Rain);
        var ctx = Context(season: Season.Winter, weather: new[] { WeatherIds.Rain });

        for (int i = 0; i < 10; i++)
            Assert.Same(winterDry, Run(new[] { winterDry, summerRain }, ctx).Item);
    }

    [Fact]
    public void ExactMatchBeatsUnrestricted()
    {
        var rainy = Item(place: Home, weather: WeatherIds.Rain);
        var any = Item(place: Home);
        var ctx = Context(weather: new[] { WeatherIds.Rain });
        Assert.Same(rainy, Run(new[] { any, rainy }, ctx).Item);
    }

    [Fact]
    public void EveningPreferredInTheEvening()
    {
        var evening = Item(place: Home, time: TimeOfDay.Evening);
        var morning = Item(place: Home, time: TimeOfDay.Morning);
        Assert.Same(evening, Run(new[] { morning, evening }, Context(time: TimeOfDay.Evening)).Item);
    }

    [Fact]
    public void MismatchIsUsedOnlyWhenNotStrict()
    {
        var summer = Item(place: Home, season: Season.Summer);

        Assert.Equal(SelectionOutcome.Matched, Run(new[] { summer }, Context(season: Season.Winter)).Outcome);

        var strict = new SelectionOptions { StrictSeason = true };
        Assert.Equal(SelectionOutcome.NothingFound, Run(new[] { summer }, Context(season: Season.Winter), strict).Outcome);
    }

    [Fact]
    public void FallbackIsUsedWhenNothingMatches()
    {
        var fallback = Item(place: Other); // резервные обои могут быть из любого места
        var result = Run(new[] { fallback }, Context(), fallback: new[] { fallback.Id });

        Assert.Equal(SelectionOutcome.Fallback, result.Outcome);
        Assert.Same(fallback, result.Item);
    }

    [Fact]
    public void PhotoPriorityDecidesBetweenEqualPhotoAndVideo()
    {
        var photo = Item(MediaKind.Photo, place: Home);
        var video = Item(MediaKind.Video, place: Home);
        var library = new[] { photo, video };

        Assert.Same(photo, Run(library, Context(), new SelectionOptions { PhotoPriority = 1.0 }).Item);
        Assert.Same(video, Run(library, Context(), new SelectionOptions { PhotoPriority = 0.0 }).Item);
    }

    [Fact]
    public void VideoCanBeDisabled()
    {
        var video = Item(MediaKind.Video, place: Home);
        Assert.Equal(SelectionOutcome.NothingFound,
            Run(new[] { video }, Context(), new SelectionOptions { VideoEnabled = false }).Outcome);
        Assert.Equal(SelectionOutcome.NothingFound,
            Run(new[] { video }, Context(), new SelectionOptions { PhotosOnly = true }).Outcome);
    }

    [Fact]
    public void EventFilesAppearOnlyDuringTheEvent()
    {
        var newYear = Item(place: Home, tag: "newyear");
        var normal = Item(place: Home);

        Assert.Same(normal, Run(new[] { newYear, normal }, Context()).Item);
        Assert.Same(newYear, Run(new[] { newYear, normal }, Context(tags: new[] { "newyear" })).Item);
    }

    [Fact]
    public void NextWallpaperDoesNotRepeatCurrentWhenThereIsChoice()
    {
        var a = Item(place: Home);
        var b = Item(place: Home);

        for (int i = 0; i < 20; i++)
            Assert.Same(b, Run(new[] { a, b }, Context(), exclude: a.Id).Item);

        // Если файл единственный — показываем его же.
        Assert.Same(a, Run(new[] { a }, Context(), exclude: a.Id).Item);
    }
}
