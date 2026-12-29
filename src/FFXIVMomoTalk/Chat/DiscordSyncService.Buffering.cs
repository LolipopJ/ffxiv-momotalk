namespace FFXIVMomoTalk.Chat;

internal sealed partial class DiscordSyncService
{
    private void OnCaptured(CapturedMessage captured, Task<long>? archive)
    {
        // Ignore filtered outgoing echoes (archive == null is only used by ChatSender echo matching).
        if (archive is null)
            return;

        if (!IsMasterEnabled)
            return;

        DiscordSyncBinding binding;
        Uri? webhookUri;
        PlayerSession session;
        long currentEpoch;
        CancellationToken epochToken;

        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, captured.Session))
                return;

            if (!bindings.TryGetValue(captured.Conversation.Key, out binding!) || !binding.Enabled)
                return;

            if (
                !DiscordWebhookUrlValidator.TryValidate(binding.WebhookUrl, out webhookUri, out _) || webhookUri is null
            )
                return;

            session = captured.Session;
            currentEpoch = epochGeneration;
            epochToken = epochCts.Token;

            if (captured.Kind == MessageKind.Chat)
            {
                if (captured.Outgoing && !binding.IncludeSelf)
                    return;

                EnqueueMergeSegmentLocked(captured, session, currentEpoch, epochToken);
                return;
            }

            if (!binding.IncludeSystem)
                return;
        }

        var systemContent = DiscordMessageFormatter.FormatSystemContent(captured.Body, captured.Detail);
        if (systemContent.Length == 0)
            return;

        EnqueueChunks(
            session,
            currentEpoch,
            captured.Conversation.Key,
            webhookUri,
            systemContent,
            null,
            null,
            epochToken
        );
    }

    private void OnRejected(PlayerSession session, ConversationKey key, CapturedMessage original, string reason)
    {
        _ = reason;
        if (!original.Outgoing || original.Kind != MessageKind.Chat)
            return;

        var senderKey = BuildSenderKey(original.Sender);
        var batchKey = new MergeBatchKey(key, senderKey);

        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, session))
                return;

            if (!mergeBatches.TryGetValue(batchKey, out var batch))
                return;

            var removed = false;
            for (var i = batch.Items.Count - 1; i >= 0; i--)
            {
                var candidate = batch.Items[i];
                if (
                    ReferenceEquals(candidate, original)
                    || (
                        candidate.Outgoing
                        && candidate.SentAt == original.SentAt
                        && StringComparer.Ordinal.Equals(candidate.Body, original.Body)
                    )
                )
                {
                    batch.Items.RemoveAt(i);
                    removed = true;
                    break;
                }
            }

            if (removed && batch.Items.Count == 0)
            {
                batch.DisposeTimer();
                mergeBatches.Remove(batchKey);
            }
        }
    }

    private void EnqueueMergeSegmentLocked(
        CapturedMessage captured,
        PlayerSession session,
        long currentEpoch,
        CancellationToken epochToken
    )
    {
        var senderKey = BuildSenderKey(captured.Sender);
        var batchKey = new MergeBatchKey(captured.Conversation.Key, senderKey);
        var now = DateTimeOffset.UtcNow;

        if (!mergeBatches.TryGetValue(batchKey, out var batch))
        {
            batch = new MergeBatch(batchKey, session, currentEpoch, captured.Sender, now, epochToken);
            batch.Items.Add(captured);
            batch.Timer = new Timer(_ => FlushMergeBatch(batch), null, mergeInterval, Timeout.InfiniteTimeSpan);
            mergeBatches[batchKey] = batch;
            return;
        }

        batch.Items.Add(captured);
        var elapsed = now - batch.FirstAt;
        var remainingCap = maxMergeWindow - elapsed;
        if (remainingCap <= TimeSpan.Zero)
        {
            batch.DisposeTimer();
            mergeBatches.Remove(batchKey);
            var snapshotItems = batch.Items.ToArray();
            TrackBackgroundTask(
                Task.Run(
                    () =>
                        DispatchChatBatch(
                            batch.Session,
                            batch.Epoch,
                            batchKey.Conversation,
                            batch.Sender,
                            snapshotItems,
                            batch.EpochToken
                        ),
                    batch.EpochToken
                )
            );
            return;
        }

        var nextDelay = remainingCap < mergeInterval ? remainingCap : mergeInterval;
        batch.Timer?.Change(nextDelay, Timeout.InfiniteTimeSpan);
    }

    private void FlushMergeBatch(MergeBatch batch)
    {
        CapturedMessage[] items;
        lock (gate)
        {
            if (disposed || !mergeBatches.TryGetValue(batch.Key, out var current) || !ReferenceEquals(current, batch))
                return;

            batch.DisposeTimer();
            mergeBatches.Remove(batch.Key);
            if (
                batch.Items.Count == 0
                || !IsMasterEnabled
                || !ReferenceEquals(activeSession, batch.Session)
                || epochGeneration != batch.Epoch
            )
                return;

            items = batch.Items.ToArray();
        }

        DispatchChatBatch(batch.Session, batch.Epoch, batch.Key.Conversation, batch.Sender, items, batch.EpochToken);
    }

    private void DispatchChatBatch(
        PlayerSession session,
        long batchEpoch,
        ConversationKey key,
        PlayerIdentity sender,
        CapturedMessage[] items,
        CancellationToken epochToken
    )
    {
        DiscordSyncBinding binding;
        Uri? webhookUri;
        lock (gate)
        {
            if (
                disposed
                || !IsMasterEnabled
                || !ReferenceEquals(activeSession, session)
                || epochGeneration != batchEpoch
            )
                return;

            if (!bindings.TryGetValue(key, out binding!) || !binding.Enabled)
                return;

            if (
                !DiscordWebhookUrlValidator.TryValidate(binding.WebhookUrl, out webhookUri, out _) || webhookUri is null
            )
                return;
        }

        var segments = new DiscordChatSegment[items.Length];
        for (var i = 0; i < items.Length; i++)
            segments[i] = new DiscordChatSegment(items[i].Body, items[i].AreaChat);

        var content = DiscordMessageFormatter.FormatChatContent(segments);
        if (content.Length == 0)
            return;

        var username = DiscordMessageFormatter.FormatUsername(sender, session.Player, binding.SourcePrefix);
        var avatarUrl = avatars.TryGetCachedAvatarUrl(sender, triggerWarmup: true);
        EnqueueChunks(session, batchEpoch, key, webhookUri, content, username, avatarUrl, epochToken);
    }

    private void CancelMergeBatchesLocked(ConversationKey key)
    {
        List<MergeBatchKey>? toRemove = null;
        foreach (var (batchKey, batch) in mergeBatches)
        {
            if (batchKey.Conversation == key)
            {
                batch.DisposeTimer();
                (toRemove ??= []).Add(batchKey);
            }
        }

        if (toRemove is not null)
        {
            foreach (var removeKey in toRemove)
                mergeBatches.Remove(removeKey);
        }
    }

    private static string BuildSenderKey(PlayerIdentity sender) =>
        sender.ContentId != 0
            ? $"c:{sender.ContentId:X16}"
            : $"n:{sender.WorldId}:{sender.Name.Trim().ToLowerInvariant()}";

    private readonly record struct MergeBatchKey(ConversationKey Conversation, string SenderKey);

    private sealed class MergeBatch(
        MergeBatchKey key,
        PlayerSession session,
        long epoch,
        PlayerIdentity sender,
        DateTimeOffset firstAt,
        CancellationToken epochToken
    )
    {
        public MergeBatchKey Key { get; } = key;
        public PlayerSession Session { get; } = session;
        public long Epoch { get; } = epoch;
        public CancellationToken EpochToken { get; } = epochToken;
        public PlayerIdentity Sender { get; } = sender;
        public DateTimeOffset FirstAt { get; } = firstAt;
        public List<CapturedMessage> Items { get; } = [];
        public Timer? Timer { get; set; }

        public void DisposeTimer()
        {
            Timer?.Dispose();
            Timer = null;
        }
    }
}
