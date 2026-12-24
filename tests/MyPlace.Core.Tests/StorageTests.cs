using System.IO.Compression;
using System.Text.RegularExpressions;
using MyPlace.Core.Addons;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;
using MyPlace.Core.Packs;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "myplace-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string File(string name, string content = "x")
    {
        var full = System.IO.Path.Combine(Path, name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        System.IO.File.WriteAllText(full, content);
        return full;
    }
    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}

public class LibraryTests
{
    private static (DataFolder, LibraryService) Create(TempDir temp)
    {
        var folder = new DataFolder(System.IO.Path.Combine(temp.Path, "data"));
        folder.EnsureCreated();
        return (folder, new LibraryService(folder));
    }

    [Fact]
    public async Task AddEditTrashRestoreDelete()
    {
        using var temp = new TempDir();
        var (folder, library) = Create(temp);
        var source = temp.File("photo.jpg");
        var bad = temp.File("virus.exe");

        var result = await library.AddFilesAsync(new[] { source, bad }, new PackInfo());
        var item = Assert.Single(result.Added);
        Assert.Single(result.Unsupported);
        Assert.Equal("photo", item.Title);
        Assert.Matches("^[0-9]{12}\\.jpg$", item.RelativePath);
        Assert.True(File.Exists(source));

        var collection = library.AddCollection("Природа");
        library.SetMembership(new[] { item.Id }, collection.Id, true);
        library.MoveToTrash(new[] { item.Id });
        Assert.Empty(library.Items);
        Assert.Single(library.Trash);

        var reloaded = new LibraryService(folder);
        Assert.Single(reloaded.Trash);
        reloaded.Restore(new[] { item.Id });
        Assert.Contains(collection.Id, Assert.Single(reloaded.Items).Collections);

        var copy = reloaded.FullPath(reloaded.Items[0])!;
        reloaded.DeleteForever(new[] { item.Id });
        Assert.False(File.Exists(copy));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void OldLibraryIsMigrated()
    {
        using var temp = new TempDir();
        var folder = new DataFolder(temp.Path);
        folder.EnsureCreated();
        var id = Guid.NewGuid();
        var place = Guid.NewGuid();
        File.WriteAllText(folder.LibraryFile,
            "{\"schemaVersion\":1,\"places\":[{\"id\":\"" + place + "\",\"name\":\"Самар\",\"latitude\":48.6,\"longitude\":35.2,\"radiusKm\":9}]," +
            "\"items\":[{\"id\":\"" + id + "\",\"relativePath\":\"2026-12/a.jpg\",\"kind\":\"Photo\",\"placeIds\":[\"" + place + "\"],\"seasons\":[\"Winter\"],\"weather\":[\"snow\"]}]}");

        var library = new LibraryService(folder);
        var item = Assert.Single(library.Items);
        Assert.Equal(id.ToString(), item.Id);
        Assert.Equal("Самар", Assert.Single(item.Conditions.Places).Name);
        Assert.Equal(Season.Winter, Assert.Single(item.Conditions.Seasons));
        Assert.Equal("snow", Assert.Single(item.Conditions.Weather));
    }

    [Fact]
    public void PackTextRoundTrip()
    {
        var text = "# комментарий\r\nНазвание: Зимний вечер\r\nМесто: Самар (48.63, 35.22, 10 км); Днепр\r\n" +
                   "Погода: снег, туман\r\nВремя года: зима, 01.12-15.01\r\nВремя суток: вечер, 18:00-21:30\r\n" +
                   "Праздники: Новый год, 14.02\r\nОтключено: погода\r\nПоложение: сверху\r\nМоя заметка: привет\r\n";
        var info = PackText.Parse(text);
        var again = PackText.Parse(PackText.Write(info, Holiday.CreateDefault()));

        Assert.Equal("Зимний вечер", again.Title);
        Assert.Equal(new[] { "Самар", "Днепр" }, again.Conditions.Places.Select(p => p.Name));
        Assert.Equal(10, again.Conditions.Places[0].RadiusKm);
        Assert.Equal(new[] { "snow", "fog" }, again.Conditions.Weather);
        Assert.Single(again.Conditions.SeasonDates);
        Assert.Equal("18:00-21:30", Assert.Single(again.Conditions.TimeRanges).ToString());
        Assert.Equal(new[] { "newyear", "14.02" }, again.Conditions.Holidays);
        Assert.Equal(Category.Weather, Assert.Single(again.Conditions.Disabled));
        Assert.Equal(0, again.PosY);
        Assert.Contains("Моя заметка: привет", again.Extra);
    }

    [Fact]
    public void TyposNeverMakeFileShowEverywhere()
    {
        var info = PackText.Parse("Погода: снеег");
        Assert.True(info.Conditions.IsActive(Category.Weather));
        Assert.NotEmpty(info.Warnings);
        Assert.True(PackText.Parse("Weather:\nМесто: любое").Conditions.IsEmpty);
    }

    [Fact]
    public void PackImportSkipsForeignFilesAndExportWorks()
    {
        using var temp = new TempDir();
        var (folder, library) = Create(temp);
        temp.File("Minecraft/839174620581.jpg");
        temp.File("Minecraft/839174620581.Text", "Название: Дом\nПогода: дождь");
        temp.File("Minecraft/screenshot.png");
        temp.File("Minecraft/setup.exe");

        var result = library.ImportPack(System.IO.Path.Combine(temp.Path, "Minecraft"));

        Assert.Equal(2, result.Added);
        Assert.Equal("setup.exe", Assert.Single(result.Foreign));
        Assert.False(File.Exists(System.IO.Path.Combine(folder.PacksDir, "Minecraft", "setup.exe")));
        Assert.Equal(2, Directory.GetFiles(System.IO.Path.Combine(folder.PacksDir, "Minecraft"), "*.Text").Length);
        var house = library.Items.Single(i => i.Title == "Дом");
        Assert.Equal("rain", Assert.Single(house.Conditions.Weather));

        library.Edit(new[] { house.Id }, new PackInfo { Title = "Новый дом", Conditions = new Conditions { Weather = { "snow" } } });
        library.SetFavorite(new[] { house.Id }, true);
        var reloaded = new LibraryService(folder);
        var same = reloaded.Find(house.Id)!;
        Assert.Equal("Новый дом", same.Title);
        Assert.True(same.Favorite);
        Assert.Equal("snow", Assert.Single(same.Conditions.Weather));

        var target = System.IO.Path.Combine(temp.Path, "export");
        Assert.Equal(2, reloaded.ExportPack(reloaded.Items.Select(i => i.Id), target));
        Assert.Equal(4, Directory.GetFiles(target).Length);

        reloaded.RemovePack("Minecraft");
        Assert.Empty(reloaded.Items);
    }

    [Fact]
    public async Task BackupRestoreAndSettingsTransfer()
    {
        using var temp = new TempDir();
        var (folder, library) = Create(temp);
        await library.AddFilesAsync(new[] { temp.File("a.jpg") }, new PackInfo());
        var zip = BackupService.CreateBackup(folder);

        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Update))
        {
            using (var w = new StreamWriter(archive.CreateEntry("../evil.jpg").Open())) w.Write("x");
            using (var w = new StreamWriter(archive.CreateEntry("Addons/x/run.exe").Open())) w.Write("x");
        }

        var other = new DataFolder(System.IO.Path.Combine(temp.Path, "other"));
        BackupService.Restore(other, zip);
        Assert.Single(new LibraryService(other).Items);
        Assert.False(File.Exists(System.IO.Path.Combine(temp.Path, "evil.jpg")));
        Assert.False(File.Exists(System.IO.Path.Combine(other.AddonsDir, "x", "run.exe")));

        var file = System.IO.Path.Combine(temp.Path, "settings-export.json");
        SettingsTransfer.Export(file, new AppSettings { Theme = "blue", LastLocation = new LastKnownLocation() }, library.Places);
        var target = new AppSettings();
        SettingsTransfer.Import(file, target, library);
        Assert.Equal("blue", target.Theme);
        Assert.Null(target.LastLocation);
    }

    [Fact]
    public async Task WipeRemovesOnlyOurFiles()
    {
        using var temp = new TempDir();
        var (folder, library) = Create(temp);
        var source = temp.File("keep.jpg");
        await library.AddFilesAsync(new[] { source }, new PackInfo());
        var stranger = temp.File("data/my-own-file.txt");

        Assert.Empty(DataWiper.Wipe(folder));
        Assert.True(File.Exists(source));
        Assert.True(File.Exists(stranger));
        Assert.False(Directory.Exists(folder.MediaDir));
        Assert.False(File.Exists(folder.LibraryFile));

        // Чужую папку (без метки) не трогаем.
        var foreign = new DataFolder(System.IO.Path.Combine(temp.Path, "foreign"));
        var file = temp.File("foreign/media/photo.jpg");
        Assert.NotEmpty(DataWiper.Wipe(foreign));
        Assert.True(File.Exists(file));

        var code = DataWiper.NewCode();
        Assert.Matches("^[0-9]{10}$", code);
        Assert.NotEqual(code, DataWiper.NewCode());
    }

    [Fact]
    public async Task MoveLibraryToAnotherFolder()
    {
        using var temp = new TempDir();
        var (folder, library) = Create(temp);
        await library.AddFilesAsync(new[] { temp.File("a.jpg") }, new PackInfo());
        var location = new DataLocation(System.IO.Path.Combine(temp.Path, "config"), folder.Root);

        Assert.Throws<InvalidOperationException>(() => location.Move(folder, System.IO.Path.Combine(folder.Root, "inside")));
        var moved = location.Move(folder, System.IO.Path.Combine(temp.Path, "moved"));

        Assert.Equal(moved.Root, location.Current);
        Assert.Single(new LibraryService(moved).Items);
    }
}

public class AddonTests
{
    private static string Script(TempDir temp, string name, string windows, string unix)
    {
        var folder = new DataFolder(temp.Path);
        folder.EnsureCreated();
        string run = OperatingSystem.IsWindows() ? "run.cmd" : "run.sh";
        temp.File("Addons/" + name + "/" + run, OperatingSystem.IsWindows() ? windows : unix);
        temp.File("Addons/" + name + "/addon.json", "{\"name\":\"" + name + "\",\"run\":\"" + run + "\"}");
        return run;
    }

    [Fact]
    public async Task WorkingAddonGivesEventsAndBrokenOneIsDisabledAlone()
    {
        using var temp = new TempDir();
        Script(temp, "good", "@echo {\"events\":[\"Party\"]}\r\n", "echo '{\"events\":[\"Party\"]}'\n");
        Script(temp, "bad", "@exit /b 3\r\n", "exit 3\n");
        var manager = new AddonManager(new DataFolder(temp.Path));
        var failed = new List<string>();
        manager.Failed += (name, _) => failed.Add(name);

        Assert.All(manager.Scan(), a => Assert.False(a.State.Enabled));
        foreach (var addon in manager.Scan()) manager.SetEnabled(addon, true);

        var events = await manager.GetEventsAsync(DateTimeOffset.Now, default);

        Assert.Equal("Party", Assert.Single(events));
        Assert.Equal("bad", Assert.Single(failed));
        Assert.True(manager.Scan().Single(a => a.Name == "good").State.Enabled);
        Assert.False(manager.Scan().Single(a => a.Name == "bad").State.Enabled);

        temp.File("Addons/good/extra.txt");
        Assert.Empty(await manager.GetEventsAsync(DateTimeOffset.Now, default));
        Assert.Equal(2, failed.Count);
    }
}

public class TranslationTests
{
    private static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(System.IO.Path.Combine(dir.FullName, "MyPlaceWallpapers.sln"))) dir = dir.Parent;
        return System.IO.Path.Combine(dir!.FullName, "src");
    }

    /// <summary>Каждая строка интерфейса должна иметь перевод на украинский и английский.</summary>
    [Fact]
    public void EveryInterfaceStringIsTranslated()
    {
        var pattern = new Regex("\\bL\\.[TF]\\(\\s*((?:\"(?:[^\"\\\\]|\\\\.)*\"\\s*\\+?\\s*)+)");
        var literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
        var missing = new SortedSet<string>();
        foreach (var file in Directory.GetFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories))
        {
            if (file.EndsWith("Strings.cs")) continue;
            foreach (Match call in pattern.Matches(File.ReadAllText(file)))
            {
                var key = Regex.Unescape(string.Concat(literal.Matches(call.Groups[1].Value).Select(m => m.Groups[1].Value)));
                if (!Strings.All.ContainsKey(key)) missing.Add(key);
            }
        }
        Assert.True(missing.Count == 0, "Нет перевода:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void TranslationsKeepPlaceholders()
    {
        foreach (var (ru, pair) in Strings.All)
        {
            for (int i = 0; i < 3; i++)
            {
                string mark = "{" + i + "}";
                Assert.True(ru.Contains(mark) == pair.Uk.Contains(mark) && ru.Contains(mark) == pair.En.Contains(mark), ru);
            }
        }
    }
}
