using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Migrations.Messages;

internal static class V2ToV3
{
    public static SqliteMigration Migration { get; } =
        new(2, 3, "add message detail column", Apply, BackupBeforeMigrate: true);

    private static void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var alter = connection.CreateCommand();
        alter.Transaction = transaction;
        alter.CommandText = "ALTER TABLE messages ADD COLUMN detail TEXT;";
        alter.ExecuteNonQuery();
    }
}
