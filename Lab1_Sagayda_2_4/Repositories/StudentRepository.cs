using Microsoft.Extensions.Logging;
using System.Text.Json;
using Lab1_Sagayda_2_4.Models;
using SQLite;
using Lab1_Sagayda_2_4.Services;

namespace Lab1_Sagayda_2_4.Repositories;

public class StudentRepository : IStudentRepository
{
    private const int CurrentSchemaVersion = 4;
    private readonly IStudentCardProtection _cardProtection;
    private readonly ILogger<StudentRepository> _logger;
    private readonly SQLiteAsyncConnection _database;
    private readonly string _legacyJsonPath;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private bool _initialized;

    public StudentRepository(string databasePath, IStudentCardProtection cardProtection, ILogger<StudentRepository> logger)
    {
        _cardProtection = cardProtection;
        _logger = logger;
        _legacyJsonPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "students.json");
        _database = new SQLiteAsyncConnection(databasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
    }

    public async Task InitializeAsync()
    {
        await _initializationLock.WaitAsync();
        try
        {
            if (_initialized)
                return;

            await _database.RunInTransactionAsync(connection =>
            {
                var version = connection.ExecuteScalar<int>("PRAGMA user_version");
                if (version > CurrentSchemaVersion)
                    throw new InvalidOperationException("Р’РµСЂСЃС–СЏ Р±Р°Р·Рё РґР°РЅРёС… РЅРѕРІС–С€Р° Р·Р° РїС–РґС‚СЂРёРјСѓРІР°РЅСѓ Р·Р°СЃС‚РѕСЃСѓРЅРєРѕРј.");

                if (version < 4)
                {
                    connection.CreateTable<Student>();
                }

                if (version < 2)
                {
                    connection.Execute("CREATE TABLE IF NOT EXISTS AppMetadata (Key TEXT PRIMARY KEY NOT NULL, Value TEXT NOT NULL)");
                    ImportLegacyStudents(connection);
                    connection.Execute("PRAGMA user_version = 2");
                }

                if (version < 3)
                {
                    connection.CreateTable<SyncQueueItem>();
                    // Existing local students also need an initial upload to the future server.
                    foreach (var student in connection.Table<Student>().ToList())
                        EnqueueChange(connection, student, "Insert");
                    connection.Execute("PRAGMA user_version = 3");
                }

                if (version < 4)
                {
                    connection.Execute("PRAGMA user_version = 4");
                }
            });

            _initialized = true;
            _logger.LogInformation("SQLite ready; schema version {SchemaVersion}", CurrentSchemaVersion);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SQLite initialization failed");
            throw;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    private void ImportLegacyStudents(SQLiteConnection connection)
    {
        if (connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM AppMetadata WHERE Key = ?", "LegacyJsonImported") > 0)
            return;

        var imported = 0;
        if (File.Exists(_legacyJsonPath))
        {
            var students = JsonSerializer.Deserialize<List<Student>>(File.ReadAllText(_legacyJsonPath))
                ?? throw new InvalidDataException("JSON-СЃРїРёСЃРѕРє СЃС‚СѓРґРµРЅС‚С–РІ РїРѕСЂРѕР¶РЅС–Р№ Р°Р±Рѕ РїРѕС€РєРѕРґР¶РµРЅРёР№.");
            var ids = new HashSet<Guid>();
            foreach (var student in students)
            {
                if (student is null || student.Id == Guid.Empty || !ids.Add(student.Id)
                    || !double.IsFinite(student.AverageScore)
                    || student.AverageScore < 0 || student.AverageScore > 5)
                    throw new InvalidDataException("JSON-СЃРїРёСЃРѕРє РјС–СЃС‚РёС‚СЊ РЅРµРєРѕСЂРµРєС‚РЅРёР№ Р·Р°РїРёСЃ Р°Р±Рѕ РїРѕРІС‚РѕСЂРЅРёР№ Id.");
            }

            foreach (var student in students)
            {
                // Existing SQLite records take precedence over the old backup.
                if (connection.Find<Student>(student.Id) is null)
                    imported += connection.Insert(student);
            }
        }

        connection.Execute("INSERT INTO AppMetadata (Key, Value) VALUES (?, ?)", "LegacyJsonImported", "1");
        _logger.LogDebug("Legacy JSON migration staged: {ImportedCount} records; commit pending", imported);
    }

    public async Task<List<Student>> GetAllAsync()
    {
        _logger.LogDebug("Repository operation started: {Operation}", "GetAllAsync");
        try
        {
            await InitializeAsync();
            var students = await _database.Table<Student>().OrderBy(student => student.FullName).ToListAsync();
            foreach (var student in students)
                student.StudentCardNumber = await _cardProtection.DecryptAsync(student.StudentCardNumberEncrypted, student.Id);
            _logger.LogInformation("Repository loaded {StudentCount} students", students.Count);
            return students;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Repository operation failed: {Operation}", "GetAllAsync");
            throw;
        }
    }

    public async Task<Student?> GetByIdAsync(Guid id)
    {
        _logger.LogDebug("Repository operation started: {Operation}", "GetByIdAsync");
        try
        {
            await InitializeAsync();
            var student = await _database.FindAsync<Student>(id);
            if (student is not null)
                student.StudentCardNumber = await _cardProtection.DecryptAsync(student.StudentCardNumberEncrypted, student.Id);
            if (student is null)
                _logger.LogWarning("Student not found: {StudentId}", id);
            else
                _logger.LogDebug("Student retrieved: {StudentId}", id);
            return student;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Repository operation failed: {Operation}", "GetByIdAsync");
            throw;
        }
    }

    public async Task<int> SaveAsync(Student student)
    {
        _logger.LogDebug("Repository operation started: {Operation}", "SaveAsync");
        try
        {
            ArgumentNullException.ThrowIfNull(student);
            if (student.Id == Guid.Empty)
                throw new ArgumentException("Р†РґРµРЅС‚РёС„С–РєР°С‚РѕСЂ СЃС‚СѓРґРµРЅС‚Р° РЅРµ РјРѕР¶Рµ Р±СѓС‚Рё РїРѕСЂРѕР¶РЅС–Рј.", nameof(student));
            if (!double.IsFinite(student.AverageScore) || student.AverageScore < 0 || student.AverageScore > 5)
                throw new ArgumentOutOfRangeException(nameof(student), "РЎРµСЂРµРґРЅС–Р№ Р±Р°Р» РјР°С” Р±СѓС‚Рё РІ РјРµР¶Р°С… РІС–Рґ 0 РґРѕ 5.");

            await InitializeAsync();
            var storedStudent = new Student
            {
                Id = student.Id,
                FullName = student.FullName,
                Group = student.Group,
                AverageScore = student.AverageScore,
                StudentCardNumberEncrypted = await _cardProtection.EncryptAsync(student.StudentCardNumber, student.Id)
            };
            var affectedRows = 0;
            var operation = "Update";
            await _database.RunInTransactionAsync(connection =>
            {
                var isNew = connection.Find<Student>(student.Id) is null;
                operation = isNew ? "Insert" : "Update";
                affectedRows = isNew
                    ? connection.Insert(storedStudent)
                    : connection.Update(storedStudent);
                EnqueueChange(connection, storedStudent, isNew ? "Insert" : "Update");
            });
            _logger.LogInformation("Repository {Operation} committed for {StudentId}; affected rows: {AffectedRows}", operation, student.Id, affectedRows);
            return affectedRows;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Repository operation failed: {Operation}", "SaveAsync");
            throw;
        }
    }

    public async Task<int> DeleteAsync(Student student)
    {
        _logger.LogDebug("Repository operation started: {Operation}", "DeleteAsync");
        try
        {
            ArgumentNullException.ThrowIfNull(student);
            await InitializeAsync();
            var affectedRows = 0;
            await _database.RunInTransactionAsync(connection =>
            {
                var existing = connection.Find<Student>(student.Id);
                if (existing is null)
                    return;

                affectedRows = connection.Delete<Student>(student.Id);
                EnqueueChange(connection, existing, "Delete");
            });
            if (affectedRows == 0)
                _logger.LogWarning("Delete skipped; student not found: {StudentId}", student.Id);
            else
                _logger.LogInformation("Repository Delete committed for {StudentId}", student.Id);
            return affectedRows;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Repository operation failed: {Operation}", "DeleteAsync");
            throw;
        }
    }

    public async Task<int> GetPendingChangeCountAsync()
    {
        await InitializeAsync();
        return await _database.Table<SyncQueueItem>().CountAsync();
    }

    public async Task<List<SyncQueueItem>> GetPendingChangesAsync()
    {
        await InitializeAsync();
        return await _database.Table<SyncQueueItem>().OrderBy(item => item.Sequence).ToListAsync();
    }

    public async Task<bool> AcknowledgeChangeAsync(Guid operationId)
    {
        await InitializeAsync();
        return await _database.ExecuteAsync("DELETE FROM SyncQueue WHERE OperationId = ?", operationId) == 1;
    }

    private static void EnqueueChange(SQLiteConnection connection, Student student, string operation)
    {
        connection.Insert(new SyncQueueItem
        {
            StudentId = student.Id,
            Operation = operation,
            PayloadJson = JsonSerializer.Serialize(student)
        });
    }
}
