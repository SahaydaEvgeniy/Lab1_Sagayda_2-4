using System.Globalization;
using SQLite;

namespace Lab1_Sagayda_2_4.Models;

[Table("WagonInspections")]
public sealed class WagonInspection
{
    [PrimaryKey] public Guid Id { get; set; } = Guid.NewGuid();
    public string WagonNumber { get; set; } = string.Empty;
    public DateTime DateUtc { get; set; } = DateTime.UtcNow;
    public string DefectDescription { get; set; } = string.Empty;
    public string PhotoPath { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTime? LocationTimestampUtc { get; set; }
    public bool IsCachedLocation { get; set; }
    [Ignore] public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath) && File.Exists(PhotoPath);
    [Ignore] public bool HasLocation => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;
    [Ignore] public string CoordinatesText => HasLocation
        ? string.Create(CultureInfo.InvariantCulture, $"{Latitude:F6}, {Longitude:F6}")
            + (AccuracyMeters is { } a ? $" (±{a:F0} м)" : "") + (IsCachedLocation ? " — остання відома позиція" : "")
        : "Координати не визначено";
    [Ignore] public string DateText => DateTime.SpecifyKind(DateUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
}
