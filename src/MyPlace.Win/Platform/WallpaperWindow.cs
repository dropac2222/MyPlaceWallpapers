using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using MyPlace.Core.Models;

namespace MyPlace.Win.Platform;

/// <summary>
/// Окно с обоями. Внутри два слоя: новый слой плавно проявляется (альфа-прозрачность) поверх старого — crossfade.
/// Видео проигрывается по кругу без звука.
/// </summary>
public sealed class WallpaperWindow : Window
{
    private sealed class Layer
    {
        public readonly Grid Host = new() { Opacity = 0, IsHitTestVisible = false };
        public readonly Image Image = new() { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
        public readonly MediaElement Video = new()
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            Stretch = Stretch.UniformToFill,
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
            Video.Source = null;
            Image.Source = null;
            Image.Visibility = Visibility.Collapsed;
            Video.Visibility = Visibility.Collapsed;
        }
    }

    private readonly Layer[] _layers = { new Layer(), new Layer() };
    private int _front = -1;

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

    public async Task<bool> ShowContentAsync(string path, MediaKind kind)
    {
        int next = _front == 0 ? 1 : 0;
        var layer = _layers[next];
        layer.Clear();

        bool loaded = kind == MediaKind.Photo
            ? await LoadPhotoAsync(layer, path)
            : await LoadVideoAsync(layer, path);
        if (!loaded)
        {
            layer.Clear();
            return false;
        }

        Panel.SetZIndex(layer.Host, 2);
        if (_front >= 0) Panel.SetZIndex(_layers[_front].Host, 1);

        await FadeInAsync(layer.Host, _front < 0 ? 500 : 1300);

        if (_front >= 0)
        {
            _layers[_front].Clear();
            _layers[_front].Host.Opacity = 0;
        }
        _front = next;
        return true;
    }

    private static async Task<bool> LoadPhotoAsync(Layer layer, string path)
    {
        var (screenW, screenH) = DesktopHost.ScreenSize();
        try
        {
            var bitmap = await Task.Run(() =>
            {
                // Сначала узнаём размер, чтобы не держать в памяти огромную картинку целиком.
                var frame = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                int w = frame.PixelWidth, h = frame.PixelHeight;

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(path);
                if (w >= h) { if (w > screenW && screenW > 0) image.DecodePixelWidth = screenW; }
                else { if (h > screenH && screenH > 0) image.DecodePixelHeight = screenH; }
                image.EndInit();
                image.Freeze();
                return image;
            });
            layer.Image.Source = bitmap;
            layer.Image.Visibility = Visibility.Visible;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static async Task<bool> LoadVideoAsync(Layer layer, string path)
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
            return winner == tcs.Task && tcs.Task.Result;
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
        foreach (var layer in _layers) layer.Clear();
        try { Close(); } catch (InvalidOperationException) { }
    }
}
