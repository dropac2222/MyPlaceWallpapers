using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MyPlace.Core.Localization;

namespace MyPlace.Win.UI;

/// <summary>Короткие помощники для построения интерфейса из кода.</summary>
public static class Ui
{
    public static TextBlock Text(string text, double size = 14, bool bold = false, string brush = "TextBrush")
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        if (bold) block.FontWeight = FontWeights.SemiBold;
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    public static TextBlock Title(string text) => Margined(Text(text, 26, true), 0, 0, 0, 18);
    public static TextBlock Section(string text) => Margined(Text(text, 16, true), 0, 0, 0, 10);
    public static TextBlock Muted(string text) => Margined(Text(text, 13, false, "MutedBrush"), 0, 2, 0, 6);
    public static TextBlock Warn(string text) => Margined(Text(text, 13, false, "WarnBrush"), 0, 4, 0, 4);
    public static TextBlock Label(string text) => Margined(Text(text), 0, 8, 0, 4);

    public static T Margined<T>(T element, double left, double top, double right, double bottom) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }

    public static Button Button(string text, Action click, string? style = null)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 8, 8) };
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += (_, _) =>
        {
            try { click(); }
            catch (Exception ex) { Error(Window.GetWindow(button), ex); }
        };
        return button;
    }

    public static Button AsyncButton(string text, Func<Task> click, string? style = null)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 8, 8) };
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await click(); }
            catch (Exception ex) { Error(Window.GetWindow(button), ex); }
            finally { button.IsEnabled = true; }
        };
        return button;
    }

    public static CheckBox Check(string text, bool value, Action<bool>? changed = null)
    {
        var box = new CheckBox { Content = text, IsChecked = value };
        if (changed != null)
        {
            box.Checked += (_, _) => changed(true);
            box.Unchecked += (_, _) => changed(false);
        }
        return box;
    }

    public static ToggleButton Chip(string text, bool value, object? tag = null)
    {
        var chip = new ToggleButton { Content = text, IsChecked = value, Tag = tag };
        chip.SetResourceReference(FrameworkElement.StyleProperty, "Chip");
        return chip;
    }

    public static ComboBox Combo<T>(IEnumerable<(T Value, string Label)> items, T selected, Action<T>? changed = null, double width = 260)
    {
        var combo = new ComboBox { Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (value, label) in items)
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            combo.Items.Add(item);
            if (EqualityComparer<T>.Default.Equals(value, selected)) combo.SelectedItem = item;
        }
        if (combo.SelectedItem == null && combo.Items.Count > 0) combo.SelectedIndex = 0;
        if (changed != null)
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is ComboBoxItem { Tag: var tag }) changed(tag is T t ? t : default!);
            };
        return combo;
    }

    public static T Value<T>(ComboBox combo) => combo.SelectedItem is ComboBoxItem { Tag: T value } ? value : default!;

    public static TextBox Input(string text, double width = 260) =>
        new() { Text = text, Width = width, HorizontalAlignment = HorizontalAlignment.Left };

    public static StackPanel Column(params UIElement?[] children) => Fill(new StackPanel(), children);
    public static WrapPanel Row(params UIElement?[] children) => Fill(new WrapPanel(), children);

    private static T Fill<T>(T panel, IEnumerable<UIElement?> children) where T : Panel
    {
        foreach (var child in children.Where(c => c != null)) panel.Children.Add(child!);
        return panel;
    }

    public static FrameBorder Card(params UIElement?[] children) => new() { Child = Column(children) };

    public static ScrollViewer Page(string title, params UIElement?[] children)
    {
        var column = Column(children);
        column.Children.Insert(0, Title(title));
        column.Margin = new Thickness(32, 28, 32, 28);
        column.MaxWidth = 900;
        column.HorizontalAlignment = HorizontalAlignment.Left;
        return new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    }

    /// <summary>Строка «подпись — значение».</summary>
    public static Grid Pair(string label, string value)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(Text(label, 14, false, "MutedBrush"));
        var right = Text(value);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    public static void Info(Window? owner, string text) => Show(owner, text, MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Alert(Window? owner, string text) => Show(owner, text, MessageBoxButton.OK, MessageBoxImage.Warning);
    public static bool Confirm(Window? owner, string text) =>
        Show(owner, text, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private static MessageBoxResult Show(Window? owner, string text, MessageBoxButton buttons, MessageBoxImage image) =>
        owner is { IsVisible: true }
            ? MessageBox.Show(owner, text, "MyPlace Wallpapers", buttons, image)
            : MessageBox.Show(text, "MyPlace Wallpapers", buttons, image);

    /// <summary>Ошибка человеческим языком; технические подробности — в crash.log.</summary>
    public static void Error(Window? owner, Exception ex)
    {
        AppHost.LogCrash(ex);
        string message = ex switch
        {
            UnauthorizedAccessException => L.T("Нет доступа к файлу или папке."),
            System.IO.InvalidDataException or InvalidOperationException => L.T(ex.Message),
            System.IO.IOException => L.T("Не удалось прочитать или записать файл. Проверьте, что он не открыт другой программой и на диске есть место."),
            System.Net.Http.HttpRequestException or TaskCanceledException => L.T("Нет связи с интернетом."),
            _ => L.T("Что-то пошло не так. Подробности записаны в файл crash.log."),
        };
        Alert(owner, message);
    }

    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true }); }
        catch (Exception) { }
    }

    public static string Time(DateTimeOffset? value) =>
        value.HasValue ? value.Value.LocalDateTime.ToString("dd.MM HH:mm") : L.T("ещё не было");
}
