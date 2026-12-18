using System;
using System.Threading.Tasks;
using System.Windows.Interop;
using MyPlace.Core.Models;
using MyPlace.Core.Services;

namespace MyPlace.Win.Platform;

/// <summary>
/// Показ обоев в Windows. Основной режим — «живые обои»: окно за значками рабочего стола (фото и видео).
/// Если встроиться не удалось, работает запасной режим: обычные обои Windows (только фото).
/// Окно обоев автоматически пересоздаётся, если проводник перезапустился.
/// </summary>
public sealed class WindowsWallpaperSurface : IWallpaperSurface
{
    private readonly bool _allowLive;
    private WallpaperWindow? _window;
    private IntPtr _handle;
    private IntPtr _parent;
    private string? _lastPath;
    private MediaKind _lastKind;

    public bool IsLive => _window != null;

    public WindowsWallpaperSurface(bool allowLive = true)
    {
        _allowLive = allowLive;
        if (allowLive) TryCreateLive();
    }

    public string ModeDescription => IsLive
        ? "Живые обои: окно за значками рабочего стола (фото и видео)"
        : "Запасной режим: системные обои Windows, только фото (встроиться за значки рабочего стола не удалось)";

    public async Task<bool> ShowAsync(string fullPath, MediaKind kind)
    {
        _lastPath = fullPath;
        _lastKind = kind;

        if (_window != null)
            return await _window.ShowContentAsync(fullPath, kind);

        if (kind == MediaKind.Video) return false;
        return DesktopHost.SetSystemWallpaper(fullPath);
    }

    public void Maintain()
    {
        if (!_allowLive) return;

        if (_window == null)
        {
            // Например, при автозапуске рабочий стол мог быть ещё не готов — пробуем снова.
            if (TryCreateLive() && _lastPath != null)
                _ = _window!.ShowContentAsync(_lastPath, _lastKind);
            return;
        }

        if (!DesktopHost.IsAlive(_handle, _parent))
        {
            // Проводник перезапускался и унёс окно обоев с собой — создаём заново.
            CloseWindow();
            if (TryCreateLive() && _lastPath != null)
                _ = _window!.ShowContentAsync(_lastPath, _lastKind);
            return;
        }

        DesktopHost.Reposition(_handle, _parent); // на случай смены разрешения экрана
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
