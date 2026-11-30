using Lab1_Sagayda_2_4.Models;
using SQLite;
using Microsoft.Extensions.Logging;
namespace Lab1_Sagayda_2_4.Repositories;
public interface IIncidentRepository
{
    Task SaveAsync(IncidentReport report);
    Task<IReadOnlyList<IncidentReport>> GetAllAsync();
}
public sealed class IncidentRepository(string databasePath, ILogger<IncidentRepository> logger) : IIncidentRepository
{
    private readonly SQLiteAsyncConnection _database = new(databasePath,
        SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
    private readonly SemaphoreSlim _gate = new(1,1);
    private bool _ready;
    private async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try { if (!_ready) { await _database.CreateTableAsync<IncidentReport>(); _ready=true; } }
        finally { _gate.Release(); }
    }
    public async Task SaveAsync(IncidentReport report)
    {
        if (report.Id==Guid.Empty || string.IsNullOrWhiteSpace(report.Description) || report.Description.Length>2000
            || report.WagonNumber.Length>32 || report.Source is not ("Shake" or "Manual"))
            throw new ArgumentException("Некоректні дані інциденту.");
        await InitializeAsync(); await _database.InsertAsync(report);
        logger.LogInformation("Incident saved: {IncidentId}; source: {Source}",report.Id,report.Source);
    }
    public async Task<IReadOnlyList<IncidentReport>> GetAllAsync()
    {
        await InitializeAsync();
        return await _database.Table<IncidentReport>().OrderByDescending(x=>x.CreatedAtUtc).Take(100).ToListAsync();
    }
}
