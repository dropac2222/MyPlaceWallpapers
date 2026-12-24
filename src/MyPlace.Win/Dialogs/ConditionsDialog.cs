using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Packs;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

/// <summary>Название, условия показа и способ отображения файла.</summary>
public sealed class ConditionsDialog : Dialog
{
    private readonly AppHost _host;
    private readonly Dictionary<Category, CheckBox> _use = new();
    private readonly WrapPanel _seasons = new(), _places = new(), _weather = new(), _times = new(), _holidays = new();
    private readonly TextBox _seasonDates = Ui.Input("", 420), _timeRanges = Ui.Input("", 420), _holidayDates = Ui.Input("", 420);
    private readonly TextBox? _title;
    private readonly ComboBox _fit, _position;
    private readonly Slider _x, _y;
    private readonly CheckBox _fallback;

    public PackInfo Result { get; private set; } = new();
    public bool AddToFallback => _fallback.IsChecked == true;

    public ConditionsDialog(AppHost host, PackInfo details, int count, bool fallback)
        : base(count == 1 ? L.T("Параметры файла") : L.F("Параметры для файлов: {0}", count), 600, 720)
    {
        _host = host;
        var c = details.Conditions;

        if (count == 1)
        {
            _title = Ui.Input(details.Title ?? "", 420);
            Add(Ui.Label(L.T("Название")), _title);
        }
        else Add(Ui.Warn(L.T("Условия будут одинаковыми у всех выбранных файлов.")));

        Add(Ui.Muted(L.T("Внутри одной группы достаточно любого из отмеченных значений. Между группами должны совпасть все. Пустая группа не учитывается.")));

        // Время года — первым: это главное условие.
        foreach (var season in Enum.GetValues<Season>())
            _seasons.Children.Add(Ui.Chip(Names.Of(season), c.Seasons.Contains(season), season));
        _seasonDates.Text = string.Join(", ", c.SeasonDates);
        Group(c, Category.Season, _seasons, Ui.Muted(L.T("Свои даты (ДД.ММ-ДД.ММ, через запятую):")), _seasonDates);

        FillPlaces(c.Places);
        Group(c, Category.Location, _places, Ui.Row(Ui.Button(L.T("Добавить населённый пункт…"), () =>
        {
            var dialog = new PlaceDialog(_host, null) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.Created == null) return;
            var selected = SelectedPlaces();
            selected.Add(PlaceSpec.From(dialog.Created));
            FillPlaces(selected);
        })));

        foreach (var id in WeatherIds.BuiltIn)
            _weather.Children.Add(Ui.Chip(Names.Weather(id), c.Weather.Contains(id), id));
        Group(c, Category.Weather, _weather);

        foreach (var time in new[] { TimeOfDay.Morning, TimeOfDay.Day, TimeOfDay.Evening, TimeOfDay.Night })
            _times.Children.Add(Ui.Chip(Names.Of(time), c.TimesOfDay.Contains(time), time));
        _timeRanges.Text = string.Join(", ", c.TimeRanges);
        Group(c, Category.Time, _times, Ui.Muted(L.T("Свои часы (ЧЧ:ММ-ЧЧ:ММ, через запятую):")), _timeRanges);

        var known = host.Settings.Holidays;
        var other = new List<string>();
        var chosen = c.Holidays.ToList();
        foreach (var holiday in known)
        {
            string name = Names.HolidayName(holiday);
            bool Is(string v) => v == holiday.Id || string.Equals(v, name, StringComparison.OrdinalIgnoreCase);
            _holidays.Children.Add(Ui.Chip(name, chosen.Any(Is), holiday.Id));
            chosen.RemoveAll(Is);
        }
        other.AddRange(chosen);
        _holidayDates.Text = string.Join(", ", other);
        Group(c, Category.Holiday, _holidays, Ui.Muted(L.T("Другие даты (ДД.ММ) или названия событий:")), _holidayDates);

        _fit = Ui.Combo<FitMode?>(new[] { ((FitMode?)null, L.T("Как в настройках")) }
            .Concat(Enum.GetValues<FitMode>().Select(f => ((FitMode?)f, Names.Of(f)))), details.Fit);
        var stretchWarning = Ui.Warn(L.T("Растягивание может исказить изображение."));
        stretchWarning.Visibility = details.Fit == FitMode.Stretch ? Visibility.Visible : Visibility.Collapsed;
        _fit.SelectionChanged += (_, _) => stretchWarning.Visibility =
            Ui.Value<FitMode?>(_fit) == FitMode.Stretch ? Visibility.Visible : Visibility.Collapsed;

        string position = details.PosX == null || details.PosY == null ? "" :
            details.PosX == 0.5 && details.PosY == 0 ? "top" :
            details.PosX == 0.5 && details.PosY == 0.5 ? "center" :
            details.PosX == 0.5 && details.PosY == 1 ? "bottom" : "custom";
        _position = Ui.Combo(PositionChoices(true), position);
        _x = PositionSlider(details.PosX ?? 0.5);
        _y = PositionSlider(details.PosY ?? 0.5);
        var custom = Ui.Column(Ui.Label(L.T("По горизонтали")), _x, Ui.Label(L.T("По вертикали")), _y);
        custom.Visibility = position == "custom" ? Visibility.Visible : Visibility.Collapsed;
        _position.SelectionChanged += (_, _) =>
            custom.Visibility = Ui.Value<string>(_position) == "custom" ? Visibility.Visible : Visibility.Collapsed;

        Add(Ui.Card(Ui.Section(L.T("Отображение на экране")), _fit, stretchWarning,
            Ui.Label(L.T("Положение")), _position, custom));

        _fallback = Ui.Check(L.T("Резервные обои: показывать, когда ничего не подходит"), fallback);
        Add(_fallback);

        Buttons.Children.Add(Ui.Button(L.T("Подставить текущие условия"), UseCurrent));
        AddButton(L.T("Сохранить"), () => Save(details), "AccentButton", isDefault: true);
        AddButton(L.T("Отмена"), Close, isCancel: true);
    }

    public static List<(string, string)> PositionChoices(bool withDefault)
    {
        var list = new List<(string, string)>
        {
            ("top", L.T("Сверху")), ("center", L.T("По центру")), ("bottom", L.T("Снизу")), ("custom", L.T("Своё")),
        };
        if (withDefault) list.Insert(0, ("", L.T("Как в настройках")));
        return list;
    }

    public static Slider PositionSlider(double value) => new()
    {
        Minimum = 0, Maximum = 1, Value = value, Width = 300, HorizontalAlignment = HorizontalAlignment.Left,
        SmallChange = 0.05, LargeChange = 0.1,
    };

    private void Group(Conditions c, Category category, params UIElement[] content)
    {
        var use = Ui.Check(L.T("Учитывать"), !c.Disabled.Contains(category));
        _use[category] = use;
        var header = new DockPanel();
        DockPanel.SetDock(use, Dock.Right);
        header.Children.Add(use);
        header.Children.Add(Ui.Section(Names.Of(category)));
        var card = Ui.Card(header);
        var column = (StackPanel)card.Child;
        foreach (var element in content) column.Children.Add(element);
        if (c.Invalid.Contains(category))
            column.Children.Add(Ui.Warn(L.T("В .Text эта строка заполнена непонятно. Отметьте значения заново.")));
        Add(card);
    }

    private void FillPlaces(IReadOnlyCollection<PlaceSpec> selected)
    {
        _places.Children.Clear();
        bool Is(PlaceSpec s, string name) => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase);
        foreach (var place in _host.Library.Places)
            _places.Children.Add(Ui.Chip(place.Name, selected.Any(s => Is(s, place.Name)), PlaceSpec.From(place)));
        // Пункты из Pack, которых нет в вашем списке.
        foreach (var spec in selected.Where(s => _host.Library.Places.All(p => !Is(s, p.Name))))
            _places.Children.Add(Ui.Chip(spec.Name, true, spec));
    }

    private static List<T> Checked<T>(Panel panel) =>
        panel.Children.OfType<ToggleButton>().Where(b => b.IsChecked == true).Select(b => (T)b.Tag).ToList();

    private List<PlaceSpec> SelectedPlaces() => Checked<PlaceSpec>(_places);

    private void UseCurrent()
    {
        var state = _host.Engine.State;
        void Mark(Panel panel, Func<object, bool> wanted)
        {
            foreach (var chip in panel.Children.OfType<ToggleButton>()) chip.IsChecked = wanted(chip.Tag);
        }
        Mark(_seasons, t => (Season)t == state.Season);
        Mark(_times, t => (TimeOfDay)t == state.TimeOfDay);
        Mark(_weather, t => state.Weather?.Conditions.Contains((string)t) == true);
        Mark(_places, t => state.Place != null && ((PlaceSpec)t).Name == state.Place.Name);
    }

    private bool Parse<T>(TextBox box, Func<string, T?> parse, List<T> into) where T : class
    {
        foreach (var part in box.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var value = parse(part);
            if (value == null)
            {
                Ui.Alert(this, L.F("Не понимаю значение «{0}». Проверьте формат.", part));
                box.Focus();
                return false;
            }
            into.Add(value);
        }
        return true;
    }

    private void Save(PackInfo original)
    {
        var c = new Conditions
        {
            Seasons = Checked<Season>(_seasons),
            Places = SelectedPlaces(),
            Weather = Checked<string>(_weather),
            TimesOfDay = Checked<TimeOfDay>(_times),
            Holidays = Checked<string>(_holidays),
        };
        if (!Parse(_seasonDates, t => DateRange.TryParse(t, out var r) ? r : null, c.SeasonDates)) return;
        if (!Parse(_timeRanges, t => TimeRange.TryParse(t, out var r) ? r : null, c.TimeRanges)) return;
        c.Holidays.AddRange(_holidayDates.Text.Split(new[] { ',', ';' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        c.Disabled = _use.Where(p => p.Value.IsChecked != true).Select(p => p.Key).ToList();
        // Непонятная строка из .Text остаётся «запретом», пока пользователь не выберет значения.
        c.Invalid = original.Conditions.Invalid.Where(k => !c.HasValues(k) && !c.Disabled.Contains(k)).ToList();

        var (x, y) = Ui.Value<string>(_position) switch
        {
            "top" => ((double?)0.5, (double?)0.0),
            "center" => (0.5, 0.5),
            "bottom" => (0.5, 1.0),
            "custom" => (Math.Round(_x.Value, 2), Math.Round(_y.Value, 2)),
            _ => (null, null),
        };

        Result = new PackInfo
        {
            Title = _title == null ? null : _title.Text.Trim(),
            Conditions = c,
            Fit = Ui.Value<FitMode?>(_fit),
            PosX = x,
            PosY = y,
        };
        DialogResult = true;
    }
}
