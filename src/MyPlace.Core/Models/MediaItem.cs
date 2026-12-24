using System.Text.Json.Serialization;

namespace MyPlace.Core.Models;

/// <summary>Фотография или видео из библиотеки пользователя или из Pack.</summary>
public sealed class MediaItem
{
    /// <summary>Уникальный номер файла. У файлов из Pack: «pack:Папка/имя_файла».</summary>
    public string Id { get; set; } = "";

    /// <summary>Путь внутри папки media (или внутри папки Pack), всегда с символами "/".</summary>
    public string RelativePath { get; set; } = "";

    public MediaKind Kind { get; set; }
    public string? Title { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

    public Conditions Conditions { get; set; } = new();

    /// <summary>Свой способ вписывания; null — как в общих настройках.</summary>
    public FitMode? Fit { get; set; }
    /// <summary>Свое положение по горизонтали/вертикали 0..1; null — как в общих настройках.</summary>
    public double? PosX { get; set; }
    public double? PosY { get; set; }

    public bool Favorite { get; set; }
    /// <summary>Участвует ли файл в подборе.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Когда перемещён в корзину; null — не в корзине.</summary>
    public DateTimeOffset? DeletedAt { get; set; }
    public List<string> Collections { get; set; } = new();

    public int ShowCount { get; set; }
    public DateTimeOffset? LastShown { get; set; }
    public long ShownSeconds { get; set; }

    /// <summary>Имя папки Pack, из которой взят файл; null — обычный файл библиотеки.</summary>
    [JsonIgnore]
    public string? Pack { get; set; }

    [JsonIgnore]
    public bool IsDeleted => DeletedAt.HasValue;

    [JsonIgnore]
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? Path.GetFileName(RelativePath) : Title!;

    // ---- Поля версии 0.1.0: читаются один раз и переносятся в Conditions ----
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Guid>? PlaceIds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Season>? Seasons { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Weather { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<TimeOfDay>? TimesOfDay { get; set; }
}
