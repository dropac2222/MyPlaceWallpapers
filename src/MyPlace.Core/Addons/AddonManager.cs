using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MyPlace.Core.Localization;
using MyPlace.Core.Services;
using MyPlace.Core.Storage;

namespace MyPlace.Core.Addons;

public sealed class AddonSetting
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    /// <summary>"text", "number" или "bool".</summary>
    public string Type { get; set; } = "text";
    public string Default { get; set; } = "";
}

/// <summary>Файл addon.json.</summary>
public sealed class AddonManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string MinAppVersion { get; set; } = "";
    public string MaxAppVersion { get; set; } = "";
    /// <summary>Файл запуска внутри папки дополнения: .exe, .cmd, .bat, .ps1 или .sh.</summary>
    public string Run { get; set; } = "";
    public List<AddonSetting> Settings { get; set; } = new();
}

public sealed class AddonState
{
    public bool Enabled { get; set; }
    public string Hash { get; set; } = "";
    public string LastError { get; set; } = "";
    public Dictionary<string, string> Settings { get; set; } = new();
}

public sealed class AddonStates
{
    public Dictionary<string, AddonState> Items { get; set; } = new();
}

public sealed class AddonInfo
{
    public string Folder { get; init; } = "";
    public string Key { get; init; } = "";
    public AddonManifest? Manifest { get; init; }
    /// <summary>Почему дополнение нельзя включить; null — можно.</summary>
    public string? Problem { get; init; }
    public AddonState State { get; init; } = new();
    public string Name => string.IsNullOrWhiteSpace(Manifest?.Name) ? Key : Manifest!.Name;
}

/// <summary>
/// Дополнения — отдельные программы в папке Addons. Программа запускает их ненадолго, передаёт JSON на вход
/// и читает JSON с выхода. Сбой, зависание или изменение файлов отключают только это дополнение.
/// </summary>
public sealed class AddonManager : IEventSource
{
    private const int MaxOutput = 64 * 1024;
    private readonly DataFolder _folder;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
    public AddonStates States { get; }
    private string StateFile => Path.Combine(_folder.AddonsDataDir, "addons.json");

    /// <summary>Дополнение отключено из-за ошибки (название, причина).</summary>
    public event Action<string, string>? Failed;

    public AddonManager(DataFolder folder)
    {
        _folder = folder;
        States = JsonStore.LoadOrCreate<AddonStates>(StateFile);
    }

    public void Save() => JsonStore.SaveAtomic(StateFile, States);

    public List<AddonInfo> Scan()
    {
        var list = new List<AddonInfo>();
        if (!Directory.Exists(_folder.AddonsDir)) return list;
        foreach (var dir in Directory.GetDirectories(_folder.AddonsDir).OrderBy(d => d))
        {
            string key = Path.GetFileName(dir);
            if (!States.Items.TryGetValue(key, out var state)) States.Items[key] = state = new AddonState();

            AddonManifest? manifest = null;
            string? problem = null;
            var file = Path.Combine(dir, "addon.json");
            try
            {
                if (!File.Exists(file)) problem = L.T("Нет файла addon.json.");
                else
                {
                    manifest = JsonSerializer.Deserialize<AddonManifest>(File.ReadAllText(file), JsonStore.Options);
                    if (manifest == null) problem = L.T("Файл addon.json повреждён.");
                    else problem = Check(dir, manifest);
                }
            }
            catch (JsonException) { problem = L.T("Файл addon.json повреждён."); }
            catch (IOException ex) { problem = ex.Message; }

            if (manifest != null)
            {
                manifest.Settings ??= new();
                foreach (var setting in manifest.Settings)
                    state.Settings.TryAdd(setting.Key, setting.Default ?? "");
            }
            list.Add(new AddonInfo { Folder = dir, Key = key, Manifest = manifest, Problem = problem, State = state });
        }
        return list;
    }

    private static string? Check(string dir, AddonManifest manifest)
    {
        var app = System.Version.Parse(AppInfo.Version);
        if (System.Version.TryParse(manifest.MinAppVersion, out var min) && app < min)
            return L.F("Нужна версия MPW {0} или новее.", manifest.MinAppVersion);
        if (System.Version.TryParse(manifest.MaxAppVersion, out var max) && app > max)
            return L.F("Работает только до версии MPW {0}.", manifest.MaxAppVersion);
        var run = RunPath(dir, manifest.Run);
        if (run == null || !File.Exists(run)) return L.T("Не найден файл запуска.");
        if (Path.GetExtension(run).ToLowerInvariant() is not (".exe" or ".cmd" or ".bat" or ".ps1" or ".sh"))
            return L.T("Такой тип файла запуска не поддерживается.");
        return null;
    }

    private static string? RunPath(string dir, string run)
    {
        if (string.IsNullOrWhiteSpace(run)) return null;
        var root = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, run));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !full.Contains('"') ? full : null;
    }

    /// <summary>Отпечаток всех файлов дополнения: если их подменят, дополнение выключится.</summary>
    public static string HashFolder(string dir)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(dir, file).Replace('\\', '/') + "\n"));
            using var stream = File.OpenRead(file);
            var buffer = new byte[65536];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) hash.AppendData(buffer, 0, read);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public void SetEnabled(AddonInfo addon, bool enabled)
    {
        addon.State.Enabled = enabled && addon.Problem == null;
        if (addon.State.Enabled)
        {
            addon.State.Hash = HashFolder(addon.Folder);
            addon.State.LastError = "";
        }
        Save();
    }

    private void Disable(AddonInfo addon, string reason)
    {
        addon.State.Enabled = false;
        addon.State.LastError = reason;
        Save();
        Failed?.Invoke(addon.Name, reason);
    }

    public async Task<IReadOnlyCollection<string>> GetEventsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var events = new List<string>();
        foreach (var addon in Scan().Where(a => a.State.Enabled))
        {
            try
            {
                if (addon.Problem != null) { Disable(addon, addon.Problem); continue; }
                if (HashFolder(addon.Folder) != addon.State.Hash)
                {
                    Disable(addon, L.T("Файлы дополнения изменились — проверьте и включите заново."));
                    continue;
                }
                events.AddRange(await RunAsync(addon, now, cancellationToken));
            }
            catch (Exception ex)
            {
                Disable(addon, ex.Message);
            }
        }
        return events.Distinct().ToList();
    }

    private async Task<List<string>> RunAsync(AddonInfo addon, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var run = RunPath(addon.Folder, addon.Manifest!.Run)!;
        var start = new ProcessStartInfo
        {
            WorkingDirectory = addon.Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        switch (Path.GetExtension(run).ToLowerInvariant())
        {
            case ".ps1":
                start.FileName = "powershell.exe";
                start.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + run + "\"";
                break;
            case ".cmd" or ".bat":
                start.FileName = "cmd.exe";
                start.Arguments = "/d /c \"\"" + run + "\"\"";
                break;
            case ".sh":
                start.FileName = "/bin/sh";
                start.ArgumentList.Add(run);
                break;
            default:
                start.FileName = run;
                break;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException(L.T("Дополнение не запустилось."));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(Timeout);
        try
        {
            var request = JsonSerializer.Serialize(new
            {
                protocol = 1,
                request = "events",
                now = now.ToString("o"),
                app = AppInfo.Version,
                settings = addon.State.Settings,
            });
            try
            {
                await process.StandardInput.WriteLineAsync(request.AsMemory(), cts.Token);
                process.StandardInput.Close();
            }
            catch (IOException) { } // дополнение может не читать вход

            var output = new StringBuilder();
            var buffer = new char[4096];
            int read;
            while ((read = await process.StandardOutput.ReadAsync(buffer.AsMemory(), cts.Token)) > 0)
            {
                output.Append(buffer, 0, read);
                if (output.Length > MaxOutput) throw new InvalidDataException(L.T("Дополнение прислало слишком много данных."));
            }
            await process.WaitForExitAsync(cts.Token);
            if (process.ExitCode != 0) throw new InvalidOperationException(L.F("Дополнение завершилось с ошибкой (код {0}).", process.ExitCode));

            using var doc = JsonDocument.Parse(output.ToString().Trim().TrimStart('\uFEFF'));
            return doc.RootElement.GetProperty("events").EnumerateArray()
                .Select(e => (e.GetString() ?? "").Trim()).Where(e => e.Length is > 0 and <= 80).Take(20).ToList();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(L.T("Дополнение не ответило вовремя."));
        }
        finally
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception) { }
        }
    }
}
