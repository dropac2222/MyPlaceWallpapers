using System.Windows;
using MyPlace.Core.Models;

namespace MyPlace.Win.Dialogs;

public partial class PlaceDialog : Window
{
    private readonly AppHost _host;

    public string PlaceName { get; private set; } = "";
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public double RadiusKm { get; private set; } = 10;

    /// <param name="existing">Редактируемый пункт или null для нового.</param>
    public PlaceDialog(AppHost host, Place? existing)
    {
        InitializeComponent();
        _host = host;

        if (existing != null)
        {
            Title = "Изменить населённый пункт";
            NameBox.Text = existing.Name;
            LatBox.Text = UiHelpers.FormatNumber(existing.Latitude);
            LonBox.Text = UiHelpers.FormatNumber(existing.Longitude);
            RadiusBox.Text = UiHelpers.FormatNumber(existing.RadiusKm, "0.##");
        }
        else
        {
            Title = "Новый населённый пункт";
            RadiusBox.Text = "10";
            // Если координаты уже известны — сразу подставляем (пользователь, скорее всего, там и находится).
            if (CurrentCoordinates() is (double lat, double lon))
            {
                LatBox.Text = UiHelpers.FormatNumber(lat);
                LonBox.Text = UiHelpers.FormatNumber(lon);
            }
        }
        UseCurrentButton.IsEnabled = CurrentCoordinates() != null;
    }

    private (double, double)? CurrentCoordinates()
    {
        var state = _host.Engine.State;
        if (state.Latitude is double lat && state.Longitude is double lon) return (lat, lon);
        return null;
    }

    private void UseCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentCoordinates() is (double lat, double lon))
        {
            LatBox.Text = UiHelpers.FormatNumber(lat);
            LonBox.Text = UiHelpers.FormatNumber(lon);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0) { ErrorText.Text = "Введите название населённого пункта."; return; }
        if (!UiHelpers.TryParseNumber(LatBox.Text, out double lat) || lat < -90 || lat > 90)
        { ErrorText.Text = "Широта должна быть числом от -90 до 90."; return; }
        if (!UiHelpers.TryParseNumber(LonBox.Text, out double lon) || lon < -180 || lon > 180)
        { ErrorText.Text = "Долгота должна быть числом от -180 до 180."; return; }
        if (!UiHelpers.TryParseNumber(RadiusBox.Text, out double radius) || radius < 0.5 || radius > 300)
        { ErrorText.Text = "Радиус должен быть числом от 0,5 до 300 км."; return; }

        PlaceName = name;
        Latitude = lat;
        Longitude = lon;
        RadiusKm = radius;
        DialogResult = true;
    }
}
