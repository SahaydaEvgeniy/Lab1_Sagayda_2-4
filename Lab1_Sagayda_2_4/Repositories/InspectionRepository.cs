using Lab1_Sagayda_2_4.Models;
using Microsoft.Extensions.Logging;
using SQLite;

namespace Lab1_Sagayda_2_4.Repositories;

public interface IInspectionRepository
{
    Task<IReadOnlyList<WagonInspection>> GetAllAsync();
    Task<WagonInspection?> GetAsync(Guid id);
    Task SaveAsync(WagonInspection inspection);
}

public sealed class InspectionRepository(string databasePath, ILogger<InspectionRepository> logger) : IInspectionRepository
{
    private readonly SQLiteAsyncConnection _database = new(databasePath,
        SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
    private readonly SemaphoreSlim _initialization = new(1, 1);
    private bool _ready;
    private async Task InitializeAsync()
    {
        await _initialization.WaitAsync();
        try
        {
            if (_ready) return;
            await _database.CreateTableAsync<WagonInspection>();
            _ready = true;
        }
        finally { _initialization.Release(); }
    }
    public async Task<IReadOnlyList<WagonInspection>> GetAllAsync()
    {
        await InitializeAsync();
        return await _database.Table<WagonInspection>().OrderByDescending(x => x.DateUtc).ToListAsync();
    }
    public async Task<WagonInspection?> GetAsync(Guid id)
    {
        await InitializeAsync();
        return await _database.FindAsync<WagonInspection>(id);
    }
    public async Task SaveAsync(WagonInspection inspection)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        if (inspection.Id == Guid.Empty || string.IsNullOrWhiteSpace(inspection.WagonNumber)
            || inspection.WagonNumber.Length > 32 || string.IsNullOrWhiteSpace(inspection.DefectDescription)
            || inspection.DefectDescription.Length > 2000 || !inspection.HasPhoto || !inspection.HasLocation)
            throw new ArgumentException("Акт має містити номер вагона, опис, фото та коректні координати.");
        await InitializeAsync();
        await _database.InsertAsync(inspection); // A stable Id prevents duplicate saves of one draft.
        logger.LogInformation("Wagon inspection saved: {InspectionId}", inspection.Id);
    }
}
