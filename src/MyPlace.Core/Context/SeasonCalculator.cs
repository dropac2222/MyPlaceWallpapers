using MyPlace.Core.Models;

namespace MyPlace.Core.Context;

public static class SeasonCalculator
{
    /// <summary>
    /// Время года для даты по интервалам пользователя. Сезон действует с даты своего начала
    /// и до начала следующего по календарю (через границу года тоже).
    /// </summary>
    public static Season GetSeason(DateOnly date, SeasonSettings settings)
    {
        var error = settings.Validate();
        if (error != null)
            throw new ArgumentException(error, nameof(settings));

        int key = date.Month * 100 + date.Day;
        var ordered = settings.Starts.OrderBy(s => s.Month * 100 + s.Day).ToList();

        // Последний сезон, начавшийся не позже этой даты. Если такого нет (дата раньше самого
        // раннего начала в году) — действует ещё прошлогодний последний сезон.
        var current = ordered[^1];
        foreach (var start in ordered)
        {
            if (start.Month * 100 + start.Day <= key)
                current = start;
        }
        return current.Season;
    }
}
