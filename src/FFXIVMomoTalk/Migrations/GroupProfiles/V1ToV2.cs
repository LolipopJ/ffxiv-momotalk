using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Migrations.GroupProfiles;

internal static class V1ToV2
{
    public static SqliteMigration Migration { get; } = new(
        1, 2, "add avatar icon and icon color columns", Apply, BackupBeforeMigrate: true);

    private static void Apply(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var alter = connection.CreateCommand();
        alter.Transaction = transaction;
        alter.CommandText = """
            ALTER TABLE group_styles ADD COLUMN avatar_icon TEXT NULL;
            ALTER TABLE group_styles ADD COLUMN avatar_icon_color_rgb INTEGER NULL;
            """;
        alter.ExecuteNonQuery();
    }
}
