using Dapper;
using Microsoft.Data.Sqlite;

namespace TaskRegister;

internal sealed class TaskStore
{
    public const int MaxTitleLength = 120;
    private const int Capacity = 1000;
    private readonly string _connectionString;

    public TaskStore(string databasePath)
    {
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            DefaultTimeout = 5
        }.ToString();

        using var connection = Open();
        connection.Execute("PRAGMA journal_mode = WAL;");
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS tasks (
                seq INTEGER PRIMARY KEY,
                id TEXT NOT NULL UNIQUE,
                title TEXT NOT NULL,
                done INTEGER NOT NULL DEFAULT 0 CHECK (done IN (0, 1))
            );
            """);
    }

    public TaskItem[] List()
    {
        using var connection = Open();
        return connection.Query<TaskRow>("SELECT id, title, done FROM tasks ORDER BY seq;")
            .Select(ToItem)
            .ToArray();
    }

    public TaskItem? Get(Guid id)
    {
        using var connection = Open();
        var row = connection.QuerySingleOrDefault<TaskRow>(
            "SELECT id, title, done FROM tasks WHERE id = @Id;", new { Id = id.ToString("D") });
        return row is null ? null : ToItem(row);
    }

    public TaskItem? Create(string title)
    {
        var item = new TaskItem(Guid.NewGuid(), title, false);
        using var connection = Open();
        var inserted = connection.Execute("""
            INSERT INTO tasks (id, title)
            SELECT @Id, @Title
            WHERE (SELECT COUNT(*) FROM tasks) < @Capacity;
            """, new { Id = item.Id.ToString("D"), item.Title, Capacity });
        return inserted == 1 ? item : null;
    }

    public TaskItem? Complete(Guid id)
    {
        using var connection = Open();
        var row = connection.QuerySingleOrDefault<TaskRow>("""
            UPDATE tasks SET done = 1 WHERE id = @Id
            RETURNING id, title, done;
            """, new { Id = id.ToString("D") });
        return row is null ? null : ToItem(row);
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static TaskItem ToItem(TaskRow row) => new(Guid.Parse(row.Id), row.Title, row.Done != 0);

    private sealed class TaskRow
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public long Done { get; set; }
    }
}

internal sealed record TaskItem(Guid Id, string Title, bool Done);
