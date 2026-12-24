using MyPlace.Core.Context;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Engine;

public enum LocationSource { None, Device, LastKnown, Manual }

/// <summary>Виды уведомлений (каждый можно отключить).</summary>
public enum Notice { WallpaperChanged, WeatherUnavailable, LocationUnavailable, UnsupportedFile, NothingMatches, AddonFailed }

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
    /// <summary>Праздники, действующие сегодня (названия для показа).</summary>
    public List<string> Holidays { get; set; } = new();

    public MediaItem? Current { get; set; }
    public SelectionOutcome? Outcome { get; set; }
    public bool Paused { get; set; }
    public bool Pinned { get; set; }

    public DateTimeOffset? LastLocationCheck { get; set; }
    public DateTimeOffset? LastWeatherCheck { get; set; }
    public DateTimeOffset? LastWallpaperChange { get; set; }

    public string? LocationNote { get; set; }
    public string? WeatherNote { get; set; }
    public string? WallpaperNote { get; set; }
}

/// <summary>
/// Главный «мозг»: раз в 30 секунд (и после пробуждения) вызывается TickAsync, который по меткам времени
/// решает, пора ли проверять местоположение, погоду и менять обои. Методы выполняются по очереди.
/// </summary>
public sealed class WallpaperEngine
{
    private static readonly TimeSpan WeatherRetryAfterFailure = TimeSpan.FromMinutes(15);
    private const double WeatherRefetchDistanceKm = 15;

    private readonly DataFolder _folder;
    private readonly ILocationProvider _location;
    private readonly IWeatherProvider _weather;
    private readonly IWallpaperSurface _surface;
    private readonly Func<DateTimeOffset> _now;
    private readonly Random _random;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private DateTimeOffset _lastWeatherAttempt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastEventsCheck = DateTimeOffset.MinValue;
    private IReadOnlyCollection<string> _events = Array.Empty<string>();
    private string _shownSignature = "";
    private string _shownPath = "";
    private DisplayOptions _shownDisplay;
    private DateTimeOffset? _shownSince;
    private bool _nothingNotified, _weatherNotified, _locationNotified;

    public AppSettings Settings { get; }
    public LibraryService Library { get; }
    public EngineState State { get; } = new();

    /// <summary>Разрешено ли сейчас видео (например, запрет при работе от батареи). Задаёт приложение.</summary>
    public Func<bool> VideoAllowedNow { get; set; } = () => true;

    /// <summary>События дополнений.</summary>
    public IEventSource? Events { get; set; }

    public event Action? StateChanged;
    public event Action<Notice, string>? Notified;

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
        Library.Holidays = () => Settings.Holidays;
        State.Weather = settings.LastWeather;
        State.LastWeatherCheck = settings.LastWeather?.ObtainedAt;
    }

    // ---------- Действия, которые вызывает приложение ----------

    public Task StartAsync() => RunLockedAsync(async () =>
    {
        await UpdateEverythingAsync(false);
        await ApplyAutoAsync();
    });

    /// <summary>Вызывается по таймеру и после пробуждения компьютера.</summary>
    public async Task TickAsync()
    {
        if (!await _gate.WaitAsync(0)) return; // предыдущая проверка ещё идёт
        try
        {
            var now = _now();
            if (State.LastLocationCheck == null || now - State.LastLocationCheck.Value >= Minutes(Settings.LocationCheckMinutes))
                await UpdateLocationAsync();
            await UpdateWeatherAsync(false);
            await UpdateEventsAsync(false);
            UpdateClock();
            _surface.Maintain();
            await ApplyAutoAsync();
        }
        catch (Exception ex)
        {
            State.WallpaperNote = L.F("Ошибка при проверке: {0}", ex.Message);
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
        await UpdateEverythingAsync(true);
        await ApplyAutoAsync();
    });

    /// <summary>Кнопка «Следующие обои». Снимает закрепление.</summary>
    public Task NextAsync() => RunLockedAsync(async () =>
    {
        Settings.PinnedMediaId = null;
        SaveSettings();
        UpdateClock();

        var context = BuildContext();
        var options = EffectiveOptions();
        var matching = WallpaperSelector.Matching(Library.Items, context, options);
        var source = matching.Count > 0 ? matching : FallbackPool(options);
        var others = source.Where(i => i.Id != State.Current?.Id).ToList();
        if (others.Count == 0 && source.Count > 0 && State.Current != null)
        {
            State.WallpaperNote = L.T("Других подходящих файлов сейчас нет.");
            return;
        }
        if (source.Count == 0)
        {
            ShowNothing();
            return;
        }
        var pool = matching.Count > 0 ? WallpaperSelector.TopTier(others, options) : others;
        await ShowFromAsync(pool, options, matching.Count > 0 ? SelectionOutcome.Matched : SelectionOutcome.Fallback, context);
    });

    /// <summary>Закрепить файл (id) или открепить (null).</summary>
    public Task PinAsync(string? id) => RunLockedAsync(async () =>
    {
        Settings.PinnedMediaId = id;
        SaveSettings();
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Показать конкретный файл прямо сейчас (из библиотеки или истории). Он будет закреплён.</summary>
    public Task ShowNowAsync(string id) => PinAsync(id);

    public Task SetPausedAsync(bool paused) => RunLockedAsync(async () =>
    {
        Settings.AutoChangePaused = paused;
        SaveSettings();
        if (!paused) await ApplyAutoAsync();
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
        await UpdateLocationAsync();
        await UpdateWeatherAsync(false);
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Библиотека изменена.</summary>
    public Task LibraryChangedAsync() => RunLockedAsync(async () =>
    {
        State.Place = State.Latitude is double lat && State.Longitude is double lon
            ? PlaceResolver.Find(Library.Places, lat, lon)
            : null;
        if (Settings.ManualPlaceId is Guid manual) State.Place = Library.FindPlace(manual) ?? State.Place;
        UpdateClock();
        await ApplyAutoAsync();
    });

    /// <summary>Сообщить о файле неподдерживаемого формата.</summary>
    public void ReportUnsupported(IReadOnlyCollection<string> files)
    {
        if (files.Count == 0) return;
        Notified?.Invoke(Notice.UnsupportedFile,
            L.F("Формат не поддерживается: {0}", string.Join(", ", files.Take(3).Select(Path.GetFileName))));
    }

    public void ReportAddonFailure(string message) => Notified?.Invoke(Notice.AddonFailed, message);

    /// <summary>Перед выходом: досчитать время показа.</summary>
    public void Flush()
    {
        try { AccountShownTime(); }
        catch (Exception) { }
    }

    public WallpaperContext BuildContext()
    {
        var now = _now();
        var weather = State.Weather;
        var maxAge = TimeSpan.FromMinutes(Math.Max(180, Settings.WeatherCheckMinutes * 2));
        IReadOnlyCollection<string> conditions =
            Settings.WeatherEnabled && weather != null && now - weather.ObtainedAt <= maxAge
                ? weather.Conditions
                : Array.Empty<string>();

        var date = DateOnly.FromDateTime(now.DateTime);
        var holidays = HolidayCalculator.Active(date, Settings.Holidays, Settings.Easter);
        holidays.AddRange(_events);

        return new WallpaperContext
        {
            Now = now,
            CurrentPlace = State.Place,
            Latitude = State.Latitude,
            Longitude = State.Longitude,
            UserPlaces = Library.Places,
            Season = State.Season,
            TimeOfDay = State.TimeOfDay,
            Weather = conditions,
            Holidays = holidays,
        };
    }

    public SelectionOptions EffectiveOptions()
    {
        var options = Settings.Selection.Clone();
        options.PhotosOnly |= !VideoAllowedNow();
        return options;
    }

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
            State.WallpaperNote = L.F("Ошибка: {0}", ex.Message);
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
        State.Pinned = Settings.PinnedMediaId != null;
        StateChanged?.Invoke();
    }

    private static TimeSpan Minutes(int minutes) => TimeSpan.FromMinutes(Math.Max(1, minutes));

    private void SaveSettings()
    {
        try { _folder.SaveSettings(Settings); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task UpdateEverythingAsync(bool force)
    {
        await UpdateLocationAsync();
        await UpdateWeatherAsync(force);
        await UpdateEventsAsync(force);
        UpdateClock();
    }

    private async Task UpdateEventsAsync(bool force)
    {
        if (Events == null) return;
        var now = _now();
        if (!force && now - _lastEventsCheck < TimeSpan.FromMinutes(30) && now.Date == _lastEventsCheck.Date) return;
        _lastEventsCheck = now;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            _events = await Events.GetEventsAsync(now, cts.Token);
        }
        catch (Exception)
        {
            _events = Array.Empty<string>(); // сбой дополнения не мешает программе
        }
    }

    private async Task UpdateLocationAsync()
    {
        var now = _now();
        State.LastLocationCheck = now;
        State.LocationNote = null;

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

        GeoPoint? point = null;
        if (Settings.LocationEnabled)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                point = await _location.GetLocationAsync(cts.Token);
            }
            catch (Exception)
            {
                // нет разрешения / нет GPS — используем последнее известное
            }
        }

        if (point != null)
        {
            // Точный адрес не нужен: храним с точностью около километра.
            Settings.LastLocation = new LastKnownLocation
            {
                Latitude = Math.Round(point.Value.Latitude, 2),
                Longitude = Math.Round(point.Value.Longitude, 2),
                At = now,
            };
            SaveSettings();
            State.Source = LocationSource.Device;
            _locationNotified = false;
        }
        else if (Settings.LastLocation != null)
        {
            State.Source = LocationSource.LastKnown;
            State.LocationNote = L.F(
                Settings.LocationEnabled
                    ? "Геолокация недоступна — используется последнее известное местоположение от {0}."
                    : "Геолокация отключена — используется последнее известное местоположение от {0}.",
                Settings.LastLocation.At.LocalDateTime.ToString("dd.MM HH:mm"));
        }
        else
        {
            State.Source = LocationSource.None;
            State.LocationNote = L.T("Местоположение неизвестно. Включите службы геолокации Windows или выберите пункт вручную.");
        }

        if (Settings.LocationEnabled && point == null && !_locationNotified)
        {
            _locationNotified = true;
            Notified?.Invoke(Notice.LocationUnavailable, L.T("Местоположение недоступно."));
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
            State.WeatherNote = L.T("Погода отключена в настройках.");
            return;
        }
        if (State.Latitude is not double lat || State.Longitude is not double lon)
        {
            State.WeatherNote = L.T("Местоположение неизвестно — погода не запрашивалась.");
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
            if (fresh == null) throw new InvalidOperationException("empty");

            fresh.Latitude = lat;
            fresh.Longitude = lon;
            Settings.LastWeather = fresh;
            SaveSettings();
            State.Weather = fresh;
            State.LastWeatherCheck = now;
            State.WeatherNote = null;
            _weatherNotified = false;
        }
        catch (Exception)
        {
            State.WeatherNote = cached == null
                ? L.T("Нет связи — погода неизвестна. Файлы с условием погоды пока не показываются.")
                : L.F("Нет связи — последняя погода получена {0}.", cached.ObtainedAt.LocalDateTime.ToString("dd.MM HH:mm"));
            if (!_weatherNotified)
            {
                _weatherNotified = true;
                Notified?.Invoke(Notice.WeatherUnavailable, L.T("Погода недоступна."));
            }
        }
    }

    private void UpdateClock()
    {
        var now = _now();
        var date = DateOnly.FromDateTime(now.DateTime);
        try { State.Season = SeasonCalculator.GetSeason(date, Settings.Seasons); }
        catch (ArgumentException) { State.Season = SeasonCalculator.GetSeason(date, new SeasonSettings()); }

        State.TimeOfDay = TimeOfDayCalculator.Current(now, State.Latitude, State.Longitude, Settings.TimeOfDayRules);
        State.Holidays = Settings.Holidays
            .Where(h => HolidayCalculator.IsActive(h, date, Settings.Easter))
            .Select(Names.HolidayName)
            .Concat(_events)
            .ToList();
    }

    private static string Signature(WallpaperContext c) =>
        c.CurrentPlace?.Id + "|" + c.Season + "|" + c.TimeOfDay + "|" +
        string.Join(",", c.Weather.OrderBy(w => w)) + "|" + string.Join(",", c.Holidays.OrderBy(h => h));

    private List<MediaItem> FallbackPool(SelectionOptions options) =>
        Library.Items.Where(i => Settings.FallbackMediaIds.Contains(i.Id) && WallpaperSelector.Usable(i, options)).ToList();

    private DisplayOptions DisplayFor(MediaItem item) => new(
        item.Fit ?? Settings.Fit,
        item.PosX ?? Settings.PosX,
        item.PosY ?? Settings.PosY,
        Settings.Crossfade ? 1300 : 0);

    /// <summary>Решает, нужно ли сейчас менять обои, и меняет.</summary>
    private async Task ApplyAutoAsync()
    {
        var now = _now();
        var context = BuildContext();
        var options = EffectiveOptions();

        if (State.Current != null) State.Current = Library.Find(State.Current.Id); // мог быть перечитан или удалён
        var current = State.Current;

        // Закреплённые обои — никакой автоматической смены.
        if (Settings.PinnedMediaId is string pinId)
        {
            var pinned = Library.Find(pinId);
            if (pinned != null && !pinned.IsDeleted)
            {
                if (current?.Id != pinId || NeedsRedisplay(pinned))
                    await TryShowAsync(pinned, context);
                return;
            }
            Settings.PinnedMediaId = null; // закреплённый файл удалён
            SaveSettings();
        }

        bool paused = Settings.AutoChangePaused;
        bool usable = current != null && !current.IsDeleted && current.Enabled;

        if (paused && usable)
        {
            if (NeedsRedisplay(current!)) await TryShowAsync(current!, context);
            return;
        }
        if (paused && current == null && Library.Data.History.Count > 0)
        {
            var previous = Library.Find(Library.Data.History[0].ItemId);
            if (previous != null && !previous.IsDeleted && await TryShowAsync(previous, context)) return;
        }

        var matching = WallpaperSelector.Matching(Library.Items, context, options);
        var allowed = matching.Count > 0 ? matching : FallbackPool(options);
        if (allowed.Count == 0)
        {
            ShowNothing();
            return;
        }

        var outcome = matching.Count > 0 ? SelectionOutcome.Matched : SelectionOutcome.Fallback;
        var pool = matching.Count > 0 ? WallpaperSelector.TopTier(matching, options) : allowed;
        bool stillValid = usable && allowed.Any(i => i.Id == current!.Id) &&
                          (_shownSignature == Signature(context) || pool.Any(i => i.Id == current!.Id));
        bool timerDue = now - (State.LastWallpaperChange ?? DateTimeOffset.MinValue) >= Minutes(Settings.WallpaperChangeMinutes);

        if (stillValid && !timerDue)
        {
            State.Outcome = outcome;
            State.WallpaperNote = null;
            _nothingNotified = false;
            if (NeedsRedisplay(current!)) await TryShowAsync(current!, context);
            return;
        }

        await ShowFromAsync(pool, options, outcome, context);
    }

    private bool NeedsRedisplay(MediaItem item) =>
        Library.FullPath(item) != _shownPath || DisplayFor(item) != _shownDisplay;

    private void ShowNothing()
    {
        State.Outcome = SelectionOutcome.NothingFound;
        bool keep = Settings.NoMatch == NoMatchBehavior.KeepPrevious &&
                    State.Current is { IsDeleted: false, Enabled: true };
        if (keep)
        {
            State.WallpaperNote = L.T("Для текущих условий нет подходящих файлов — оставлены прежние обои.");
        }
        else
        {
            AccountShownTime();
            State.Current = null;
            _shownPath = "";
            _surface.Clear();
            State.WallpaperNote = L.T("Для текущих условий нет подходящих файлов — видны обычные обои Windows.");
        }

        if (!_nothingNotified && Library.Items.Count > 0)
        {
            _nothingNotified = true;
            Notified?.Invoke(Notice.NothingMatches, L.T("Нет материалов, подходящих под текущие условия."));
        }
    }

    private async Task ShowFromAsync(List<MediaItem> pool, SelectionOptions options, SelectionOutcome outcome, WallpaperContext context)
    {
        var candidates = pool.ToList();
        for (int attempt = 0; attempt < 5 && candidates.Count > 0; attempt++)
        {
            var pick = WallpaperSelector.Pick(candidates, options, _random, State.Current?.Id);
            if (pick == null) return;

            if (pick.Id == State.Current?.Id && !NeedsRedisplay(pick))
            {
                // Подходит только тот, что уже показан.
                State.Outcome = outcome;
                State.LastWallpaperChange = _now();
                _shownSignature = Signature(context);
                return;
            }

            if (await TryShowAsync(pick, context))
            {
                State.Outcome = outcome;
                _nothingNotified = false;
                return;
            }
            candidates.Remove(pick);
        }
    }

    private void AccountShownTime()
    {
        if (State.Current != null && _shownSince is DateTimeOffset since)
            Library.AddShownTime(State.Current, _now() - since);
        _shownSince = null;
    }

    private async Task<bool> TryShowAsync(MediaItem item, WallpaperContext context)
    {
        var path = Library.FullPath(item);
        if (path == null || !File.Exists(path))
        {
            State.WallpaperNote = L.F("Файл «{0}» не найден в папке данных.", item.DisplayTitle);
            return false;
        }

        var display = DisplayFor(item);
        bool ok;
        try { ok = await _surface.ShowAsync(path, item.Kind, display); }
        catch (Exception) { ok = false; }

        if (!ok)
        {
            State.WallpaperNote = L.F("Не удалось открыть «{0}». Возможно, формат не поддерживается этим компьютером.", item.DisplayTitle);
            return false;
        }

        bool changed = State.Current?.Id != item.Id;
        if (changed) AccountShownTime();
        State.Current = item;
        _shownPath = path;
        _shownDisplay = display;
        _shownSignature = Signature(context);
        State.WallpaperNote = null;
        if (changed)
        {
            _shownSince = _now();
            State.LastWallpaperChange = _now();
            Library.RecordShown(item, _now());
            Notified?.Invoke(Notice.WallpaperChanged, L.F("Обои изменены: {0}", item.DisplayTitle));
        }
        return true;
    }
}
