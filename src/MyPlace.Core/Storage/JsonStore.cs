using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyPlace.Core.Storage;

/// <summary>
/// Чтение и запись JSON-файлов безопасным способом: сначала пишем во временный файл,
/// потом подменяем основной (старый остаётся как «.bak»). Так сбой питания посреди записи
/// не портит данные.
/// </summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Читает файл. Если его нет — возвращает пустой объект. Если повреждён — пробует «.bak»,
    /// а повреждённый файл сохраняет рядом как «.corrupt», ничего не удаляя.
    /// </summary>
    public static T LoadOrCreate<T>(string path) where T : class, new()
    {
        var value = TryRead<T>(path);
        if (value != null) return value;

        if (File.Exists(path))
        {
            try { File.Move(path, path + ".corrupt", overwrite: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        return TryRead<T>(path + ".bak") ?? new T();
    }

    public static void SaveAtomic<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temp = path + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, value, Options);
            stream.Flush(true);
        }

        if (File.Exists(path))
            File.Replace(temp, path, path + ".bak");
        else
            File.Move(temp, path);
    }

    private static T? TryRead<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options);
        }
        catch (JsonException) { return null; }
        catch (IOException) { return null; }
    }
}
