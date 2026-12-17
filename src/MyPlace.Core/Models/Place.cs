namespace MyPlace.Core.Models;

/// <summary>
/// Населённый пункт. Создаётся пользователем (улицы и точные адреса не используются).
/// Определение «где я сейчас» идёт локально: ближайший из пунктов пользователя,
/// в радиус которого попала текущая точка. Никаких запросов на сервер для этого не нужно.
/// </summary>
public sealed class Place
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Радиус «границы» населённого пункта в километрах.</summary>
    public double RadiusKm { get; set; } = 10;
}
