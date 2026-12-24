namespace MyPlace.Core.Localization;

/// <summary>
/// Перевод интерфейса. Ключ — русский текст; переводы на украинский и английский лежат в Strings.cs.
/// Тест проверяет, что переведены все строки.
/// </summary>
public static class L
{
    public static string Language { get; set; } = "ru";

    public static string T(string ru)
    {
        if (Language == "ru") return ru;
        if (!Strings.All.TryGetValue(ru, out var pair)) return ru;
        return Language == "uk" ? pair.Uk : pair.En;
    }

    public static string F(string ru, params object?[] args) => string.Format(T(ru), args);
}
