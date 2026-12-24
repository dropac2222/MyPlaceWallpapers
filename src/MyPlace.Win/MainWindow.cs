using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core;
using MyPlace.Core.Localization;
using MyPlace.Win.Pages;
using MyPlace.Win.UI;

namespace MyPlace.Win;

public sealed class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly ContentControl _content = new() { IsTabStop = false };
    private int _page;

    public MainWindow(AppHost host)
    {
        _host = host;
        Title = "MyPlace Wallpapers";
        Width = 1120;
        Height = 760;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        FontSize = 14;
        SetResourceReference(BackgroundProperty, "BgBrush");
        SetResourceReference(ForegroundProperty, "TextBrush");
        SourceInitialized += (_, _) => Theme.StyleTitleBar(this);

        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
            try
            {
                await AddFlow.AddDroppedAsync(_host, this, paths);
                Navigate(_page);
            }
            catch (Exception ex) { Ui.Error(this, ex); }
        };

        Build();
    }

    /// <summary>Строит окно заново (после смены языка).</summary>
    public void Build()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        var menu = new StackPanel();
        string[] names = { L.T("Главная"), L.T("Добавить"), L.T("Мои фото и видео"), L.T("Настройки"), L.T("Дополнения") };
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var item = new RadioButton { Content = names[i], GroupName = "nav", IsChecked = i == _page, Tag = i };
            item.SetResourceReference(StyleProperty, "Nav");
            item.Checked += (_, _) => Navigate(index);
            menu.Children.Add(item);
        }

        var header = Ui.Column(
            Ui.Text("MyPlace", 24, true),
            Ui.Text("Wallpapers", 15, false, "MutedBrush"),
            Ui.Margined(Ui.Text(L.T("Моё место — мои обои"), 12, false, "MutedBrush"), 0, 6, 0, 0));
        header.Margin = new Thickness(8, 8, 8, 22);

        var version = Ui.Margined(Ui.Text(L.F("Версия {0}", AppInfo.Version), 12, false, "MutedBrush"), 8, 8, 8, 4);

        var dock = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(version, Dock.Bottom);
        dock.Children.Add(header);
        dock.Children.Add(version);
        dock.Children.Add(menu);

        var side = new FrameBorder { Child = dock, CornerRadius = new CornerRadius(0), Margin = new Thickness(0), Padding = new Thickness(0) };
        side.SetResourceReference(Border.BackgroundProperty, "SidebarBrush");

        if (_content.Parent is Panel old) old.Children.Remove(_content);
        Grid.SetColumn(_content, 1);
        grid.Children.Add(side);
        grid.Children.Add(_content);
        Content = grid;
        Navigate(_page);
    }

    public void Navigate(int page)
    {
        _page = page;
        if (Content is Grid grid && grid.Children[0] is FrameBorder { Child: DockPanel dock })
        {
            var item = dock.Children.OfType<StackPanel>().Last().Children.OfType<RadioButton>().ElementAt(page);
            if (item.IsChecked != true)
            {
                item.IsChecked = true; // вызовет Navigate ещё раз
                return;
            }
        }
        _content.Content = page switch
        {
            1 => new AddPage(_host),
            2 => new LibraryPage(_host),
            3 => new SettingsPage(_host),
            4 => new AddonsPage(_host),
            _ => new HomePage(_host),
        };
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
