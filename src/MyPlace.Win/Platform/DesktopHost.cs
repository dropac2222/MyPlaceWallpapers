using System;
using static MyPlace.Win.Platform.NativeMethods;

namespace MyPlace.Win.Platform;

/// <summary>
/// Встраивает окно обоев «за значки рабочего стола» (приём с окном WorkerW, как в Lively Wallpaper).
/// Поддерживаются обе схемы устройства рабочего стола: классическая и Windows 11 24H2.
/// </summary>
internal static class DesktopHost
{
    /// <summary>Находит окно, внутри которого можно показывать обои. Нет рабочего стола — IntPtr.Zero.</summary>
    public static IntPtr FindWallpaperParent()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;

        // Просим рабочий стол создать окно WorkerW за значками.
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);

        // Классическая схема: берём WorkerW, идущий сразу ПОСЛЕ окна со значками (SHELLDLL_DefView).
        IntPtr workerW = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            if (FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                workerW = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        if (workerW != IntPtr.Zero) return workerW;

        // Windows 11 24H2 и новее: WorkerW — дочернее окно Progman.
        IntPtr child = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (child != IntPtr.Zero) return child;

        return progman;
    }

    /// <summary>Делает окно дочерним для рабочего стола. Возвращает родителя или IntPtr.Zero при неудаче.</summary>
    public static IntPtr Attach(IntPtr window)
    {
        IntPtr parent = FindWallpaperParent();
        if (parent == IntPtr.Zero || window == IntPtr.Zero) return IntPtr.Zero;

        SetParent(window, parent);

        long style = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
        style = (style & ~WS_POPUP & ~WS_CAPTION & ~WS_THICKFRAME) | WS_CHILD;
        SetWindowLongPtr(window, GWL_STYLE, new IntPtr(style));

        long ex = GetWindowLongPtr(window, GWL_EXSTYLE).ToInt64();
        ex = (ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW;
        SetWindowLongPtr(window, GWL_EXSTYLE, new IntPtr(ex));

        Reposition(window, parent);
        return GetParent(window) == parent ? parent : IntPtr.Zero;
    }

    /// <summary>Растягивает окно на основной монитор (несколько мониторов по ТЗ не нужны).</summary>
    public static void Reposition(IntPtr window, IntPtr parent)
    {
        int width = GetSystemMetrics(0);   // SM_CXSCREEN
        int height = GetSystemMetrics(1);  // SM_CYSCREEN
        var origin = new POINT { X = 0, Y = 0 };
        ScreenToClient(parent, ref origin);
        SetWindowPos(window, HWND_BOTTOM, origin.X, origin.Y, width, height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED);
    }

    public static (int Width, int Height) ScreenSize() => (GetSystemMetrics(0), GetSystemMetrics(1));

    public static bool IsAlive(IntPtr window, IntPtr parent) =>
        window != IntPtr.Zero && parent != IntPtr.Zero && IsWindow(window) && IsWindow(parent) && GetParent(window) == parent;

    public static string? GetSystemWallpaper()
    {
        var buffer = new System.Text.StringBuilder(520);
        return SystemParametersInfoGet(0x0073, (uint)buffer.Capacity, buffer, 0) ? buffer.ToString() : null; // SPI_GETDESKWALLPAPER
    }

    /// <summary>Способ вписывания для запасного режима (системные обои).</summary>
    public static void SetFitStyle(MyPlace.Core.Models.FitMode fit)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true);
        key?.SetValue("WallpaperStyle", fit switch
        {
            MyPlace.Core.Models.FitMode.Fit => "6",
            MyPlace.Core.Models.FitMode.Stretch => "2",
            _ => "10",
        });
        key?.SetValue("TileWallpaper", "0");
    }

    /// <summary>Идёт полноэкранная игра, видео или презентация.</summary>
    public static bool FullscreenAppActive() =>
        SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4;

    /// <summary>Запасной вариант: обычные обои Windows (только фото, без плавных переходов).</summary>
    public static bool SetSystemWallpaper(string path) =>
        SystemParametersInfo(0x0014, 0, path, 0x01 | 0x02); // SPI_SETDESKWALLPAPER, UPDATEINIFILE | SENDCHANGE
}
