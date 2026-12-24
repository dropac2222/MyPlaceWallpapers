using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Packs;
using MyPlace.Win.Dialogs;
using MyPlace.Win.Pages;
using MyPlace.Win.UI;

namespace MyPlace.Win;

/// <summary>
/// Автопроверка: запуск программы с ключом --selftest создаёт все окна и страницы, добавляет тестовые файлы,
/// прогоняет движок и сохраняет снимки окон. Так ошибки находятся на сборке, а не у пользователя.
/// </summary>
internal static class SelfTest
{
    public static async Task<int> RunAsync(string? logPath, string? screenshotDir)
    {
        var log = new StringBuilder();
        int failures = 0;
        string temp = Path.Combine(Path.GetTempPath(), "myplace-selftest-" + Guid.NewGuid().ToString("N"));
        string log_ = logPath ?? "selftest.log";
        if (screenshotDir != null) Directory.CreateDirectory(screenshotDir);

        async Task Pump() => await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

        async Task Step(string name, Func<Task> body)
        {
            try { await body(); log.AppendLine("OK    " + name); }
            catch (Exception ex) { failures++; log.AppendLine("FAIL  " + name + Environment.NewLine + ex); }
            File.WriteAllText(log_, log.ToString());
        }

        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(180) };
        watchdog.Tick += (_, _) =>
        {
            File.AppendAllText(log_, "FAIL  Превышено время самопроверки (зависание)");
            Environment.Exit(3);
        };
        watchdog.Start();

        void Shot(Window window, string name)
        {
            if (screenshotDir == null || window.Content is not FrameworkElement root) return;
            window.UpdateLayout();
            int width = (int)Math.Max(1, root.ActualWidth), height = (int)Math.Max(1, root.ActualHeight);
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                var area = new Rect(0, 0, width, height);
                context.DrawRectangle(window.Background, null, area);
                context.DrawRectangle(new VisualBrush(root), null, area);
            }
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(screenshotDir, name + ".png"));
            encoder.Save(file);
        }

        async Task Open(Window window, string name)
        {
            window.ShowInTaskbar = false;
            window.Show();
            await Pump();
            Shot(window, name);
            window.Close();
        }

        AppHost? host = null;
        MainWindow? main = null;

        await Step("Создание частей программы", () =>
        {
            host = AppHost.Create(temp, online: false);
            Theme.Apply(host.Settings);
            return Task.CompletedTask;
        });
        if (host == null) return Finish();

        await Step("Добавление фото с условиями и подбор обоев", async () =>
        {
            var sources = Path.Combine(temp, "sources");
            Directory.CreateDirectory(sources);
            var first = Path.Combine(sources, "Закат.png");
            var second = Path.Combine(sources, "Горы.png");
            SavePicture(first, Colors.OrangeRed);
            SavePicture(second, Colors.SteelBlue);
            await host.Library.AddFilesAsync(new[] { first }, new PackInfo { Title = "Закат" }, null);
            await host.Library.AddFilesAsync(new[] { second }, new PackInfo { Title = "Горы" }, null);
            if (host.Library.Items.Count != 2) throw new InvalidOperationException("Файлы не добавились");
            await host.Engine.StartAsync();
            await host.Engine.NextAsync();
            if (host.Engine.State.Current == null) throw new InvalidOperationException("Обои не выбраны");
            log.AppendLine("INFO  Живой слой за значками: " + host.Surface.IsLive);
        });

        await Step("Pack: выгрузка и загрузка", () =>
        {
            var folder = Path.Combine(temp, "pack-export");
            int count = host.Library.ExportPack(host.Library.Items.Select(i => i.Id).ToList(), folder);
            var result = host.Library.ImportPack(folder);
            if (count != 2 || result.Added != 2) throw new InvalidOperationException($"Pack: {count}/{result.Added}");
            return Task.CompletedTask;
        });

        await Step("Главное окно: все разделы", async () =>
        {
            main = new MainWindow(host) { ShowInTaskbar = false };
            main.Show();
            for (int page = 0; page < 5; page++)
            {
                main.Navigate(page);
                await Pump();
                await Task.Delay(300);
                await Pump();
                Shot(main, "page-" + page);
            }
        });

        await Step("Настройки: все категории", async () =>
        {
            main!.Navigate(3);
            await Pump();
            var settings = Find<SettingsPage>(main) ?? throw new InvalidOperationException("Нет страницы настроек");
            for (int section = 0; section < SettingsPage.SectionCount; section++)
            {
                settings.Show(section);
                await Pump();
                Shot(main, "settings-" + section);
            }
        });

        await Step("Темы и языки", async () =>
        {
            foreach (var theme in new[] { "white", "blue", "lilac", "fullblack", "custom", "black" })
            {
                host.Settings.Theme = theme;
                host.Settings.LightningFrame = theme == "black";
                Theme.Apply(host.Settings);
                main!.Navigate(0);
                await Pump();
                Shot(main, "theme-" + theme);
            }
            foreach (var language in new[] { "uk", "en", "ru" })
            {
                host.Settings.Language = L.Language = language;
                main!.Build();
                for (int page = 0; page < 5; page++) { main.Navigate(page); await Pump(); }
                main.Navigate(0);
                await Pump();
                Shot(main, "language-" + language);
            }
        });

        await Step("Все диалоговые окна", async () =>
        {
            var item = host.Library.Items.First();
            await Open(new ConditionsDialog(host, new PackInfo { Title = item.DisplayTitle }, 1, false), "dialog-conditions");
            await Open(new PlaceDialog(host, null), "dialog-place");
            await Open(new PlacesDialog(host), "dialog-places");
            await Open(new WelcomeWindow(host), "dialog-welcome");
            await Open(new LegalWindow(accept: true), "dialog-legal");
            await Open(new DeleteAllDialog(host), "dialog-delete");
            await Open(new PropertiesDialog(host, item), "dialog-properties");
            await Open(new QuickWindow(host), "dialog-quick");
            await Open(new CollectionsDialog(host), "dialog-collections");
            await Open(new PacksDialog(host), "dialog-packs");
            await Open(new HolidayDialog(host.Settings.Holidays[0]), "dialog-holiday");
            await Open(new ViewerWindow(host.Library.FullPath(item)!, item.Kind), "dialog-viewer");
        });

        await Step("Завершение", () =>
        {
            main?.Close();
            host.Shutdown();
            return Task.CompletedTask;
        });

        return Finish();

        int Finish()
        {
            watchdog.Stop();
            log.AppendLine(failures == 0 ? "RESULT: OK" : "RESULT: FAILURES " + failures);
            File.WriteAllText(log_, log.ToString());
            try { Directory.Delete(temp, true); } catch (Exception) { }
            return failures == 0 ? 0 : 1;
        }
    }

    private static T? Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T found) return found;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            if (Find<T>(child) is { } result) return result;
        return null;
    }

    private static void SavePicture(string path, Color color)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new LinearGradientBrush(color, Colors.Black, 90), null, new Rect(0, 0, 640, 360));
        }
        var bitmap = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
