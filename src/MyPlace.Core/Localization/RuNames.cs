using MyPlace.Core.Engine;
using MyPlace.Core.Models;
using MyPlace.Core.Selection;

namespace MyPlace.Core.Localization;

/// <summary>Русские названия для интерфейса.</summary>
public static class RuNames
{
    public static string Of(Season s) => s switch
    {
        Season.Winter => "Зима",
        Season.Spring => "Весна",
        Season.Summer => "Лето",
        _ => "Осень",
    };

    public static string Of(TimeOfDay t) => t switch
    {
        TimeOfDay.Night => "Ночь",
        TimeOfDay.Morning => "Утро",
        TimeOfDay.Day => "День",
        _ => "Вечер",
    };

    public static string Weather(string id) => id switch
    {
        WeatherIds.Clear => "Ясно",
        WeatherIds.Cloudy => "Облачно",
        WeatherIds.Rain => "Дождь",
        WeatherIds.Snow => "Снег",
        WeatherIds.Fog => "Туман",
        WeatherIds.Wind => "Ветер",
        _ => id,
    };

    public static string Of(LocationSource s) => s switch
    {
        LocationSource.Device => "определено по геолокации",
        LocationSource.LastKnown => "последнее известное (геолокация недоступна)",
        LocationSource.Manual => "выбрано вручную",
        _ => "не определено",
    };

    public static string Of(SelectionOutcome o) => o switch
    {
        SelectionOutcome.Matched => "подобрано под текущие условия",
        SelectionOutcome.Fallback => "резервные обои (подходящих нет)",
        _ => "подходящих файлов нет",
    };
}
