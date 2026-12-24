using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MyPlace.Core.Engine;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Dialogs;
using MyPlace.Win.Platform;
using MyPlace.Win.UI;

namespace MyPlace.Win;

public partial class App : Application
{
    private const string MutexName = "MyPlaceWallpapers.SingleInstance";
    private const string ShowEventName = "MyPlaceWallpapers.ShowWindow";

    public static bool IsExiting { get; private set; }

    private AppHost? _host;
    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private MainWindow? _main;
    private QuickWindow? _quick;
    private TrayIcon? _tray;
    private DispatcherTimer? _timer;
    private DispatcherTimer? _videoTimer;
    private bool _sessionLocked;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, args) =>
        {
            AppHost.LogCrash(args.Exception);
            args.Handled = true;
        };

        try
        {
            if (await RunCommandAsync(e.Args)) return;

            // Только одна копия программы: второй запуск просто показывает окно первой.
            _mutex = new Mutex(true, MutexName, out bool first);
            if (!first)
            {
                try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch (Exception) { }
                Shutdown();
                return;
            }
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            new Thread(() =>
            {
                while (_showEvent.WaitOne())
                    Dispatcher.BeginInvoke(new Action(ShowMainWindow));
            }) { IsBackground = true }.Start();

            if (!CheckDataFolder()) { ExitApp(); return; }

            _host = AppHost.Create();
            Theme.Apply(_host.Settings);
            _host.Settings.AutoStart = AutoStart.IsEnabled();

            bool background = e.Args.Contains("--background");
            if (!background && !_host.Settings.WelcomeDone)
            {
                if (new WelcomeWindow(_host).ShowDialog() != true) { ExitApp(); return; }
                _host.Settings.WelcomeDone = true;
                _host.Save();
            }

            _main = new MainWindow(_host);
            _tray = new TrayIcon(
                open: ShowMainWindow,
                quick: ShowQuickWindow,
                next: () => _ = _host.Engine.NextAsync(),
                togglePause: () => _ = _host.Engine.SetPausedAsync(!_host.Settings.AutoChangePaused),
                isPaused: () => _host.Settings.AutoChangePaused,
                exit: ExitApp);
            _host.Engine.Notified += OnNotice;

            if (!background) ShowMainWindow();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += (_, _) => _ = _host.Engine.TickAsync();
            _timer.Start();

            // Видео ставится на паузу, когда поверх идёт игра/фильм на весь экран или компьютер заблокирован.
            _videoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _videoTimer.Tick += (_, _) =>
            {
                if (_host.Surface.ShowingVideo)
                    _host.Surface.SetVideoPaused(_sessionLocked ||
                        (_host.Settings.PauseVideoOnFullscreen && DesktopHost.FullscreenAppActive()));
            };
            _videoTimer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            await _host.Engine.StartAsync();
        }
        catch (Exception ex)
        {
            AppHost.LogCrash(ex);
            MessageBox.Show(L.T("Не удалось запустить программу. Подробности записаны в файл crash.log.") + "\n\n" + ex.Message,
                "MyPlace Wallpapers", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApp();
        }
    }

    /// <summary>Служебные команды: самопроверка и действия установщика.</summary>
    private async Task<bool> RunCommandAsync(string[] args)
    {
        string? Argument(string name, int offset = 1)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + offset < args.Length ? args[i + offset] : null;
        }

        if (args.Contains("--selftest"))
        {
            Shutdown(await SelfTest.RunAsync(Argument("--selftest"), Argument("--selftest", 2)));
            return true;
        }
        if (args.Contains("--set-autostart"))
        {
            AutoStart.Set(Argument("--set-autostart") == "on");
            Shutdown();
            return true;
        }
        if (args.Contains("--uninstall-cleanup"))
        {
            AutoStart.Set(false);
            try
            {
                var folder = new DataFolder(new DataLocation().Current);
                if (File.Exists(folder.SettingsFile) &&
                    folder.LoadSettings().OriginalWallpaper is { } original && File.Exists(original))
                    DesktopHost.SetSystemWallpaper(original);
            }
            catch (Exception) { }
            Shutdown();
            return true;
        }
        return false;
    }

    /// <summary>Если библиотека перенесена на диск, которого сейчас нет, не создаём пустую вместо неё.</summary>
    private static bool CheckDataFolder()
    {
        var location = new DataLocation();
        while (location.IsCustom && !Directory.Exists(location.Current))
        {
            var answer = MessageBox.Show(
                "Папка библиотеки не найдена / Теку бібліотеки не знайдено / Library folder not found:\n" + location.Current +
                "\n\nДа / Yes — повторить (retry)\nНет / No — использовать стандартную папку (use the default folder)\n" +
                "Отмена / Cancel — выйти (exit)",
                "MyPlace Wallpapers", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.Cancel) return false;
            if (answer == MessageBoxResult.No) location.Reset();
        }
        return true;
    }

    private void OnNotice(Notice notice, string message)
    {
        var n = _host!.Settings.Notifications;
        bool enabled = notice switch
        {
            Notice.WallpaperChanged => n.WallpaperChanged,
            Notice.WeatherUnavailable => n.WeatherUnavailable,
            Notice.LocationUnavailable => n.LocationUnavailable,
            Notice.UnsupportedFile => n.UnsupportedFile,
            Notice.NothingMatches => n.NothingMatches,
            _ => n.AddonFailed,
        };
        if (enabled) Dispatcher.BeginInvoke(new Action(() => _tray?.Notify(message)));
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume && e.Mode != PowerModes.StatusChange) return;
        int delay = e.Mode == PowerModes.Resume ? 8000 : 1000; // после сна даём сети проснуться
        Dispatcher.BeginInvoke(new Action(async () =>
        {
            await Task.Delay(delay);
            if (_host != null && !IsExiting) await _host.Engine.TickAsync();
        }));
    }

    private void OnDisplayChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(new Action(() => _host?.Surface.Maintain()));

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock) _sessionLocked = true;
        if (e.Reason == SessionSwitchReason.SessionUnlock) _sessionLocked = false;
    }

    public void ShowMainWindow()
    {
        if (_main == null) return;
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    public void ShowQuickWindow()
    {
        if (_host == null) return;
        if (_quick is { IsVisible: true }) { _quick.Activate(); return; }
        _quick = new QuickWindow(_host);
        _quick.Show();
        _quick.Activate();
    }

    /// <summary>Перезапуск (после переноса или восстановления библиотеки).</summary>
    public static void Restart()
    {
        if (Current is App app)
        {
            try { app._mutex?.ReleaseMutex(); app._mutex?.Dispose(); app._mutex = null; } catch (Exception) { }
        }
        if (Environment.ProcessPath is { } exe) System.Diagnostics.Process.Start(exe);
        ExitApp();
    }

    public static void ExitApp()
    {
        if (IsExiting) return;
        IsExiting = true;
        if (Current is App app)
        {
            app._timer?.Stop();
            app._videoTimer?.Stop();
            SystemEvents.PowerModeChanged -= app.OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= app.OnDisplayChanged;
            SystemEvents.SessionSwitch -= app.OnSessionSwitch;
            app._tray?.Dispose();
            app._host?.Shutdown();
            try { app._mutex?.ReleaseMutex(); } catch (Exception) { }
        }
        Current.Shutdown();
    }

    /// <summary>Полное удаление данных (после двух подтверждений).</summary>
    public static void WipeAndExit(AppHost host)
    {
        if (Current is not App app) return;
        app._timer?.Stop();
        app._videoTimer?.Stop();
        app._host = null; // чтобы при выходе ничего не записать обратно
        AppHost.StopLogging();

        host.Surface.Clear();
        host.Surface.Dispose();
        AutoStart.Set(false);
        var errors = DataWiper.Wipe(host.Folder);
        host.Location.Reset();

        MessageBox.Show(errors.Count == 0
                ? L.T("Все данные MPW удалены. Программа сейчас закроется.")
                : L.F("Удалить удалось не всё. Проверьте вручную: {0}", string.Join("\n", errors)),
            "MyPlace Wallpapers", MessageBoxButton.OK, MessageBoxImage.Information);
        ExitApp();
    }
}
