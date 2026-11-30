using Microsoft.Maui.Devices.Sensors;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public sealed record InspectionLocation(double Latitude, double Longitude, double? Accuracy,
    DateTime TimestampUtc, bool IsCached);

public interface IDeviceLocationService
{
    Task<InspectionLocation> GetCurrentAsync(CancellationToken cancellationToken);
}

public sealed class DeviceLocationService(IGeolocation geolocation, IPermissionService permissions,
    ILogger<DeviceLocationService> logger) : IDeviceLocationService
{
    public async Task<InspectionLocation> GetCurrentAsync(CancellationToken cancellationToken)
    {
        if (!await permissions.EnsureAsync<Permissions.LocationWhenInUse>("Місцеперебування потрібне, щоб зберегти місце огляду вагона на карті."))
            throw new DeviceActionException("Дозвіл на місцеперебування не надано. Дозвольте доступ під час використання застосунку.");
        var location = await geolocation.GetLocationAsync(
            new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15)), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var cached = false;
        if (location is null)
        {
            location = await geolocation.GetLastKnownLocationAsync();
            cached = true;
            if (location is not null && (DateTimeOffset.UtcNow - location.Timestamp > TimeSpan.FromMinutes(5)
                || location.Timestamp > DateTimeOffset.UtcNow.AddMinutes(1))) location = null;
        }
        if (location is null || !double.IsFinite(location.Latitude) || !double.IsFinite(location.Longitude)
            || location.Latitude is < -90 or > 90 || location.Longitude is < -180 or > 180)
            throw new DeviceActionException("Не вдалося визначити координати. Перевірте GPS і повторіть запит.");
        logger.LogInformation("Inspection location obtained; cached: {Cached}", cached);
        return new(location.Latitude, location.Longitude, location.Accuracy, location.Timestamp.UtcDateTime, cached);
    }
}
