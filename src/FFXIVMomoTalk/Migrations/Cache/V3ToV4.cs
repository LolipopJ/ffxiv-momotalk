using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Migrations.Cache;

internal static class V3ToV4
{
    public static SqliteMigration Migration { get; } =
        new(3, 4, "add temporary chat metadata", (connection, transaction) =>
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                ALTER TABLE hidden_conversations ADD COLUMN hidden_at INTEGER NOT NULL DEFAULT 0;
                """;
            command.ExecuteNonQuery();
        });
}
