using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MyPlace.Core.Localization;
using MyPlace.Core.Packs;
using MyPlace.Core.Storage;
using MyPlace.Win.Dialogs;
using MyPlace.Win.UI;

namespace MyPlace.Win.Pages;

public sealed class AddPage : UserControl
{
    public AddPage(AppHost host)
    {
        var drop = Ui.Margined(Ui.Text(L.T("Перетащите сюда фото, видео или папку Pack"), 18, true), 0, 30, 0, 6);
        drop.HorizontalAlignment = HorizontalAlignment.Center;
        var formats = Ui.Muted(string.Join("  ", LibraryService.PhotoExtensions.Concat(LibraryService.VideoExtensions)));
        formats.HorizontalAlignment = HorizontalAlignment.Center;
        formats.Margin = new Thickness(0, 0, 0, 18);

        var pick = Ui.AsyncButton(L.T("Выбрать фото и видео…"), () => AddFlow.PickFilesAsync(host, Window.GetWindow(this)), "AccentButton");
        var pack = Ui.Button(L.T("Добавить Pack (папку)…"), () => AddFlow.PickPack(host, Window.GetWindow(this)));
        var buttons = Ui.Row(pick, pack);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        buttons.Margin = new Thickness(0, 0, 0, 22);

        Content = Ui.Page(L.T("Добавить"),
            Ui.Card(drop, formats, buttons),
            Ui.Card(
                Ui.Section(L.T("Что такое MPW Pack")),
                Ui.Label(L.T("Обычная папка с фото и видео. Рядом с каждым файлом лежит .Text с тем же номером — его можно открыть и изменить в Блокноте. Такую папку можно отправить другу или перенести на флешке.")),
                Ui.Muted(L.T("Из Pack копируются только фото, видео и .Text. Программы из него никогда не запускаются. Это не антивирус."))),
            Ui.Card(
                Ui.Section(L.T("Населённые пункты")),
                Ui.Label(L.T("Чтобы привязывать обои к местам, создайте свои населённые пункты — можно найти город по названию.")),
                Ui.Row(Ui.Button(L.T("Населённые пункты…"), () =>
                    new PlacesDialog(host) { Owner = Window.GetWindow(this) }.ShowDialog()))));
    }
}

/// <summary>Общий сценарий добавления файлов и Pack (кнопки и перетаскивание).</summary>
public static class AddFlow
{
    public static async Task PickFilesAsync(AppHost host, Window? owner)
    {
        var all = string.Join(";", LibraryService.PhotoExtensions.Concat(LibraryService.VideoExtensions).Select(e => "*" + e));
        var picker = new OpenFileDialog
        {
            Multiselect = true,
            Title = L.T("Выберите фото или видео"),
            Filter = L.T("Фото и видео") + "|" + all + "|" + L.T("Все файлы") + "|*.*",
        };
        if (picker.ShowDialog(owner) != true) return;
        await AddFilesAsync(host, owner, picker.FileNames);
    }

    public static async Task AddDroppedAsync(AppHost host, Window owner, string[] paths)
    {
        foreach (var folder in paths.Where(Directory.Exists)) ImportPack(host, owner, folder);
        var files = paths.Where(File.Exists).ToList();
        if (files.Count > 0) await AddFilesAsync(host, owner, files);
        await host.Engine.LibraryChangedAsync();
    }

    public static async Task AddFilesAsync(AppHost host, Window? owner, IReadOnlyList<string> paths)
    {
        var supported = paths.Where(p => LibraryService.DetectKind(p) != null).ToList();
        var unsupported = paths.Except(supported).ToList();
        if (unsupported.Count > 0)
        {
            host.Engine.ReportUnsupported(unsupported);
            Ui.Alert(owner, L.F("Формат не поддерживается: {0}", string.Join(", ", unsupported.Select(Path.GetFileName))));
        }
        if (supported.Count == 0) return;

        var dialog = new ConditionsDialog(host, new PackInfo
        {
            Title = supported.Count == 1 ? Path.GetFileNameWithoutExtension(supported[0]) : null,
        }, supported.Count, fallback: false) { Owner = owner };
        if (dialog.ShowDialog() != true) return;

        var wait = new Window
        {
            Owner = owner is { IsVisible: true } ? owner : null,
            Width = 360, Height = 110, ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.ToolWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Title = "MyPlace Wallpapers",
        };
        wait.SetResourceReference(Window.BackgroundProperty, "BgBrush");
        var text = Ui.Margined(Ui.Text(L.T("Копирую файлы…")), 20, 24, 20, 0);
        wait.Content = text;
        if (owner != null) owner.IsEnabled = false;
        wait.Show();
        try
        {
            var progress = new Progress<(int Done, int Total)>(p => text.Text = L.F("Копирую файлы: {0} из {1}…", p.Done, p.Total));
            var result = await host.Library.AddFilesAsync(supported, dialog.Result, progress);
            if (dialog.AddToFallback)
            {
                host.Settings.FallbackMediaIds.AddRange(result.Added.Select(i => i.Id));
                host.Save();
            }
            await host.Engine.LibraryChangedAsync();
            if (result.Failed.Count > 0)
                Ui.Alert(owner, L.F("Не удалось скопировать файлов: {0}", result.Failed.Count));
        }
        finally
        {
            wait.Close();
            if (owner != null) owner.IsEnabled = true;
        }
    }

    public static void PickPack(AppHost host, Window? owner)
    {
        var picker = new OpenFolderDialog { Title = L.T("Выберите папку Pack") };
        if (picker.ShowDialog(owner) != true) return;
        ImportPack(host, owner, picker.FolderName);
        _ = host.Engine.LibraryChangedAsync();
    }

    private static void ImportPack(AppHost host, Window? owner, string folder)
    {
        var result = host.Library.ImportPack(folder);
        var message = L.F("Pack «{0}» добавлен. Файлов: {1}.", result.PackName, result.Added);
        if (result.Foreign.Count > 0)
            message += "\n\n" + L.F("В папке есть посторонние файлы — они не скопированы и не запускались: {0}",
                string.Join(", ", result.Foreign.Take(8)));
        Ui.Info(owner, message);
    }
}
