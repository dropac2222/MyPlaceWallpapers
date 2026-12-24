using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Interop;
using MyPlace.Core.Models;
using MyPlace.Core.Services;

namespace MyPlace.Win.Platform;

/// <summary>
/// Показ обоев в Windows. Основной режим — «живые обои»: окно за значками рабочего стола (фото и видео),
/// системные обои при этом не меняются. Если встроиться не удалось — обычные обои Windows (только фото).
/// </summary>
public sealed class WindowsWallpaperSurface : IWallpaperSurface
{
    private readonly bool _allowLive;
    private readonly AppSettings _settings;
    private WallpaperWindow? _window;
    private IntPtr _handle;
    private IntPtr _parent;
    private (string Path, MediaKind Kind, DisplayOptions Display)? _last;
    private bool _videoPaused;

    public bool IsLive => _window != null;

    public WindowsWallpaperSurface(AppSettings settings, bool allowLive = true)
    {
        _settings = settings;
        _allowLive = allowLive;
        if (allowLive) TryCreateLive();
    }

    public async Task<bool> ShowAsync(string fullPath, MediaKind kind, DisplayOptions display)
    {
        if (_window != null)
        {
            _window.Show();
            bool ok = await _window.ShowContentAsync(fullPath, kind, display);
            if (ok) _last = (fullPath, kind, display);
            else if (_last == null) _window.Hide();
            return ok;
        }

        if (kind == MediaKind.Video) return false;
        _settings.OriginalWallpaper ??= DesktopHost.GetSystemWallpaper();
        DesktopHost.SetFitStyle(display.Fit);
        bool set = DesktopHost.SetSystemWallpaper(fullPath);
        if (set) _last = (fullPath, kind, display);
        return set;
    }

    public void Clear()
    {
        _last = null;
        if (_window != null)
        {
            _window.ClearContent();
            _window.Hide();
        }
        else RestoreSystemWallpaper();
    }

    /// <summary>Возвращает обои, которые были до запуска программы (нужно только в запасном режиме).</summary>
    public void RestoreSystemWallpaper()
    {
        if (_settings.OriginalWallpaper is { Length: > 0 } original && File.Exists(original))
            DesktopHost.SetSystemWallpaper(original);
    }

    public void SetVideoPaused(bool paused)
    {
        if (_videoPaused == paused) return;
        _videoPaused = paused;
        _window?.SetVideoPaused(paused);
    }

    public bool ShowingVideo => _window != null && _last?.Kind == MediaKind.Video;

    public void Maintain()
    {
        if (!_allowLive) return;

        if (_window == null)
        {
            // Например, при автозапуске рабочий стол мог быть ещё не готов — пробуем снова.
            if (TryCreateLive()) Reshow();
            return;
        }

        if (!DesktopHost.IsAlive(_handle, _parent))
        {
            // Проводник перезапускался и унёс окно обоев с собой — создаём заново.
            CloseWindow();
            if (TryCreateLive()) Reshow();
            return;
        }

        if (_last != null) DesktopHost.Reposition(_handle, _parent); // на случай смены разрешения экрана
    }

    private void Reshow()
    {
        if (_last is { } last) _ = _window!.ShowContentAsync(last.Path, last.Kind, last.Display);
        else _window!.Hide();
    }

    public void Dispose() => CloseWindow();

    private bool TryCreateLive()
    {
        WallpaperWindow? window = null;
        try
        {
            window = new WallpaperWindow();
            window.Show();
            IntPtr handle = new WindowInteropHelper(window).Handle;
            IntPtr parent = DesktopHost.Attach(handle);
            if (parent == IntPtr.Zero)
            {
                window.Dispose();
                return false;
            }
            _window = window;
            _handle = handle;
            _parent = parent;
            if (_last == null) window.Hide(); // пока показывать нечего — не закрываем обои Windows чёрным
            return true;
        }
        catch (Exception)
        {
            try { window?.Dispose(); } catch (Exception) { }
            return false;
        }
    }

    private void CloseWindow()
    {
        try { _window?.Dispose(); } catch (Exception) { }
        _window = null;
        _handle = IntPtr.Zero;
        _parent = IntPtr.Zero;
    }
}
