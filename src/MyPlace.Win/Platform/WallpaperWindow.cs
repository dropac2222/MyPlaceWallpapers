using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MyPlace.Core.Models;
using MyPlace.Core.Services;
using MyPlace.Win.UI;

namespace MyPlace.Win.Platform;

/// <summary>
/// Окно с обоями. Два слоя: новый плавно проявляется поверх старого (crossfade). Видео идёт по кругу без звука.
/// </summary>
public sealed class WallpaperWindow : Window
{
    private sealed class Layer
    {
        public readonly FitPanel Host = new() { Opacity = 0, IsHitTestVisible = false, Background = Brushes.Black };
        public readonly Image Image = new() { Stretch = Stretch.Fill, Visibility = Visibility.Collapsed };
        public readonly MediaElement Video = new()
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            Stretch = Stretch.Fill,
            IsMuted = true,
            Volume = 0,
            Visibility = Visibility.Collapsed,
        };

        public Layer()
        {
            RenderOptions.SetBitmapScalingMode(Image, BitmapScalingMode.HighQuality);
            Host.Children.Add(Image);
            Host.Children.Add(Video);
            Video.MediaEnded += (_, _) =>
            {
                Video.Position = TimeSpan.Zero;
                Video.Play();
            };
        }

        public void Clear()
        {
            try { Video.Stop(); } catch (InvalidOperationException) { }
            Video.Close();
            Video.Source = null;
            Image.Source = null;
            Image.Visibility = Visibility.Collapsed;
            Video.Visibility = Visibility.Collapsed;
            Host.Opacity = 0;
        }
    }

    private readonly Layer[] _layers = { new Layer(), new Layer() };
    private int _front = -1;
    private bool _paused;

    public WallpaperWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = false;
        Background = Brushes.Black;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -20000;
        Top = -20000;
        Width = 640;
        Height = 360;

        var root = new Grid { Background = Brushes.Black, ClipToBounds = true };
        foreach (var layer in _layers) root.Children.Add(layer.Host);
        Content = root;
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    public async Task<bool> ShowContentAsync(string path, MediaKind kind, DisplayOptions display)
    {
        int next = _front == 0 ? 1 : 0;
        var layer = _layers[next];
        layer.Clear();

        bool loaded = kind == MediaKind.Photo
            ? await LoadPhotoAsync(layer, path, display)
            : await LoadVideoAsync(layer, path, display);
        if (!loaded)
        {
            layer.Clear();
            return false;
        }

        Panel.SetZIndex(layer.Host, 2);
        if (_front >= 0) Panel.SetZIndex(_layers[_front].Host, 1);

        if (display.TransitionMs > 0) await FadeInAsync(layer.Host, display.TransitionMs);
        else layer.Host.Opacity = 1;

        if (_front >= 0) _layers[_front].Clear();
        _front = next;
        if (_paused) SetVideoPaused(true);
        return true;
    }

    public void ClearContent()
    {
        foreach (var layer in _layers) layer.Clear();
        _front = -1;
    }

    public void SetVideoPaused(bool paused)
    {
        _paused = paused;
        if (_front < 0 || _layers[_front].Video.Source == null) return;
        try
        {
            if (paused) _layers[_front].Video.Pause();
            else _layers[_front].Video.Play();
        }
        catch (InvalidOperationException) { }
    }

    private static async Task<bool> LoadPhotoAsync(Layer layer, string path, DisplayOptions display)
    {
        var (screenW, screenH) = DesktopHost.ScreenSize();
        var bitmap = await Task.Run(() => Images.Load(path, Math.Max(screenW, 640), Math.Max(screenH, 360),
            cover: display.Fit != FitMode.Fit));
        if (bitmap == null) return false;
        layer.Image.Source = bitmap;
        layer.Image.Visibility = Visibility.Visible;
        layer.Host.Set(new Size(bitmap.PixelWidth, bitmap.PixelHeight), display.Fit, display.PosX, display.PosY);
        return true;
    }

    private static async Task<bool> LoadVideoAsync(Layer layer, string path, DisplayOptions display)
    {
        var tcs = new TaskCompletionSource<bool>();
        RoutedEventHandler opened = (_, _) => tcs.TrySetResult(true);
        EventHandler<ExceptionRoutedEventArgs> failed = (_, _) => tcs.TrySetResult(false);
        layer.Video.MediaOpened += opened;
        layer.Video.MediaFailed += failed;
        try
        {
            layer.Video.Visibility = Visibility.Visible;
            layer.Video.Source = new Uri(path);
            layer.Video.Play();
            var winner = await Task.WhenAny(tcs.Task, Task.Delay(10000));
            if (winner != tcs.Task || !tcs.Task.Result) return false;
            layer.Host.Set(new Size(layer.Video.NaturalVideoWidth, layer.Video.NaturalVideoHeight),
                display.Fit, display.PosX, display.PosY);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            layer.Video.MediaOpened -= opened;
            layer.Video.MediaFailed -= failed;
        }
    }

    private static Task FadeInAsync(UIElement element, int milliseconds)
    {
        var tcs = new TaskCompletionSource<bool>();
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
        };
        animation.Completed += (_, _) =>
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            element.Opacity = 1;
            tcs.TrySetResult(true);
        };
        element.BeginAnimation(UIElement.OpacityProperty, animation);
        return tcs.Task;
    }

    /// <summary>Останавливает видео и закрывает окно.</summary>
    public void Dispose()
    {
        ClearContent();
        try { Close(); } catch (InvalidOperationException) { }
    }
}
