using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Pages;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

public sealed class CollectionsDialog : Dialog
{
    public CollectionsDialog(AppHost host) : base(L.T("Коллекции"), 440, 440)
    {
        var list = new ListBox { Height = 270 };
        void Fill() => list.ItemsSource = host.Library.Collections.ToList();
        Fill();
        Add(Ui.Muted(L.T("Удаление коллекции не удаляет файлы.")), list);
        AddButton(L.T("Создать…"), () =>
        {
            var name = InputDialog.Ask(this, L.T("Новая коллекция"), L.T("Название"));
            if (name != null) host.Library.AddCollection(name);
            Fill();
        }, "AccentButton");
        AddButton(L.T("Удалить"), () =>
        {
            if (list.SelectedItem is not MediaCollection c) return;
            if (Ui.Confirm(this, L.F("Удалить коллекцию «{0}»?", c.Name))) host.Library.RemoveCollection(c.Id);
            Fill();
        }, "DangerButton");
        AddClose();
    }
}

public sealed class PacksDialog : Dialog
{
    public PacksDialog(AppHost host) : base("MPW Packs", 540, 540)
    {
        var list = new ListBox { Height = 240, DisplayMemberPath = "Item2" };
        var foreign = Ui.Warn("");

        void Fill()
        {
            list.ItemsSource = host.Library.PackNames
                .Select(n => Tuple.Create(n, n + " — " + L.F("файлов: {0}", host.Library.All.Count(i => i.Pack == n))))
                .ToList();
            foreign.Text = host.Library.ForeignPackFiles.Count == 0 ? "" :
                L.F("Посторонние файлы в Pack (не используются и не запускаются): {0}",
                    string.Join(", ", host.Library.ForeignPackFiles.Take(10)));
        }
        Fill();

        Add(Ui.Muted(L.T("Отдельные файлы Pack можно выключать и менять в разделе «Мои фото и видео». После правки .Text в Блокноте нажмите «Перечитать».")),
            list, foreign);

        AddButton(L.T("Добавить…"), () => { AddFlow.PickPack(host, this); Fill(); }, "AccentButton");
        AddButton(L.T("Перечитать"), () =>
        {
            host.Library.ReloadPacks();
            _ = host.Engine.LibraryChangedAsync();
            Fill();
        });
        AddButton(L.T("Открыть папку"), () => Ui.Open(host.Folder.PacksDir));
        AddButton(L.T("Удалить"), () =>
        {
            if (list.SelectedItem is not Tuple<string, string> pack) return;
            if (!Ui.Confirm(this, L.F("Удалить Pack «{0}» из программы? Его копия в папке программы будет удалена.", pack.Item1))) return;
            host.Library.RemovePack(pack.Item1);
            _ = host.Engine.LibraryChangedAsync();
            Fill();
        }, "DangerButton");
        AddClose();
    }
}

/// <summary>Свой праздник или даты встроенного.</summary>
public sealed class HolidayDialog : Dialog
{
    public HolidayDialog(Holiday holiday) : base(L.T("Праздник или особая дата"), 460, 420)
    {
        var name = Ui.Input(holiday.IsBuiltIn ? Names.HolidayName(holiday) : holiday.Name, 340);
        name.IsEnabled = !holiday.IsBuiltIn;
        var dates = Ui.Input(holiday.Range?.ToString() ?? "", 220);
        var yearly = Ui.Check(L.T("Повторять каждый год"), holiday.Year == null);
        var year = Ui.Input((holiday.Year ?? DateTime.Now.Year).ToString(), 100);
        year.IsEnabled = holiday.Year != null;
        yearly.Checked += (_, _) => year.IsEnabled = false;
        yearly.Unchecked += (_, _) => year.IsEnabled = true;

        Add(Ui.Label(L.T("Название")), name,
            Ui.Label(L.T("Дата (ДД.ММ) или диапазон (ДД.ММ-ДД.ММ)")), dates,
            holiday.Id == Holiday.Easter ? Ui.Muted(L.T("Для Пасхи оставьте пустым — дата вычисляется сама.")) : null,
            yearly, Ui.Label(L.T("Год (для разового события)")), year);

        AddButton(L.T("Сохранить"), () =>
        {
            DateRange? range = null;
            if (dates.Text.Trim().Length > 0)
            {
                if (!DateRange.TryParse(dates.Text, out var parsed)) { Ui.Alert(this, L.T("Дата должна быть в формате ДД.ММ.")); return; }
                range = parsed;
            }
            else if (holiday.Id != Holiday.Easter && !holiday.IsBuiltIn) { Ui.Alert(this, L.T("Дата должна быть в формате ДД.ММ.")); return; }
            if (name.Text.Trim().Length == 0) { Ui.Alert(this, L.T("Введите название.")); return; }
            int? once = null;
            if (yearly.IsChecked != true)
            {
                if (!int.TryParse(year.Text, out int y) || y < 2000 || y > 2099) { Ui.Alert(this, L.T("Проверьте год.")); return; }
                once = y;
            }
            if (!holiday.IsBuiltIn) holiday.Name = name.Text.Trim().Replace(",", " ").Replace(";", " ");
            holiday.Range = range;
            holiday.Year = once;
            DialogResult = true;
        }, "AccentButton", isDefault: true);
        AddButton(L.T("Отмена"), Close, isCancel: true);
    }
}
