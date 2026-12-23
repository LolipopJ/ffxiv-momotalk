namespace FFXIVMomoTalk.Chat;

internal sealed partial class MessageStore
{
    public Task<(bool Exists, bool HasMessages, bool Named)> EndTempAsync(
        ulong owner,
        ConversationDescriptor chat,
        string name
    ) => Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var select = connection.CreateCommand();
            select.Transaction = transaction;
            select.CommandText = """
                SELECT last_message_id, is_custom_named, ended_at, display_name
                FROM conversations
                WHERE kind=$kind AND stable_key=$stableKey
                """;
            BindConversationKey(select, chat.Key);
            bool hasMessages;
            bool named;
            long currentEndedAt;
            string currentName;
            using (var reader = select.ExecuteReader())
            {
                if (!reader.Read())
                    return (false, false, false);
                hasMessages = !reader.IsDBNull(0);
                named = reader.GetBoolean(1);
                currentEndedAt = reader.GetInt64(2);
                currentName = reader.GetString(3);
            }

            var nextEndedAt = currentEndedAt == 0 ? chat.EndedAt : currentEndedAt;
            var nextName = named ? currentName : name;
            if (nextEndedAt != currentEndedAt || !StringComparer.Ordinal.Equals(nextName, currentName))
            {
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = """
                    UPDATE conversations SET
                        ended_at=$end,
                        display_name=$name
                    WHERE kind=$kind AND stable_key=$stableKey
                    """;
                BindConversationKey(update, chat.Key);
                update.Parameters.AddWithValue("$end", nextEndedAt);
                update.Parameters.AddWithValue("$name", nextName);
                if (update.ExecuteNonQuery() > 0)
                {
                    transaction.Commit();
                    Interlocked.Increment(ref revision);
                }
            }

            return (true, hasMessages, named);
        });

    public Task RenameTempAsync(ulong owner, ConversationDescriptor chat) => Enqueue(owner, connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText =
                chat.EndedAt == 0
                    ? """
                        INSERT INTO conversations(kind,stable_key,display_name,world_id,world_name,started_at,is_custom_named)
                        VALUES ($kind,$stableKey,$name,0,'',$start,$custom)
                        ON CONFLICT(kind,stable_key) DO UPDATE SET display_name=$name,is_custom_named=$custom
                        WHERE conversations.display_name <> excluded.display_name
                           OR conversations.is_custom_named <> excluded.is_custom_named
                        """
                    : """
                        UPDATE conversations SET display_name=$name,is_custom_named=$custom
                        WHERE kind=$kind AND stable_key=$stableKey
                          AND (display_name <> $name OR is_custom_named <> $custom)
                        """;
            BindConversationKey(command, chat.Key);
            command.Parameters.AddWithValue("$start", chat.StartedAt);
            command.Parameters.AddWithValue("$name", chat.DisplayName);
            command.Parameters.AddWithValue("$custom", chat.IsCustomNamed);
            if (command.ExecuteNonQuery() > 0)
                Interlocked.Increment(ref revision);
            return true;
        });
}
