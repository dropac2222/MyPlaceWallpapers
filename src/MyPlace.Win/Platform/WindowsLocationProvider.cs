using System;
using System.Threading;
using System.Threading.Tasks;
using MyPlace.Core.Services;
using Windows.Devices.Geolocation;

namespace MyPlace.Win.Platform;

/// <summary>Местоположение из служб геолокации Windows (GPS, Wi-Fi). Нужно разрешение в «Параметры → Конфиденциальность → Расположение».</summary>
public sealed class WindowsLocationProvider : ILocationProvider
{
    public async Task<GeoPoint?> GetLocationAsync(CancellationToken cancellationToken)
    {
        var access = await Geolocator.RequestAccessAsync();
        if (access != GeolocationAccessStatus.Allowed) return null;

        var locator = new Geolocator { DesiredAccuracyInMeters = 1000 };
        var position = await locator
            .GetGeopositionAsync(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(20))
            .AsTask(cancellationToken);

        var point = position.Coordinate.Point.Position;
        return new GeoPoint(point.Latitude, point.Longitude);
    }
}
