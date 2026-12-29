using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Chat;

internal sealed record DiscordSyncBinding(
    ConversationKey Conversation,
    string WebhookUrl,
    bool Enabled,
    bool IncludeSelf,
    bool IncludeSystem,
    string SourcePrefix,
    string? AutoPausedReason,
    long UpdatedAt
);

internal sealed class DiscordSyncStore(string charactersDirectory, Action<string>? onInfo = null)
    : CharacterSqliteStore(
        charactersDirectory,
        "discord_sync.sqlite3",
        "discord sync",
        SchemaVersion,
        Schema,
        onInfo: onInfo
    )
{
    private const int SchemaVersion = 1;

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS discord_sync_bindings (
            kind INTEGER NOT NULL,
            stable_key TEXT NOT NULL,
            webhook_url TEXT NOT NULL,
            enabled INTEGER NOT NULL DEFAULT 1,
            include_self INTEGER NOT NULL DEFAULT 1,
            include_system INTEGER NOT NULL DEFAULT 0,
            source_prefix TEXT NOT NULL DEFAULT '',
            auto_paused_reason TEXT,
            updated_at INTEGER NOT NULL,
            PRIMARY KEY (kind, stable_key)
        );
        """;

    private long revision;

    public long Revision => Interlocked.Read(ref revision);

    public event Action<ulong, ConversationKey, DiscordSyncBinding?>? BindingChanged;

    public Task<IReadOnlyDictionary<ConversationKey, DiscordSyncBinding>> ReadAllAsync(ulong owner) =>
        Enqueue(owner, connection =>
        {
            var result = new Dictionary<ConversationKey, DiscordSyncBinding>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT kind, stable_key, webhook_url, enabled, include_self, include_system, source_prefix, auto_paused_reason, updated_at
                FROM discord_sync_bindings
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var binding = ReadBinding(reader);
                result[binding.Conversation] = binding;
            }

            return (IReadOnlyDictionary<ConversationKey, DiscordSyncBinding>)result;
        });

    public async Task<DiscordSyncBinding> UpsertAsync(
        ulong owner,
        ConversationKey key,
        string webhookUrl,
        bool enabled,
        bool includeSelf,
        bool includeSystem,
        string sourcePrefix,
        string? autoPausedReason = null,
        long? updatedAt = null
    )
    {
        var binding = new DiscordSyncBinding(
            key,
            webhookUrl,
            enabled,
            includeSelf,
            includeSystem,
            sourcePrefix,
            autoPausedReason,
            updatedAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        );

        await Enqueue(owner, connection =>
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO discord_sync_bindings
                        (kind, stable_key, webhook_url, enabled, include_self, include_system, source_prefix, auto_paused_reason, updated_at)
                    VALUES
                        ($kind, $stableKey, $webhookUrl, $enabled, $includeSelf, $includeSystem, $sourcePrefix, $autoPausedReason, $updatedAt)
                    ON CONFLICT (kind, stable_key) DO UPDATE SET
                        webhook_url = excluded.webhook_url,
                        enabled = excluded.enabled,
                        include_self = excluded.include_self,
                        include_system = excluded.include_system,
                        source_prefix = excluded.source_prefix,
                        auto_paused_reason = excluded.auto_paused_reason,
                        updated_at = excluded.updated_at
                    """;
                BindConversationKey(cmd, key);
                cmd.Parameters.AddWithValue("$webhookUrl", binding.WebhookUrl);
                cmd.Parameters.AddWithValue("$enabled", binding.Enabled ? 1 : 0);
                cmd.Parameters.AddWithValue("$includeSelf", binding.IncludeSelf ? 1 : 0);
                cmd.Parameters.AddWithValue("$includeSystem", binding.IncludeSystem ? 1 : 0);
                cmd.Parameters.AddWithValue("$sourcePrefix", binding.SourcePrefix);
                cmd.Parameters.AddWithValue("$autoPausedReason", (object?)binding.AutoPausedReason ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$updatedAt", binding.UpdatedAt);
                cmd.ExecuteNonQuery();
                Interlocked.Increment(ref revision);
                return true;
            })
            .ConfigureAwait(false);

        BindingChanged?.Invoke(owner, key, binding);
        return binding;
    }

    public async Task<bool> SetEnabledAsync(
        ulong owner,
        ConversationKey key,
        bool enabled,
        bool clearAutoPausedReason = true
    )
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var updated = await Enqueue(owner, connection =>
            {
                using var tx = connection.BeginTransaction();
                using var cmd = connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText =
                    enabled || clearAutoPausedReason
                        ? """
                            UPDATE discord_sync_bindings
                            SET enabled = $enabled,
                                auto_paused_reason = NULL,
                                updated_at = $updatedAt
                            WHERE kind = $kind AND stable_key = $stableKey
                              AND (enabled IS NOT $enabled OR auto_paused_reason IS NOT NULL)
                            """
                        : """
                            UPDATE discord_sync_bindings
                            SET enabled = $enabled,
                                updated_at = $updatedAt
                            WHERE kind = $kind AND stable_key = $stableKey
                              AND enabled IS NOT $enabled
                            """;
                BindConversationKey(cmd, key);
                cmd.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
                cmd.Parameters.AddWithValue("$updatedAt", now);
                if (cmd.ExecuteNonQuery() == 0)
                    return null;

                var row = ReadSingle(connection, tx, key);
                tx.Commit();
                Interlocked.Increment(ref revision);
                return row;
            })
            .ConfigureAwait(false);

        if (updated is null)
            return false;

        BindingChanged?.Invoke(owner, key, updated);
        return true;
    }

    public async Task<bool> AutoPauseAsync(ulong owner, ConversationKey key, string reason)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var updated = await Enqueue(owner, connection =>
            {
                using var tx = connection.BeginTransaction();
                using var cmd = connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE discord_sync_bindings
                    SET enabled = 0,
                        auto_paused_reason = $reason,
                        updated_at = $updatedAt
                    WHERE kind = $kind AND stable_key = $stableKey
                      AND (enabled != 0 OR auto_paused_reason IS NOT $reason)
                    """;
                BindConversationKey(cmd, key);
                cmd.Parameters.AddWithValue("$reason", reason);
                cmd.Parameters.AddWithValue("$updatedAt", now);
                if (cmd.ExecuteNonQuery() == 0)
                    return null;

                var row = ReadSingle(connection, tx, key);
                tx.Commit();
                Interlocked.Increment(ref revision);
                return row;
            })
            .ConfigureAwait(false);

        if (updated is null)
            return false;

        BindingChanged?.Invoke(owner, key, updated);
        return true;
    }

    public async Task<bool> PauseIfBoundAsync(ulong owner, ConversationKey key)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var updated = await Enqueue(owner, connection =>
            {
                using var tx = connection.BeginTransaction();
                using var cmd = connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE discord_sync_bindings
                    SET enabled = 0,
                        auto_paused_reason = NULL,
                        updated_at = $updatedAt
                    WHERE kind = $kind AND stable_key = $stableKey
                      AND (enabled != 0 OR auto_paused_reason IS NOT NULL)
                    """;
                BindConversationKey(cmd, key);
                cmd.Parameters.AddWithValue("$updatedAt", now);
                if (cmd.ExecuteNonQuery() == 0)
                    return null;

                var row = ReadSingle(connection, tx, key);
                tx.Commit();
                Interlocked.Increment(ref revision);
                return row;
            })
            .ConfigureAwait(false);

        if (updated is null)
            return false;

        BindingChanged?.Invoke(owner, key, updated);
        return true;
    }

    public async Task<bool> DeleteAsync(ulong owner, ConversationKey key)
    {
        var deleted = await Enqueue(owner, connection =>
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "DELETE FROM discord_sync_bindings WHERE kind = $kind AND stable_key = $stableKey";
                BindConversationKey(cmd, key);
                if (cmd.ExecuteNonQuery() == 0)
                    return false;

                Interlocked.Increment(ref revision);
                return true;
            })
            .ConfigureAwait(false);

        if (!deleted)
            return false;

        BindingChanged?.Invoke(owner, key, null);
        return true;
    }

    private static DiscordSyncBinding? ReadSingle(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ConversationKey key
    )
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT kind, stable_key, webhook_url, enabled, include_self, include_system, source_prefix, auto_paused_reason, updated_at
            FROM discord_sync_bindings
            WHERE kind = $kind AND stable_key = $stableKey
            """;
        BindConversationKey(cmd, key);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadBinding(reader) : null;
    }

    private static DiscordSyncBinding ReadBinding(SqliteDataReader reader) =>
        new(
            new ConversationKey((ConversationKind)reader.GetInt32(0), reader.GetString(1)),
            reader.GetString(2),
            reader.GetInt32(3) != 0,
            reader.GetInt32(4) != 0,
            reader.GetInt32(5) != 0,
            reader.GetString(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.GetInt64(8)
        );
}
