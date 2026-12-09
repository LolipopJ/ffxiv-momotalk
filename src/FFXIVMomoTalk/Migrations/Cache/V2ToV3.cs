using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Migrations.Cache;

internal static class V2ToV3
{
    public static SqliteMigration Migration { get; } = new(2, 3, "add pinned_items table", Apply);

    private static void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS pinned_items (
                scope INTEGER NOT NULL,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (scope, kind, stable_key)
            );
            """;
        command.ExecuteNonQuery();
    }
}
