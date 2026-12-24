using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MyPlace.Core.Engine;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Win.Platform;
using MyPlace.Win.UI;

namespace MyPlace.Win.Pages;

public sealed class HomePage : UserControl
{
    private readonly AppHost _host;
    private string _previewPath = "";
    private ImageSource? _preview;

    public HomePage(AppHost host)
    {
        _host = host;
        Loaded += (_, _) => { _host.Engine.StateChanged += Rebuild; Rebuild(); };
        Unloaded += (_, _) => _host.Engine.StateChanged -= Rebuild;
        Rebuild();
    }

    private void Rebuild()
    {
        double offset = Content is ScrollViewer old ? old.VerticalOffset : 0;
        var page = Ui.Page(L.T("Главная"), FirstSteps(), Wallpaper(), Conditions());
        Content = page;
        page.ScrollToVerticalOffset(offset);
    }

    private UIElement? FirstSteps()
    {
        if (_host.Library.All.Count > 0) return null;
        return Ui.Card(
            Ui.Section(L.T("С чего начать")),
            Ui.Label(L.T("1. Откройте «Добавить» и выберите свои фото или видео (или перетащите их в это окно).")),
            Ui.Label(L.T("2. Укажите, где и когда их показывать. Можно ничего не указывать — тогда всегда.")),
            Ui.Label(L.T("3. Всё остальное программа сделает сама. Крестик только прячет окно в трей.")));
    }

    private UIElement Wallpaper()
    {
        var state = _host.Engine.State;
        var current = state.Current;
        var settings = _host.Settings;

        // Показываем то, что действительно на рабочем столе: свой файл или обычные обои Windows.
        string? path = current != null ? _host.Library.FullPath(current) : DesktopHost.GetSystemWallpaper();
        if (path != _previewPath)
        {
            _previewPath = path ?? "";
            _preview = string.IsNullOrEmpty(path) || !File.Exists(path) ? null
                : current?.Kind == MediaKind.Video ? Images.Thumbnail(path, MediaKind.Video)
                : Images.Load(path, 900, 500, cover: true);
        }

        var frame = new Border { Height = 260, CornerRadius = new CornerRadius(10), ClipToBounds = true };
        frame.SetResourceReference(Border.BackgroundProperty, "InputBrush");
        if (_preview != null)
            frame.Background = new ImageBrush(_preview) { Stretch = Stretch.UniformToFill };

        string status = current == null ? L.T("Сейчас на рабочем столе обычные обои Windows.")
            : state.Pinned ? L.T("Закреплены вручную — автоматическая смена отключена")
            : state.Paused ? L.T("Автоматическая смена на паузе")
            : L.F("{0} · автосмена каждые {1} мин", Outcome(state.Outcome), settings.WallpaperChangeMinutes);

        var buttons = Ui.Row(
            Ui.AsyncButton(L.T("Следующие обои"), () => _host.Engine.NextAsync(), "AccentButton"),
            Ui.AsyncButton(settings.AutoChangePaused ? L.T("Продолжить автосмену") : L.T("Пауза автосмены"),
                () => _host.Engine.SetPausedAsync(!settings.AutoChangePaused)),
            current != null || state.Pinned
                ? Ui.AsyncButton(state.Pinned ? L.T("Открепить обои") : L.T("Закрепить эти обои"),
                    () => _host.Engine.PinAsync(state.Pinned ? null : current!.Id))
                : null,
            current != null
                ? Ui.Button(current.Favorite ? L.T("★ В избранном") : L.T("☆ В избранное"), () =>
                {
                    _host.Library.SetFavorite(new[] { current.Id }, !current.Favorite);
                    Rebuild();
                })
                : null);
        buttons.Margin = new Thickness(0, 14, 0, 0);

        return Ui.Card(
            Ui.Section(L.T("Текущие обои")),
            frame,
            current != null ? Ui.Margined(Ui.Text(current.DisplayTitle, 15, true), 0, 12, 0, 0) : null,
            Ui.Muted(status),
            string.IsNullOrEmpty(state.WallpaperNote) ? null : Ui.Warn(state.WallpaperNote),
            _host.Surface.IsLive ? null : Ui.Warn(L.T("Запасной режим: встроиться за значки рабочего стола не удалось, поэтому меняются обычные обои Windows — только фото и без плавного перехода.")),
            buttons);
    }

    private static string Outcome(SelectionOutcome? outcome) => outcome switch
    {
        SelectionOutcome.Matched => L.T("Подобрано под текущие условия"),
        SelectionOutcome.Fallback => L.T("Резервные обои (подходящих нет)"),
        _ => L.T("Подходящих файлов нет"),
    };

    public static string Describe(WeatherSnapshot? weather)
    {
        if (weather == null || weather.Conditions.Count == 0) return L.T("неизвестна");
        string text = string.Join(", ", weather.Conditions.Select(Names.Weather));
        if (weather.TemperatureC.HasValue) text += ", " + Math.Round(weather.TemperatureC.Value).ToString("0") + " °C";
        return text;
    }

    private UIElement Conditions()
    {
        var state = _host.Engine.State;
        var source = state.Source switch
        {
            LocationSource.Device => L.T("определено по геолокации"),
            LocationSource.LastKnown => L.T("последнее известное"),
            LocationSource.Manual => L.T("выбрано вручную"),
            _ => L.T("не определено"),
        };

        var choices = new List<(Guid?, string)> { (null, L.T("Определять автоматически")) };
        choices.AddRange(_host.Library.Places.Select(p => ((Guid?)p.Id, p.Name)));
        var combo = Ui.Combo(choices, _host.Settings.ManualPlaceId, id => _ = _host.Engine.SetManualPlaceAsync(id));
        combo.Margin = new Thickness(0, 0, 8, 8);

        var row = Ui.Row(combo, Ui.AsyncButton(L.T("Обновить сейчас"), () => _host.Engine.RefreshAsync()));
        row.Margin = new Thickness(0, 14, 0, 0);

        var notes = new[] { state.LocationNote, state.WeatherNote }.Where(n => !string.IsNullOrEmpty(n)).ToList();

        return Ui.Card(
            Ui.Section(L.T("Где вы и какие сейчас условия")),
            Ui.Pair(L.T("Населённый пункт"), state.Place?.Name
                ?? (state.Latitude.HasValue ? L.T("Вне ваших населённых пунктов") : L.T("Не определён"))),
            Ui.Pair(L.T("Как определено"), source),
            Ui.Pair(L.T("Время года"), Names.Of(state.Season)),
            Ui.Pair(L.T("Время суток"), Names.Of(state.TimeOfDay)),
            Ui.Pair(L.T("Погода"), Describe(state.Weather)),
            Ui.Pair(L.T("Праздники сегодня"), state.Holidays.Count == 0 ? "—" : string.Join(", ", state.Holidays)),
            Ui.Pair(L.T("Последняя проверка погоды"), Ui.Time(state.LastWeatherCheck)),
            Ui.Pair(L.T("Последняя проверка места"), Ui.Time(state.LastLocationCheck)),
            notes.Count == 0 ? null : Ui.Warn(string.Join("\n", notes)),
            row);
    }
}
