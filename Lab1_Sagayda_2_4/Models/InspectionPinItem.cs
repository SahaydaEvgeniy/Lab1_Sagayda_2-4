using Microsoft.Maui.Devices.Sensors;
namespace Lab1_Sagayda_2_4.Models;
public sealed class InspectionPinItem(WagonInspection inspection)
{
    public WagonInspection Inspection { get; } = inspection;
    public Guid Id => Inspection.Id;
    public Location Location => new(Inspection.Latitude!.Value, Inspection.Longitude!.Value);
    public string Label => $"Вагон {Inspection.WagonNumber}";
    public string Address => Inspection.DefectDescription;
    public string CoordinatesText => Inspection.CoordinatesText;
}

public sealed record InspectionMapViewport(double Latitude, double Longitude, double RadiusMeters);

public static class InspectionMapViewportCalculator
{
    public static InspectionMapViewport? Calculate(IEnumerable<WagonInspection> inspections)
    {
        var points = inspections.Where(x => x.HasLocation).ToArray();
        if (points.Length == 0) return null;
        var latitude = Math.Clamp((points.Min(x => x.Latitude!.Value) + points.Max(x => x.Latitude!.Value)) / 2, -85, 85);
        // Smallest circular arc keeps points around +/-180 together.
        var longitudes = points.Select(x => (x.Longitude!.Value + 360) % 360).Order().ToArray();
        var largestGap = -1d; var start = longitudes[0]; var span = 0d;
        for (var i = 0; i < longitudes.Length; i++)
        {
            var next = i + 1 < longitudes.Length ? longitudes[i + 1] : longitudes[0] + 360;
            if (next - longitudes[i] <= largestGap) continue;
            largestGap = next - longitudes[i]; start = next % 360; span = 360 - largestGap;
        }
        var longitude = (start + span / 2 + 180) % 360 - 180;
        var center = new Location(latitude, longitude);
        var radius = points.Max(x => Location.CalculateDistance(center,
            new Location(x.Latitude!.Value, x.Longitude!.Value), DistanceUnits.Kilometers)) * 1000;
        return new(latitude, longitude, Math.Clamp(radius * 1.3, 500, 20_000_000));
    }
}
