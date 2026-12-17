namespace MyPlace.Core.Models;

/// <summary>
/// Фотография или видео из библиотеки пользователя.
/// Правило для всех списков параметров: ПУСТОЙ список = «подходит для любого значения».
/// Один файл может иметь несколько значений (например два населённых пункта и две погоды).
/// </summary>
public sealed class MediaItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Путь внутри папки media, всегда с символами "/" — чтобы папку можно было копировать между компьютерами.</summary>
    public string RelativePath { get; set; } = "";

    public MediaKind Kind { get; set; }
    public string? Title { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

    public List<Guid> PlaceIds { get; set; } = new();
    public List<Season> Seasons { get; set; } = new();
    public List<string> Weather { get; set; } = new();
    public List<TimeOfDay> TimesOfDay { get; set; } = new();

    /// <summary>
    /// Особые события (например "newyear"). Заполняются только аддонами. Файл с такими тегами
    /// показывается ТОЛЬКО когда событие активно.
    /// </summary>
    public List<string> Tags { get; set; } = new();
}
