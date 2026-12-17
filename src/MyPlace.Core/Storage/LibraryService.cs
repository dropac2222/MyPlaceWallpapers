using MyPlace.Core.Models;

namespace MyPlace.Core.Storage;

/// <summary>Набор параметров, который пользователь задаёт файлу (пустой список = «любое значение»).</summary>
public sealed class MediaTags
{
    public List<Guid> PlaceIds { get; set; } = new();
    public List<Season> Seasons { get; set; } = new();
    public List<string> Weather { get; set; } = new();
    public List<TimeOfDay> TimesOfDay { get; set; } = new();

    public void ApplyTo(MediaItem item)
    {
        item.PlaceIds = PlaceIds.Distinct().ToList();
        item.Seasons = Seasons.Distinct().ToList();
        item.Weather = Weather.Distinct().ToList();
        item.TimesOfDay = TimesOfDay.Distinct().ToList();
    }

    public static MediaTags From(MediaItem item) => new()
    {
        PlaceIds = item.PlaceIds.ToList(),
        Seasons = item.Seasons.ToList(),
        Weather = item.Weather.ToList(),
        TimesOfDay = item.TimesOfDay.ToList(),
    };
}

public sealed record AddFilesResult(IReadOnlyList<MediaItem> Added, IReadOnlyList<string> Skipped);

/// <summary>
/// Библиотека фотографий и видео. Файлы КОПИРУЮТСЯ в папку media, поэтому всю папку данных
/// можно перенести на другой компьютер простым копированием.
/// </summary>
public sealed class LibraryService
{
    public static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp" };
    public static readonly string[] VideoExtensions = { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm" };

    private readonly DataFolder _folder;

    public LibraryData Data { get; }
    public IReadOnlyList<MediaItem> Items => Data.Items;
    public IReadOnlyList<Place> Places => Data.Places;

    /// <summary>Срабатывает после любого изменения библиотеки (уже сохранённого на диск).</summary>
    public event Action? Changed;

    public LibraryService(DataFolder folder)
    {
        _folder = folder;
        Data = folder.LoadLibrary();
    }

    public static MediaKind? DetectKind(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (PhotoExtensions.Contains(ext)) return MediaKind.Photo;
        if (VideoExtensions.Contains(ext)) return MediaKind.Video;
        return null;
    }

    public MediaItem? Find(Guid id) => Data.Items.FirstOrDefault(i => i.Id == id);
    public Place? FindPlace(Guid id) => Data.Places.FirstOrDefault(p => p.Id == id);

    /// <summary>Полный путь к файлу. Возвращает null, если путь в библиотеке выходит за пределы папки media.</summary>
    public string? FullPath(MediaItem item)
    {
        string root = Path.GetFullPath(_folder.MediaDir) + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(Path.Combine(_folder.MediaDir, item.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    public async Task<AddFilesResult> AddFilesAsync(
        IEnumerable<string> sourcePaths, MediaTags tags,
        IProgress<(int Done, int Total)>? progress = null, CancellationToken cancellationToken = default)
    {
        var paths = sourcePaths.ToList();
        var added = new List<MediaItem>();
        var skipped = new List<string>();
        _folder.EnsureCreated();

        int done = 0;
        foreach (var source in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var kind = DetectKind(source);
            if (kind == null || !File.Exists(source))
            {
                skipped.Add(source);
            }
            else
            {
                var item = new MediaItem { Kind = kind.Value, Title = Path.GetFileNameWithoutExtension(source) };
                string sub = DateTime.Now.ToString("yyyy-MM");
                string fileName = item.Id.ToString("N")[..8] + "-" + SafeName(Path.GetFileName(source));
                item.RelativePath = sub + "/" + fileName;
                tags.ApplyTo(item);

                string target = FullPath(item)!;
                try
                {
                    await Task.Run(() =>
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        File.Copy(source, target, overwrite: false);
                    }, cancellationToken);
                    added.Add(item);
                }
                catch (IOException) { skipped.Add(source); }
                catch (UnauthorizedAccessException) { skipped.Add(source); }
            }
            progress?.Report((++done, paths.Count));
        }

        if (added.Count > 0)
        {
            Data.Items.AddRange(added);
            Save();
        }
        return new AddFilesResult(added, skipped);
    }

    /// <summary>Заменяет параметры у перечисленных файлов.</summary>
    public void ApplyTags(IEnumerable<Guid> ids, MediaTags tags)
    {
        var set = ids.ToHashSet();
        foreach (var item in Data.Items.Where(i => set.Contains(i.Id)))
            tags.ApplyTo(item);
        Save();
    }

    public void Remove(IEnumerable<Guid> ids, bool deleteFiles = true)
    {
        var set = ids.ToHashSet();
        foreach (var item in Data.Items.Where(i => set.Contains(i.Id)).ToList())
        {
            if (deleteFiles)
            {
                var path = FullPath(item);
                try { if (path != null && File.Exists(path)) File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Data.Items.Remove(item);
        }
        Save();
    }

    public Place AddPlace(string name, double latitude, double longitude, double radiusKm)
    {
        var place = new Place { Name = name.Trim(), Latitude = latitude, Longitude = longitude, RadiusKm = radiusKm };
        Data.Places.Add(place);
        Save();
        return place;
    }

    public void UpdatePlace(Place place)
    {
        place.Name = place.Name.Trim();
        Save();
    }

    /// <summary>Удаляет пункт и убирает его из параметров файлов (файлы остаются, но «привязка» к пункту пропадает).</summary>
    public void RemovePlace(Guid id)
    {
        Data.Places.RemoveAll(p => p.Id == id);
        foreach (var item in Data.Items)
            item.PlaceIds.RemoveAll(p => p == id);
        Save();
    }

    private void Save()
    {
        _folder.SaveLibrary(Data);
        Changed?.Invoke();
    }

    private static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        if (cleaned.Length > 80)
        {
            string ext = Path.GetExtension(cleaned);
            cleaned = cleaned[..(80 - ext.Length)] + ext;
        }
        return cleaned;
    }
}
