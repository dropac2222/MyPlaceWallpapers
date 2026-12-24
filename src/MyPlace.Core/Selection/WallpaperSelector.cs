using MyPlace.Core.Models;

namespace MyPlace.Core.Selection;

public enum SelectionOutcome
{
    /// <summary>Найден файл, подходящий под условия.</summary>
    Matched,
    /// <summary>Подходящих нет — взят резервный файл.</summary>
    Fallback,
    /// <summary>Нет ни подходящих, ни резервных.</summary>
    NothingFound
}

public static class WallpaperSelector
{
    public static bool Usable(MediaItem item, SelectionOptions options) =>
        item.Enabled && !item.IsDeleted &&
        (item.Kind == MediaKind.Photo || (options.VideoEnabled && !options.PhotosOnly));

    /// <summary>Все файлы, у которых совпали ВСЕ активные категории.</summary>
    public static List<MediaItem> Matching(IEnumerable<MediaItem> library, WallpaperContext context, SelectionOptions options) =>
        library.Where(i => Usable(i, options) && ConditionMatcher.Matches(i.Conditions, context, options)).ToList();

    /// <summary>
    /// Чем точнее условия, тем выше оценка: праздник, время года, место, погода, время суток.
    /// Используется только чтобы упорядочить уже подходящие файлы.
    /// </summary>
    public static int Specificity(Conditions c, SelectionOptions options)
    {
        int score = 0;
        void Add(Category category, int weight)
        {
            if (options.Uses(category) && c.IsActive(category)) score += weight;
        }
        Add(Category.Holiday, 16);
        Add(Category.Season, 8);
        Add(Category.Location, 4);
        Add(Category.Weather, 2);
        Add(Category.Time, 1);
        return score;
    }

    public static List<MediaItem> TopTier(IReadOnlyList<MediaItem> matching, SelectionOptions options)
    {
        if (!options.PreferSpecific || matching.Count == 0) return matching.ToList();
        int best = matching.Max(i => Specificity(i.Conditions, options));
        return matching.Where(i => Specificity(i.Conditions, options) == best).ToList();
    }

    /// <summary>Случайный выбор из списка; текущий файл по возможности не повторяется.</summary>
    public static MediaItem? Pick(IReadOnlyList<MediaItem> pool, SelectionOptions options, Random random, string? avoidId)
    {
        var list = pool.ToList();
        if (avoidId != null && list.Count > 1) list.RemoveAll(i => i.Id == avoidId);
        if (list.Count == 0) return null;

        var photos = list.Where(i => i.Kind == MediaKind.Photo).ToList();
        var videos = list.Where(i => i.Kind == MediaKind.Video).ToList();
        if (photos.Count > 0 && videos.Count > 0)
            list = random.NextDouble() < options.PhotoPriority ? photos : videos;

        int Weight(MediaItem i) => options.FavoritesMoreOften && i.Favorite ? 3 : 1;
        int roll = random.Next(list.Sum(Weight));
        foreach (var item in list)
        {
            roll -= Weight(item);
            if (roll < 0) return item;
        }
        return list[^1];
    }
}
