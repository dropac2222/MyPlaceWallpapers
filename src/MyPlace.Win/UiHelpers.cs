using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using MyPlace.Core.Models;
using MyPlace.Core.Localization;
using System.Collections.Generic;
using System.Linq;

namespace MyPlace.Win;

/// <summary>Элемент выпадающего списка выбора населённого пункта.</summary>
public sealed class PlaceChoice
{
    public Guid? Id { get; init; }
    public string Name { get; init; } = "";
    public override string ToString() => Name;
}

public static class UiHelpers
{
    public static ToggleButton Chip(string text, bool isChecked, object? tag = null)
    {
        return new ToggleButton
        {
            Content = text,
            IsChecked = isChecked,
            Tag = tag,
            Style = (Style)Application.Current.FindResource("Chip"),
        };
    }

    public static void OpenFolder(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true }); }
        catch (Exception) { }
    }

    public static bool TryParseNumber(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static string FormatNumber(double value, string format = "0.0000") =>
        value.ToString(format, CultureInfo.InvariantCulture);

    public static BitmapImage? LoadThumbnail(string path, int decodeWidth)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = decodeWidth;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Краткое описание параметров файла для списка.</summary>
    public static string Describe(MediaItem item, IEnumerable<Place> places)
    {
        var parts = new List<string>();
        if (item.PlaceIds.Count > 0)
        {
            var names = item.PlaceIds.Select(id => places.FirstOrDefault(p => p.Id == id)?.Name).Where(n => n != null);
            parts.Add("Места: " + string.Join(", ", names));
        }
        else parts.Add("Любое место");

        if (item.Seasons.Count > 0) parts.Add(string.Join(", ", item.Seasons.Select(RuNames.Of)));
        if (item.Weather.Count > 0) parts.Add(string.Join(", ", item.Weather.Select(RuNames.Weather)));
        if (item.TimesOfDay.Count > 0) parts.Add(string.Join(", ", item.TimesOfDay.Select(RuNames.Of)));
        if (parts.Count == 1 && item.PlaceIds.Count == 0) return "Подходит для любых условий";
        return string.Join("  ·  ", parts);
    }
}
