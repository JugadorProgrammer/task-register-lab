using Dapper;

namespace TaskRegister.Infrastructure;

internal sealed class SqliteDatabaseInitializer(SqliteConnectionFactory connections)
{
    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(connections.DatabasePath)!);

        using var connection = connections.Open();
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
}
