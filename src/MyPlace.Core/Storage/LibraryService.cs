using System.Security.Cryptography;
using MyPlace.Core.Models;
using MyPlace.Core.Packs;

namespace MyPlace.Core.Storage;

public sealed class MediaCollection
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public override string ToString() => Name;
}

/// <summary>Личные отметки о файле из Pack (сам Pack их не содержит).</summary>
public sealed class ItemState
{
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;
    public bool Favorite { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTimeOffset? DeletedAt { get; set; }
    public List<string> Collections { get; set; } = new();
    public int ShowCount { get; set; }
    public DateTimeOffset? LastShown { get; set; }
    public long ShownSeconds { get; set; }
}

public sealed class HistoryEntry
{
    public string ItemId { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

/// <summary>Содержимое library.json.</summary>
public sealed class LibraryData
{
    public int SchemaVersion { get; set; } = 2;
    public List<Place> Places { get; set; } = new();
    public List<MediaItem> Items { get; set; } = new();
    public List<MediaCollection> Collections { get; set; } = new();
    public Dictionary<string, ItemState> PackStates { get; set; } = new();
    public List<HistoryEntry> History { get; set; } = new();
}

public sealed record AddFilesResult(IReadOnlyList<MediaItem> Added, IReadOnlyList<string> Unsupported, IReadOnlyList<string> Failed);

public sealed record PackImportResult(string PackName, int Added, IReadOnlyList<string> Foreign);

/// <summary>
/// Библиотека фотографий и видео. Файлы КОПИРУЮТСЯ в папку данных — оригиналы не изменяются.
/// </summary>
public sealed class LibraryService
{
    public const int HistoryLimit = 200;

    public static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp" };
    public static readonly string[] VideoExtensions = { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm" };

    private readonly DataFolder _folder;
    private readonly object _sync = new();
    private List<MediaItem> _packItems = new();
    private List<MediaItem>? _all;

    public LibraryData Data { get; }

    /// <summary>Праздники из настроек — нужны, чтобы записать их названия в .Text.</summary>
    public Func<IEnumerable<Holiday>> Holidays { get; set; } = () => Array.Empty<Holiday>();

    /// <summary>Посторонние файлы, найденные в папках Pack (они не используются и не запускаются).</summary>
    public List<string> ForeignPackFiles { get; } = new();

    /// <summary>Срабатывает после любого изменения библиотеки (уже сохранённого на диск).</summary>
    public event Action? Changed;

    public LibraryService(DataFolder folder)
    {
        _folder = folder;
        Data = JsonStore.LoadOrCreate<LibraryData>(folder.LibraryFile);
        Migrate();
        ScanPacks();
    }

    /// <summary>Все файлы, включая лежащие в корзине.</summary>
    public IReadOnlyList<MediaItem> All => _all ??= Data.Items.Concat(_packItems).ToList();
    public IReadOnlyList<MediaItem> Items => All.Where(i => !i.IsDeleted).ToList();
    public IReadOnlyList<MediaItem> Trash => All.Where(i => i.IsDeleted).ToList();
    public IReadOnlyList<Place> Places => Data.Places;
    public IReadOnlyList<MediaCollection> Collections => Data.Collections;

    public static MediaKind? DetectKind(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (PhotoExtensions.Contains(ext)) return MediaKind.Photo;
        if (VideoExtensions.Contains(ext)) return MediaKind.Video;
        return null;
    }

    public MediaItem? Find(string id) => All.FirstOrDefault(i => i.Id == id);
    public Place? FindPlace(Guid id) => Data.Places.FirstOrDefault(p => p.Id == id);
    private Place? FindPlace(string name) =>
        Data.Places.FirstOrDefault(p => string.Equals(p.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

    private string BaseDir(MediaItem item) => item.Pack == null ? _folder.MediaDir : Path.Combine(_folder.PacksDir, item.Pack);

    /// <summary>Полный путь к файлу. Null, если путь выходит за пределы своей папки.</summary>
    public string? FullPath(MediaItem item)
    {
        string root = Path.GetFullPath(BaseDir(item)) + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(Path.Combine(root, item.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    public string? TextPath(MediaItem item) =>
        item.Pack == null || FullPath(item) is not string path ? null : Path.ChangeExtension(path, ".Text");

    private void Migrate()
    {
        foreach (var item in Data.Items)
        {
            var c = item.Conditions ??= new Conditions();
            item.Collections ??= new();
            if (item.PlaceIds != null)
                c.Places.AddRange(item.PlaceIds.Select(id => Data.Places.FirstOrDefault(p => p.Id == id))
                    .Where(p => p != null).Select(p => PlaceSpec.From(p!)));
            if (item.Seasons != null) c.Seasons.AddRange(item.Seasons);
            if (item.Weather != null) c.Weather.AddRange(item.Weather);
            if (item.TimesOfDay != null) c.TimesOfDay.AddRange(item.TimesOfDay);
            item.PlaceIds = null;
            item.Seasons = null;
            item.Weather = null;
            item.TimesOfDay = null;
        }
        Data.SchemaVersion = 2;
    }

    public void Save()
    {
        lock (_sync)
        {
            foreach (var item in _packItems) Data.PackStates[item.Id] = StateOf(item);
            JsonStore.SaveAtomic(_folder.LibraryFile, Data);
        }
    }

    private void SaveAndNotify()
    {
        _all = null;
        Save();
        Changed?.Invoke();
    }

    private static ItemState StateOf(MediaItem i) => new()
    {
        AddedAt = i.AddedAt,
        Favorite = i.Favorite,
        Enabled = i.Enabled,
        DeletedAt = i.DeletedAt,
        Collections = i.Collections.ToList(),
        ShowCount = i.ShowCount,
        LastShown = i.LastShown,
        ShownSeconds = i.ShownSeconds,
    };

    public string NewId()
    {
        while (true)
        {
            string id = RandomNumberGenerator.GetInt32(100000, 1000000).ToString() +
                        RandomNumberGenerator.GetInt32(0, 1000000).ToString("000000");
            if (All.All(i => i.Id != id && Path.GetFileNameWithoutExtension(i.RelativePath) != id)) return id;
        }
    }

    // ---------- Добавление ----------

    public async Task<AddFilesResult> AddFilesAsync(
        IEnumerable<string> sourcePaths, PackInfo details,
        IProgress<(int Done, int Total)>? progress = null, CancellationToken cancellationToken = default)
    {
        var paths = sourcePaths.ToList();
        var added = new List<MediaItem>();
        var unsupported = new List<string>();
        var failed = new List<string>();
        _folder.EnsureCreated();

        int done = 0;
        foreach (var source in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var kind = DetectKind(source);
            if (kind == null) unsupported.Add(source);
            else
            {
                string id = NewId();
                while (added.Any(a => a.Id == id)) id = NewId();
                var item = new MediaItem
                {
                    Id = id,
                    Kind = kind.Value,
                    Title = !string.IsNullOrWhiteSpace(details.Title) && paths.Count == 1
                        ? details.Title : Path.GetFileNameWithoutExtension(source),
                    RelativePath = id + Path.GetExtension(source).ToLowerInvariant(),
                    Conditions = details.Conditions.Clone(),
                    Fit = details.Fit,
                    PosX = details.PosX,
                    PosY = details.PosY,
                };
                string target = FullPath(item)!;
                try
                {
                    await Task.Run(() => File.Copy(source, target, overwrite: false), cancellationToken);
                    added.Add(item);
                }
                catch (IOException) { failed.Add(source); }
                catch (UnauthorizedAccessException) { failed.Add(source); }
            }
            progress?.Report((++done, paths.Count));
        }

        if (added.Count > 0)
        {
            Data.Items.AddRange(added);
            SaveAndNotify();
        }
        return new AddFilesResult(added, unsupported, failed);
    }

    // ---------- Изменения ----------

    private List<MediaItem> Select(IEnumerable<string> ids)
    {
        var set = ids.ToHashSet();
        return All.Where(i => set.Contains(i.Id)).ToList();
    }

    private void WriteText(MediaItem item)
    {
        var path = TextPath(item);
        if (path == null) return;
        var info = File.Exists(path) ? PackText.Load(path) : new PackInfo();
        info.Title = item.Title;
        info.Conditions = item.Conditions;
        info.Fit = item.Fit;
        info.PosX = item.PosX;
        info.PosY = item.PosY;
        info.Warnings.Clear();
        PackText.Save(path, info, Holidays());
    }

    /// <summary>Меняет название, условия и отображение. title == null — названия не трогать.</summary>
    public void Edit(IEnumerable<string> ids, PackInfo details)
    {
        foreach (var item in Select(ids))
        {
            if (details.Title != null) item.Title = details.Title.Trim();
            item.Conditions = details.Conditions.Clone();
            item.Fit = details.Fit;
            item.PosX = details.PosX;
            item.PosY = details.PosY;
            WriteText(item);
        }
        SaveAndNotify();
    }

    public void SetFavorite(IEnumerable<string> ids, bool value) => Update(ids, i => i.Favorite = value);
    public void SetEnabled(IEnumerable<string> ids, bool value) => Update(ids, i => i.Enabled = value);
    public void MoveToTrash(IEnumerable<string> ids) => Update(ids, i => i.DeletedAt = DateTimeOffset.Now);
    public void Restore(IEnumerable<string> ids) => Update(ids, i => i.DeletedAt = null);

    private void Update(IEnumerable<string> ids, Action<MediaItem> change)
    {
        foreach (var item in Select(ids)) change(item);
        SaveAndNotify();
    }

    /// <summary>Удаляет копии файлов из папки программы. Ваши оригиналы не затрагиваются.</summary>
    public void DeleteForever(IEnumerable<string> ids)
    {
        foreach (var item in Select(ids))
        {
            foreach (var path in new[] { FullPath(item), TextPath(item) })
            {
                try { if (path != null && File.Exists(path)) File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Data.Items.Remove(item);
            _packItems.Remove(item);
            Data.PackStates.Remove(item.Id);
        }
        SaveAndNotify();
    }

    // ---------- Статистика и история ----------

    public void RecordShown(MediaItem item, DateTimeOffset at)
    {
        item.ShowCount++;
        item.LastShown = at;
        Data.History.Insert(0, new HistoryEntry { ItemId = item.Id, Title = item.DisplayTitle, At = at });
        if (Data.History.Count > HistoryLimit) Data.History.RemoveRange(HistoryLimit, Data.History.Count - HistoryLimit);
        Save();
    }

    public void AddShownTime(MediaItem item, TimeSpan time)
    {
        if (time <= TimeSpan.Zero) return;
        item.ShownSeconds += (long)Math.Min(time.TotalSeconds, 7 * 24 * 3600);
        Save();
    }

    public void ClearHistory()
    {
        Data.History.Clear();
        foreach (var item in All)
        {
            item.ShowCount = 0;
            item.ShownSeconds = 0;
            item.LastShown = null;
        }
        SaveAndNotify();
    }

    // ---------- Коллекции ----------

    public MediaCollection AddCollection(string name)
    {
        var existing = Data.Collections.FirstOrDefault(c => string.Equals(c.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing;
        var collection = new MediaCollection { Id = Guid.NewGuid().ToString("N"), Name = name.Trim() };
        Data.Collections.Add(collection);
        SaveAndNotify();
        return collection;
    }

    /// <summary>Удаляет коллекцию. Сами файлы остаются.</summary>
    public void RemoveCollection(string id)
    {
        Data.Collections.RemoveAll(c => c.Id == id);
        foreach (var item in All) item.Collections.Remove(id);
        SaveAndNotify();
    }

    public void SetMembership(IEnumerable<string> ids, string collectionId, bool member) => Update(ids, i =>
    {
        i.Collections.Remove(collectionId);
        if (member) i.Collections.Add(collectionId);
    });

    // ---------- Населённые пункты ----------

    public Place AddPlace(string name, double latitude, double longitude, double radiusKm)
    {
        var place = new Place { Name = name.Trim(), Latitude = latitude, Longitude = longitude, RadiusKm = radiusKm };
        Data.Places.Add(place);
        SaveAndNotify();
        return place;
    }

    /// <summary>Изменяет пункт и обновляет его во всех файлах.</summary>
    public void UpdatePlace(Place place, string name, double latitude, double longitude, double radiusKm)
    {
        string oldName = place.Name;
        place.Name = name.Trim();
        place.Latitude = latitude;
        place.Longitude = longitude;
        place.RadiusKm = radiusKm;
        ReplaceInItems(oldName, PlaceSpec.From(place));
        SaveAndNotify();
    }

    /// <summary>Удаляет пункт из списка. Файлы сохраняют привязку (координаты записаны в них самих).</summary>
    public void RemovePlace(Guid id)
    {
        var place = FindPlace(id);
        if (place == null) return;
        ReplaceInItems(place.Name, PlaceSpec.From(place));
        Data.Places.Remove(place);
        SaveAndNotify();
    }

    private void ReplaceInItems(string oldName, PlaceSpec fresh)
    {
        foreach (var item in All)
        {
            bool changed = false;
            var places = item.Conditions.Places;
            for (int i = 0; i < places.Count; i++)
            {
                if (!string.Equals(places[i].Name, oldName, StringComparison.OrdinalIgnoreCase)) continue;
                places[i] = fresh.Clone();
                changed = true;
            }
            if (changed) WriteText(item);
        }
    }

    // ---------- Pack ----------

    public IReadOnlyList<string> PackNames =>
        Directory.Exists(_folder.PacksDir)
            ? Directory.GetDirectories(_folder.PacksDir).Select(d => Path.GetFileName(d)!).OrderBy(n => n).ToList()
            : new List<string>();

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private void ScanPacks()
    {
        ForeignPackFiles.Clear();
        var items = new List<MediaItem>();
        foreach (var name in PackNames)
        {
            var dir = Path.Combine(_folder.PacksDir, name);
            if (IsLink(dir)) continue;
            var files = Directory.GetFiles(dir);
            foreach (var sub in Directory.GetDirectories(dir))
                ForeignPackFiles.Add(name + "/" + Path.GetFileName(sub) + "/");

            foreach (var file in files.OrderBy(f => f))
            {
                string fileName = Path.GetFileName(file);
                var kind = DetectKind(file);
                if (kind == null || IsLink(file))
                {
                    bool isText = fileName.EndsWith(".Text", StringComparison.OrdinalIgnoreCase) &&
                                  files.Any(f => f != file && DetectKind(f) != null &&
                                      Path.GetFileNameWithoutExtension(f).Equals(Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase));
                    if (!isText && !fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                        ForeignPackFiles.Add(name + "/" + fileName);
                    continue;
                }

                var item = new MediaItem
                {
                    Id = "pack:" + name + "/" + fileName,
                    Pack = name,
                    Kind = kind.Value,
                    RelativePath = fileName,
                };
                ReadText(item);
                if (Data.PackStates.TryGetValue(item.Id, out var state))
                {
                    item.AddedAt = state.AddedAt;
                    item.Favorite = state.Favorite;
                    item.Enabled = state.Enabled;
                    item.DeletedAt = state.DeletedAt;
                    item.Collections = state.Collections.ToList();
                    item.ShowCount = state.ShowCount;
                    item.LastShown = state.LastShown;
                    item.ShownSeconds = state.ShownSeconds;
                }
                items.Add(item);
            }
        }
        _packItems = items;
        _all = null;
    }

    private void ReadText(MediaItem item)
    {
        item.Title = Path.GetFileNameWithoutExtension(item.RelativePath);
        var path = TextPath(item);
        if (path == null || !File.Exists(path)) return;
        try
        {
            var info = PackText.Load(path);
            if (!string.IsNullOrWhiteSpace(info.Title)) item.Title = info.Title;
            item.Conditions = info.Conditions;
            item.Fit = info.Fit;
            item.PosX = info.PosX;
            item.PosY = info.PosY;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // .Text не читается — не показываем файл «где попало».
            item.Conditions.Invalid.Add(Category.Location);
        }
    }

    /// <summary>Перечитывает папку Packs (после ручных изменений в ней или в .Text).</summary>
    public void ReloadPacks()
    {
        Save();
        ScanPacks();
        SaveAndNotify();
    }

    /// <summary>Копирует из папки только фото, видео и их .Text. Ничего не запускается.</summary>
    public PackImportResult ImportPack(string sourceDir)
    {
        sourceDir = Path.GetFullPath(sourceDir);
        var files = Directory.GetFiles(sourceDir);
        var media = files.Where(f => DetectKind(f) != null && !IsLink(f)).ToList();
        if (media.Count == 0) throw new InvalidOperationException("В этой папке нет поддерживаемых фото и видео.");

        string baseName = new DirectoryInfo(sourceDir).Name.Trim().Trim('.', ':', '\\', '/');
        if (baseName.Length == 0) baseName = "Pack";
        string name = baseName;
        for (int n = 2; Directory.Exists(Path.Combine(_folder.PacksDir, name)); n++) name = baseName + " (" + n + ")";
        string target = Path.Combine(_folder.PacksDir, name);
        Directory.CreateDirectory(target);

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var copiedTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in media)
        {
            string stem = Path.GetFileNameWithoutExtension(file);
            var text = files.FirstOrDefault(f =>
                f.EndsWith(".Text", StringComparison.OrdinalIgnoreCase) && !IsLink(f) &&
                Path.GetFileNameWithoutExtension(f).Equals(stem, StringComparison.OrdinalIgnoreCase));

            // У каждого файла должен быть свой номер и свой .Text.
            string id = stem;
            bool numbered = stem.Length >= 6 && stem.All(char.IsDigit);
            if ((!numbered && text == null) || !used.Add(id))
            {
                do id = NewId(); while (!used.Add(id));
            }
            File.Copy(file, Path.Combine(target, id + Path.GetExtension(file).ToLowerInvariant()));
            var textTarget = Path.Combine(target, id + ".Text");
            if (text != null)
            {
                File.Copy(text, textTarget, overwrite: true);
                copiedTexts.Add(text);
            }
            else PackText.Save(textTarget, new PackInfo { Title = stem }, Holidays());
        }

        var foreign = files.Where(f => !media.Contains(f) && !copiedTexts.Contains(f))
            .Select(f => Path.GetFileName(f)!)
            .Concat(Directory.GetDirectories(sourceDir).Select(d => Path.GetFileName(d) + "/"))
            .Where(f => !f.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            .ToList();

        ScanPacks();
        SaveAndNotify();
        return new PackImportResult(name, media.Count, foreign);
    }

    /// <summary>Удаляет Pack из программы (копию в папке данных).</summary>
    public void RemovePack(string name)
    {
        if (!PackNames.Contains(name)) return;
        Directory.Delete(Path.Combine(_folder.PacksDir, name), true);
        string prefix = "pack:" + name + "/";
        foreach (var key in Data.PackStates.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            Data.PackStates.Remove(key);
        _packItems.RemoveAll(i => i.Pack == name);
        ScanPacks();
        SaveAndNotify();
    }

    /// <summary>Создаёт из выбранных файлов обычную папку-Pack, которую можно передать другу.</summary>
    public int ExportPack(IEnumerable<string> ids, string targetDir)
    {
        var items = Select(ids);
        Directory.CreateDirectory(targetDir);
        if (Directory.EnumerateFileSystemEntries(targetDir).Any())
            throw new InvalidOperationException("Выберите пустую папку.");

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var item in items)
        {
            var source = FullPath(item);
            if (source == null || !File.Exists(source)) continue;
            string id = Path.GetFileNameWithoutExtension(item.RelativePath);
            if (!(id.Length >= 6 && id.All(char.IsDigit)) || !used.Add(id))
            {
                do id = NewId(); while (!used.Add(id));
            }
            File.Copy(source, Path.Combine(targetDir, id + Path.GetExtension(source).ToLowerInvariant()));
            PackText.Save(Path.Combine(targetDir, id + ".Text"), new PackInfo
            {
                Title = item.Title,
                Conditions = Portable(item.Conditions),
                Fit = item.Fit,
                PosX = item.PosX,
                PosY = item.PosY,
            }, Holidays());
            count++;
        }
        return count;
    }

    /// <summary>Готовит условия для другого компьютера: свежие координаты пунктов и даты своих праздников.</summary>
    private Conditions Portable(Conditions source)
    {
        var copy = source.Clone();
        for (int i = 0; i < copy.Places.Count; i++)
        {
            var own = FindPlace(copy.Places[i].Name);
            if (own != null) copy.Places[i] = PlaceSpec.From(own);
        }
        var holidays = Holidays().ToList();
        copy.Holidays = copy.Holidays
            .Select(h => holidays.FirstOrDefault(x => x.Id == h) is { IsBuiltIn: false, Range: not null } own ? own.Range.ToString() : h)
            .ToList();
        return copy;
    }
}
