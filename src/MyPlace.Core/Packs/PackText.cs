using System.Globalization;
using System.Text;
using MyPlace.Core.Localization;
using MyPlace.Core.Models;

namespace MyPlace.Core.Packs;

/// <summary>Содержимое одного файла .Text.</summary>
public sealed class PackInfo
{
    public string? Title { get; set; }
    public Conditions Conditions { get; set; } = new();
    public FitMode? Fit { get; set; }
    public double? PosX { get; set; }
    public double? PosY { get; set; }

    /// <summary>Строки, которые программа не поняла. При сохранении они остаются в файле.</summary>
    public List<string> Extra { get; set; } = new();

    /// <summary>Значения, которые не удалось разобрать.</summary>
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Простой текстовый формат «Ключ: значение», который можно править в Блокноте.
/// Ключи и значения понимаются на русском, украинском и английском.
/// </summary>
public static class PackText
{
    private static readonly Dictionary<string, string> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Название"] = "title", ["Назва"] = "title", ["Title"] = "title",
        ["Место"] = "place", ["Местоположение"] = "place", ["Місце"] = "place", ["Місцеположення"] = "place",
        ["Place"] = "place", ["Location"] = "place",
        ["Погода"] = "weather", ["Weather"] = "weather",
        ["Время года"] = "season", ["Пора року"] = "season", ["Season"] = "season",
        ["Время суток"] = "time", ["Час доби"] = "time", ["Time of day"] = "time", ["Time"] = "time",
        ["Праздники"] = "holiday", ["Праздник"] = "holiday", ["Свята"] = "holiday", ["Свято"] = "holiday",
        ["Holidays"] = "holiday", ["Holiday"] = "holiday",
        ["Отключено"] = "disabled", ["Вимкнено"] = "disabled", ["Disabled"] = "disabled",
        ["Отображение"] = "fit", ["Відображення"] = "fit", ["Display"] = "fit",
        ["Положение"] = "position", ["Положення"] = "position", ["Position"] = "position",
    };

    private static readonly string[] AnyWords = { "любое", "любая", "любой", "будь-яке", "будь-яка", "будь-який", "any", "-" };

    public static PackInfo Parse(string text)
    {
        var info = new PackInfo();
        foreach (var raw in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            int colon = line.IndexOf(':');
            if (colon <= 0 || !Keys.TryGetValue(line[..colon].Trim(), out var key))
            {
                info.Extra.Add(raw);
                continue;
            }

            var value = line[(colon + 1)..].Trim();
            if (value.Length == 0 || AnyWords.Contains(value.ToLowerInvariant())) continue;
            Apply(info, key, value, line);
        }
        return info;
    }

    private static void Apply(PackInfo info, string key, string value, string line)
    {
        var c = info.Conditions;
        int recognized = 0;
        void Bad() => info.Warnings.Add(line);

        switch (key)
        {
            case "title":
                info.Title = value;
                break;

            case "place":
                foreach (var part in SplitOutsideParentheses(value))
                {
                    var place = ParsePlace(part);
                    if (place == null) { Bad(); continue; }
                    c.Places.Add(place);
                    recognized++;
                }
                if (recognized == 0) c.Invalid.Add(Category.Location);
                break;

            case "weather":
                foreach (var part in Split(value))
                {
                    if (Names.TryParseWeather(part, out var id)) { c.Weather.Add(id); recognized++; }
                    else Bad();
                }
                if (recognized == 0) c.Invalid.Add(Category.Weather);
                break;

            case "season":
                foreach (var part in Split(value))
                {
                    if (Names.TryParseSeason(part, out var season)) { c.Seasons.Add(season); recognized++; }
                    else if (DateRange.TryParse(part, out var range)) { c.SeasonDates.Add(range); recognized++; }
                    else Bad();
                }
                if (recognized == 0) c.Invalid.Add(Category.Season);
                break;

            case "time":
                foreach (var part in Split(value))
                {
                    if (Names.TryParseTime(part, out var time)) { c.TimesOfDay.Add(time); recognized++; }
                    else if (TimeRange.TryParse(part, out var range)) { c.TimeRanges.Add(range); recognized++; }
                    else Bad();
                }
                if (recognized == 0) c.Invalid.Add(Category.Time);
                break;

            case "holiday":
                foreach (var part in Split(value))
                    c.Holidays.Add(Names.TryParseHoliday(part, out var id) ? id : part);
                break;

            case "disabled":
                foreach (var part in Split(value))
                {
                    if (Names.TryParseCategory(part, out var category)) c.Disabled.Add(category);
                    else Bad();
                }
                break;

            case "fit":
                if (Names.TryParseFit(value, out var fit)) info.Fit = fit;
                else Bad();
                break;

            case "position":
                if (TryParsePosition(value, out double x, out double y)) { info.PosX = x; info.PosY = y; }
                else Bad();
                break;
        }
    }

    public static bool TryParsePosition(string value, out double x, out double y)
    {
        x = 0.5;
        y = 0.5;
        switch (value.Trim().ToLowerInvariant())
        {
            case "сверху" or "зверху" or "top": y = 0; return true;
            case "по центру" or "центр" or "center": return true;
            case "снизу" or "знизу" or "bottom": y = 1; return true;
        }
        var parts = value.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2) return false;
        if (!double.TryParse(parts[0].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var px)) return false;
        if (!double.TryParse(parts[1].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var py)) return false;
        x = Math.Clamp(px / 100, 0, 1);
        y = Math.Clamp(py / 100, 0, 1);
        return true;
    }

    private static IEnumerable<string> Split(string value) =>
        value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<string> SplitOutsideParentheses(string value)
    {
        var current = new StringBuilder();
        int depth = 0;
        foreach (char ch in value)
        {
            if (ch == '(') depth++;
            if (ch == ')') depth--;
            if ((ch == ',' || ch == ';') && depth <= 0)
            {
                if (current.ToString().Trim().Length > 0) yield return current.ToString().Trim();
                current.Clear();
            }
            else current.Append(ch);
        }
        if (current.ToString().Trim().Length > 0) yield return current.ToString().Trim();
    }

    /// <summary>«Название» или «Название (широта, долгота, радиус км)».</summary>
    private static PlaceSpec? ParsePlace(string text)
    {
        int open = text.LastIndexOf('(');
        if (open < 0 || !text.EndsWith(')')) return new PlaceSpec { Name = text.Trim() };

        var name = text[..open].Trim();
        if (name.Length == 0) return null;

        var numbers = new List<double>();
        foreach (var part in text[(open + 1)..^1].Split(',', ';'))
        {
            var digits = new string(part.Trim().TakeWhile(ch => char.IsDigit(ch) || ch is '.' or '-').ToArray());
            if (!double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                return new PlaceSpec { Name = text.Trim() }; // в скобках не координаты, а часть названия
            numbers.Add(n);
        }

        var spec = new PlaceSpec { Name = name };
        if (numbers.Count >= 2 && Math.Abs(numbers[0]) <= 90 && Math.Abs(numbers[1]) <= 180)
        {
            spec.Latitude = numbers[0];
            spec.Longitude = numbers[1];
            if (numbers.Count >= 3 && numbers[2] > 0) spec.RadiusKm = numbers[2];
        }
        return spec;
    }

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    public static string Write(PackInfo info, IEnumerable<Holiday> knownHolidays)
    {
        var holidays = knownHolidays.ToList();
        var c = info.Conditions;
        string previous = L.Language;
        var sb = new StringBuilder();

        sb.Append("# ").AppendLine(L.T("MyPlace Wallpapers — параметры файла. Можно редактировать в Блокноте."));
        sb.Append("# ").AppendLine(L.T("Значения перечисляются через запятую. Пустая строка — условие не используется."));

        void Line(string ru, string value) => sb.Append(Keyword(ru)).Append(": ").AppendLine(value);

        Line("Название", info.Title ?? "");
        Line("Место", string.Join("; ", c.Places.Select(p =>
            p.Latitude.HasValue && p.Longitude.HasValue
                ? p.Name + " (" + Number(p.Latitude.Value) + ", " + Number(p.Longitude.Value) +
                  (p.RadiusKm.HasValue ? ", " + Number(p.RadiusKm.Value) : "") + ")"
                : p.Name)));
        Line("Погода", string.Join(", ", c.Weather.Select(Names.Weather)));
        Line("Время года", string.Join(", ", c.Seasons.Select(Names.Of).Concat(c.SeasonDates.Select(r => r.ToString()))));
        Line("Время суток", string.Join(", ", c.TimesOfDay.Select(Names.Of).Concat(c.TimeRanges.Select(r => r.ToString()))));
        Line("Праздники", string.Join(", ", c.Holidays.Select(h => Names.HolidayValue(h, holidays))));
        Line("Отключено", string.Join(", ", c.Disabled.Select(Names.Of)));
        Line("Отображение", info.Fit.HasValue ? Names.Of(info.Fit.Value) : "");
        Line("Положение", info.PosX.HasValue && info.PosY.HasValue
            ? Number(info.PosX.Value * 100) + "% " + Number(info.PosY.Value * 100) + "%"
            : "");

        // Строки, которые не удалось разобрать, не теряем.
        foreach (var warning in info.Warnings) sb.Append("# ").AppendLine(warning);
        foreach (var extra in info.Extra) sb.AppendLine(extra);
        return sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    private static string Keyword(string ru) => L.Language switch
    {
        "uk" => ru switch
        {
            "Название" => "Назва", "Место" => "Місце", "Время года" => "Пора року", "Время суток" => "Час доби",
            "Праздники" => "Свята", "Отключено" => "Вимкнено", "Отображение" => "Відображення", "Положение" => "Положення",
            _ => ru,
        },
        "en" => ru switch
        {
            "Название" => "Title", "Место" => "Place", "Погода" => "Weather", "Время года" => "Season",
            "Время суток" => "Time of day", "Праздники" => "Holidays", "Отключено" => "Disabled",
            "Отображение" => "Display", "Положение" => "Position",
            _ => ru,
        },
        _ => ru,
    };

    /// <summary>Читает .Text в UTF-8; если файл сохранён в старой кодировке Windows — в Windows-1251.</summary>
    public static PackInfo Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length > 256 * 1024) throw new IOException("Text file is too large");

        string text;
        if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
        {
            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true);
            text = reader.ReadToEnd();
        }
        else
        {
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                text = Encoding.GetEncoding(1251).GetString(bytes);
            }
        }
        return Parse(text.TrimStart('\uFEFF'));
    }

    public static void Save(string path, PackInfo info, IEnumerable<Holiday> holidays)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, Write(info, holidays), new UTF8Encoding(true));
        File.Move(temp, path, overwrite: true);
    }
}
