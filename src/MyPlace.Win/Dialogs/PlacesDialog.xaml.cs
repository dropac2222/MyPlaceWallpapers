using System;
using System.Linq;
using System.Windows;
using MyPlace.Core.Models;

namespace MyPlace.Win.Dialogs;

public partial class PlacesDialog : Window
{
    private readonly AppHost _host;

    private sealed class Row
    {
        public Place Place { get; init; } = null!;
        public override string ToString() =>
            Place.Name + "   (" + UiHelpers.FormatNumber(Place.Latitude, "0.000") + ", " +
            UiHelpers.FormatNumber(Place.Longitude, "0.000") + ", радиус " +
            UiHelpers.FormatNumber(Place.RadiusKm, "0.##") + " км)";
    }

    public PlacesDialog(AppHost host)
    {
        InitializeComponent();
        _host = host;
        Reload();
    }

    private void Reload()
    {
        PlaceList.ItemsSource = _host.Library.Places.Select(p => new Row { Place = p }).ToList();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PlaceDialog(_host, null) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _host.Library.AddPlace(dialog.PlaceName, dialog.Latitude, dialog.Longitude, dialog.RadiusKm);
        Reload();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (PlaceList.SelectedItem is not Row row) return;
        var dialog = new PlaceDialog(_host, row.Place) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        row.Place.Name = dialog.PlaceName;
        row.Place.Latitude = dialog.Latitude;
        row.Place.Longitude = dialog.Longitude;
        row.Place.RadiusKm = dialog.RadiusKm;
        _host.Library.UpdatePlace(row.Place);
        Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (PlaceList.SelectedItem is not Row row) return;
        int used = _host.Library.Items.Count(i => i.PlaceIds.Contains(row.Place.Id));
        string text = "Удалить населённый пункт «" + row.Place.Name + "»?";
        if (used > 0) text += "\n\nУ " + used + " файлов пропадёт привязка к нему (сами файлы останутся).";
        if (MessageBox.Show(this, text, "Удаление", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        _host.Library.RemovePlace(row.Place.Id);
        Reload();
    }
}
