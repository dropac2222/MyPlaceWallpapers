using MyPlace.Core.Models;

namespace MyPlace.Core.Context;

/// <summary>Определяет, в каком из населённых пунктов пользователя находится точка. Работает без интернета.</summary>
public static class PlaceResolver
{
    private const double EarthRadiusKm = 6371.0088;

    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = ToRad(lat2 - lat1);
        double dLon = ToRad(lon2 - lon1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    /// <summary>
    /// Пункт, в радиус которого попала точка. Если подходят несколько (радиусы пересеклись) —
    /// тот, к центру которого точка ближе относительно его радиуса. Если ни один — null:
    /// соседние населённые пункты автоматически НЕ подставляются.
    /// </summary>
    public static Place? Find(IEnumerable<Place> places, double latitude, double longitude)
    {
        Place? best = null;
        double bestRatio = double.MaxValue;

        foreach (var place in places)
        {
            double radius = Math.Max(place.RadiusKm, 0.1);
            double distance = DistanceKm(latitude, longitude, place.Latitude, place.Longitude);
            if (distance > radius) continue;

            double ratio = distance / radius;
            if (ratio < bestRatio)
            {
                bestRatio = ratio;
                best = place;
            }
        }
        return best;
    }

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}
