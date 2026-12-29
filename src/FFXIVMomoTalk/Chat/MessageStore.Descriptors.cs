using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Chat;

internal readonly record struct MessageDeleteResult(bool Deleted, bool ConversationPruned);

internal sealed partial class MessageStore
{
    public Task UpdateFriendDescriptorsAsync(
        ulong owner,
        IReadOnlyList<PlayerIdentity> friends,
        Func<string, string, string, string, string>? formatChangeNotice = null,
        long? recordedAt = null
    )
    {
        if (friends.Count == 0)
            return Task.CompletedTask;

        return Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var selectConv = connection.CreateCommand();
            selectConv.Transaction = transaction;
            selectConv.CommandText = """
                SELECT id, display_name, world_id, world_name
                FROM conversations
                WHERE kind = 0 AND stable_key = $stableKey
                """;
            var selectKey = selectConv.Parameters.Add("$stableKey", SqliteType.Text);

            using var updateConv = connection.CreateCommand();
            updateConv.Transaction = transaction;
            updateConv.CommandText = """
                UPDATE conversations
                SET display_name = $name, world_id = $world, world_name = $worldName
                WHERE id = $id
                """;
            var updateId = updateConv.Parameters.Add("$id", SqliteType.Integer);
            var updateName = updateConv.Parameters.Add("$name", SqliteType.Text);
            var updateWorld = updateConv.Parameters.Add("$world", SqliteType.Integer);
            var updateWorldName = updateConv.Parameters.Add("$worldName", SqliteType.Text);

            var timestamp = recordedAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var changed = false;
            foreach (var friend in friends)
            {
                selectKey.Value = ConversationKey.Tell(friend.ContentId).StableKey;
                long convId;
                string oldName;
                uint oldWorldId;
                string oldWorldName;
                using (var reader = selectConv.ExecuteReader())
                {
                    if (!reader.Read())
                        continue;

                    convId = reader.GetInt64(0);
                    oldName = reader.GetString(1);
                    oldWorldId = (uint)reader.GetInt64(2);
                    oldWorldName = reader.GetString(3);
                }

                if (
                    StringComparer.Ordinal.Equals(oldName, friend.Name)
                    && oldWorldId == friend.WorldId
                    && StringComparer.Ordinal.Equals(oldWorldName, friend.World)
                )
                {
                    continue;
                }

                updateId.Value = convId;
                updateName.Value = friend.Name;
                updateWorld.Value = (long)friend.WorldId;
                updateWorldName.Value = friend.World;
                updateConv.ExecuteNonQuery();
                changed = true;

                if (formatChangeNotice is null)
                    continue;

                var nameChanged =
                    !string.IsNullOrWhiteSpace(oldName) && !StringComparer.Ordinal.Equals(oldName, friend.Name);
                var worldChanged =
                    !string.IsNullOrWhiteSpace(oldWorldName)
                    && !string.IsNullOrWhiteSpace(friend.World)
                    && (
                        oldWorldId != 0 && friend.WorldId != 0
                            ? oldWorldId != friend.WorldId
                            : !StringComparer.OrdinalIgnoreCase.Equals(oldWorldName, friend.World)
                    );
                if (!nameChanged && !worldChanged)
                    continue;

                var notice = formatChangeNotice(oldName, oldWorldName, friend.Name, friend.World);
                if (!string.IsNullOrWhiteSpace(notice))
                    InsertSilentSystemRow(connection, transaction, convId, timestamp, outgoing: false, friend, notice);
            }

            transaction.Commit();
            if (changed)
                Interlocked.Increment(ref revision);

            return changed;
        });
    }

    public Task UpdateChannelNamesAsync(
        ulong owner,
        ConversationKind kind,
        IReadOnlyList<ChannelInfo> channels,
        Func<string, string, string>? formatRenameNotice = null,
        IReadOnlyDictionary<ConversationKey, string>? previousNames = null,
        long? recordedAt = null
    )
    {
        var hasNamedChannel = false;
        foreach (var channel in channels)
        {
            if (channel.HasRealName)
            {
                hasNamedChannel = true;
                break;
            }
        }

        if (!hasNamedChannel)
            return Task.CompletedTask;

        return Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var selectConv = connection.CreateCommand();
            selectConv.Transaction = transaction;
            selectConv.CommandText = """
                SELECT id, display_name
                FROM conversations
                WHERE kind = $kind AND stable_key = $stableKey
                """;
            var selectKind = selectConv.Parameters.Add("$kind", SqliteType.Integer);
            var selectKey = selectConv.Parameters.Add("$stableKey", SqliteType.Text);

            using var updateConv = connection.CreateCommand();
            updateConv.Transaction = transaction;
            updateConv.CommandText = "UPDATE conversations SET display_name = $name WHERE id = $id";
            var updateId = updateConv.Parameters.Add("$id", SqliteType.Integer);
            var updateName = updateConv.Parameters.Add("$name", SqliteType.Text);

            var timestamp = recordedAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var changed = false;
            foreach (var channel in channels)
            {
                if (!channel.HasRealName)
                    continue;

                selectKind.Value = (int)kind;
                selectKey.Value = channel.Key.StableKey;
                long? existingId = null;
                string? existingName = null;
                using (var reader = selectConv.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        existingId = reader.GetInt64(0);
                        existingName = reader.GetString(1);
                    }
                }

                if (existingId is { } convId)
                {
                    if (StringComparer.Ordinal.Equals(existingName, channel.Name))
                        continue;

                    updateId.Value = convId;
                    updateName.Value = channel.Name;
                    updateConv.ExecuteNonQuery();
                    changed = true;

                    if (
                        formatRenameNotice is not null
                        && !string.IsNullOrWhiteSpace(existingName)
                        && !IsPlaceholderChannelName(kind, existingName)
                    )
                    {
                        var notice = formatRenameNotice(existingName, channel.Name);
                        if (!string.IsNullOrWhiteSpace(notice))
                            InsertSilentSystemRow(
                                connection,
                                transaction,
                                convId,
                                timestamp,
                                outgoing: false,
                                SystemSender,
                                notice
                            );
                    }
                }
                else if (
                    formatRenameNotice is not null
                    && previousNames is not null
                    && previousNames.TryGetValue(channel.Key, out var previousName)
                    && !string.IsNullOrWhiteSpace(previousName)
                    && !IsPlaceholderChannelName(kind, previousName)
                    && !StringComparer.Ordinal.Equals(previousName, channel.Name)
                )
                {
                    var notice = formatRenameNotice(previousName, channel.Name);
                    if (string.IsNullOrWhiteSpace(notice))
                        continue;

                    var insertedId = InsertConversationShell(connection, transaction, channel.ToDescriptor());
                    InsertSilentSystemRow(
                        connection,
                        transaction,
                        insertedId,
                        timestamp,
                        outgoing: false,
                        SystemSender,
                        notice
                    );
                    changed = true;
                }
            }

            transaction.Commit();
            if (changed)
                Interlocked.Increment(ref revision);

            return changed;
        });
    }

    public Task RenameConversationAsync(
        ulong owner,
        ConversationKey key,
        string newName,
        string? systemNotice = null,
        PlayerIdentity? noticeSender = null,
        long? recordedAt = null
    )
    {
        var trimmed = newName.Trim();
        if (trimmed.Length == 0)
            return Task.CompletedTask;

        return Enqueue(owner, connection =>
        {
            if (string.IsNullOrWhiteSpace(systemNotice))
            {
                using var command = connection.CreateCommand();
                command.CommandText = """
                    UPDATE conversations
                    SET display_name = $name
                    WHERE kind = $kind AND stable_key = $stableKey AND display_name <> $name
                    """;
                BindConversationKey(command, key);
                command.Parameters.AddWithValue("$name", trimmed);
                var updated = command.ExecuteNonQuery() != 0;
                if (updated)
                    Interlocked.Increment(ref revision);

                return updated;
            }

            using var transaction = connection.BeginTransaction();
            var descriptor = new ConversationDescriptor(key, trimmed);
            long convId;
            using (var upsert = connection.CreateCommand())
            {
                upsert.Transaction = transaction;
                upsert.CommandText = """
                    INSERT INTO conversations (kind, stable_key, display_name, world_id, world_name)
                    VALUES ($kind, $stableKey, $name, 0, '')
                    ON CONFLICT (kind, stable_key) DO UPDATE SET display_name = excluded.display_name
                    RETURNING id
                    """;
                BindConversationKey(upsert, descriptor.Key);
                upsert.Parameters.AddWithValue("$name", descriptor.DisplayName);
                convId = (long)upsert.ExecuteScalar()!;
            }

            var timestamp = recordedAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            InsertSilentSystemRow(
                connection,
                transaction,
                convId,
                timestamp,
                outgoing: noticeSender is not null,
                noticeSender ?? SystemSender,
                systemNotice
            );
            transaction.Commit();
            Interlocked.Increment(ref revision);
            return true;
        });
    }

    public Task<StaticHistoryInfo?> ReadStaticHistoryInfoAsync(ulong owner, string stableKey)
    {
        if (string.IsNullOrWhiteSpace(stableKey))
            return Task.FromResult<StaticHistoryInfo?>(null);

        return Enqueue<StaticHistoryInfo?>(owner, connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT c.display_name, (SELECT COUNT(*) FROM messages m WHERE m.conversation_id = c.id)
                FROM conversations c
                WHERE c.kind = $kind AND c.stable_key = $stableKey
                """;
            command.Parameters.AddWithValue("$kind", (int)ConversationKind.Static);
            command.Parameters.AddWithValue("$stableKey", stableKey);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                return null;

            var name = reader.GetString(0);
            var count = reader.GetInt32(1);
            return count > 0 ? new StaticHistoryInfo(name, count) : null;
        });
    }

    public Task<bool> RecordStaticReformedAsync(
        ulong owner,
        ConversationKey key,
        string newName,
        string? reformNotice,
        PlayerIdentity actor,
        long? recordedAt = null
    ) => Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            long convId;
            int messageCount;
            using (var select = connection.CreateCommand())
            {
                select.Transaction = transaction;
                select.CommandText = """
                    SELECT id, (SELECT COUNT(*) FROM messages m WHERE m.conversation_id = c.id)
                    FROM conversations c
                    WHERE c.kind = $kind AND c.stable_key = $stableKey
                    """;
                BindConversationKey(select, key);
                using var reader = select.ExecuteReader();
                if (!reader.Read())
                {
                    transaction.Commit();
                    return false;
                }

                convId = reader.GetInt64(0);
                messageCount = reader.GetInt32(1);
            }

            var trimmed = newName.Trim();
            if (trimmed.Length > 0)
            {
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = "UPDATE conversations SET display_name = $name WHERE id = $id";
                update.Parameters.AddWithValue("$id", convId);
                update.Parameters.AddWithValue("$name", trimmed);
                update.ExecuteNonQuery();
            }

            if (messageCount > 0 && !string.IsNullOrWhiteSpace(reformNotice))
            {
                InsertSilentSystemRow(
                    connection,
                    transaction,
                    convId,
                    recordedAt ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    outgoing: true,
                    actor,
                    reformNotice
                );
            }

            transaction.Commit();
            Interlocked.Increment(ref revision);
            return true;
        });

    public Task<bool> DeleteConversationAsync(ulong owner, ConversationKey key) => Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            long conversationId;
            using (var select = connection.CreateCommand())
            {
                select.Transaction = transaction;
                select.CommandText = """
                    SELECT id
                    FROM conversations
                    WHERE kind = $kind AND stable_key = $stableKey
                    """;
                BindConversationKey(select, key);
                if (select.ExecuteScalar() is not long id)
                {
                    transaction.Commit();
                    return false;
                }

                conversationId = id;
            }

            using (var deleteRejections = connection.CreateCommand())
            {
                deleteRejections.Transaction = transaction;
                deleteRejections.CommandText = """
                    DELETE FROM message_rejections
                    WHERE message_id IN (SELECT id FROM messages WHERE conversation_id = $conversation)
                    """;
                deleteRejections.Parameters.AddWithValue("$conversation", conversationId);
                deleteRejections.ExecuteNonQuery();
            }

            using (var deleteMessages = connection.CreateCommand())
            {
                deleteMessages.Transaction = transaction;
                deleteMessages.CommandText = "DELETE FROM messages WHERE conversation_id = $conversation";
                deleteMessages.Parameters.AddWithValue("$conversation", conversationId);
                deleteMessages.ExecuteNonQuery();
            }

            bool deleted;
            using (var deleteConversation = connection.CreateCommand())
            {
                deleteConversation.Transaction = transaction;
                deleteConversation.CommandText = "DELETE FROM conversations WHERE id = $conversation";
                deleteConversation.Parameters.AddWithValue("$conversation", conversationId);
                deleted = deleteConversation.ExecuteNonQuery() != 0;
            }

            transaction.Commit();
            if (deleted)
            {
                Interlocked.Increment(ref rejectionRevision);
                Interlocked.Increment(ref revision);
            }

            return deleted;
        });

    public Task<MessageDeleteResult> DeleteMessageAsync(ulong owner, ConversationKey key, long messageId) =>
        DeleteMessagesAsync(owner, key, [messageId]);

    public Task<MessageDeleteResult> DeleteMessagesAsync(
        ulong owner,
        ConversationKey key,
        IReadOnlyList<long> messageIds
    )
    {
        var ids = messageIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0)
            return Task.FromResult(new MessageDeleteResult(false, false));

        return Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            long conversationId;
            long? lastMessageId;
            long endedAt;
            bool isCustomNamed;
            using (var select = connection.CreateCommand())
            {
                select.Transaction = transaction;
                select.CommandText = """
                    SELECT id, last_message_id, ended_at, is_custom_named
                    FROM conversations
                    WHERE kind = $kind AND stable_key = $stableKey
                    """;
                BindConversationKey(select, key);
                using var reader = select.ExecuteReader();
                if (!reader.Read())
                {
                    transaction.Commit();
                    return new MessageDeleteResult(false, false);
                }

                conversationId = reader.GetInt64(0);
                lastMessageId = reader.IsDBNull(1) ? null : reader.GetInt64(1);
                endedAt = reader.GetInt64(2);
                isCustomNamed = reader.GetBoolean(3);
            }

            var deletedRejections = 0;
            var deletedCount = 0;
            var deletedLast = false;

            using var deleteRejections = connection.CreateCommand();
            deleteRejections.Transaction = transaction;
            deleteRejections.CommandText = """
                DELETE FROM message_rejections
                WHERE message_id = $messageId
                  AND EXISTS (SELECT 1 FROM messages WHERE id = $messageId AND conversation_id = $conversation)
                """;
            var rejMessageParam = deleteRejections.Parameters.Add("$messageId", SqliteType.Integer);
            deleteRejections.Parameters.AddWithValue("$conversation", conversationId);

            using var deleteMessage = connection.CreateCommand();
            deleteMessage.Transaction = transaction;
            deleteMessage.CommandText =
                "DELETE FROM messages WHERE id = $messageId AND conversation_id = $conversation";
            var msgIdParam = deleteMessage.Parameters.Add("$messageId", SqliteType.Integer);
            deleteMessage.Parameters.AddWithValue("$conversation", conversationId);

            foreach (var messageId in ids)
            {
                rejMessageParam.Value = messageId;
                deletedRejections += deleteRejections.ExecuteNonQuery();

                msgIdParam.Value = messageId;
                if (deleteMessage.ExecuteNonQuery() != 0)
                {
                    deletedCount++;
                    if (lastMessageId == messageId)
                        deletedLast = true;
                }
            }

            if (deletedCount == 0)
            {
                transaction.Commit();
                return new MessageDeleteResult(false, false);
            }

            var conversationPruned = false;
            if (deletedLast)
            {
                long? nextLastId = null;
                long? nextLastSentAt = null;
                using (var findLatest = connection.CreateCommand())
                {
                    findLatest.Transaction = transaction;
                    findLatest.CommandText = """
                        SELECT id, sent_at
                        FROM messages
                        WHERE conversation_id = $conversation AND kind != $silentKind
                        ORDER BY sent_at DESC, id DESC
                        LIMIT 1
                        """;
                    findLatest.Parameters.AddWithValue("$conversation", conversationId);
                    findLatest.Parameters.AddWithValue("$silentKind", (int)MessageKind.SilentSystem);
                    using var reader = findLatest.ExecuteReader();
                    if (reader.Read())
                    {
                        nextLastId = reader.GetInt64(0);
                        nextLastSentAt = reader.GetInt64(1);
                    }
                }

                var shouldPruneEmptyTemp = false;
                if (nextLastId is null && key.IsTemporary && !(endedAt == 0 && isCustomNamed))
                {
                    using var anyRemaining = connection.CreateCommand();
                    anyRemaining.Transaction = transaction;
                    anyRemaining.CommandText = "SELECT 1 FROM messages WHERE conversation_id = $conversation LIMIT 1";
                    anyRemaining.Parameters.AddWithValue("$conversation", conversationId);
                    shouldPruneEmptyTemp = anyRemaining.ExecuteScalar() is null;
                }

                if (shouldPruneEmptyTemp)
                {
                    using var deleteConv = connection.CreateCommand();
                    deleteConv.Transaction = transaction;
                    deleteConv.CommandText = "DELETE FROM conversations WHERE id = $conversation";
                    deleteConv.Parameters.AddWithValue("$conversation", conversationId);
                    conversationPruned = deleteConv.ExecuteNonQuery() != 0;
                }
                else
                {
                    using var updateConv = connection.CreateCommand();
                    updateConv.Transaction = transaction;
                    updateConv.CommandText = """
                        UPDATE conversations
                        SET last_message_id = $lastId, last_sent_at = $lastSentAt
                        WHERE id = $conversation
                        """;
                    updateConv.Parameters.AddWithValue("$conversation", conversationId);
                    updateConv.Parameters.AddWithValue("$lastId", (object?)nextLastId ?? DBNull.Value);
                    updateConv.Parameters.AddWithValue("$lastSentAt", (object?)nextLastSentAt ?? DBNull.Value);
                    updateConv.ExecuteNonQuery();
                }
            }

            transaction.Commit();
            if (deletedRejections > 0)
                Interlocked.Increment(ref rejectionRevision);
            Interlocked.Increment(ref revision);
            return new MessageDeleteResult(true, conversationPruned);
        });
    }

    internal static bool IsPlaceholderChannelName(ConversationKind kind, string name)
    {
        var trimmed = name.Trim();
        return kind switch
        {
            ConversationKind.FreeCompany => StringComparer.Ordinal.Equals(trimmed, "Free Company"),
            ConversationKind.Linkshell => trimmed.Length == 11
                && trimmed.StartsWith("Linkshell ", StringComparison.Ordinal)
                && trimmed[10] is >= '1' and <= '8',
            ConversationKind.CrossWorldLinkshell => trimmed.Length == 6
                && trimmed.StartsWith("CWLS ", StringComparison.Ordinal)
                && trimmed[5] is >= '1' and <= '8',
            _ => false,
        };
    }

    private static long InsertConversationShell(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ConversationDescriptor descriptor
    )
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO conversations (kind, stable_key, display_name, world_id, world_name)
            VALUES ($kind, $stableKey, $name, $world, $worldName)
            RETURNING id
            """;
        BindConversationKey(command, descriptor.Key);
        command.Parameters.AddWithValue("$name", descriptor.DisplayName);
        command.Parameters.AddWithValue("$world", (long)descriptor.WorldId);
        command.Parameters.AddWithValue("$worldName", descriptor.WorldName);
        return (long)command.ExecuteScalar()!;
    }
}
