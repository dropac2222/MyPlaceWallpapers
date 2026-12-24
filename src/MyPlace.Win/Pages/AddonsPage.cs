using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Addons;
using MyPlace.Core.Localization;
using MyPlace.Win.Dialogs;
using MyPlace.Win.UI;

namespace MyPlace.Win.Pages;

public sealed class AddonsPage : UserControl
{
    private readonly AppHost _host;

    public AddonsPage(AppHost host)
    {
        _host = host;
        Build();
    }

    private void Build()
    {
        var cards = new List<UIElement?>
        {
            Ui.Card(
                Ui.Label(L.T("Дополнения расширяют программу. Положите папку дополнения в папку Addons и нажмите «Обновить список».")),
                Ui.Warn(L.T("Дополнение — это обычная программа: она может делать на компьютере всё, что можете вы. Включайте только те, которым доверяете. Новые дополнения выключены.")),
                Ui.Row(
                    Ui.Button(L.T("Открыть папку аддонов"), () => Ui.Open(_host.Folder.AddonsDir), "AccentButton"),
                    Ui.Button(L.T("Обновить список"), Build))),
        };

        var addons = _host.Addons.Scan();
        if (addons.Count == 0) cards.Add(Ui.Muted(L.T("Дополнений пока нет. Программа полностью работает и без них.")));
        foreach (var addon in addons) cards.Add(CardFor(addon));
        Content = Ui.Page(L.T("Дополнения"), cards.ToArray());
    }

    private UIElement CardFor(AddonInfo addon)
    {
        var manifest = addon.Manifest;
        var enabled = Ui.Check(L.T("Включено"), addon.State.Enabled);
        enabled.IsEnabled = addon.Problem == null;
        enabled.Click += async (_, _) =>
        {
            bool on = enabled.IsChecked == true;
            if (on && !Ui.Confirm(Window.GetWindow(this), L.F("Включить «{0}»? Это программа стороннего автора.", addon.Name)))
            {
                enabled.IsChecked = false;
                return;
            }
            try
            {
                _host.Addons.SetEnabled(addon, on);
                await _host.Engine.RefreshAsync();
            }
            catch (Exception ex) { Ui.Error(Window.GetWindow(this), ex); }
            Build();
        };

        var range = manifest == null ? "" :
            (manifest.MinAppVersion.Length == 0 ? "…" : manifest.MinAppVersion) + " – " +
            (manifest.MaxAppVersion.Length == 0 ? "…" : manifest.MaxAppVersion);

        return Ui.Card(
            Ui.Section(addon.Name + (manifest == null ? "" : "  " + manifest.Version)),
            manifest?.Description is { Length: > 0 } d ? Ui.Label(d) : null,
            manifest?.Author is { Length: > 0 } a ? Ui.Muted(L.F("Автор: {0}", a)) : null,
            manifest == null ? null : Ui.Muted(L.F("Совместимые версии MPW: {0}", range)),
            addon.Problem == null ? null : Ui.Warn(addon.Problem),
            addon.State.LastError.Length == 0 ? null : Ui.Warn(L.F("Отключено из-за ошибки: {0}", addon.State.LastError)),
            enabled,
            manifest?.Settings.Count > 0
                ? Ui.Row(Ui.Button(L.T("Настройки дополнения…"), () =>
                    new AddonSettingsDialog(_host, addon) { Owner = Window.GetWindow(this) }.ShowDialog()))
                : null);
    }
}

/// <summary>Окно настроек дополнения строится по описанию из addon.json и хранится отдельно от настроек MPW.</summary>
public sealed class AddonSettingsDialog : Dialog
{
    public AddonSettingsDialog(AppHost host, AddonInfo addon) : base(addon.Name, 460, 460)
    {
        var readers = new List<(string Key, Func<string> Read)>();
        foreach (var setting in addon.Manifest!.Settings)
        {
            addon.State.Settings.TryGetValue(setting.Key, out var value);
            value ??= setting.Default;
            if (setting.Type == "bool")
            {
                var box = Ui.Check(setting.Label, value == "true");
                Add(box);
                readers.Add((setting.Key, () => box.IsChecked == true ? "true" : "false"));
            }
            else
            {
                var box = Ui.Input(value, 340);
                Add(Ui.Label(setting.Label), box);
                readers.Add((setting.Key, () => box.Text));
            }
        }
        AddButton(L.T("Сохранить"), () =>
        {
            foreach (var (key, read) in readers) addon.State.Settings[key] = read();
            host.Addons.Save();
            _ = host.Engine.RefreshAsync();
            DialogResult = true;
        }, "AccentButton", isDefault: true);
        AddButton(L.T("Отмена"), Close, isCancel: true);
    }
}
