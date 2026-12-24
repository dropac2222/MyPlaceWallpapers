using System.Globalization;
using System.Text.Json;
using MyPlace.Core.Models;

namespace MyPlace.Core.Services;

/// <summary>Переводит данные погоды в наши условия (ясно, облачно, дождь, снег, туман, ветер, гроза).</summary>
public static class OpenMeteoMapper
{
    public static List<string> Map(int? code, double? cloudCover, double? windMs,
        double? rain, double? showers, double? snowfall)
    {
        int c = code ?? -1;
        bool snow = (c >= 71 && c <= 77) || c == 85 || c == 86 || (snowfall ?? 0) > 0;
        bool rainy = (c >= 51 && c <= 67) || (c >= 80 && c <= 82) || (c >= 95 && c <= 99)
                     || (rain ?? 0) > 0 || (showers ?? 0) > 0;
        bool fog = c == 45 || c == 48;
        bool storm = c >= 95 && c <= 99;
        bool cloudy = (cloudCover ?? 0) >= 60 || c == 3;
        bool wind = (windMs ?? 0) >= 8;

        var result = new List<string>();
        if (rainy) result.Add(WeatherIds.Rain);
        if (snow) result.Add(WeatherIds.Snow);
        if (fog) result.Add(WeatherIds.Fog);
        if (cloudy) result.Add(WeatherIds.Cloudy);
        if (wind) result.Add(WeatherIds.Wind);
        if (storm) result.Add(WeatherIds.Storm);
        if (!rainy && !snow && !fog && !cloudy) result.Add(WeatherIds.Clear);
        return result;
    }
}

/// <summary>
/// Погода от Open-Meteo (бесплатно, без регистрации и ключей).
/// Приватность: на сервер уходят только координаты, округлённые до ~1 км.
/// </summary>
public sealed class OpenMeteoWeatherProvider : IWeatherProvider
{
    private readonly HttpClient _http;

    public OpenMeteoWeatherProvider(HttpClient? http = null)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MyPlaceWallpapers/0.1.1");
    }

    public async Task<WeatherSnapshot?> GetWeatherAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        string la = Round(latitude), lo = Round(longitude);
        string url = "https://api.open-meteo.com/v1/forecast?latitude=" + la + "&longitude=" + lo +
                     "&current=temperature_2m,weather_code,cloud_cover,wind_speed_10m,rain,showers,snowfall" +
                     "&wind_speed_unit=ms";

        using var response = await _http.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return Parse(doc, DateTimeOffset.Now);
    }

    public static WeatherSnapshot? Parse(JsonDocument doc, DateTimeOffset now)
    {
        if (!doc.RootElement.TryGetProperty("current", out var cur) || cur.ValueKind != JsonValueKind.Object)
            return null;

        double? code = Num(cur, "weather_code");
        return new WeatherSnapshot
        {
            Conditions = OpenMeteoMapper.Map(
                code.HasValue ? (int)code.Value : null,
                Num(cur, "cloud_cover"), Num(cur, "wind_speed_10m"),
                Num(cur, "rain"), Num(cur, "showers"), Num(cur, "snowfall")),
            TemperatureC = Num(cur, "temperature_2m"),
            ObtainedAt = now,
            Source = "Open-Meteo",
        };
    }

    private static string Round(double value)
    {
        double r = Math.Round(value, 2);
        if (r == 0) r = 0; // убираем «-0.00»
        return r.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static double? Num(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}
