using Dapper;
using TaskRegister.Application;

namespace TaskRegister.Infrastructure;

internal sealed class SqliteTaskRepository(SqliteConnectionFactory connections) : ITaskRepository
{
    public TaskItem[] List()
    {
        using var connection = connections.Open();
        return connection.Query<TaskRow>("SELECT id, title, done FROM tasks ORDER BY seq;")
            .Select(ToItem)
            .ToArray();
    }

    public TaskItem? Get(Guid id)
    {
        using var connection = connections.Open();
        var row = connection.QuerySingleOrDefault<TaskRow>(
            "SELECT id, title, done FROM tasks WHERE id = @Id;", new { Id = id.ToString("D") });
        return row is null ? null : ToItem(row);
    }

    public bool TryCreate(TaskItem item, int capacity)
    {
        using var connection = connections.Open();
        var inserted = connection.Execute("""
            INSERT INTO tasks (id, title)
            SELECT @Id, @Title
            WHERE (SELECT COUNT(*) FROM tasks) < @Capacity;
            """, new { Id = item.Id.ToString("D"), item.Title, Capacity = capacity });
        return inserted == 1;
    }

    public TaskItem? Complete(Guid id)
    {
        using var connection = connections.Open();
        var row = connection.QuerySingleOrDefault<TaskRow>("""
            UPDATE tasks SET done = 1 WHERE id = @Id
            RETURNING id, title, done;
            """, new { Id = id.ToString("D") });
        return row is null ? null : ToItem(row);
    }

    private static TaskItem ToItem(TaskRow row) => new(Guid.Parse(row.Id), row.Title, row.Done != 0);

    private sealed class TaskRow
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public long Done { get; set; }
    }
}
