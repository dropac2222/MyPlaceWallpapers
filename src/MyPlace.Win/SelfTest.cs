using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MyPlace.Core.Models;
using MyPlace.Core.Storage;
using MyPlace.Win.Dialogs;
using MyPlace.Win.Platform;

namespace MyPlace.Win;

/// <summary>
/// Автопроверка: запуск программы с ключом --selftest создаёт все окна и страницы, добавляет тестовый файл
/// и прогоняет движок. Так ошибки в оформлении находятся на сборке, а не у пользователя.
/// </summary>
internal static class SelfTest
{
    public static async Task<int> RunAsync(string? logPath)
    {
        var log = new StringBuilder();
        int failures = 0;
        string temp = Path.Combine(Path.GetTempPath(), "myplace-selftest-" + Guid.NewGuid().ToString("N"));

        async Task Step(string name, Func<Task> body)
        {
            try { await body(); log.AppendLine("OK    " + name); }
            catch (Exception ex) { failures++; log.AppendLine("FAIL  " + name + "\n" + ex); }
        }

        async Task Pump() => await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

        // Страховка от зависания
        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(120) };
        watchdog.Tick += (_, _) =>
        {
            File.WriteAllText(logPath ?? "selftest.log", log + "\nFAIL  Превышено время самопроверки (зависание)");
            Environment.Exit(3);
        };
        watchdog.Start();

        AppHost? host = null;
        MainWindow? main = null;

        await Step("Создание частей программы и окна обоев", async () =>
        {
            host = AppHost.Create(temp, liveSurface: true, weather: false);
            log.AppendLine("INFO  Режим показа: " + host.Surface.ModeDescription);
            await Task.CompletedTask;
        });
        if (host == null) return Finish(log, logPath, failures + 1, watchdog);

        await Step("Темы оформления (светлая и тёмная)", async () =>
        {
            ThemeManager.Apply("light");
            ThemeManager.Apply("dark");
            await Task.CompletedTask;
        });

        await Step("Главное окно и четыре страницы", async () =>
        {
            main = new MainWindow(host!);
            main.Show();
            for (int i = 0; i < 4; i++)
            {
                main.ShowPage(i);
                main.UpdateLayout();
                await Pump();
            }
        });

        await Step("Диалоги (пункт, список пунктов, параметры файла)", async () =>
        {
            var place = host!.Library.AddPlace("Тестовый пункт", 50.45, 30.52, 10);

            var d1 = new PlaceDialog(host, null);
            d1.Show(); d1.UpdateLayout(); await Pump(); d1.Close();

            var d2 = new PlacesDialog(host);
            d2.Show(); d2.UpdateLayout(); await Pump(); d2.Close();

            var tags = new MediaTags();
            tags.PlaceIds.Add(place.Id);
            var d3 = new MediaTagsDialog(host, tags, "Проверка", false);
            d3.Show(); d3.UpdateLayout(); await Pump(); d3.Close();
        });

        await Step("Добавление файла, выбор и показ обоев", async () =>
        {
            string png = Path.Combine(temp, "test.png");
            var pixels = new byte[64 * 64 * 3];
            for (int i = 0; i < pixels.Length; i += 3) { pixels[i] = 200; pixels[i + 1] = 120; pixels[i + 2] = 40; }
            var bitmap = BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgr24, null, pixels, 64 * 3);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(png)) encoder.Save(stream);

            var place = host!.Library.Places[0];
            var tags = new MediaTags();
            tags.PlaceIds.Add(place.Id);
            var result = await host.Library.AddFilesAsync(new[] { png }, tags);
            if (result.Added.Count != 1) throw new Exception("файл не добавлен");

            await host.Engine.SetManualPlaceAsync(place.Id);
            if (host.Engine.State.Current == null)
                throw new Exception("обои не показаны. Заметка: " + host.Engine.State.WallpaperNote);
            await host.Engine.NextAsync();
            await host.Engine.RefreshAsync();
        });

        await Step("Страницы с данными (список файлов, настройки)", async () =>
        {
            main!.ShowPage(1); main.UpdateLayout(); await Pump();
            main.ShowPage(0); main.UpdateLayout(); await Pump();
            main.ShowPage(2); main.UpdateLayout(); await Pump();
        });

        await Step("Значок в трее", async () =>
        {
            using var tray = new TrayIcon(() => { }, () => { }, () => { }, () => false, () => { });
            await Task.CompletedTask;
        });

        await Step("Резервная копия", async () =>
        {
            string zip = await Task.Run(() => BackupService.CreateBackup(host!.Folder));
            if (!File.Exists(zip)) throw new Exception("файл копии не создан");
        });

        try { main?.Close(); } catch (Exception) { }
        host.Shutdown();
        try { Directory.Delete(temp, true); } catch (Exception) { }
        return Finish(log, logPath, failures, watchdog);
    }

    private static int Finish(StringBuilder log, string? logPath, int failures, DispatcherTimer watchdog)
    {
        watchdog.Stop();
        log.AppendLine(failures == 0 ? "\nРЕЗУЛЬТАТ: всё в порядке" : "\nРЕЗУЛЬТАТ: ошибок — " + failures);
        try { File.WriteAllText(logPath ?? "selftest.log", log.ToString()); } catch (Exception) { }
        return failures == 0 ? 0 : 1;
    }
}
