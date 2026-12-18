using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MyPlace.Win.Platform;

namespace MyPlace.Win;

public partial class App : Application
{
    private const string MutexName = "MyPlaceWallpapers.SingleInstance";
    private const string ShowEventName = "MyPlaceWallpapers.ShowWindow";

    public static bool IsExiting { get; private set; }
    public static AppHost? Host { get; private set; }

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private MainWindow? _main;
    private TrayIcon? _tray;
    private DispatcherTimer? _timer;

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
            int selfTest = Array.IndexOf(e.Args, "--selftest");
            if (selfTest >= 0)
            {
                string? log = selfTest + 1 < e.Args.Length ? e.Args[selfTest + 1] : null;
                Shutdown(await SelfTest.RunAsync(log));
                return;
            }

            // Только одна копия программы: вторая запуск просто показывает окно первой.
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

            Host = AppHost.Create();
            ThemeManager.Apply(Host.Settings.Theme);
            Host.Settings.AutoStart = AutoStart.IsEnabled();

            _main = new MainWindow(Host);
            _tray = new TrayIcon(
                open: ShowMainWindow,
                next: () => _ = Host.Engine.NextAsync(),
                togglePause: () => _ = Host.Engine.SetPausedAsync(!Host.Settings.AutoChangePaused),
                isPaused: () => Host.Settings.AutoChangePaused,
                exit: ExitApp);

            bool background = e.Args.Contains("--background");
            if (!background) ShowMainWindow();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += (_, _) => _ = Host.Engine.TickAsync();
            _timer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += (_, _) =>
                Dispatcher.BeginInvoke(new Action(() => Host?.Surface.Maintain()));

            await Host.Engine.StartAsync();
        }
        catch (Exception ex)
        {
            AppHost.LogCrash(ex);
            MessageBox.Show("Не удалось запустить программу:\n" + ex.Message +
                            "\n\nПодробности записаны в файл crash.log в папке «Документы\\MyPlaceWallpapers».",
                "MyPlace Wallpapers", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApp();
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume) return;
        // После сна ничего не перепроверяем «вслепую»: движок сам сравнит время с интервалами.
        Dispatcher.BeginInvoke(new Action(async () =>
        {
            await Task.Delay(8000); // даём сети проснуться
            if (Host != null) await Host.Engine.TickAsync();
        }));
    }

    public void ShowMainWindow()
    {
        if (_main == null) return;
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    public static void ExitApp()
    {
        IsExiting = true;
        if (Current is App app)
        {
            app._timer?.Stop();
            app._tray?.Dispose();
            Host?.Shutdown();
            try { app._mutex?.ReleaseMutex(); } catch (Exception) { }
        }
        Current.Shutdown();
    }
}
