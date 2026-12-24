using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MyPlace.Core.Models;
using MyPlace.Win.Platform;

namespace MyPlace.Win.UI;

public static class Images
{
    private static readonly Dictionary<string, ImageSource> Cache = new();

    /// <summary>
    /// Загружает фото не крупнее, чем нужно, с учётом поворота из данных камеры. Файл не блокируется.
    /// </summary>
    public static BitmapSource? Load(string path, int maxWidth, int maxHeight, bool cover = false)
    {
        try
        {
            int width, height, orientation = 1;
            using (var stream = File.OpenRead(path))
            {
                var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                width = frame.PixelWidth;
                height = frame.PixelHeight;
                try
                {
                    if (frame.Metadata is BitmapMetadata meta && meta.GetQuery("System.Photo.Orientation") is ushort o)
                        orientation = o;
                }
                catch (Exception ex) when (ex is NotSupportedException or ArgumentException or COMException) { }
            }

            bool turned = orientation is 6 or 8;
            double sx = (double)maxWidth / (turned ? height : width);
            double sy = (double)maxHeight / (turned ? width : height);
            double scale = cover ? Math.Max(sx, sy) : Math.Min(sx, sy);

            var image = new BitmapImage();
            using (var stream = File.OpenRead(path))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                if (scale < 1) image.DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
                image.EndInit();
            }
            image.Freeze();

            double angle = orientation switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
            if (angle == 0) return image;
            var rotated = new TransformedBitmap(image, new RotateTransform(angle));
            rotated.Freeze();
            return rotated;
        }
        catch (Exception)
        {
            return null; // повреждённый файл или нет кодека
        }
    }

    /// <summary>Миниатюра для списка (фото — сами, видео — средствами Windows).</summary>
    public static ImageSource? Thumbnail(string path, MediaKind kind)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(path, out var cached)) return cached;
        }
        ImageSource? image = kind == MediaKind.Photo ? Load(path, 264, 148, cover: true) : ShellThumbnail(path);
        if (image != null)
        {
            lock (Cache)
            {
                if (Cache.Count > 300) Cache.Clear();
                Cache[path] = image;
            }
        }
        return image;
    }

    private static ImageSource? ShellThumbnail(string path)
    {
        IntPtr bitmap = IntPtr.Zero;
        try
        {
            var iid = typeof(NativeMethods.IShellItemImageFactory).GUID;
            NativeMethods.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory);
            if (factory.GetImage(new NativeMethods.SIZE { Width = 264, Height = 148 }, 0, out bitmap) != 0) return null;
            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (bitmap != IntPtr.Zero) NativeMethods.DeleteObject(bitmap);
        }
    }
}
