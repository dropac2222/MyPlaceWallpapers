using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Services;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

/// <summary>Новый или изменяемый населённый пункт.</summary>
public sealed class PlaceDialog : Dialog
{
    public Place? Created { get; private set; }

    public PlaceDialog(AppHost host, Place? existing)
        : base(existing == null ? L.T("Новый населённый пункт") : L.T("Изменить населённый пункт"), 520, 640)
    {
        var name = Ui.Input(existing?.Name ?? "", 420);
        var lat = Ui.Input(existing == null ? "" : Number(existing.Latitude), 200);
        var lon = Ui.Input(existing == null ? "" : Number(existing.Longitude), 200);
        var radius = Ui.Input(Number(existing?.RadiusKm ?? 10), 120);
        var results = new ListBox { MaxHeight = 160, Width = 420, HorizontalAlignment = HorizontalAlignment.Left };

        results.SelectionChanged += (_, _) =>
        {
            if (results.SelectedItem is not CityMatch city) return;
            name.Text = city.Name;
            lat.Text = Number(city.Latitude);
            lon.Text = Number(city.Longitude);
        };

        var find = Ui.AsyncButton(L.T("Найти по названию"), async () =>
        {
            if (name.Text.Trim().Length < 2) return;
            var found = await GeocodingService.SearchAsync(name.Text, L.Language);
            results.ItemsSource = found;
            if (found.Count == 0) Ui.Info(this, L.T("Ничего не найдено."));
        });

        var state = host.Engine.State;
        var here = Ui.Button(L.T("Взять текущее местоположение"), () =>
        {
            if (state.Latitude is double la && state.Longitude is double lo)
            {
                lat.Text = Number(la);
                lon.Text = Number(lo);
            }
        });
        here.IsEnabled = state.Latitude.HasValue;

        Add(Ui.Label(L.T("Название")), name,
            Ui.Margined(Ui.Row(find), 0, 8, 0, 0),
            Ui.Muted(L.T("При поиске в интернет отправляется только набранное название.")),
            results,
            Ui.Label(L.T("Широта")), lat, Ui.Label(L.T("Долгота")), lon,
            Ui.Margined(Ui.Row(here), 0, 8, 0, 0),
            Ui.Label(L.T("Радиус действия, км")), radius);

        AddButton(L.T("Сохранить"), () =>
        {
            if (name.Text.Trim().Length == 0) { Ui.Alert(this, L.T("Введите название.")); return; }
            if (!TryNumber(lat.Text, out var la) || Math.Abs(la) > 90 || !TryNumber(lon.Text, out var lo) || Math.Abs(lo) > 180)
            {
                Ui.Alert(this, L.T("Укажите координаты: найдите город по названию или возьмите текущее местоположение."));
                return;
            }
            if (!TryNumber(radius.Text, out var r) || r <= 0 || r > 500)
            {
                Ui.Alert(this, L.T("Радиус должен быть от 1 до 500 км."));
                return;
            }
            bool duplicate = host.Library.Places.Any(p => p.Id != existing?.Id &&
                string.Equals(p.Name, name.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (duplicate) { Ui.Alert(this, L.T("Пункт с таким названием уже есть.")); return; }

            if (existing == null) Created = host.Library.AddPlace(name.Text, la, lo, r);
            else host.Library.UpdatePlace(existing, name.Text, la, lo, r);
            _ = host.Engine.LibraryChangedAsync();
            DialogResult = true;
        }, "AccentButton", isDefault: true);
        AddButton(L.T("Отмена"), Close, isCancel: true);
    }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

/// <summary>Список населённых пунктов пользователя.</summary>
public sealed class PlacesDialog : Dialog
{
    public PlacesDialog(AppHost host) : base(L.T("Населённые пункты"), 500, 480)
    {
        var list = new ListBox { Height = 300, DisplayMemberPath = "Item2" };

        void Fill() => list.ItemsSource = host.Library.Places
            .Select(p => (p, p.Name + " — " + L.F("радиус {0} км", p.RadiusKm)).ToTuple()).ToList();
        Place? Selected() => (list.SelectedItem as Tuple<Place, string>)?.Item1;

        void Edit(Place? place)
        {
            if (new PlaceDialog(host, place) { Owner = this }.ShowDialog() == true) Fill();
        }

        Fill();
        list.MouseDoubleClick += (_, _) => { if (Selected() is { } p) Edit(p); };
        Add(list);
        AddButton(L.T("Добавить…"), () => Edit(null), "AccentButton");
        AddButton(L.T("Изменить…"), () => { if (Selected() is { } p) Edit(p); });
        AddButton(L.T("Удалить"), () =>
        {
            if (Selected() is not { } p || !Ui.Confirm(this, L.F("Удалить пункт «{0}»? Файлы сохранят свою привязку к месту.", p.Name))) return;
            host.Library.RemovePlace(p.Id);
            _ = host.Engine.LibraryChangedAsync();
            Fill();
        }, "DangerButton");
        AddClose();
    }
}
