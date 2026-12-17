namespace MyPlace.Core.Models;

/// <summary>
/// «Что происходит прямо сейчас»: где пользователь, какой сезон, время суток, погода.
/// По этим данным выбираются обои.
/// </summary>
/// <param name="PlaceId">Текущий населённый пункт или null, если он не определён.</param>
/// <param name="Tags">Активные события от аддонов (обычно пусто).</param>
public sealed record WallpaperContext(
    Guid? PlaceId,
    Season Season,
    TimeOfDay TimeOfDay,
    IReadOnlyCollection<string> Weather,
    IReadOnlyCollection<string> Tags);
