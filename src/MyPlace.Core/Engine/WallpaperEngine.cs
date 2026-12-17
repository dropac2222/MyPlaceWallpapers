using MyPlace.Core.Context;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Engine;

public enum LocationSource { None, Device, LastKnown, Manual }

/// <summary>Что сейчас известно программе. Интерфейс только читает это состояние.</summary>
public sealed class EngineState
{
    public Place? Place { get; set; }
    public LocationSource Source { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public Season Season { get; set; }
    public TimeOfDay TimeOfDay { get; set; }
    public WeatherSnapshot? Weather { get; set; }

    public MediaItem? Current { get; set; }
    public SelectionOutcome? Outcome { get; set; }
    public bool Paused { get; set; }
    public bool Pinned { get; set; }

    public DateTimeOffset? LastLocationCheck { get; set; }
    public DateTimeOffset? LastWeatherCheck { get; set; }
    public DateTimeOffset? LastWallpaperChange { get; set; }

    /// <summary>Пояснения для пользователя (null — всё в порядке).</summary>
    public string? LocationNote { get; set; }
    public string? WeatherNote { get; set; }
    public string? WallpaperNote { get; set; }
}

/// <summary>
/// Главный «мозг» программы: раз в 30 секунд (и после пробуждения компьютера) вызывается TickAsync,
/// который по МЕТКАМ ВРЕМЕНИ решает, пора ли проверять местоположение, погоду и менять обои.
/// Поэтому после сна компьютера ничего не перепроверяется, пока не пройдёт заданный интервал.
/// Все методы выполняются по очереди (не одновременно).
/// </summary>
public sealed class WallpaperEngine
{
    private static readonly TimeSpan WeatherRetryAfterFailure = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan WeatherMaxAge = TimeSpan.FromHours(48);
    private const double WeatherRefetchDistanceKm = 15;

    private readonly DataFolder _folder;
    private readonly ILocationProvider _location;
    private readonly IWeatherProvider _weather;
    private readonly IWallpaperSurface _surface;
    private readonly Func<DateTimeOffset> _now;
    private readonly Random _random;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private bool _placeKnown;
    private Guid? _lastPlaceId;
    private DateTimeOffset _lastWeatherAttempt = DateTimeOffset.MinValue;

    public AppSettings Settings { get; }
    public LibraryService Library { get; }
    public EngineState State { get; } = new();
    public IWallpaperSurface Surface => _surface;

    /// <summary>Разрешено ли сейчас видео (например, запрет при работе от батареи). Задаёт приложение.</summary>
    public Func<bool> VideoAllowedNow { get; set; } = () => true;

    /// <summary>Активные события от аддонов (обычно пусто).</summary>
    public IReadOnlyCollection<string> ActiveTags { get; set; } = Array.Empty<string>();

    public event Action? StateChanged;

    public WallpaperEngine(
        DataFolder folder, AppSettings settings, LibraryService library,
        ILocationProvider location, IWeatherProvider weather, IWallpaperSurface surface,
        Func<DateTimeOffset>? now = null, Random? random = null)
    {
        _folder = folder;
        Settings = settings;
        Library = library;
        _location = location;
        _weather = weather;
        _surface = surface;
        _now = now ?? (() => DateTimeOffset.Now);
        _random = random ?? new Random();
        State.Weather = settings.LastWeather;
        State.LastWeatherCheck = settings.LastWeather?.ObtainedAt;
    }

    // ---------- Действия, которые вызывает приложение ----------

    /// <summary>Первый запуск: определяем место, погоду, время и показываем обои.</summary>
    public Task StartAsync() => RunLockedAsync(async () =>
    {
        await UpdateLocationAsync();
        await UpdateWeatherAsync(false);
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Вызывается по таймеру и после пробуждения компьютера.</summary>
    public async Task TickAsync()
    {
        if (!await _gate.WaitAsync(0)) return; // предыдущая проверка ещё идёт
        try
        {
            var now = _now();
            if (State.LastLocationCheck == null ||
                now - State.LastLocationCheck.Value >= Minutes(Settings.LocationCheckMinutes))
                await UpdateLocationAsync();

            await UpdateWeatherAsync(false);
            UpdateClock();
            _surface.Maintain();
            await ApplyAutoAsync();
        }
        catch (Exception ex)
        {
            State.WallpaperNote = "Ошибка при проверке: " + ex.Message;
        }
        finally
        {
            _gate.Release();
        }
        Raise();
    }

    /// <summary>Кнопка «Обновить»: принудительно проверяет местоположение и погоду.</summary>
    public Task RefreshAsync() => RunLockedAsync(async () =>
    {
        await UpdateLocationAsync();
        await UpdateWeatherAsync(true);
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Кнопка «Следующие обои». Снимает закрепление.</summary>
    public Task NextAsync() => RunLockedAsync(async () =>
    {
        Settings.PinnedMediaId = null;
        SaveSettings();
        UpdateClock();
        await SelectAndShowAsync(excludeCurrent: true);
    });

    /// <summary>Закрепить файл (id) или открепить (null).</summary>
    public Task PinAsync(Guid? id) => RunLockedAsync(async () =>
    {
        Settings.PinnedMediaId = id;
        SaveSettings();
        if (id.HasValue)
        {
            var item = Library.Find(id.Value);
            if (item != null) await TryShowAsync(item);
        }
    });

    public Task SetPausedAsync(bool paused) => RunLockedAsync(() =>
    {
        Settings.AutoChangePaused = paused;
        SaveSettings();
        return Task.CompletedTask;
    });

    /// <summary>Выбрать населённый пункт вручную (null — определять автоматически).</summary>
    public Task SetManualPlaceAsync(Guid? placeId) => RunLockedAsync(async () =>
    {
        Settings.ManualPlaceId = placeId;
        SaveSettings();
        await UpdateLocationAsync();
        await UpdateWeatherAsync(false);
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Настройки изменены в окне настроек.</summary>
    public Task SettingsChangedAsync() => RunLockedAsync(async () =>
    {
        SaveSettings();
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Библиотека изменена (добавлены, удалены или отредактированы файлы).</summary>
    public Task LibraryChangedAsync() => RunLockedAsync(async () =>
    {
        if (State.Current != null && Library.Find(State.Current.Id) == null)
            State.Current = null; // файл удалили — нужно подобрать другой
        UpdateClock();
        await ApplyAutoAsync();
    });

    // ---------- Внутренняя кухня ----------

    private async Task RunLockedAsync(Func<Task> body)
    {
        await _gate.WaitAsync();
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            State.WallpaperNote = "Ошибка: " + ex.Message;
        }
        finally
        {
            _gate.Release();
        }
        Raise();
    }

    private void Raise()
    {
        State.Paused = Settings.AutoChangePaused;
        State.Pinned = Settings.PinnedMediaId.HasValue;
        StateChanged?.Invoke();
    }

    private static TimeSpan Minutes(int minutes) => TimeSpan.FromMinutes(Math.Max(1, minutes));

    private void SaveSettings()
    {
        try { _folder.SaveSettings(Settings); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task UpdateLocationAsync()
    {
        var now = _now();
        State.LastLocationCheck = now;
        State.LocationNote = null;

        // 1. Выбранный вручную пункт
        if (Settings.ManualPlaceId is Guid manualId)
        {
            var manual = Library.FindPlace(manualId);
            if (manual != null)
            {
                State.Source = LocationSource.Manual;
                State.Place = manual;
                State.Latitude = manual.Latitude;
                State.Longitude = manual.Longitude;
                return;
            }
            Settings.ManualPlaceId = null; // пункт удалён
            SaveSettings();
        }

        // 2. Служба геолокации
        GeoPoint? point = null;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            point = await _location.GetLocationAsync(cts.Token);
        }
        catch (Exception)
        {
            // нет разрешения / нет GPS — используем последнее известное
        }

        if (point != null)
        {
            Settings.LastLocation = new LastKnownLocation
            {
                Latitude = point.Value.Latitude,
                Longitude = point.Value.Longitude,
                At = now,
            };
            SaveSettings();
            State.Source = LocationSource.Device;
        }
        else if (Settings.LastLocation != null)
        {
            State.Source = LocationSource.LastKnown;
            State.LocationNote = "Геолокация недоступна — используется последнее известное местоположение от " +
                                 Settings.LastLocation.At.LocalDateTime.ToString("dd.MM HH:mm") + ".";
        }
        else
        {
            State.Source = LocationSource.None;
            State.LocationNote = "Местоположение неизвестно. Включите службы геолокации Windows или выберите пункт вручную.";
        }

        var last = Settings.LastLocation;
        State.Latitude = last?.Latitude;
        State.Longitude = last?.Longitude;
        State.Place = last == null ? null : PlaceResolver.Find(Library.Places, last.Latitude, last.Longitude);
    }

    private async Task UpdateWeatherAsync(bool force)
    {
        State.Weather = Settings.LastWeather;

        if (!Settings.WeatherEnabled)
        {
            State.WeatherNote = "Погода отключена в настройках.";
            return;
        }
        if (State.Latitude is not double lat || State.Longitude is not double lon)
        {
            State.WeatherNote = "Местоположение неизвестно — погода не запрашивалась.";
            return;
        }

        var now = _now();
        var cached = Settings.LastWeather;
        bool stale = cached == null || now - cached.ObtainedAt >= Minutes(Settings.WeatherCheckMinutes);
        bool moved = cached?.Latitude is double cl && cached.Longitude is double cn &&
                     PlaceResolver.DistanceKm(lat, lon, cl, cn) > WeatherRefetchDistanceKm;
        bool mayTry = force || now - _lastWeatherAttempt >= WeatherRetryAfterFailure;

        if (!(force || ((stale || moved) && mayTry)))
            return;

        _lastWeatherAttempt = now;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var fresh = await _weather.GetWeatherAsync(lat, lon, cts.Token);
            if (fresh == null) throw new InvalidOperationException("пустой ответ");

            fresh.Latitude = lat;
            fresh.Longitude = lon;
            Settings.LastWeather = fresh;
            SaveSettings();
            State.Weather = fresh;
            State.LastWeatherCheck = now;
            State.WeatherNote = null;
        }
        catch (Exception)
        {
            State.WeatherNote = cached == null
                ? "Нет связи — погода неизвестна. Обои подбираются по сезону и времени суток."
                : "Нет связи — используется сохранённая погода от " + cached.ObtainedAt.LocalDateTime.ToString("dd.MM HH:mm") + ".";
        }
    }

    private void UpdateClock()
    {
        var now = _now();
        try
        {
            State.Season = SeasonCalculator.GetSeason(DateOnly.FromDateTime(now.DateTime), Settings.Seasons);
        }
        catch (ArgumentException)
        {
            State.Season = SeasonCalculator.GetSeason(DateOnly.FromDateTime(now.DateTime), new SeasonSettings());
        }

        State.TimeOfDay = State.Latitude is double lat && State.Longitude is double lon
            ? TimeOfDayCalculator.Get(now, lat, lon, Settings.TimeOfDayRules)
            : TimeOfDayCalculator.ByClock(now);
    }

    private WallpaperContext BuildContext()
    {
        var weather = State.Weather;
        IReadOnlyCollection<string> conditions =
            weather != null && _now() - weather.ObtainedAt <= WeatherMaxAge
                ? weather.Conditions
                : Array.Empty<string>();

        return new WallpaperContext(State.Place?.Id, State.Season, State.TimeOfDay, conditions, ActiveTags);
    }

    /// <summary>Решает, нужно ли сейчас менять обои, и меняет.</summary>
    private async Task ApplyAutoAsync()
    {
        var now = _now();
        bool placeChanged = _placeKnown && State.Place?.Id != _lastPlaceId;
        _lastPlaceId = State.Place?.Id;
        _placeKnown = true;

        // Закреплённые обои — никакой автоматической смены.
        if (Settings.PinnedMediaId is Guid pinId)
        {
            var pinned = Library.Find(pinId);
            if (pinned != null)
            {
                if (State.Current?.Id != pinId) await TryShowAsync(pinned);
                return;
            }
            Settings.PinnedMediaId = null; // закреплённый файл удалён
            SaveSettings();
        }

        bool paused = Settings.AutoChangePaused;
        bool timerDue = !paused && now - (State.LastWallpaperChange ?? DateTimeOffset.MinValue)
                        >= Minutes(Settings.WallpaperChangeMinutes);
        bool due = State.Current == null || (placeChanged && !paused) || timerDue;
        if (!due) return;

        await SelectAndShowAsync(excludeCurrent: State.Current != null && !placeChanged);
    }

    private async Task<bool> SelectAndShowAsync(bool excludeCurrent)
    {
        var context = BuildContext();
        var failed = new HashSet<Guid>();

        for (int attempt = 0; attempt < 5; attempt++)
        {
            var sel = Settings.Selection;
            var options = new SelectionOptions
            {
                VideoEnabled = sel.VideoEnabled,
                PhotosOnly = sel.PhotosOnly || !VideoAllowedNow(),
                PhotoPriority = sel.PhotoPriority,
                StrictSeason = sel.StrictSeason,
                StrictWeather = sel.StrictWeather,
                StrictTimeOfDay = sel.StrictTimeOfDay,
            };

            var candidates = Library.Items.Where(i => !failed.Contains(i.Id)).ToList();
            var result = WallpaperSelector.Select(candidates, context, options,
                Settings.FallbackMediaIds, _random, excludeCurrent ? State.Current?.Id : null);
            State.Outcome = result.Outcome;

            if (result.Item == null)
            {
                State.WallpaperNote = State.Current == null
                    ? "Для текущих условий нет подходящих файлов. Добавьте фотографии или задайте резервные обои."
                    : "Для текущих условий нет подходящих файлов — оставлены прежние обои.";
                return false;
            }

            if (await TryShowAsync(result.Item))
                return true;

            failed.Add(result.Item.Id);
        }
        return false;
    }

    private async Task<bool> TryShowAsync(MediaItem item)
    {
        var path = Library.FullPath(item);
        if (path == null || !File.Exists(path))
        {
            State.WallpaperNote = "Файл «" + (item.Title ?? item.RelativePath) + "» не найден в папке данных.";
            return false;
        }

        bool ok;
        try { ok = await _surface.ShowAsync(path, item.Kind); }
        catch (Exception) { ok = false; }

        if (!ok)
        {
            State.WallpaperNote = "Не удалось открыть «" + (item.Title ?? item.RelativePath) + "».";
            return false;
        }

        State.Current = item;
        State.LastWallpaperChange = _now();
        State.WallpaperNote = null;
        return true;
    }
}
