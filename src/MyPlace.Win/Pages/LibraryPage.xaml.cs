using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Dialogs;

namespace MyPlace.Win.Pages;

/// <summary>Строка списка файлов.</summary>
public sealed class MediaRow
{
    private ImageSource? _thumb;

    public MediaItem Item { get; init; } = null!;
    public string Path { get; init; } = "";
    public string Title { get; init; } = "";
    public string Summary { get; init; } = "";
    public string Flags { get; init; } = "";
    public bool IsVideo => Item.Kind == MediaKind.Video;
    public Visibility PhotoVisibility => IsVideo ? Visibility.Collapsed : Visibility.Visible;
    public Visibility VideoVisibility => IsVideo ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Миниатюра подгружается в фоне (привязка с IsAsync), поэтому список не тормозит.</summary>
    public ImageSource? Thumb
    {
        get
        {
            if (IsVideo || Path.Length == 0) return null;
            return _thumb ??= UiHelpers.LoadThumbnail(Path, 264);
        }
    }
}

public partial class LibraryPage : UserControl
{
    private const string PhotoVideoFilter =
        "Фото и видео|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm|Все файлы|*.*";

    private readonly AppHost _host;
    private bool _updating;

    public LibraryPage(AppHost host)
    {
        InitializeComponent();
        _host = host;
    }

    private Window? Owner => Window.GetWindow(this);

    public void Refresh()
    {
        FillFilter();
        FillList();
    }

    private void FillFilter()
    {
        _updating = true;
        var previous = (FilterCombo.SelectedItem as PlaceChoice)?.Id;
        var choices = new List<PlaceChoice>
        {
            new() { Id = null, Name = "Все файлы" },
            new() { Id = Guid.Empty, Name = "Без привязки к пункту" },
        };
        choices.AddRange(_host.Library.Places.Select(p => new PlaceChoice { Id = p.Id, Name = p.Name }));
        FilterCombo.ItemsSource = choices;
        FilterCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == previous) ?? choices[0];
        _updating = false;
    }

    private void FillList()
    {
        var filter = (FilterCombo.SelectedItem as PlaceChoice)?.Id;
        var fallback = _host.Settings.FallbackMediaIds.ToHashSet();
        var pinned = _host.Settings.PinnedMediaId;

        IEnumerable<MediaItem> items = _host.Library.Items;
        if (filter == Guid.Empty) items = items.Where(i => i.PlaceIds.Count == 0);
        else if (filter.HasValue) items = items.Where(i => i.PlaceIds.Contains(filter.Value));

        var rows = items.OrderByDescending(i => i.AddedAt).Select(i =>
        {
            var flags = new List<string>();
            if (i.Id == pinned) flags.Add("📌 закреплено");
            if (fallback.Contains(i.Id)) flags.Add("★ резервные обои");
            return new MediaRow
            {
                Item = i,
                Path = _host.Library.FullPath(i) ?? "",
                Title = (i.Title ?? System.IO.Path.GetFileName(i.RelativePath)) + (i.Kind == MediaKind.Video ? "  (видео)" : ""),
                Summary = UiHelpers.Describe(i, _host.Library.Places),
                Flags = string.Join("   ", flags),
            };
        }).ToList();

        List.ItemsSource = rows;

        int photos = _host.Library.Items.Count(i => i.Kind == MediaKind.Photo);
        int videos = _host.Library.Items.Count - photos;
        CountText.Text = "Всего: " + photos + " фото и " + videos + " видео. Файлы хранятся в папке данных программы (оригиналы не изменяются).";
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateButtons();
    }

    private List<MediaRow> Selected() => List.SelectedItems.OfType<MediaRow>().ToList();

    private void UpdateButtons()
    {
        int count = List.SelectedItems.Count;
        EditButton.IsEnabled = count >= 1;
        DeleteButton.IsEnabled = count >= 1;
        FallbackButton.IsEnabled = count >= 1;
        PinButton.IsEnabled = count == 1;
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();
    private void List_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => Edit_Click(sender, e);
    private void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (!_updating) FillList(); }

    // ---------- Добавление ----------

    private MediaTags DefaultTags()
    {
        var state = _host.Engine.State;
        var tags = new MediaTags();
        if (state.Place != null) tags.PlaceIds.Add(state.Place.Id);
        tags.Seasons.Add(state.Season);
        tags.TimesOfDay.Add(state.TimeOfDay);
        if (state.Weather != null) tags.Weather.AddRange(state.Weather.Conditions);
        return tags;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Multiselect = true, Filter = PhotoVideoFilter, Title = "Выберите фотографии или видео" };
        if (picker.ShowDialog(Owner) != true) return;

        string heading = picker.FileNames.Length == 1
            ? "Параметры для файла «" + System.IO.Path.GetFileName(picker.FileName) + "»"
            : "Параметры для " + picker.FileNames.Length + " файлов";
        var dialog = new MediaTagsDialog(_host, DefaultTags(), heading, fallback: false) { Owner = Owner };
        if (dialog.ShowDialog() != true) return;

        IsEnabled = false;
        CountText.Text = "Копирую файлы в папку программы…";
        try
        {
            var progress = new Progress<(int Done, int Total)>(p =>
                CountText.Text = "Копирую файлы: " + p.Done + " из " + p.Total + "…");
            var result = await _host.Library.AddFilesAsync(picker.FileNames, dialog.Tags, progress);

            if (dialog.AddToFallback)
            {
                _host.Settings.FallbackMediaIds.AddRange(result.Added.Select(i => i.Id));
                _host.Folder.SaveSettings(_host.Settings);
            }
            await _host.Engine.LibraryChangedAsync();

            if (result.Skipped.Count > 0)
                MessageBox.Show(Owner!, "Не удалось добавить файлов: " + result.Skipped.Count +
                    "\n(неподдерживаемый формат или файл недоступен).", "Добавление", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Owner!, "Ошибка при добавлении: " + ex.Message, "Добавление", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsEnabled = true;
            Refresh();
        }
    }

    // ---------- Редактирование и прочее ----------

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        var rows = Selected();
        if (rows.Count == 0) return;

        string heading = rows.Count == 1
            ? "Параметры файла «" + rows[0].Title + "»"
            : "Параметры будут заменены у " + rows.Count + " файлов";
        bool fallback = rows.All(r => _host.Settings.FallbackMediaIds.Contains(r.Item.Id));
        var dialog = new MediaTagsDialog(_host, MediaTags.From(rows[0].Item), heading, fallback) { Owner = Owner };
        if (dialog.ShowDialog() != true) return;

        var ids = rows.Select(r => r.Item.Id).ToList();
        _host.Library.ApplyTags(ids, dialog.Tags);
        SetFallback(ids, dialog.AddToFallback);
        await _host.Engine.LibraryChangedAsync();
        Refresh();
    }

    private void SetFallback(IEnumerable<Guid> ids, bool on)
    {
        var list = _host.Settings.FallbackMediaIds;
        foreach (var id in ids)
        {
            list.Remove(id);
            if (on) list.Add(id);
        }
        _host.Folder.SaveSettings(_host.Settings);
    }

    private async void Fallback_Click(object sender, RoutedEventArgs e)
    {
        var ids = Selected().Select(r => r.Item.Id).ToList();
        if (ids.Count == 0) return;
        bool allIn = ids.All(id => _host.Settings.FallbackMediaIds.Contains(id));
        SetFallback(ids, !allIn);
        await _host.Engine.LibraryChangedAsync();
        Refresh();
    }

    private async void Pin_Click(object sender, RoutedEventArgs e)
    {
        var rows = Selected();
        if (rows.Count != 1) return;
        bool alreadyPinned = _host.Settings.PinnedMediaId == rows[0].Item.Id;
        await _host.Engine.PinAsync(alreadyPinned ? null : rows[0].Item.Id);
        Refresh();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var rows = Selected();
        if (rows.Count == 0) return;
        string text = rows.Count == 1
            ? "Удалить «" + rows[0].Title + "» из библиотеки?"
            : "Удалить выбранные файлы (" + rows.Count + ") из библиотеки?";
        text += "\n\nБудет удалена копия в папке программы. Ваш исходный файл не затрагивается.";
        if (MessageBox.Show(Owner!, text, "Удаление", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var ids = rows.Select(r => r.Item.Id).ToList();
        _host.Library.Remove(ids);
        _host.Settings.FallbackMediaIds.RemoveAll(ids.Contains);
        if (_host.Settings.PinnedMediaId is Guid pin && ids.Contains(pin)) _host.Settings.PinnedMediaId = null;
        _host.Folder.SaveSettings(_host.Settings);
        await _host.Engine.LibraryChangedAsync();
        Refresh();
    }

    private void Places_Click(object sender, RoutedEventArgs e)
    {
        new PlacesDialog(_host) { Owner = Owner }.ShowDialog();
        Refresh();
    }
}
