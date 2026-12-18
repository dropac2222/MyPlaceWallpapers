using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Platform;

namespace MyPlace.Win.Pages;

public partial class SettingsPage : UserControl
{
    private readonly AppHost _host;
    private readonly Dictionary<Season, (TextBox Day, TextBox Month)> _seasonBoxes = new();

    public SettingsPage(AppHost host)
    {
        InitializeComponent();
        _host = host;
        BuildSeasonRows();
    }

    private void BuildSeasonRows()
    {
        foreach (var season in new[] { Season.Winter, Season.Spring, Season.Summer, Season.Autumn })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(new TextBlock { Text = RuNames.Of(season), Width = 120, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = "начинается", Width = 90, VerticalAlignment = VerticalAlignment.Center, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush") });
            var day = new TextBox { Width = 56, Margin = new Thickness(0, 0, 8, 0) };
            var month = new TextBox { Width = 56 };
            row.Children.Add(day);
            row.Children.Add(new TextBlock { Text = "число", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0), Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush") });
            row.Children.Add(month);
            row.Children.Add(new TextBlock { Text = "месяц (1–12)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush") });
            SeasonsPanel.Children.Add(row);
            _seasonBoxes[season] = (day, month);
        }
    }

    /// <summary>Заполняет поля текущими настройками.</summary>
    public void Load()
    {
        var s = _host.Settings;
        ThemeCombo.SelectedIndex = s.Theme == "light" ? 1 : 0;
        AutoStartCheck.IsChecked = AutoStart.IsEnabled();
        ChangeBox.Text = s.WallpaperChangeMinutes.ToString();
        LocationBox.Text = s.LocationCheckMinutes.ToString();
        WeatherBox.Text = Math.Max(1, s.WeatherCheckMinutes / 60).ToString();
        WeatherCheck.IsChecked = s.WeatherEnabled;

        VideoCheck.IsChecked = s.Selection.VideoEnabled;
        PhotosOnlyCheck.IsChecked = s.Selection.PhotosOnly;
        MainsCheck.IsChecked = s.VideoOnlyOnMains;
        PrioritySlider.Value = Math.Round(s.Selection.PhotoPriority * 100);
        StrictSeasonCheck.IsChecked = s.Selection.StrictSeason;
        StrictWeatherCheck.IsChecked = s.Selection.StrictWeather;
        StrictTimeCheck.IsChecked = s.Selection.StrictTimeOfDay;

        foreach (var start in s.Seasons.Starts)
        {
            if (!_seasonBoxes.TryGetValue(start.Season, out var boxes)) continue;
            boxes.Day.Text = start.Day.ToString();
            boxes.Month.Text = start.Month.ToString();
        }

        DataPathText.Text = "Папка данных: " + _host.Folder.Root;
        SaveText.Text = "";
    }

    private void Priority_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PriorityText != null) PriorityText.Text = ((int)e.NewValue) + " %";
    }

    private static bool TryInt(string text, int min, int max, out int value) =>
        int.TryParse(text.Trim(), out value) && value >= min && value <= max;

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryInt(ChangeBox.Text, 1, 100000, out int change)) { Fail("Интервал смены обоев: целое число минут от 1."); return; }
        if (!TryInt(LocationBox.Text, 1, 100000, out int location)) { Fail("Интервал проверки местоположения: целое число минут от 1."); return; }
        if (!TryInt(WeatherBox.Text, 1, 10000, out int weatherHours)) { Fail("Интервал проверки погоды: целое число часов от 1."); return; }

        var starts = new List<SeasonStart>();
        foreach (var (season, boxes) in _seasonBoxes)
        {
            if (!TryInt(boxes.Day.Text, 1, 31, out int day) || !TryInt(boxes.Month.Text, 1, 12, out int month))
            {
                Fail("Времена года: укажите число (1–31) и месяц (1–12) для «" + RuNames.Of(season) + "».");
                return;
            }
            starts.Add(new SeasonStart(season, month, day));
        }
        var seasons = new SeasonSettings { Starts = starts };
        string? error = seasons.Validate();
        if (error != null) { Fail("Времена года: " + error); return; }

        var s = _host.Settings;
        s.Theme = ThemeCombo.SelectedIndex == 1 ? "light" : "dark";
        s.WallpaperChangeMinutes = change;
        s.LocationCheckMinutes = location;
        s.WeatherCheckMinutes = weatherHours * 60;
        s.WeatherEnabled = WeatherCheck.IsChecked == true;
        s.Selection.VideoEnabled = VideoCheck.IsChecked == true;
        s.Selection.PhotosOnly = PhotosOnlyCheck.IsChecked == true;
        s.VideoOnlyOnMains = MainsCheck.IsChecked == true;
        s.Selection.PhotoPriority = PrioritySlider.Value / 100.0;
        s.Selection.StrictSeason = StrictSeasonCheck.IsChecked == true;
        s.Selection.StrictWeather = StrictWeatherCheck.IsChecked == true;
        s.Selection.StrictTimeOfDay = StrictTimeCheck.IsChecked == true;
        s.Seasons = seasons;

        try
        {
            bool autoStart = AutoStartCheck.IsChecked == true;
            AutoStart.Set(autoStart);
            s.AutoStart = autoStart;
        }
        catch (Exception ex)
        {
            Fail("Не удалось изменить автозапуск: " + ex.Message);
            return;
        }

        ThemeManager.Apply(s.Theme);
        await _host.Engine.SettingsChangedAsync();
        SaveText.Foreground = (System.Windows.Media.Brush)FindResource("TextBrush");
        SaveText.Text = "Сохранено.";
    }

    private void Fail(string message)
    {
        SaveText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
        SaveText.Text = message;
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => UiHelpers.OpenFolder(_host.Folder.Root);

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        BackupButton.IsEnabled = false;
        BackupText.Text = "Создаю резервную копию…";
        try
        {
            string path = await Task.Run(() => BackupService.CreateBackup(_host.Folder));
            BackupText.Text = "Готово: " + path;
            UiHelpers.OpenFolder(_host.Folder.BackupsDir);
        }
        catch (Exception ex)
        {
            BackupText.Text = "Не удалось создать копию: " + ex.Message;
        }
        finally
        {
            BackupButton.IsEnabled = true;
        }
    }
}
