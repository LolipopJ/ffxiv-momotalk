#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal sealed class ShowcaseAiReplyService(ShowcaseDataset.ShowcaseData data, TimeSpan? simulatedReplyDelay = null)
    : IAiReplyService,
        IChatTranslationService,
        IDisposable
{
    private static readonly TimeSpan DefaultSimulatedReplyDelay = TimeSpan.FromSeconds(2);

    private readonly TimeSpan replyDelay = simulatedReplyDelay ?? DefaultSimulatedReplyDelay;
    private readonly Lock gate = new();
    private readonly Dictionary<ConversationKey, AiReplySnapshot> replyStates = new();
    private readonly Dictionary<ConversationKey, CancellationTokenSource> pendingReplyTokens = new();
    private readonly Dictionary<ConversationKey, TranslationSnapshot> translationStates = new();
    private readonly ChatTranslationCache translationCache = new();
    private long nextGenerationId;
    private long translationRevision;
    private AiConnectionTestSnapshot connectionTest = AiConnectionTestSnapshot.Idle;
    private bool disposed;

    internal Func<bool>? HasDeepLApiKey { get; set; }

    public bool IsConfigured => true;

    public long TranslationRevision => Interlocked.Read(ref translationRevision);

    public AiReplySnapshot GetState(ConversationKey key)
    {
        lock (gate)
            return replyStates.GetValueOrDefault(key, AiReplySnapshot.Idle);
    }

    public void Clear(ConversationKey key)
    {
        CancellationTokenSource? pendingCts;
        lock (gate)
        {
            replyStates.Remove(key);
            pendingReplyTokens.Remove(key, out pendingCts);
        }

        CancelSafely(pendingCts);
    }

    public void ClearAll()
    {
        List<CancellationTokenSource> toCancel;
        lock (gate)
        {
            replyStates.Clear();
            translationStates.Clear();
            toCancel = [.. pendingReplyTokens.Values];
            pendingReplyTokens.Clear();
        }

        foreach (var cts in toCancel)
            CancelSafely(cts);
    }

    public void SyncSession(PlayerSession? session)
    {
        _ = session;
        ClearAll();
    }

    public bool TryGenerate(
        PlayerSession session,
        ConversationDescriptor conversation,
        SendTarget target,
        string channelTag,
        IReadOnlyList<ChatMessage> messages,
        string? note,
        string? forcedLanguageCode = null
    )
    {
        _ = session;
        _ = target;
        _ = channelTag;
        _ = messages;
        _ = note;

        var key = conversation.Key;
        var options = ShowcaseDataset.GetPresetReplies(data, key, forcedLanguageCode);
        long generationId;
        CancellationTokenSource? previousCts;
        CancellationTokenSource cts;
        CancellationToken token;

        lock (gate)
        {
            if (disposed)
                return false;

            if (replyStates.TryGetValue(key, out var existing) && existing.Status == AiReplyStatus.Loading)
            {
                return false;
            }

            pendingReplyTokens.Remove(key, out previousCts);
            generationId = ++nextGenerationId;
            cts = new CancellationTokenSource();
            token = cts.Token;
            pendingReplyTokens[key] = cts;
            replyStates[key] = new AiReplySnapshot(AiReplyStatus.Loading, [], null, generationId);
        }

        CancelSafely(previousCts);

        if (replyDelay <= TimeSpan.Zero)
        {
            try
            {
                CompleteGeneration(key, generationId, options, cts, token);
            }
            finally
            {
                cts.Dispose();
            }

            return true;
        }

        _ = CompleteAfterDelayAsync(key, generationId, options, cts, token);
        return true;
    }

    public void Dispose()
    {
        List<CancellationTokenSource> toCancel;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            replyStates.Clear();
            translationStates.Clear();
            toCancel = [.. pendingReplyTokens.Values];
            pendingReplyTokens.Clear();
        }

        foreach (var cts in toCancel)
            CancelSafely(cts);
    }

    private async Task CompleteAfterDelayAsync(
        ConversationKey key,
        long generationId,
        IReadOnlyList<AiReplyOption> options,
        CancellationTokenSource cts,
        CancellationToken token
    )
    {
        try
        {
            await Task.Delay(replyDelay, token).ConfigureAwait(false);
            CompleteGeneration(key, generationId, options, cts, token);
        }
        catch (OperationCanceledException) { }
        finally
        {
            cts.Dispose();
        }
    }

    private void CompleteGeneration(
        ConversationKey key,
        long generationId,
        IReadOnlyList<AiReplyOption> options,
        CancellationTokenSource expectedCts,
        CancellationToken token
    )
    {
        lock (gate)
        {
            if (
                disposed
                || token.IsCancellationRequested
                || !replyStates.TryGetValue(key, out var current)
                || current.Status != AiReplyStatus.Loading
                || current.GenerationId != generationId
            )
            {
                return;
            }

            if (
                pendingReplyTokens.TryGetValue(key, out var registeredCts)
                && ReferenceEquals(registeredCts, expectedCts)
            )
            {
                pendingReplyTokens.Remove(key);
            }

            replyStates[key] = new AiReplySnapshot(AiReplyStatus.Ready, options, null, generationId);
        }
    }

    private static void CancelSafely(CancellationTokenSource? cts)
    {
        if (cts is null)
            return;

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException) { }
    }

    public string? GetTranslation(ulong ownerContentId, ChatMessage message) =>
        translationCache.TryGet(ownerContentId, message);

    public TranslationSnapshot GetTranslationState(ConversationKey key)
    {
        lock (gate)
            return translationStates.GetValueOrDefault(key, TranslationSnapshot.Idle);
    }

    public void ClearTranslationState(ConversationKey key)
    {
        lock (gate)
            translationStates.Remove(key);
    }

    public void CancelProviderTranslations(TranslationProviderKind providerKind)
    {
        _ = providerKind;
        lock (gate)
            translationStates.Clear();
    }

    public void SyncTranslationLanguage() { }

    public void WarmUpConfiguredTraditionalProvider() { }

    public bool TryTranslateMessages(
        PlayerSession session,
        ConversationDescriptor conversation,
        string channelTag,
        IReadOnlyList<ChatMessage> visibleMessages,
        long anchorMessageId,
        TranslationProviderKind providerKind
    )
    {
        _ = channelTag;
        var supportsBatch =
            providerKind == TranslationProviderKind.Ai
            || (providerKind == TranslationProviderKind.DeepL && HasDeepLApiKey?.Invoke() == true);
        var window = supportsBatch
            ? ChatTranslationService.SelectTranslationWindow(visibleMessages, anchorMessageId)
            : ChatTranslationService.SelectSingleMessage(visibleMessages, anchorMessageId);
        if (window.Length == 0)
            return false;

        lock (gate)
        {
            var anyUpdated = false;
            foreach (var message in window)
            {
                if (data.PresetTranslations.TryGetValue((conversation.Key, message.Body), out var preset))
                {
                    translationCache.Set(session.ContentId, message, preset);
                    anyUpdated = true;
                }
                else if (message.Id == anchorMessageId)
                {
                    var langTag = ShowcaseDataset.NormalizeLanguage(Loc.Culture.Name);
                    translationCache.Set(session.ContentId, message, $"[{langTag}] {message.Body}");
                    anyUpdated = true;
                }
            }

            if (anyUpdated)
                Interlocked.Increment(ref translationRevision);

            translationStates.Remove(conversation.Key);
            return true;
        }
    }

    public AiConnectionTestSnapshot GetConnectionTestState()
    {
        lock (gate)
            return connectionTest;
    }

    public void ResetConnectionTest()
    {
        lock (gate)
            connectionTest = AiConnectionTestSnapshot.Idle;
    }

    public bool TryTestConnection()
    {
        lock (gate)
        {
            connectionTest = new AiConnectionTestSnapshot(
                AiConnectionTestStatus.Success,
                new AiNotice("AiConnected", 38)
            );
            return true;
        }
    }
}
#endif
