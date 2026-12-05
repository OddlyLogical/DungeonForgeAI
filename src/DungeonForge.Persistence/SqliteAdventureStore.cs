using System.Text.Json;
using DungeonForge.Core;
using Microsoft.Data.Sqlite;

namespace DungeonForge.Persistence;

public sealed class SqliteAdventureStore : IAdventureStore
{
    private readonly string database;
    private readonly string connectionString;

    public SqliteAdventureStore(string path)
    {
        database = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        connectionString = new SqliteConnectionStringBuilder { DataSource = database, ForeignKeys = true }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        long version = (long)command.ExecuteScalar()!;
        if (version > 1) throw new InvalidOperationException("This adventure database requires a newer DungeonForge version.");
        if (version == 0)
        {
            command.CommandText = """
                CREATE TABLE Adventure(Id TEXT PRIMARY KEY, Document TEXT NOT NULL);
                CREATE TABLE Checkpoint(AdventureId TEXT NOT NULL REFERENCES Adventure(Id), TaskId TEXT NOT NULL,
                    Document TEXT NOT NULL, PRIMARY KEY(AdventureId, TaskId));
                CREATE TABLE Attempt(AdventureId TEXT NOT NULL REFERENCES Adventure(Id), CorrelationId TEXT NOT NULL,
                    Document TEXT NOT NULL, PRIMARY KEY(AdventureId, CorrelationId));
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IDisposable Acquire(Guid id) => new FileStream($"{database}.{id:N}.lock", FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None);

    public Task SaveAsync(Adventure adventure, CancellationToken token) => ExecuteAsync(
        "INSERT INTO Adventure VALUES ($id,$document)", adventure.Id, null, adventure, token);

    public async Task<Adventure?> FindAsync(Guid id, CancellationToken token) =>
        (await ReadAsync<Adventure>("SELECT Document FROM Adventure WHERE Id = $id", id, token)).SingleOrDefault();

    public async Task<IReadOnlyList<Adventure>> ListAsync(CancellationToken token) =>
        (await ReadAsync<Adventure>("SELECT Document FROM Adventure", null, token)).OrderByDescending(a => a.Created).ToArray();

    public async Task<IReadOnlyDictionary<string, Checkpoint>> CheckpointsAsync(Guid id, CancellationToken token) =>
        (await ReadAsync<Checkpoint>("SELECT Document FROM Checkpoint WHERE AdventureId = $id ORDER BY rowid", id, token))
            .ToDictionary(checkpoint => checkpoint.TaskId);

    public Task WriteAsync(Guid id, Checkpoint checkpoint, CancellationToken token) =>
        ExecuteAsync("""
            INSERT INTO Checkpoint VALUES ($id,$key,$document)
            ON CONFLICT(AdventureId,TaskId) DO UPDATE SET Document = excluded.Document
            WHERE json_extract(Checkpoint.Document, '$.State') != 2
            """, id, checkpoint.TaskId, checkpoint, token);

    public Task RecordAttemptAsync(Guid id, Attempt attempt, CancellationToken token) => ExecuteAsync(
        "INSERT INTO Attempt VALUES ($id,$key,$document)", id, attempt.CorrelationId.ToString("D"), attempt, token);

    private async Task ExecuteAsync<T>(string sql, Guid id, string? key, T value, CancellationToken token)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        command.Parameters.AddWithValue("$document", JsonSerializer.Serialize(value));
        if (key is not null) command.Parameters.AddWithValue("$key", key);
        await command.ExecuteNonQueryAsync(token);
    }

    private async Task<List<T>> ReadAsync<T>(string sql, Guid? id, CancellationToken token)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (id is not null) command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(token);
        var documents = new List<T>();
        while (await reader.ReadAsync(token))
            documents.Add(JsonSerializer.Deserialize<T>(reader.GetString(0))!);
        return documents;
    }
}
