using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Packs;
using MyPlace.Core.Selection;
using MyPlace.Win.Dialogs;
using MyPlace.Win.UI;

namespace MyPlace.Win.Pages;

/// <summary>Строка списка файлов. Миниатюра подгружается в фоне, только для видимых строк.</summary>
public sealed class MediaRow
{
    public MediaItem Item { get; init; } = null!;
    public string Path { get; init; } = "";
    public string Title { get; init; } = "";
    public string Summary { get; init; } = "";
    public string Flags { get; init; } = "";
    public string Badge => Item.Kind == MediaKind.Video ? "▶" : "";
    public ImageSource? Thumb => Path.Length == 0 ? null : Images.Thumbnail(Path, Item.Kind);
}

public sealed class LibraryPage : UserControl
{
    // Выбранные фильтры запоминаются, пока программа открыта.
    private static string _view = "library", _search = "", _kind = "", _collection = "", _source = "", _condition = "", _sort = "date";

    private readonly AppHost _host;
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Extended };
    private readonly TextBlock _count = Ui.Muted("");
    private readonly WrapPanel _actions = new();

    public LibraryPage(AppHost host)
    {
        _host = host;
        _list.SetResourceReference(ItemsControl.ItemTemplateProperty, "MediaRowTemplate");
        _list.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_list, source) != null)
                Guard(View);
        };
        _list.KeyDown += (_, e) => { if (e.Key == Key.Delete && _view == "library") Guard(Trash); };
        Build();
    }

    private Window? Owner => Window.GetWindow(this);
    private List<MediaItem> Selected() => _list.SelectedItems.OfType<MediaRow>().Select(r => r.Item).ToList();
    private List<string> Ids() => Selected().Select(i => i.Id).ToList();

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { Ui.Error(Owner, ex); }
    }

    private void Changed()
    {
        _ = _host.Engine.LibraryChangedAsync();
        Fill();
    }

    private void Build()
    {
        var view = Ui.Combo(new[]
        {
            ("library", L.T("Библиотека")), ("trash", L.T("Корзина")), ("history", L.T("История и статистика")),
        }, _view, v => { _view = v; Build(); }, 220);

        var search = Ui.Input(_search, 200);
        search.ToolTip = L.T("Поиск по названию");
        search.TextChanged += (_, _) => { _search = search.Text; Fill(); };

        var filters = Ui.Row(view, Ui.Margined(Ui.Text("  " + L.T("Поиск:") + " "), 6, 8, 4, 0), search);

        if (_view != "history")
        {
            var kinds = new[] { ("", L.T("Фото и видео")), ("photo", L.T("Только фото")), ("video", L.T("Только видео")), ("fav", L.T("Избранное")) };
            filters.Children.Add(Spaced(Ui.Combo(kinds, _kind, v => { _kind = v; Fill(); }, 160)));

            var collections = new List<(string, string)> { ("", L.T("Все коллекции")) };
            collections.AddRange(_host.Library.Collections.Select(c => (c.Id, c.Name)));
            filters.Children.Add(Spaced(Ui.Combo(collections, _collection, v => { _collection = v; Fill(); }, 180)));

            var sources = new List<(string, string)> { ("", L.T("Все источники")), ("own", L.T("Только свои файлы")) };
            sources.AddRange(_host.Library.PackNames.Select(n => ("pack:" + n, "Pack: " + n)));
            filters.Children.Add(Spaced(Ui.Combo(sources, _source, v => { _source = v; Fill(); }, 180)));

            var conditions = new List<(string, string)> { ("", L.T("Любые условия")), ("none", L.T("Без условий")), ("now", L.T("Подходят сейчас")) };
            conditions.AddRange(Enum.GetValues<Category>().Select(c => (c.ToString(), L.F("С условием: {0}", Names.Of(c)))));
            filters.Children.Add(Spaced(Ui.Combo(conditions, _condition, v => { _condition = v; Fill(); }, 220)));

            var sorts = new[] { ("date", L.T("Сначала новые")), ("name", L.T("По названию")), ("fav", L.T("Сначала избранные")) };
            filters.Children.Add(Spaced(Ui.Combo(sorts, _sort, v => { _sort = v; Fill(); }, 190)));
        }

        FillActions();

        var top = Ui.Column(Ui.Title(L.T("Мои фото и видео")), filters, _actions, _count);
        var root = new DockPanel { Margin = new Thickness(32, 28, 32, 24) };
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        if (_list.Parent is Border parent) parent.Child = null;
        root.Children.Add(new FrameBorder { Child = _list, Padding = new Thickness(8), Margin = new Thickness(0) });
        Content = root;
        Fill();
    }

    private static FrameworkElement Spaced(FrameworkElement element)
    {
        element.Margin = new Thickness(0, 0, 8, 8);
        return element;
    }

    private void FillActions()
    {
        _actions.Children.Clear();
        _actions.Margin = new Thickness(0, 8, 0, 0);
        void Add(string text, Action action, string? style = null) =>
            _actions.Children.Add(Ui.Button(text, action, style));

        _list.ContextMenu = null;
        if (_view == "library")
        {
            Add(L.T("Открыть"), View, "AccentButton");
            Add(L.T("Изменить"), Edit);
            Add(L.T("★ Избранное"), () => { var s = Selected(); if (s.Count > 0) { _host.Library.SetFavorite(Ids(), !s.All(i => i.Favorite)); Changed(); } });
            Add(L.T("Показать сейчас"), () => { if (Selected().FirstOrDefault() is { } i) _ = _host.Engine.ShowNowAsync(i.Id); });
            Add(L.T("Удалить"), Trash, "DangerButton");

            var more = new Button { Content = L.T("Ещё ▾"), Margin = new Thickness(0, 0, 8, 8) };
            more.Click += (_, _) =>
            {
                var menu = Menu();
                menu.PlacementTarget = more;
                menu.IsOpen = true;
            };
            _actions.Children.Add(more);
            Add(L.T("Коллекции…"), () => { new CollectionsDialog(_host) { Owner = Owner }.ShowDialog(); Build(); });
            Add("Pack…", () => { new PacksDialog(_host) { Owner = Owner }.ShowDialog(); Build(); });
            var context = new ContextMenu();
            _list.ContextMenu = context;
            _list.ContextMenuOpening += RefreshContextMenu;
        }
        else if (_view == "trash")
        {
            Add(L.T("Восстановить"), () => { _host.Library.Restore(Ids()); Changed(); }, "AccentButton");
            Add(L.T("Удалить навсегда"), () => Forever(Ids()), "DangerButton");
            Add(L.T("Очистить корзину"), () => Forever(_host.Library.Trash.Select(i => i.Id).ToList()), "DangerButton");
        }
        else
        {
            Add(L.T("Показать сейчас"), () => { if (Selected().FirstOrDefault() is { } i) _ = _host.Engine.ShowNowAsync(i.Id); }, "AccentButton");
            Add(L.T("Очистить историю и статистику"), () =>
            {
                if (!Ui.Confirm(Owner, L.T("Очистить историю и статистику?"))) return;
                _host.Library.ClearHistory();
                Fill();
            });
        }
    }

    private void RefreshContextMenu(object sender, ContextMenuEventArgs e)
    {
        if (_view != "library" || _list.ContextMenu == null) return;
        var fresh = Menu();
        _list.ContextMenu.Items.Clear();
        while (fresh.Items.Count > 0)
        {
            var item = fresh.Items[0];
            fresh.Items.RemoveAt(0);
            _list.ContextMenu.Items.Add(item);
        }
    }

    private ContextMenu Menu()
    {
        var menu = new ContextMenu();
        var selected = Selected();
        MenuItem Item(ItemsControl parent, string header, Action? action = null)
        {
            var item = new MenuItem { Header = header, IsEnabled = selected.Count > 0 };
            if (action != null) item.Click += (_, _) => Guard(action);
            parent.Items.Add(item);
            return item;
        }

        Item(menu, L.T("Открыть"), View);
        Item(menu, L.T("Изменить"), Edit);
        Item(menu, L.T("Свойства"), () =>
        {
            if (Selected().FirstOrDefault() is { } i) new PropertiesDialog(_host, i) { Owner = Owner }.ShowDialog();
        });
        Item(menu, L.T("Использовать в подборе"), () => { _host.Library.SetEnabled(Ids(), true); Changed(); });
        Item(menu, L.T("Не использовать в подборе"), () => { _host.Library.SetEnabled(Ids(), false); Changed(); });
        Item(menu, L.T("Резервные обои: вкл/выкл"), ToggleFallback);

        var collections = Item(menu, L.T("Коллекции"));
        foreach (var collection in _host.Library.Collections)
        {
            bool all = selected.Count > 0 && selected.All(i => i.Collections.Contains(collection.Id));
            var entry = Item(collections, collection.Name, () =>
            {
                _host.Library.SetMembership(Ids(), collection.Id, !all);
                Fill();
            });
            entry.IsChecked = all;
        }
        Item(collections, L.T("Новая коллекция…"), () =>
        {
            var name = InputDialog.Ask(Owner, L.T("Новая коллекция"), L.T("Название"));
            if (name == null) return;
            _host.Library.SetMembership(Ids(), _host.Library.AddCollection(name).Id, true);
            Build();
        });

        Item(menu, L.T("Создать Pack из выбранных…"), ExportPack);
        Item(menu, L.T("Удалить"), Trash);
        return menu;
    }

    private void Fill()
    {
        if (_view == "history") { FillHistory(); return; }

        var context = _host.Engine.BuildContext();
        var options = _host.Engine.EffectiveOptions();
        var fallback = _host.Settings.FallbackMediaIds.ToHashSet();

        IEnumerable<MediaItem> items = _view == "trash" ? _host.Library.Trash : _host.Library.Items;
        if (_search.Trim().Length > 0)
            items = items.Where(i => i.DisplayTitle.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase));
        if (_kind == "photo") items = items.Where(i => i.Kind == MediaKind.Photo);
        if (_kind == "video") items = items.Where(i => i.Kind == MediaKind.Video);
        if (_kind == "fav") items = items.Where(i => i.Favorite);
        if (_collection.Length > 0 && _host.Library.Collections.Any(c => c.Id == _collection))
            items = items.Where(i => i.Collections.Contains(_collection));
        if (_source == "own") items = items.Where(i => i.Pack == null);
        if (_source.StartsWith("pack:") && _host.Library.PackNames.Contains(_source[5..]))
            items = items.Where(i => i.Pack == _source[5..]);
        if (_condition == "none") items = items.Where(i => i.Conditions.IsEmpty);
        else if (_condition == "now") items = items.Where(i => i.Enabled && ConditionMatcher.Matches(i.Conditions, context, options));
        else if (Enum.TryParse<Category>(_condition, out var category)) items = items.Where(i => i.Conditions.IsActive(category));

        items = _sort switch
        {
            "name" => items.OrderBy(i => i.DisplayTitle, StringComparer.CurrentCultureIgnoreCase),
            "fav" => items.OrderByDescending(i => i.Favorite).ThenByDescending(i => i.AddedAt),
            _ => items.OrderByDescending(i => i.AddedAt),
        };

        var rows = items.Select(i =>
        {
            var flags = new List<string>();
            if (i.Favorite) flags.Add("★ " + L.T("Избранное"));
            if (i.Id == _host.Settings.PinnedMediaId) flags.Add(L.T("закреплено"));
            if (fallback.Contains(i.Id)) flags.Add(L.T("резервные обои"));
            if (!i.Enabled) flags.Add(L.T("выключен"));
            if (i.Pack != null) flags.Add("Pack: " + i.Pack);
            if (i.Conditions.Invalid.Count > 0) flags.Add(L.T("⚠ проверьте .Text"));
            return new MediaRow
            {
                Item = i,
                Path = _host.Library.FullPath(i) ?? "",
                Title = i.DisplayTitle,
                Summary = Describe(i),
                Flags = string.Join("   ", flags),
            };
        }).ToList();

        _list.ItemsSource = rows;
        _count.Text = rows.Count == 0
            ? (_view == "trash" ? L.T("Ничего не найдено в корзине.") : L.T("Ничего нет. Добавьте файлы в разделе «Добавить» или измените фильтры."))
            : L.F("Показано: {0}", rows.Count);
    }

    private string Describe(MediaItem item)
    {
        var c = item.Conditions;
        var parts = new List<string>();
        void Add(Category category, IEnumerable<string> values)
        {
            if (c.IsActive(category)) parts.Add(string.Join(" / ", values));
        }
        Add(Category.Season, c.Seasons.Select(Names.Of).Concat(c.SeasonDates.Select(r => r.ToString())));
        Add(Category.Location, c.Places.Select(p => p.Name));
        Add(Category.Weather, c.Weather.Select(Names.Weather));
        Add(Category.Time, c.TimesOfDay.Select(Names.Of).Concat(c.TimeRanges.Select(r => r.ToString())));
        Add(Category.Holiday, c.Holidays.Select(h => Names.HolidayValue(h, _host.Settings.Holidays)));
        return parts.Count == 0 ? L.T("Подходит для любых условий") : string.Join("  ·  ", parts);
    }

    private void FillHistory()
    {
        var rows = _host.Library.Data.History
            .Where(h => _search.Length == 0 || h.Title.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(h => (Entry: h, Item: _host.Library.Find(h.ItemId)))
            .Where(x => x.Item != null)
            .Select(x => new MediaRow
            {
                Item = x.Item!,
                Path = _host.Library.FullPath(x.Item!) ?? "",
                Title = x.Entry.Title,
                Summary = Ui.Time(x.Entry.At),
                Flags = L.F("Показов: {0}, на экране {1} мин", x.Item!.ShowCount, x.Item.ShownSeconds / 60),
            }).ToList();
        _list.ItemsSource = rows;

        var all = _host.Library.Items;
        var top = all.Where(i => i.ShowCount > 0).OrderByDescending(i => i.ShowCount).Take(3)
            .Select(i => i.DisplayTitle + " (" + i.ShowCount + ")");
        _count.Text = L.F("Файлов: {0} (фото {1}, видео {2}), избранных {3}. Смен обоев: {4}. Чаще всего: {5}",
            all.Count, all.Count(i => i.Kind == MediaKind.Photo), all.Count(i => i.Kind == MediaKind.Video),
            all.Count(i => i.Favorite), all.Sum(i => i.ShowCount), string.Join(", ", top));
    }

    private void View()
    {
        if (Selected().FirstOrDefault() is not { } item) return;
        var path = _host.Library.FullPath(item);
        if (path != null && File.Exists(path)) new ViewerWindow(path, item.Kind) { Owner = Owner }.ShowDialog();
    }

    private void Edit()
    {
        var items = Selected();
        if (items.Count == 0) return;
        var first = items[0];
        bool fallback = items.All(i => _host.Settings.FallbackMediaIds.Contains(i.Id));
        var dialog = new ConditionsDialog(_host, new PackInfo
        {
            Title = items.Count == 1 ? first.DisplayTitle : null,
            Conditions = first.Conditions.Clone(),
            Fit = first.Fit,
            PosX = first.PosX,
            PosY = first.PosY,
        }, items.Count, fallback) { Owner = Owner };
        if (dialog.ShowDialog() != true) return;

        var ids = items.Select(i => i.Id).ToList();
        _host.Library.Edit(ids, dialog.Result);
        SetFallback(ids, dialog.AddToFallback);
        Changed();
    }

    private void SetFallback(IReadOnlyCollection<string> ids, bool on)
    {
        _host.Settings.FallbackMediaIds.RemoveAll(ids.Contains);
        if (on) _host.Settings.FallbackMediaIds.AddRange(ids);
        _host.Save();
    }

    private void ToggleFallback()
    {
        var ids = Ids();
        if (ids.Count == 0) return;
        SetFallback(ids, !ids.All(_host.Settings.FallbackMediaIds.Contains));
        Changed();
    }

    private void Trash()
    {
        var ids = Ids();
        if (ids.Count == 0) return;
        _host.Library.MoveToTrash(ids);
        Changed();
    }

    private void Forever(IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0 || !Ui.Confirm(Owner, L.F("Удалить навсегда файлов: {0}? Ваши оригиналы не затрагиваются.", ids.Count))) return;
        _host.Settings.FallbackMediaIds.RemoveAll(ids.Contains);
        _host.Save();
        _host.Library.DeleteForever(ids);
        Changed();
    }

    private void ExportPack()
    {
        var ids = Ids();
        if (ids.Count == 0) return;
        var name = InputDialog.Ask(Owner, L.T("Новый Pack"), L.T("Название папки Pack"));
        if (name == null) return;
        name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim().Trim('.');
        if (name.Length == 0) return;
        var picker = new OpenFolderDialog { Title = L.T("Где создать папку Pack") };
        if (picker.ShowDialog(Owner) != true) return;
        var target = Path.Combine(picker.FolderName, name);
        int count = _host.Library.ExportPack(ids, target);
        Ui.Info(Owner, L.F("Готово. Файлов в Pack: {0}.", count));
        Ui.Open(target);
    }
}
