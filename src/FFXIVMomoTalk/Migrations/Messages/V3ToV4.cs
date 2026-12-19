using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Migrations.Messages;

internal static class V3ToV4
{
    public static SqliteMigration Migration { get; } =
        new(
            3,
            4,
            "add temporary chat metadata",
            (connection, transaction) =>
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    ALTER TABLE conversations ADD COLUMN is_custom_named INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE conversations ADD COLUMN started_at INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE conversations ADD COLUMN ended_at INTEGER NOT NULL DEFAULT 0;
                    """;
                command.ExecuteNonQuery();
            },
            BackupBeforeMigrate: true
        );
}
