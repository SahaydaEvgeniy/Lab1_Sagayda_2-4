namespace Lab1_Sagayda_2_4.Models;

public sealed record LogEntry(string Timestamp, string Level, string Source, string Message)
{
    public string Header => $"{Timestamp} [{Level}] {Source}";
}
