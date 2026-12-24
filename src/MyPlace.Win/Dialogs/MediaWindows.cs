using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;
using MyPlace.Win.UI;

namespace MyPlace.Win.Dialogs;

/// <summary>Полноэкранный просмотр. Esc или щелчок — закрыть.</summary>
public sealed class ViewerWindow : Window
{
    public ViewerWindow(string path, MediaKind kind)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Background = Brushes.Black;

        if (kind == MediaKind.Photo)
        {
            var image = Images.Load(path, (int)Math.Max(1920, SystemParameters.PrimaryScreenWidth * 2),
                (int)Math.Max(1080, SystemParameters.PrimaryScreenHeight * 2));
            Content = image == null
                ? new TextBlock { Text = L.T("Не удалось открыть файл."), Foreground = Brushes.White, Margin = new Thickness(40) }
                : new Image { Source = image, Stretch = Stretch.Uniform };
        }
        else
        {
            var video = new MediaElement
            {
                Source = new Uri(path), LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
                Stretch = Stretch.Uniform,
            };
            video.MediaEnded += (_, _) => { video.Position = TimeSpan.Zero; video.Play(); };
            video.Loaded += (_, _) => video.Play();
            Content = video;
        }

        KeyDown += (_, e) => { if (e.Key is Key.Escape or Key.Space or Key.Enter) Close(); };
        MouseLeftButtonUp += (_, _) => Close();
    }
}

/// <summary>Свойства файла и объяснение, почему он сейчас показывается или нет.</summary>
public sealed class PropertiesDialog : Dialog
{
    public PropertiesDialog(AppHost host, MediaItem item) : base(L.T("Свойства"), 560, 560)
    {
        string? path = host.Library.FullPath(item);
        var file = path != null && File.Exists(path) ? new FileInfo(path) : null;
        string size = file == null ? "—" : (file.Length / 1048576.0).ToString("0.00") + " MB";

        string dimensions = "—";
        if (file != null && item.Kind == MediaKind.Photo)
        {
            try
            {
                using var stream = File.OpenRead(path!);
                var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,
                    System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
                dimensions = frame.PixelWidth + " × " + frame.PixelHeight;
            }
            catch (Exception) { }
        }

        var failed = ConditionMatcher.Failed(item.Conditions, host.Engine.BuildContext(), host.Engine.EffectiveOptions());
        string now = item.IsDeleted ? L.T("в корзине")
            : !item.Enabled ? L.T("выключен пользователем")
            : !WallpaperSelector.Usable(item, host.Engine.EffectiveOptions()) ? L.T("видео сейчас отключено")
            : failed.Count == 0 ? L.T("подходит под текущие условия")
            : L.F("не подходит: {0}", string.Join(", ", failed.Select(Names.Of)));

        Add(Ui.Pair(L.T("Название"), item.DisplayTitle),
            Ui.Pair(L.T("Тип"), item.Kind == MediaKind.Photo ? L.T("Фото") : L.T("Видео")),
            Ui.Pair(L.T("Размер"), size),
            Ui.Pair(L.T("Разрешение"), dimensions),
            Ui.Pair("Pack", item.Pack ?? "—"),
            Ui.Pair(L.T("Добавлен"), Ui.Time(item.AddedAt)),
            Ui.Pair(L.T("Показан раз"), item.ShowCount.ToString()),
            Ui.Pair(L.T("Всего на экране"), L.F("{0} мин", item.ShownSeconds / 60)),
            Ui.Pair(L.T("Последний показ"), Ui.Time(item.LastShown)),
            Ui.Pair(L.T("Сейчас"), now),
            Ui.Pair(L.T("Файл"), path ?? "—"));

        if (path != null)
            AddButton(L.T("Открыть папку"), () => Ui.Open(Path.GetDirectoryName(path)!));
        AddClose();
    }
}

/// <summary>Маленькое окно у трея.</summary>
public sealed class QuickWindow : Window
{
    private readonly AppHost _host;

    public QuickWindow(AppHost host)
    {
        _host = host;
        Title = L.T("Быстрое управление");
        Width = 320;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.ToolWindow;
        Topmost = true;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "BgBrush");
        SetResourceReference(ForegroundProperty, "TextBrush");
        SourceInitialized += (_, _) => Theme.StyleTitleBar(this);

        var area = SystemParameters.WorkArea;
        SizeChanged += (_, _) =>
        {
            Left = area.Right - ActualWidth - 12;
            Top = area.Bottom - ActualHeight - 12;
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        _host.Engine.StateChanged += Build;
        Closed += (_, _) => _host.Engine.StateChanged -= Build;
        Build();
    }

    private void Build()
    {
        var state = _host.Engine.State;
        var current = state.Current;
        var panel = Ui.Column(
            Ui.Margined(Ui.Text(current?.DisplayTitle ?? L.T("Обычные обои Windows"), 14, true), 0, 0, 0, 10),
            Ui.AsyncButton(L.T("Следующие обои"), () => _host.Engine.NextAsync(), "AccentButton"),
            Ui.AsyncButton(_host.Settings.AutoChangePaused ? L.T("Продолжить автосмену") : L.T("Пауза автосмены"),
                () => _host.Engine.SetPausedAsync(!_host.Settings.AutoChangePaused)),
            current != null || state.Pinned
                ? Ui.AsyncButton(state.Pinned ? L.T("Открепить обои") : L.T("Закрепить эти обои"),
                    () => _host.Engine.PinAsync(state.Pinned ? null : current!.Id))
                : null,
            current != null
                ? Ui.Button(current.Favorite ? L.T("★ В избранном") : L.T("☆ В избранное"), () =>
                {
                    _host.Library.SetFavorite(new[] { current.Id }, !current.Favorite);
                    Build();
                })
                : null,
            Ui.Button(L.T("Открыть MyPlace Wallpapers"), () =>
            {
                (Application.Current as App)?.ShowMainWindow();
                Close();
            }));
        panel.Margin = new Thickness(14, 14, 6, 6);
        Content = panel;
    }
}
