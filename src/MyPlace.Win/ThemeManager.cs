using System;
using System.Windows;

namespace MyPlace.Win;

public static class ThemeManager
{
    /// <summary>Применяет тему: "dark" (по умолчанию) или "light". Первый словарь ресурсов приложения — это тема.</summary>
    public static void Apply(string theme)
    {
        string name = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
        var dictionary = new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Themes/" + name + ".xaml", UriKind.Absolute),
        };
        Application.Current.Resources.MergedDictionaries[0] = dictionary;
    }
}
