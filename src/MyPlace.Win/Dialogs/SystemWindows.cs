using System;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Localization;
using MyPlace.Core.Storage;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

/// <summary>Приветствие при первом запуске, затем политика и соглашение.</summary>
public sealed class WelcomeWindow : Dialog
{
    public WelcomeWindow(AppHost host) : base("MyPlace Wallpapers", 560, 420)
    {
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Build(host);
    }

    private void Build(AppHost host)
    {
        Body.Children.Clear();
        Buttons.Children.Clear();

        var hello = Ui.Margined(Ui.Text(L.T("Добро пожаловать в MyPlace Wallpapers!"), 24, true), 0, 50, 0, 14);
        var slogan = Ui.Margined(Ui.Text(L.T("Моё место — мои обои"), 17, false, "MutedBrush"), 0, 0, 0, 40);
        hello.TextAlignment = slogan.TextAlignment = TextAlignment.Center;

        var language = Ui.Combo(new[] { ("ru", "Русский"), ("uk", "Українська"), ("en", "English") },
            host.Settings.Language, value =>
            {
                host.Settings.Language = L.Language = value;
                Build(host);
            }, 180);
        language.HorizontalAlignment = HorizontalAlignment.Center;

        var start = Ui.Button(L.T("Начать"), () =>
        {
            var legal = new LegalWindow(accept: true) { Owner = this };
            if (legal.ShowDialog() == true) DialogResult = true;
        }, "AccentButton");
        start.IsDefault = true;
        start.HorizontalAlignment = HorizontalAlignment.Center;
        start.Padding = new Thickness(48, 12, 48, 12);
        start.Margin = new Thickness(0, 0, 0, 24);

        Add(hello, slogan, start, language);
    }
}

/// <summary>Политика конфиденциальности и пользовательское соглашение.</summary>
public sealed class LegalWindow : Dialog
{
    public LegalWindow(bool accept, bool agreementFirst = false) : base(L.T("Конфиденциальность и соглашение"), 660, 640)
    {
        var privacy = Ui.Text(LegalTexts.Privacy(L.Language));
        var agreement = Ui.Text(LegalTexts.Agreement(L.Language));
        var first = Ui.Card(Ui.Section(L.T("Политика конфиденциальности")), privacy);
        var second = Ui.Card(Ui.Section(L.T("Пользовательское соглашение")), agreement);
        if (agreementFirst) Add(second, first);
        else Add(first, second);

        if (accept)
        {
            AddButton(L.T("Принимаю"), () => DialogResult = true, "AccentButton", isDefault: true);
            AddButton(L.T("Не принимаю — выйти"), Close, isCancel: true);
        }
        else AddClose();
    }
}

/// <summary>Защита от случайного удаления: 10 новых случайных цифр при каждой попытке.</summary>
public sealed class DeleteAllDialog : Dialog
{
    public DeleteAllDialog(AppHost host) : base(L.T("Удалить все данные MPW"), 520, 420)
    {
        string code = DataWiper.NewCode();
        var input = Ui.Input("", 220);
        input.MaxLength = 10;
        var shown = Ui.Margined(Ui.Text(code, 30, true, "DangerBrush"), 0, 8, 0, 8);

        Add(Ui.Label(L.T("Будут удалены все настройки, копии фото и видео, Pack, дополнения и резервные копии из папки программы. Ваши оригиналы в других папках останутся.")),
            Ui.Muted(host.Folder.Root),
            Ui.Label(L.T("Чтобы продолжить, введите эти цифры:")),
            shown, input);

        AddButton(L.T("Продолжить"), () =>
        {
            if (input.Text.Trim() != code)
            {
                Ui.Alert(this, L.T("Цифры введены неверно. Удаление отменено."));
                Close();
                return;
            }
            if (MessageBox.Show(this, L.T("Последнее предупреждение: все данные MPW будут удалены без возможности восстановления. Удалить?"),
                    "MyPlace Wallpapers", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                Close();
                return;
            }
            App.WipeAndExit(host);
        }, "DangerButton");
        AddButton(L.T("Отмена"), Close, isCancel: true);
    }
}
