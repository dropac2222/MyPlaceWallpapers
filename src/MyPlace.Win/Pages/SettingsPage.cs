using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MyPlace.Core;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Dialogs;
using MyPlace.Win.Platform;
using MyPlace.Win.UI;
using WinForms = System.Windows.Forms;

namespace MyPlace.Win.Pages;

public sealed class SettingsPage : UserControl
{
    public const int SectionCount = 10;
    private static int _section;

    private readonly AppHost _host;
    private readonly ContentControl _content = new() { IsTabStop = false };

    private AppSettings S => _host.Settings;
    private Window? Owner => Window.GetWindow(this);

    public SettingsPage(AppHost host)
    {
        _host = host;

        string[] names =
        {
            L.T("Внешний вид"), L.T("Обои"), L.T("Местоположение"), L.T("Погода"), L.T("Автоматическая смена"),
            L.T("Уведомления"), L.T("Библиотека"), L.T("Конфиденциальность"), L.T("Дополнения"), L.T("Общие"),
        };
        var menu = new StackPanel { Width = 210, Margin = new Thickness(20, 28, 0, 20) };
        menu.Children.Add(Ui.Title(L.T("Настройки")));
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var item = new RadioButton { Content = names[i], GroupName = "settings", IsChecked = i == _section };
            item.SetResourceReference(StyleProperty, "Nav");
            item.Checked += (_, _) => Show(index);
            menu.Children.Add(item);
        }

        var root = new DockPanel();
        var side = new ScrollViewer { Content = menu, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(side, Dock.Left);
        root.Children.Add(side);
        root.Children.Add(_content);
        Content = root;
        Show(_section);
    }

    public void Show(int section)
    {
        _section = section;
        UIElement?[] cards = section switch
        {
            0 => Appearance(), 1 => Wallpapers(), 2 => Location(), 3 => Weather(), 4 => AutoChange(),
            5 => Notifications(), 6 => Library(), 7 => Privacy(), 8 => Addons(), _ => General(),
        };
        var column = Ui.Column(cards);
        column.Margin = new Thickness(16, 76, 24, 20);
        column.MaxWidth = 700;
        column.HorizontalAlignment = HorizontalAlignment.Left;
        _content.Content = new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Reload() => Show(_section);

    private void Apply() => _ = _host.Engine.SettingsChangedAsync();

    private CheckBox Toggle(string text, bool value, Action<bool> set) =>
        Ui.Check(text, value, v => { set(v); Apply(); });

    /// <summary>Выбор интервала: значения в минутах.</summary>
    private ComboBox Interval(int current, Action<int> set, params int[] minutes)
    {
        var values = minutes.Append(current).Distinct().OrderBy(m => m).Select(m => (m,
            m < 60 ? L.F("{0} мин", m) : m % 1440 == 0 ? L.F("{0} дн.", m / 1440) : m % 60 == 0 ? L.F("{0} ч", m / 60) : L.F("{0} мин", m)));
        return Ui.Combo(values, current, v => { set(v); Apply(); });
    }

    // ---------- 1. Внешний вид ----------

    private UIElement?[] Appearance()
    {
        var themes = new[]
        {
            ("black", L.T("Чёрная")), ("white", L.T("Белая")), ("blue", L.T("Синяя")), ("lilac", L.T("Сиреневая")),
            ("fullblack", "Full Black"), ("custom", L.T("Свой цвет")),
        };
        var theme = Ui.Combo(themes, S.Theme, v => { S.Theme = v; _host.Save(); Theme.Apply(S); Reload(); });

        var color = Ui.Button(L.F("Выбрать цвет… ({0})", S.CustomColor), () =>
        {
            using var dialog = new WinForms.ColorDialog { FullOpen = true };
            if (Theme.TryParseColor(S.CustomColor, out var c)) dialog.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
            if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
            S.CustomColor = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            S.Theme = "custom";
            _host.Save();
            Theme.Apply(S);
            Reload();
        });

        var language = Ui.Combo(new[] { ("ru", "Русский"), ("uk", "Українська"), ("en", "English") }, S.Language, v =>
        {
            S.Language = L.Language = v;
            _host.Save();
            Dispatcher.BeginInvoke(new Action(() => (Owner as MainWindow)?.Build()));
            _ = _host.Engine.RefreshAsync();
        });

        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Цветовая тема")), theme, Ui.Margined(Ui.Row(color), 0, 10, 0, 0)),
            Ui.Card(Ui.Section("Lightning Frame"),
                Ui.Check(L.T("Неровные «электрические» края рамок"), S.LightningFrame, v =>
                {
                    S.LightningFrame = v;
                    _host.Save();
                    Theme.Apply(S);
                })),
            Ui.Card(Ui.Section(L.T("Язык")), language),
        };
    }

    // ---------- 2. Обои ----------

    private UIElement?[] Wallpapers()
    {
        var warning = Ui.Warn(L.T("Растягивание может исказить изображение."));
        warning.Visibility = S.Fit == FitMode.Stretch ? Visibility.Visible : Visibility.Collapsed;
        var fit = Ui.Combo(Enum.GetValues<FitMode>().Select(f => (f, Names.Of(f))), S.Fit, v =>
        {
            S.Fit = v;
            warning.Visibility = v == FitMode.Stretch ? Visibility.Visible : Visibility.Collapsed;
            Apply();
        });

        string position = S.PosX == 0.5 && S.PosY == 0 ? "top" : S.PosX == 0.5 && S.PosY == 0.5 ? "center"
            : S.PosX == 0.5 && S.PosY == 1 ? "bottom" : "custom";
        var x = ConditionsDialog.PositionSlider(S.PosX);
        var y = ConditionsDialog.PositionSlider(S.PosY);
        var custom = Ui.Column(Ui.Label(L.T("По горизонтали")), x, Ui.Label(L.T("По вертикали")), y,
            Ui.Margined(Ui.Row(Ui.Button(L.T("Применить положение"), () => { S.PosX = x.Value; S.PosY = y.Value; Apply(); })), 0, 8, 0, 0));
        custom.Visibility = position == "custom" ? Visibility.Visible : Visibility.Collapsed;
        var positions = Ui.Combo(ConditionsDialog.PositionChoices(false), position, v =>
        {
            custom.Visibility = v == "custom" ? Visibility.Visible : Visibility.Collapsed;
            if (v == "custom") return;
            (S.PosX, S.PosY) = v switch { "top" => (0.5, 0.0), "bottom" => (0.5, 1.0), _ => (0.5, 0.5) };
            Apply();
        });

        var noMatch = Ui.Combo(new[]
        {
            (NoMatchBehavior.ShowWindowsWallpaper, L.T("Показать обычные обои Windows")),
            (NoMatchBehavior.KeepPrevious, L.T("Оставить прежние")),
        }, S.NoMatch, v => { S.NoMatch = v; Apply(); }, 320);

        var photoShare = Ui.Combo(new[] { 1.0, 0.8, 0.5, 0.2 }.Append(S.Selection.PhotoPriority).Distinct()
            .OrderByDescending(v => v).Select(v => (v, L.F("Фото в {0}% случаев", Math.Round(v * 100)))),
            S.Selection.PhotoPriority, v => { S.Selection.PhotoPriority = v; Apply(); });

        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Отображение")), fit, warning, Ui.Label(L.T("Положение")), positions, custom,
                Toggle(L.T("Плавный переход (crossfade)"), S.Crossfade, v => S.Crossfade = v)),
            Ui.Card(Ui.Section(L.T("Если ничего не подходит и нет резервных")), noMatch,
                Ui.Muted(L.T("Резервные обои отмечаются в разделе «Мои фото и видео»."))),
            Ui.Card(Ui.Section(L.T("Видео")),
                Toggle(L.T("Показывать видео"), S.Selection.VideoEnabled, v => S.Selection.VideoEnabled = v),
                Toggle(L.T("Только фотографии (экономный режим)"), S.Selection.PhotosOnly, v => S.Selection.PhotosOnly = v),
                Toggle(L.T("Видео только при питании от сети"), S.VideoOnlyOnMains, v => S.VideoOnlyOnMains = v),
                Toggle(L.T("Пауза видео во время игр и фильмов на весь экран"), S.PauseVideoOnFullscreen, v => S.PauseVideoOnFullscreen = v),
                Ui.Label(L.T("Когда подходят и фото, и видео")), photoShare),
        };
    }

    // ---------- 3. Местоположение ----------

    private UIElement?[] Location()
    {
        var choices = new List<(Guid?, string)> { (null, L.T("Определять автоматически")) };
        choices.AddRange(_host.Library.Places.Select(p => ((Guid?)p.Id, p.Name)));
        var state = _host.Engine.State;

        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Определение местоположения")),
                Toggle(L.T("Использовать геолокацию Windows (GPS, Wi-Fi)"), S.LocationEnabled, v => S.LocationEnabled = v),
                Ui.Muted(L.T("Точный адрес не нужен: координаты хранятся с точностью около километра и никуда не отправляются, кроме запроса погоды.")),
                Ui.Label(L.T("Проверять по расписанию")),
                Interval(S.LocationCheckMinutes, v => S.LocationCheckMinutes = v, 15, 30, 60, 180, 720, 1440),
                Ui.Label(L.T("Населённый пункт")),
                Ui.Combo(choices, S.ManualPlaceId, v => _ = _host.Engine.SetManualPlaceAsync(v)),
                Ui.Muted(L.F("Последняя проверка: {0}", Ui.Time(state.LastLocationCheck))),
                state.LocationNote == null ? null : Ui.Warn(state.LocationNote),
                Ui.Row(
                    Ui.AsyncButton(L.T("Обновить сейчас"), async () => { await _host.Engine.RefreshAsync(); Reload(); }),
                    Ui.Button(L.T("Населённые пункты…"), () => { new PlacesDialog(_host) { Owner = Owner }.ShowDialog(); Reload(); }),
                    Ui.Button(L.T("Разрешения Windows"), () => Ui.Open("ms-settings:privacy-location")))),
        };
    }

    // ---------- 4. Погода ----------

    private UIElement?[] Weather()
    {
        var state = _host.Engine.State;
        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Погода")),
                Toggle(L.T("Получать погоду из интернета (Open-Meteo)"), S.WeatherEnabled, v => S.WeatherEnabled = v),
                Ui.Muted(L.T("Отправляются только координаты, округлённые примерно до километра. Без имени и ваших файлов.")),
                Ui.Label(L.T("Проверять по расписанию")),
                Interval(S.WeatherCheckMinutes, v => S.WeatherCheckMinutes = v, 30, 60, 120, 180, 360),
                Ui.Pair(L.T("Сейчас"), HomePage.Describe(state.Weather)),
                Ui.Pair(L.T("Последняя проверка погоды"), Ui.Time(state.LastWeatherCheck)),
                state.WeatherNote == null ? null : Ui.Warn(state.WeatherNote),
                Ui.Row(Ui.AsyncButton(L.T("Проверить сейчас"), async () => { await _host.Engine.RefreshAsync(); Reload(); }))),
        };
    }

    // ---------- 5. Автоматическая смена ----------

    private UIElement?[] AutoChange()
    {
        var categories = Ui.Card(Ui.Section(L.T("Какие условия учитывать")),
            Toggle(Names.Of(Category.Season), S.Selection.UseSeason, v => S.Selection.UseSeason = v),
            Toggle(Names.Of(Category.Location), S.Selection.UseLocation, v => S.Selection.UseLocation = v),
            Toggle(Names.Of(Category.Weather), S.Selection.UseWeather, v => S.Selection.UseWeather = v),
            Toggle(Names.Of(Category.Time), S.Selection.UseTime, v => S.Selection.UseTime = v),
            Toggle(Names.Of(Category.Holiday), S.Selection.UseHoliday, v => S.Selection.UseHoliday = v));

        var main = Ui.Card(Ui.Section(L.T("Смена обоев")),
            Ui.Check(L.T("Автоматическая смена на паузе"), S.AutoChangePaused, v => _ = _host.Engine.SetPausedAsync(v)),
            Ui.Label(L.T("Менять каждые")),
            Interval(S.WallpaperChangeMinutes, v => S.WallpaperChangeMinutes = v, 1, 5, 10, 15, 30, 60, 180, 720, 1440),
            Toggle(L.T("Сначала файлы с более точными условиями (праздник, время года…)"), S.Selection.PreferSpecific, v => S.Selection.PreferSpecific = v),
            Toggle(L.T("Избранные показывать чаще"), S.Selection.FavoritesMoreOften, v => S.Selection.FavoritesMoreOften = v));

        return new UIElement?[] { main, categories, TimesCard(), SeasonsCard(), HolidaysCard() };
    }

    private UIElement TimesCard()
    {
        var t = S.TimeOfDayRules;
        var boxes = new[] { t.MorningStart, t.DayStart, t.EveningStart, t.NightStart }
            .Select(m => Ui.Input(TimeRange.FormatTime(m), 90)).ToArray();
        var names = new[] { TimeOfDay.Morning, TimeOfDay.Day, TimeOfDay.Evening, TimeOfDay.Night };
        var card = Ui.Card(Ui.Section(L.T("Время суток")),
            Toggle(L.T("Считать по восходу и закату солнца в вашем месте"), t.UseSun, v => t.UseSun = v),
            Ui.Muted(L.T("Иначе — по часам компьютера. Начало каждого периода:")));
        var column = (StackPanel)card.Child;
        for (int i = 0; i < 4; i++)
        {
            column.Children.Add(Ui.Label(Names.Of(names[i])));
            column.Children.Add(boxes[i]);
        }
        column.Children.Add(Ui.Margined(Ui.Row(Ui.Button(L.T("Сохранить часы"), () =>
        {
            var values = new int[4];
            for (int i = 0; i < 4; i++)
                if (!TimeRange.TryParseTime(boxes[i].Text, out values[i])) { Ui.Alert(Owner, L.T("Время должно быть в формате ЧЧ:ММ.")); return; }
            var check = new TimeOfDayOptions { MorningStart = values[0], DayStart = values[1], EveningStart = values[2], NightStart = values[3] };
            if (!check.IntervalsValid()) { Ui.Alert(Owner, L.T("Периоды должны идти по порядку: утро, день, вечер, ночь.")); return; }
            (t.MorningStart, t.DayStart, t.EveningStart, t.NightStart) = (values[0], values[1], values[2], values[3]);
            Apply();
        })), 0, 10, 0, 0));
        return card;
    }

    private UIElement SeasonsCard()
    {
        var order = new[] { Season.Spring, Season.Summer, Season.Autumn, Season.Winter };
        var boxes = order.Select(season =>
        {
            var start = S.Seasons.Starts.First(s => s.Season == season);
            return Ui.Input(DateRange.FormatDay(start.Day, start.Month), 90);
        }).ToArray();

        var card = Ui.Card(Ui.Section(L.T("Времена года")), Ui.Muted(L.T("Дата начала каждого времени года (ДД.ММ):")));
        var column = (StackPanel)card.Child;
        for (int i = 0; i < 4; i++)
        {
            column.Children.Add(Ui.Label(Names.Of(order[i])));
            column.Children.Add(boxes[i]);
        }
        column.Children.Add(Ui.Margined(Ui.Row(Ui.Button(L.T("Сохранить даты"), () =>
        {
            var settings = new SeasonSettings { Starts = new() };
            for (int i = 0; i < 4; i++)
            {
                if (!DateRange.TryParseDay(boxes[i].Text, out int day, out int month)) { Ui.Alert(Owner, L.T("Дата должна быть в формате ДД.ММ.")); return; }
                settings.Starts.Add(new SeasonStart(order[i], month, day));
            }
            if (settings.Validate() is { } error) { Ui.Alert(Owner, L.T(error)); return; }
            S.Seasons = settings;
            Apply();
        })), 0, 10, 0, 0));
        return card;
    }

    private UIElement HolidaysCard()
    {
        var list = new ListBox { MaxHeight = 220, DisplayMemberPath = "Item2" };
        list.ItemsSource = S.Holidays.Select(h => Tuple.Create(h, Names.HolidayName(h) + " — " +
            (h.Range?.ToString() ?? (h.Id == Holiday.Easter ? L.T("вычисляется") : L.T("дата не задана"))) +
            (h.Year.HasValue ? " (" + h.Year + ")" : ""))).ToList();
        Holiday? Selected() => (list.SelectedItem as Tuple<Holiday, string>)?.Item1;

        void Edit(Holiday holiday, bool isNew)
        {
            if (new HolidayDialog(holiday) { Owner = Owner }.ShowDialog() != true) return;
            if (isNew) S.Holidays.Add(holiday);
            Apply();
            Reload();
        }
        list.MouseDoubleClick += (_, _) => { if (Selected() is { } h) Edit(h, false); };

        return Ui.Card(Ui.Section(L.T("Праздники и особые даты")), list,
            Ui.Margined(Ui.Row(
                Ui.Button(L.T("Добавить…"), () => Edit(new Holiday { Id = Guid.NewGuid().ToString("N") }, true)),
                Ui.Button(L.T("Изменить…"), () => { if (Selected() is { } h) Edit(h, false); }),
                Ui.Button(L.T("Удалить"), () =>
                {
                    if (Selected() is not { IsBuiltIn: false } h) return;
                    S.Holidays.Remove(h);
                    Apply();
                    Reload();
                }, "DangerButton")), 0, 10, 0, 0),
            Ui.Label(L.T("Пасха по календарю")),
            Ui.Combo(new[] { (EasterKind.Orthodox, L.T("Православная")), (EasterKind.Western, L.T("Западная (католическая)")) },
                S.Easter, v => { S.Easter = v; Apply(); }));
    }

    // ---------- 6. Уведомления ----------

    private UIElement?[] Notifications()
    {
        var n = S.Notifications;
        CheckBox Box(string text, bool value, Action<bool> set) => Ui.Check(text, value, v => { set(v); _host.Save(); });
        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Показывать уведомления")),
                Box(L.T("Обои изменены"), n.WallpaperChanged, v => n.WallpaperChanged = v),
                Box(L.T("Погода недоступна"), n.WeatherUnavailable, v => n.WeatherUnavailable = v),
                Box(L.T("Местоположение недоступно"), n.LocationUnavailable, v => n.LocationUnavailable = v),
                Box(L.T("Файл не поддерживается"), n.UnsupportedFile, v => n.UnsupportedFile = v),
                Box(L.T("Нет подходящих материалов"), n.NothingMatches, v => n.NothingMatches = v),
                Box(L.T("Дополнение завершило работу с ошибкой"), n.AddonFailed, v => n.AddonFailed = v)),
        };
    }

    // ---------- 7. Библиотека ----------

    private UIElement?[] Library()
    {
        string json = L.T("Файл настроек") + "|*.json";
        return new UIElement?[]
        {
            Ui.Card(Ui.Section(L.T("Где хранится библиотека")), Ui.Muted(_host.Folder.Root),
                Ui.Row(
                    Ui.Button(L.T("Открыть папку"), () => Ui.Open(_host.Folder.Root)),
                    Ui.Button(L.T("Перенести на другой диск…"), Move))),
            Ui.Card(Ui.Section(L.T("Резервная копия")),
                Ui.Muted(L.T("Один ZIP-файл с настройками, фото, видео и Pack. Дополнения в копию не входят.")),
                Ui.Row(
                    Ui.AsyncButton(L.T("Создать копию"), async () =>
                    {
                        var zip = await System.Threading.Tasks.Task.Run(() => BackupService.CreateBackup(_host.Folder));
                        Ui.Info(Owner, L.F("Копия создана: {0}", zip));
                        Ui.Open(_host.Folder.BackupsDir);
                    }),
                    Ui.Button(L.T("Восстановить из копии…"), RestoreBackup))),
            Ui.Card(Ui.Section(L.T("Перенос настроек")),
                Ui.Row(
                    Ui.Button(L.T("Экспортировать настройки…"), () =>
                    {
                        var picker = new SaveFileDialog { Filter = json, FileName = "MyPlace-settings.json" };
                        if (picker.ShowDialog(Owner) != true) return;
                        SettingsTransfer.Export(picker.FileName, S, _host.Library.Places);
                        Ui.Info(Owner, L.T("Настройки сохранены в файл."));
                    }),
                    Ui.Button(L.T("Импортировать настройки…"), () =>
                    {
                        var picker = new OpenFileDialog { Filter = json };
                        if (picker.ShowDialog(Owner) != true) return;
                        SettingsTransfer.Import(picker.FileName, S, _host.Library);
                        L.Language = S.Language;
                        Theme.Apply(S);
                        _host.Save();
                        Apply();
                        (Owner as MainWindow)?.Build();
                    }))),
            Ui.Card(Ui.Section(L.T("Наборы и коллекции")),
                Ui.Row(
                    Ui.Button("MPW Packs…", () => new PacksDialog(_host) { Owner = Owner }.ShowDialog()),
                    Ui.Button(L.T("Коллекции…"), () => new CollectionsDialog(_host) { Owner = Owner }.ShowDialog()))),
        };
    }

    private void Move()
    {
        var picker = new OpenFolderDialog { Title = L.T("Выберите пустую папку для библиотеки") };
        if (picker.ShowDialog(Owner) != true) return;
        var target = Path.Combine(picker.FolderName, "MyPlaceWallpapers");
        if (!Ui.Confirm(Owner, L.F("Библиотека будет скопирована в {0}, и программа перезапустится. Старая папка останется на месте — удалите её сами, когда убедитесь, что всё работает. Если новый диск отключить, программа не найдёт библиотеку. Продолжить?", target)))
            return;
        _host.Save();
        _host.Library.Save();
        _host.Location.Move(_host.Folder, target);
        App.Restart();
    }

    private void RestoreBackup()
    {
        var picker = new OpenFileDialog { Filter = "ZIP|*.zip", InitialDirectory = _host.Folder.BackupsDir };
        if (picker.ShowDialog(Owner) != true) return;
        if (!Ui.Confirm(Owner, L.T("Настройки и библиотека будут заменены данными из копии, программа перезапустится. Продолжить?"))) return;
        BackupService.CreateBackup(_host.Folder); // на случай, если передумаете
        BackupService.Restore(_host.Folder, picker.FileName);
        AppHost.StopLogging();
        App.Restart();
    }

    // ---------- 8. Конфиденциальность ----------

    private UIElement?[] Privacy() => new UIElement?[]
    {
        Ui.Card(Ui.Section(L.T("Ваши данные остаются у вас")),
            Ui.Label(L.T("Нет регистрации, телеметрии и отправки фотографий. Подробности — в политике.")),
            Ui.Row(
                Ui.Button(L.T("Политика конфиденциальности"), () => new LegalWindow(accept: false) { Owner = Owner }.ShowDialog()),
                Ui.Button(L.T("Пользовательское соглашение"), () => new LegalWindow(accept: false, agreementFirst: true) { Owner = Owner }.ShowDialog()))),
        Ui.Card(Ui.Section(L.T("Удаление")),
            Ui.Muted(L.T("Удаляет всё, что создала программа. Ваши оригинальные фото и видео не затрагиваются.")),
            Ui.Row(Ui.Button(L.T("Удалить все данные MPW…"), () => new DeleteAllDialog(_host) { Owner = Owner }.ShowDialog(), "DangerButton"))),
    };

    // ---------- 9 и 10 ----------

    private UIElement?[] Addons() => new UIElement?[]
    {
        Ui.Card(Ui.Section(L.T("Дополнения")),
            Ui.Muted(L.T("Включаются и настраиваются в разделе «Дополнения» слева. Их настройки хранятся отдельно.")),
            Ui.Row(
                Ui.Button(L.T("Открыть папку аддонов"), () => Ui.Open(_host.Folder.AddonsDir)),
                Ui.Button(L.T("Перейти к дополнениям"), () => (Owner as MainWindow)?.Navigate(4)))),
    };

    private UIElement?[] General() => new UIElement?[]
    {
        Ui.Card(Ui.Section(L.T("Запуск")),
            Ui.Check(L.T("Запускать вместе с Windows (в трее)"), AutoStart.IsEnabled(), v =>
            {
                AutoStart.Set(v);
                S.AutoStart = v;
                _host.Save();
            }),
            Ui.Muted(L.T("Крестик прячет окно в трей; выйти полностью можно через меню значка.")),
            Ui.Row(Ui.Button(L.T("Быстрое управление"), () => (Application.Current as App)?.ShowQuickWindow()))),
        Ui.Card(Ui.Section(L.T("О программе")),
            Ui.Label("MyPlace Wallpapers " + AppInfo.Version),
            Ui.Muted(L.T("Бесплатно, без регистрации. Обновления — только вручную.")),
            Ui.Row(
                Ui.Button(L.T("Открыть журнал ошибок"), () =>
                {
                    if (File.Exists(_host.Folder.LogFile)) Ui.Open(_host.Folder.LogFile);
                    else Ui.Info(Owner, L.T("Ошибок не записано."));
                }),
                Ui.Button(L.T("Выйти из программы"), App.ExitApp))),
    };
}
