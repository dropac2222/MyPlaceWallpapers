using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Localization;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

/// <summary>Общий вид диалоговых окон: прокручиваемое содержимое и ряд кнопок внизу.</summary>
public class Dialog : Window
{
    protected readonly StackPanel Body = new() { Margin = new Thickness(24, 20, 24, 8) };
    protected readonly StackPanel Buttons = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Right,
        Margin = new Thickness(24, 8, 16, 14),
    };

    public Dialog(string title, double width, double height)
    {
        Title = title;
        Width = width;
        Height = height;
        MinWidth = 360;
        MinHeight = 200;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        FontSize = 14;
        SetResourceReference(BackgroundProperty, "BgBrush");
        SetResourceReference(ForegroundProperty, "TextBrush");
        SourceInitialized += (_, _) => Theme.StyleTitleBar(this);
        Loaded += (_, _) => { if (Owner == null) WindowStartupLocation = WindowStartupLocation.CenterScreen; };

        var dock = new DockPanel();
        DockPanel.SetDock(Buttons, Dock.Bottom);
        dock.Children.Add(Buttons);
        dock.Children.Add(new ScrollViewer { Content = Body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dock;
    }

    protected void Add(params UIElement?[] children)
    {
        foreach (var child in children)
            if (child != null) Body.Children.Add(child);
    }

    protected Button AddButton(string text, System.Action click, string? style = null, bool isDefault = false, bool isCancel = false)
    {
        var button = Ui.Button(text, click, style);
        button.IsDefault = isDefault;
        button.IsCancel = isCancel;
        Buttons.Children.Add(button);
        return button;
    }

    protected void AddClose() => AddButton(L.T("Закрыть"), Close, isCancel: true);
}

/// <summary>Просьба ввести одну строку.</summary>
public sealed class InputDialog : Dialog
{
    private InputDialog(string title, string label, string value) : base(title, 420, 220)
    {
        var box = Ui.Input(value, 340);
        Add(Ui.Label(label), box);
        AddButton(L.T("Готово"), () =>
        {
            if (box.Text.Trim().Length == 0) return;
            Result = box.Text.Trim();
            DialogResult = true;
        }, "AccentButton", isDefault: true);
        AddButton(L.T("Отмена"), Close, isCancel: true);
        Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
    }

    private string Result = "";

    public static string? Ask(Window? owner, string title, string label, string value = "")
    {
        var dialog = new InputDialog(title, label, value) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }
}
