using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Engine;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;

namespace MyPlace.Win.Pages;

public partial class HomePage : UserControl
{
    private readonly AppHost _host;
    private bool _updating;
    private Guid? _previewFor;

    public HomePage(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _host.Engine.StateChanged += Refresh;
        _host.Library.Changed += Refresh;
    }

    public void Refresh()
    {
        var state = _host.Engine.State;
        var settings = _host.Settings;

        PlaceText.Text = state.Place?.Name
            ?? (state.Latitude.HasValue ? "Вне известных населённых пунктов" : "Не определён");
        SourceText.Text = RuNames.Of(state.Source);
        SeasonText.Text = RuNames.Of(state.Season);
        TimeText.Text = RuNames.Of(state.TimeOfDay);
        WeatherText.Text = DescribeWeather(state.Weather);
        CheckedText.Text = "местоположение — " + Time(state.LastLocationCheck) + ", погода — " + Time(state.LastWeatherCheck);

        var notes = new[] { state.LocationNote, state.WeatherNote }.Where(n => !string.IsNullOrEmpty(n));
        NotesText.Text = string.Join("\n", notes);
        NotesText.Visibility = NotesText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        FillPlaceCombo();
        FillWallpaper(state, settings);
    }

    private static string Time(DateTimeOffset? value) =>
        value.HasValue ? value.Value.LocalDateTime.ToString("dd.MM HH:mm") : "ещё не было";

    private static string DescribeWeather(WeatherSnapshot? weather)
    {
        if (weather == null || weather.Conditions.Count == 0) return "неизвестна";
        string text = string.Join(", ", weather.Conditions.Select(RuNames.Weather));
        if (weather.TemperatureC.HasValue)
            text += ", " + Math.Round(weather.TemperatureC.Value).ToString("0") + " °C";
        return text;
    }

    private void FillPlaceCombo()
    {
        _updating = true;
        var choices = new List<PlaceChoice> { new() { Id = null, Name = "Определять автоматически" } };
        choices.AddRange(_host.Library.Places.Select(p => new PlaceChoice { Id = p.Id, Name = p.Name }));
        PlaceCombo.ItemsSource = choices;
        PlaceCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == _host.Settings.ManualPlaceId) ?? choices[0];
        _updating = false;
    }

    private void FillWallpaper(EngineState state, AppSettings settings)
    {
        var current = state.Current;
        ModeText.Text = "Режим показа: " + _host.Engine.Surface.ModeDescription;
        WallNoteText.Text = state.WallpaperNote ?? "";
        WallNoteText.Visibility = string.IsNullOrEmpty(state.WallpaperNote) ? Visibility.Collapsed : Visibility.Visible;

        PauseButton.Content = settings.AutoChangePaused ? "Продолжить автосмену" : "Пауза автосмены";
        PinButton.Content = state.Pinned ? "Открепить обои" : "Закрепить эти обои";
        PinButton.IsEnabled = current != null || state.Pinned;

        if (current == null)
        {
            PreviewImage.Source = null;
            PreviewText.Text = "Пока ничего не показывается.\nДобавьте фотографии в разделе «Мои фото и видео».";
            CurrentTitle.Text = "";
            StatusText.Text = state.Outcome.HasValue ? RuNames.Of(state.Outcome.Value) : "";
            _previewFor = null;
            return;
        }

        CurrentTitle.Text = current.Title ?? current.RelativePath;
        if (state.Pinned) StatusText.Text = "Закреплены вручную — автоматическая смена отключена";
        else if (settings.AutoChangePaused) StatusText.Text = "Автоматическая смена на паузе";
        else
            StatusText.Text = (state.Outcome.HasValue ? RuNames.Of(state.Outcome.Value) : "") +
                              "  ·  смена каждые " + settings.WallpaperChangeMinutes + " мин";

        if (_previewFor == current.Id) return;
        _previewFor = current.Id;

        if (current.Kind == MediaKind.Video)
        {
            PreviewImage.Source = null;
            PreviewText.Text = "Видео";
            return;
        }
        PreviewText.Text = "";
        string? path = _host.Library.FullPath(current);
        PreviewImage.Source = path == null ? null : UiHelpers.LoadThumbnail(path, 720);
    }

    private void PlaceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || PlaceCombo.SelectedItem is not PlaceChoice choice) return;
        _ = _host.Engine.SetManualPlaceAsync(choice.Id);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        _ = RefreshAsync();
    }

    private async System.Threading.Tasks.Task RefreshAsync()
    {
        try { await _host.Engine.RefreshAsync(); }
        finally { RefreshButton.IsEnabled = true; }
    }

    private void Next_Click(object sender, RoutedEventArgs e) => _ = _host.Engine.NextAsync();

    private void Pause_Click(object sender, RoutedEventArgs e) =>
        _ = _host.Engine.SetPausedAsync(!_host.Settings.AutoChangePaused);

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        if (_host.Settings.PinnedMediaId.HasValue) _ = _host.Engine.PinAsync(null);
        else if (_host.Engine.State.Current != null) _ = _host.Engine.PinAsync(_host.Engine.State.Current.Id);
    }
}
