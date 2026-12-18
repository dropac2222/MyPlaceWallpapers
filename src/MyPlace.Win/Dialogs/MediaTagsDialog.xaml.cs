using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;

namespace MyPlace.Win.Dialogs;

/// <summary>Окно параметров: используется и при добавлении файлов, и при редактировании.</summary>
public partial class MediaTagsDialog : Window
{
    private readonly AppHost _host;
    private readonly List<ToggleButton> _seasonChips = new();
    private readonly List<ToggleButton> _weatherChips = new();
    private readonly List<ToggleButton> _timeChips = new();

    public MediaTags Tags { get; private set; } = new();
    public bool AddToFallback => FallbackCheck.IsChecked == true;

    public MediaTagsDialog(AppHost host, MediaTags initial, string heading, bool fallback)
    {
        InitializeComponent();
        _host = host;
        HeadingText.Text = heading;
        FallbackCheck.IsChecked = fallback;

        foreach (var season in Enum.GetValues<Season>())
        {
            var chip = UiHelpers.Chip(RuNames.Of(season), initial.Seasons.Contains(season), season);
            _seasonChips.Add(chip);
            SeasonsPanel.Children.Add(chip);
        }
        foreach (var id in WeatherIds.BuiltIn)
        {
            var chip = UiHelpers.Chip(RuNames.Weather(id), initial.Weather.Contains(id), id);
            _weatherChips.Add(chip);
            WeatherPanel.Children.Add(chip);
        }
        foreach (var time in new[] { TimeOfDay.Night, TimeOfDay.Morning, TimeOfDay.Day, TimeOfDay.Evening })
        {
            var chip = UiHelpers.Chip(RuNames.Of(time), initial.TimesOfDay.Contains(time), time);
            _timeChips.Add(chip);
            TimesPanel.Children.Add(chip);
        }
        BuildPlaces(initial.PlaceIds);
    }

    private IEnumerable<Guid> SelectedPlaces() =>
        PlacesPanel.Children.OfType<ToggleButton>().Where(c => c.IsChecked == true && c.Tag is Guid).Select(c => (Guid)c.Tag);

    private void BuildPlaces(IEnumerable<Guid> selected)
    {
        var selectedSet = selected.ToHashSet();
        PlacesPanel.Children.Clear();
        foreach (var place in _host.Library.Places)
            PlacesPanel.Children.Add(UiHelpers.Chip(place.Name, selectedSet.Contains(place.Id), place.Id));

        var add = new Button { Content = "＋ Новый пункт", Margin = new Thickness(0, 0, 8, 8) };
        add.Click += NewPlace_Click;
        PlacesPanel.Children.Add(add);

        var state = _host.Engine.State;
        if (_host.Library.Places.Count == 0)
            PlaceHint.Text = "У вас ещё нет населённых пунктов. Нажмите «Новый пункт» — программа подставит ваши текущие координаты.";
        else if (state.Place == null && state.Latitude.HasValue)
            PlaceHint.Text = "Сейчас вы вне известных населённых пунктов. Если вы в новом месте — создайте его кнопкой «Новый пункт».";
        else
            PlaceHint.Text = "";
        PlaceHint.Visibility = PlaceHint.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void NewPlace_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PlaceDialog(_host, null) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        var place = _host.Library.AddPlace(dialog.PlaceName, dialog.Latitude, dialog.Longitude, dialog.RadiusKm);
        var selected = SelectedPlaces().ToList();
        selected.Add(place.Id);
        BuildPlaces(selected);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Tags = new MediaTags
        {
            PlaceIds = SelectedPlaces().ToList(),
            Seasons = _seasonChips.Where(c => c.IsChecked == true).Select(c => (Season)c.Tag).ToList(),
            Weather = _weatherChips.Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList(),
            TimesOfDay = _timeChips.Where(c => c.IsChecked == true).Select(c => (TimeOfDay)c.Tag).ToList(),
        };
        DialogResult = true;
    }
}
