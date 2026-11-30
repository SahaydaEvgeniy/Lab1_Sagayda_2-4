using SQLite;
namespace Lab1_Sagayda_2_4.Models;
[Table("IncidentReports")]
public sealed class IncidentReport
{
    [PrimaryKey] public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string WagonNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = "Manual";
    [Ignore] public string DateText => DateTime.SpecifyKind(CreatedAtUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    [Ignore] public string SourceText => Source == "Shake" ? "Відкрито струшуванням" : "Створено вручну";
}
