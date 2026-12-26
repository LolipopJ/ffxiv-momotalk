using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Migrations.Cache;

internal static class V4ToV5
{
    public static SqliteMigration Migration { get; } =
        new(4, 5, "add player_track_notes table", Apply, BackupBeforeMigrate: true);

    private static void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE player_track_notes (
                content_id INTEGER PRIMARY KEY,
                note TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }
}
