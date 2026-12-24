using System.Globalization;
using System.Text.Json;

namespace MyPlace.Core.Services;

public sealed record CityMatch(string Name, string Region, double Latitude, double Longitude)
{
    public override string ToString() => Region.Length == 0 ? Name : Name + " — " + Region;
}

/// <summary>
/// Поиск населённого пункта по названию (Open-Meteo, без регистрации).
/// На сервер уходит только набранное пользователем название — и только по нажатию кнопки «Найти».
/// </summary>
public static class GeocodingService
{
    public static async Task<List<CityMatch>> SearchAsync(string query, string language, CancellationToken token = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        string url = "https://geocoding-api.open-meteo.com/v1/search?count=10&format=json&language=" + language +
                     "&name=" + Uri.EscapeDataString(query.Trim());
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url, token));
        return Parse(doc);
    }

    public static List<CityMatch> Parse(JsonDocument doc)
    {
        var list = new List<CityMatch>();
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var r in results.EnumerateArray())
        {
            string Text(string key) => r.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            if (!r.TryGetProperty("latitude", out var la) || !r.TryGetProperty("longitude", out var lo)) continue;
            string region = string.Join(", ", new[] { Text("admin1"), Text("country") }.Where(x => x.Length > 0));
            list.Add(new CityMatch(Text("name"), region,
                Math.Round(la.GetDouble(), 4), Math.Round(lo.GetDouble(), 4)));
        }
        return list;
    }
}
