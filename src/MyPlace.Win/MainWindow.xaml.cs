using System;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using MyPlace.Win.Pages;

namespace MyPlace.Win;

public partial class MainWindow : Window
{
    private readonly HomePage _home;
    private readonly LibraryPage _library;
    private readonly SettingsPage _settings;
    private readonly AddonsPage _addons;

    public MainWindow(AppHost host)
    {
        InitializeComponent();
        _home = new HomePage(host);
        _library = new LibraryPage(host);
        _settings = new SettingsPage(host);
        _addons = new AddonsPage(host);

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = "Версия " + (version == null ? "?" : version.ToString(3));

        NavHome.IsChecked = true;
    }

    /// <summary>Для самопроверки: показать страницу по номеру (0–3).</summary>
    public void ShowPage(int index)
    {
        switch (index)
        {
            case 0: NavHome.IsChecked = true; break;
            case 1: NavLibrary.IsChecked = true; break;
            case 2: NavSettings.IsChecked = true; break;
            default: NavAddons.IsChecked = true; break;
        }
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (_addons == null) return; // событие пришло во время создания окна

        if (NavHome.IsChecked == true) { PageHost.Content = _home; _home.Refresh(); }
        else if (NavLibrary.IsChecked == true) { PageHost.Content = _library; _library.Refresh(); }
        else if (NavSettings.IsChecked == true) { PageHost.Content = _settings; _settings.Load(); }
        else if (NavAddons.IsChecked == true) { PageHost.Content = _addons; }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Крестик только скрывает окно — программа продолжает работать в фоне (значок в трее).
        if (!App.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
