namespace FFXIVMomoTalk.Chat;

internal sealed partial class MessageStore
{
    public Task<(bool Exists, bool HasMessages, bool Named)> EndTempAsync(
        ulong owner,
        ConversationDescriptor chat,
        string name
    ) => Enqueue(owner, connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE conversations SET
                    ended_at=CASE WHEN ended_at = 0 THEN $end ELSE ended_at END,
                    display_name=CASE WHEN is_custom_named THEN display_name ELSE $name END
                WHERE kind=$kind AND stable_key=$stableKey
                RETURNING last_message_id, is_custom_named
                """;
            BindConversationKey(command, chat.Key);
            command.Parameters.AddWithValue("$end", chat.EndedAt);
            command.Parameters.AddWithValue("$name", name);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                return (false, false, false);
            Interlocked.Increment(ref revision);
            return (true, !reader.IsDBNull(0), reader.GetBoolean(1));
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
                        """
                    : """
                        UPDATE conversations SET display_name=$name,is_custom_named=$custom WHERE kind=$kind AND stable_key=$stableKey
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
