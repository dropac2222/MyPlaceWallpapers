using MyPlace.Core.Models;

namespace MyPlace.Core.Selection;

public enum SelectionOutcome
{
    /// <summary>Найден файл, подходящий под условия.</summary>
    Matched,
    /// <summary>Подходящих нет — взят резервный файл.</summary>
    Fallback,
    /// <summary>Нет ни подходящих, ни резервных: текущие обои лучше не трогать.</summary>
    NothingFound
}

public sealed record SelectionResult(MediaItem? Item, SelectionOutcome Outcome);

/// <summary>
/// Выбор обоев. Правила:
/// 1. Населённый пункт — строгий фильтр. Файл подходит, если он привязан к текущему пункту
///    или не привязан ни к какому (пустой список = «везде»). Соседние пункты не подставляются.
/// 2. Остальные параметры — приоритеты по убыванию важности: события (аддоны) → время года →
///    погода → время суток. По каждому файл получает оценку: 2 — совпал, 1 — не ограничен,
///    0 — указано другое значение. Побеждает лучшая комбинация; среди равных выбор случайный.
/// 3. Если среди равных есть и фото, и видео — фото выбираются с вероятностью PhotoPriority.
/// 4. Если ничего нет — резервные обои; если их нет — NothingFound.
/// </summary>
public static class WallpaperSelector
{
    public static SelectionResult Select(
        IReadOnlyCollection<MediaItem> library,
        WallpaperContext context,
        SelectionOptions options,
        IReadOnlyCollection<Guid> fallbackIds,
        Random random,
        Guid? excludeId = null)
    {
        bool KindAllowed(MediaItem item) =>
            item.Kind == MediaKind.Photo || (options.VideoEnabled && !options.PhotosOnly);

        var scored = new List<(MediaItem Item, int Score)>();
        foreach (var item in library)
        {
            if (!KindAllowed(item)) continue;
            if (!PlaceMatches(item, context.PlaceId)) continue;

            int tags = Rank(item.Tags, t => ContainsText(context.Tags, t));
            if (tags == 0) continue; // событийный файл вне события не показываем никогда

            int season = Rank(item.Seasons, s => s == context.Season);
            // Погода неизвестна (нет интернета и нет сохранённой) — не отдаём предпочтение никому.
            int weather = context.Weather.Count == 0
                ? 1
                : Rank(item.Weather, w => ContainsText(context.Weather, w));
            int time = Rank(item.TimesOfDay, t => t == context.TimeOfDay);

            if (options.StrictSeason && season == 0) continue;
            if (options.StrictWeather && weather == 0) continue;
            if (options.StrictTimeOfDay && time == 0) continue;

            int score = ((tags * 3 + season) * 3 + weather) * 3 + time;
            scored.Add((item, score));
        }

        // Для кнопки «Следующие обои»: не показывать тот же файл, если есть из чего выбрать.
        if (excludeId.HasValue && scored.Count > 1)
            scored.RemoveAll(x => x.Item.Id == excludeId.Value);

        if (scored.Count == 0)
        {
            var fallback = library
                .Where(i => fallbackIds.Contains(i.Id) && KindAllowed(i))
                .ToList();
            if (excludeId.HasValue && fallback.Count > 1)
                fallback.RemoveAll(i => i.Id == excludeId.Value);

            if (fallback.Count > 0)
                return new SelectionResult(fallback[random.Next(fallback.Count)], SelectionOutcome.Fallback);
            return new SelectionResult(null, SelectionOutcome.NothingFound);
        }

        int best = scored.Max(x => x.Score);
        var top = scored.Where(x => x.Score == best).Select(x => x.Item).ToList();
        var photos = top.Where(i => i.Kind == MediaKind.Photo).ToList();
        var videos = top.Where(i => i.Kind == MediaKind.Video).ToList();

        List<MediaItem> pool;
        if (photos.Count == 0) pool = videos;
        else if (videos.Count == 0) pool = photos;
        else pool = random.NextDouble() < options.PhotoPriority ? photos : videos;

        return new SelectionResult(pool[random.Next(pool.Count)], SelectionOutcome.Matched);
    }

    private static bool PlaceMatches(MediaItem item, Guid? placeId)
    {
        if (item.PlaceIds.Count == 0) return true;
        return placeId.HasValue && item.PlaceIds.Contains(placeId.Value);
    }

    private static int Rank<T>(IReadOnlyCollection<T> fileValues, Func<T, bool> matches)
    {
        if (fileValues.Count == 0) return 1;
        return fileValues.Any(matches) ? 2 : 0;
    }

    private static bool ContainsText(IReadOnlyCollection<string> values, string wanted) =>
        values.Any(v => string.Equals(v, wanted, StringComparison.OrdinalIgnoreCase));
}
