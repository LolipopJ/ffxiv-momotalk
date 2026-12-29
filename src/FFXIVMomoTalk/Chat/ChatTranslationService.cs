using System.Net;
using Dalamud.Plugin.Services;

namespace FFXIVMomoTalk.Chat;

internal sealed class ChatTranslationService : IChatTranslationService, IAsyncDisposable
{
    internal const int TranslationMessagesBefore = 5;
    internal const int TranslationMessagesAfter = 4;
    private static readonly TimeSpan WarmUpCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WarmUpTimeout = TimeSpan.FromSeconds(10);

    private readonly Configuration config;
    private readonly IReadOnlyDictionary<TranslationProviderKind, ITranslationProvider> providers;
    private readonly IPluginLog log;
    private readonly Func<DateTimeOffset> utcNow;
    private readonly CancellationTokenSource shutdown = new();
    private readonly Lock gate = new();
    private readonly Dictionary<ConversationKey, ConversationTranslationState> translationStates = new();
    private readonly ChatTranslationCache translationCache = new();
    private readonly Dictionary<long, Task> inFlight = new();

    private PlayerSession? activeSession;
    private string? translationLanguage;
    private long nextGenerationId;
    private long translationRevision;
    private string? lastWarmUpTargetKey;
    private long lastWarmUpGenerationId;
    private DateTimeOffset lastWarmUpUtc;
    private bool warmUpInFlight;
    private bool disposed;

    public ChatTranslationService(Configuration config, AiReplyService aiReply, IPluginLog log)
        : this(
            config,
            new Dictionary<TranslationProviderKind, ITranslationProvider>
            {
                [TranslationProviderKind.Ai] = new AiTranslationProvider(config, aiReply),
                [TranslationProviderKind.Google] = new GoogleTranslationProvider(),
                [TranslationProviderKind.Bing] = new BingTranslationProvider(),
                [TranslationProviderKind.DeepL] = new DeepLTranslationProvider(config),
            },
            log
        ) { }

    internal ChatTranslationService(
        Configuration config,
        IReadOnlyDictionary<TranslationProviderKind, ITranslationProvider> providers,
        IPluginLog log,
        Func<DateTimeOffset>? utcNow = null
    )
    {
        this.config = config;
        this.providers = providers;
        this.log = log;
        this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        translationLanguage = config.EffectiveTranslationLanguage;
    }

    public long TranslationRevision => Interlocked.Read(ref translationRevision);

    public void SyncTranslationLanguage()
    {
        var language = config.EffectiveTranslationLanguage;
        List<CancellationTokenSource>? toCancel;
        lock (gate)
        {
            if (disposed)
                return;

            toCancel = RolloverTranslationLanguageLocked(language);
        }

        CancelAllSafely(toCancel);
    }

    public void SyncSession(PlayerSession? session)
    {
        List<CancellationTokenSource>? toCancel;
        lock (gate)
        {
            if (disposed || ReferenceEquals(activeSession, session))
                return;

            toCancel = SyncSessionLocked(session);
        }

        CancelAllSafely(toCancel);
    }

    public string? GetTranslation(ulong ownerContentId, ChatMessage message) =>
        translationCache.TryGet(ownerContentId, message);

    public TranslationSnapshot GetTranslationState(ConversationKey key)
    {
        lock (gate)
        {
            return translationStates.TryGetValue(key, out var state)
                ? new TranslationSnapshot(state.Status, state.AnchorMessageId, state.ErrorMessage)
                : TranslationSnapshot.Idle;
        }
    }

    public void ClearTranslationState(ConversationKey key)
    {
        CancellationTokenSource? toCancel = null;
        lock (gate)
        {
            if (translationStates.Remove(key, out var existing))
            {
                toCancel = existing.Cts;
                existing.Cts = null;
            }
        }

        CancelSafely(toCancel);
    }

    public void CancelProviderTranslations(TranslationProviderKind providerKind)
    {
        List<CancellationTokenSource>? toCancel = null;
        lock (gate)
        {
            List<ConversationKey>? toRemove = null;
            foreach (var (key, state) in translationStates)
            {
                if (state.ProviderKind != providerKind)
                    continue;

                if (state.Cts is { } cts)
                {
                    (toCancel ??= []).Add(cts);
                    state.Cts = null;
                }
                (toRemove ??= []).Add(key);
            }

            if (toRemove is null)
                return;

            foreach (var key in toRemove)
                translationStates.Remove(key);
        }

        CancelAllSafely(toCancel);
    }

    public void WarmUpConfiguredTraditionalProvider()
    {
        var deepLApiKey = config.DeepLApiKey;
        var target = ResolveTraditionalWarmUpTarget(deepLApiKey);
        if (target is not var (kind, targetKey))
            return;

        if (!providers.TryGetValue(kind, out var provider))
            return;

        lock (gate)
        {
            if (disposed)
                return;

            if (warmUpInFlight && string.Equals(lastWarmUpTargetKey, targetKey, StringComparison.Ordinal))
                return;

            var now = utcNow();
            if (
                string.Equals(lastWarmUpTargetKey, targetKey, StringComparison.Ordinal)
                && now - lastWarmUpUtc < WarmUpCooldown
            )
            {
                return;
            }

            var generationId = ++nextGenerationId;
            warmUpInFlight = true;
            lastWarmUpTargetKey = targetKey;
            lastWarmUpGenerationId = generationId;
            lastWarmUpUtc = now;
            inFlight[generationId] = Task.Run(() => RunWarmUpAsync(provider, targetKey, deepLApiKey, generationId));
        }
    }

    public bool TryTranslateMessages(
        PlayerSession session,
        ConversationDescriptor conversation,
        string channelTag,
        IReadOnlyList<ChatMessage> visibleMessages,
        long anchorMessageId,
        TranslationProviderKind providerKind
    )
    {
        if (!providers.TryGetValue(providerKind, out var provider))
            return false;

        if (providerKind == TranslationProviderKind.Ai && !config.IsAiTranslationEnabled)
            return false;

        List<CancellationTokenSource>? toCancel = null;
        var started = false;
        lock (gate)
        {
            if (disposed)
                return false;

            if (providerKind == TranslationProviderKind.Ai && !config.IsAiTranslationEnabled)
                return false;

            if (!ReferenceEquals(activeSession, session))
                toCancel = SyncSessionLocked(session);

            var targetLanguage = config.EffectiveTranslationLanguage;
            if (RolloverTranslationLanguageLocked(targetLanguage) is { } languageCts)
                (toCancel ??= []).AddRange(languageCts);

            var blockedByLoading = false;
            if (translationStates.TryGetValue(conversation.Key, out var existing))
            {
                if (existing.Status == TranslationStatus.Loading)
                {
                    blockedByLoading = true;
                }
                else if (existing.Cts is { } staleCts)
                {
                    (toCancel ??= []).Add(staleCts);
                    existing.Cts = null;
                }
            }

            if (!blockedByLoading)
            {
                var deepLApiKey = config.DeepLApiKey;
                var supportsBatch =
                    provider is DeepLTranslationProvider
                        ? !string.IsNullOrWhiteSpace(deepLApiKey)
                        : provider.SupportsBatchTranslation;
                var window = supportsBatch
                    ? SelectTranslationWindow(visibleMessages, anchorMessageId)
                    : SelectSingleMessage(visibleMessages, anchorMessageId);
                if (window.Length > 0)
                {
                    var generationId = ++nextGenerationId;
                    var requestCts = new CancellationTokenSource();
                    translationStates[conversation.Key] = new ConversationTranslationState
                    {
                        ProviderKind = providerKind,
                        Status = TranslationStatus.Loading,
                        AnchorMessageId = anchorMessageId,
                        ErrorMessage = null,
                        GenerationId = generationId,
                        Cts = requestCts,
                    };

                    var batchRequest = new TranslationBatchRequest(
                        conversation,
                        channelTag,
                        targetLanguage,
                        window,
                        anchorMessageId
                    )
                    {
                        LlmEndpoint = config.LlmEndpoint,
                        LlmApiKey = config.LlmApiKey,
                        LlmModel = config.LlmModel,
                        DeepLApiKey = deepLApiKey,
                    };
                    var request = new ActiveTranslationRequest(
                        session,
                        provider,
                        batchRequest,
                        generationId,
                        requestCts
                    );
                    inFlight[generationId] = Task.Run(() => RunTranslateAsync(request));
                    started = true;
                }
            }
        }

        CancelAllSafely(toCancel);
        return started;
    }

    public async ValueTask DisposeAsync()
    {
        Task[] running;
        List<CancellationTokenSource>? toCancel;
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            activeSession = null;
            warmUpInFlight = false;
            translationCache.Clear();
            running = inFlight.Values.ToArray();
            toCancel = TakeAllTranslationCtsLocked();
        }

        CancelAllSafely(toCancel);
        await shutdown.CancelAsync().ConfigureAwait(false);

        if (running.Length > 0)
        {
            try
            {
                await Task.WhenAll(running).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Background task exceptions are handled inside RunTranslateAsync.
            }
        }

        foreach (var provider in providers.Values)
        {
            if (provider is IDisposable disposable)
                disposable.Dispose();
        }

        shutdown.Dispose();
    }

    internal static ChatMessage[] SelectTranslationWindow(IReadOnlyList<ChatMessage> messages, long anchorMessageId)
    {
        var anchor = FindAnchorIndex(messages, anchorMessageId);
        if (anchor < 0)
            return [];

        var window = new List<ChatMessage>(TranslationMessagesBefore + 1 + TranslationMessagesAfter);
        for (var i = anchor - 1; i >= 0 && window.Count < TranslationMessagesBefore; i--)
        {
            if (messages[i] is { IsSystem: false, Rejection: null } previous)
                window.Add(previous);
        }

        window.Reverse();
        window.Add(messages[anchor]);
        var limit = window.Count + TranslationMessagesAfter;
        for (var i = anchor + 1; i < messages.Count && window.Count < limit; i++)
        {
            if (messages[i] is { IsSystem: false, Rejection: null } next)
                window.Add(next);
        }

        return window.ToArray();
    }

    internal static ChatMessage[] SelectSingleMessage(IReadOnlyList<ChatMessage> messages, long anchorMessageId)
    {
        var anchor = FindAnchorIndex(messages, anchorMessageId);
        return anchor < 0 ? [] : [messages[anchor]];
    }

    private static int FindAnchorIndex(IReadOnlyList<ChatMessage> messages, long anchorMessageId)
    {
        var anchor = messages.Count - 1;
        while (anchor >= 0 && messages[anchor].Id != anchorMessageId)
            anchor--;

        return anchor >= 0 && !messages[anchor].IsSystem ? anchor : -1;
    }

    private List<CancellationTokenSource>? RolloverTranslationLanguageLocked(string language)
    {
        if (translationLanguage == language)
            return null;

        translationLanguage = language;
        var toCancel = TakeAllTranslationCtsLocked();
        translationCache.Clear();
        Interlocked.Increment(ref translationRevision);
        return toCancel;
    }

    private List<CancellationTokenSource>? SyncSessionLocked(PlayerSession? session)
    {
        activeSession = session;
        return TakeAllTranslationCtsLocked();
    }

    private List<CancellationTokenSource>? TakeAllTranslationCtsLocked()
    {
        List<CancellationTokenSource>? toCancel = null;
        foreach (var state in translationStates.Values)
        {
            if (state.Cts is { } cts)
            {
                (toCancel ??= []).Add(cts);
                state.Cts = null;
            }
        }

        translationStates.Clear();
        return toCancel;
    }

    private static void CancelSafely(CancellationTokenSource? cts)
    {
        if (cts is null)
            return;

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Worker already completed and disposed this CTS.
        }
    }

    private static void CancelAllSafely(List<CancellationTokenSource>? sources)
    {
        if (sources is null)
            return;

        foreach (var cts in sources)
            CancelSafely(cts);
    }

    internal static AiReplyService.AiRequestException CreateTraditionalHttpError(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.TooManyRequests => new AiReplyService.AiRequestException(new("TranslationRateLimit")),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new AiReplyService.AiRequestException(
                new("TranslationAuthError", (int)statusCode)
            ),
            _ => new AiReplyService.AiRequestException(new("TranslationHttpError", (int)statusCode)),
        };

    private (TranslationProviderKind Kind, string TargetKey)? ResolveTraditionalWarmUpTarget(string deepLApiKey) =>
        config.TraditionalTranslationEngine switch
        {
            Configuration.TraditionalEngineGoogle => (TranslationProviderKind.Google, "google"),
            Configuration.TraditionalEngineBing => (TranslationProviderKind.Bing, "bing"),
            Configuration.TraditionalEngineDeepL => (
                TranslationProviderKind.DeepL,
                !string.IsNullOrWhiteSpace(deepLApiKey)
                    ? (
                        deepLApiKey.Trim().EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
                            ? "deepl:free"
                            : "deepl:pro"
                    )
                    : "deepl:oneshot"
            ),
            _ => null,
        };

    private async Task RunWarmUpAsync(
        ITranslationProvider provider,
        string targetKey,
        string deepLApiKey,
        long generationId
    )
    {
        var succeeded = false;
        try
        {
            using var timeoutCts = new CancellationTokenSource(WarmUpTimeout);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token, timeoutCts.Token);
            if (provider is DeepLTranslationProvider deepL)
                await deepL.WarmUpAsync(deepLApiKey, linked.Token).ConfigureAwait(false);
            else
                await provider.WarmUpAsync(linked.Token).ConfigureAwait(false);
            succeeded = true;
        }
        catch (OperationCanceledException)
        {
            // Shutting down or timed out during background warmup.
        }
        catch (Exception exception)
        {
            log.Debug(
                "Background {Provider} translation warmup skipped ({FailureType}).",
                provider.Kind,
                exception.GetType().Name
            );
        }
        finally
        {
            lock (gate)
            {
                inFlight.Remove(generationId);
                if (
                    lastWarmUpGenerationId == generationId
                    && string.Equals(lastWarmUpTargetKey, targetKey, StringComparison.Ordinal)
                )
                {
                    warmUpInFlight = false;
                    if (!succeeded)
                        lastWarmUpUtc = DateTimeOffset.MinValue;
                }
            }
        }
    }

    private async Task RunTranslateAsync(ActiveTranslationRequest request)
    {
        var kind = request.Provider.Kind;
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token, request.Cts.Token);
            var parsed = await request.Provider.TranslateAsync(request.Batch, linked.Token).ConfigureAwait(false);
            CommitTranslationSuccess(request, parsed);
        }
        catch (OperationCanceledException)
            when (shutdown.IsCancellationRequested || request.Cts.IsCancellationRequested)
        {
            // Superseded, cleared, switched character, or shutting down.
        }
        catch (OperationCanceledException)
        {
            CommitTranslationError(
                request.Session,
                request.Batch.Conversation.Key,
                request.GenerationId,
                kind == TranslationProviderKind.Ai ? new("AiRequestTimedOut") : new("TranslationTimedOut")
            );
        }
        catch (AiReplyService.AiRequestException exception)
        {
            log.Warning("{Provider} translation request failed: {Reason}", kind, exception.Message);
            CommitTranslationError(
                request.Session,
                request.Batch.Conversation.Key,
                request.GenerationId,
                exception.DisplayMessage
            );
        }
        catch (HttpRequestException exception)
        {
            log.Warning("{Provider} translation HTTP request failed ({FailureType}).", kind, exception.GetType().Name);
            CommitTranslationError(
                request.Session,
                request.Batch.Conversation.Key,
                request.GenerationId,
                kind == TranslationProviderKind.Ai ? new("AiEndpointUnreachable") : new("TranslationUnreachable")
            );
        }
        catch (Exception exception)
        {
            log.Error("Unexpected {Provider} translation failure ({FailureType}).", kind, exception.GetType().Name);
            CommitTranslationError(
                request.Session,
                request.Batch.Conversation.Key,
                request.GenerationId,
                kind == TranslationProviderKind.Ai ? new("AiTranslateFailed") : new("TranslationFailed")
            );
        }
        finally
        {
            lock (gate)
            {
                inFlight.Remove(request.GenerationId);
                if (
                    translationStates.TryGetValue(request.Batch.Conversation.Key, out var state)
                    && state.GenerationId == request.GenerationId
                )
                {
                    state.Cts = null;
                }

                request.Cts.Dispose();
            }
        }
    }

    private void CommitTranslationSuccess(
        ActiveTranslationRequest request,
        IReadOnlyDictionary<long, TranslationEntry> parsed
    )
    {
        lock (gate)
        {
            if (
                disposed
                || !ReferenceEquals(activeSession, request.Session)
                || !string.Equals(translationLanguage, request.Batch.TargetLanguage, StringComparison.Ordinal)
            )
                return;

            if (
                !translationStates.TryGetValue(request.Batch.Conversation.Key, out var state)
                || state.GenerationId != request.GenerationId
            )
            {
                return;
            }

            var isAi = request.Provider.Kind == TranslationProviderKind.Ai;
            foreach (var message in request.Batch.Messages)
            {
                if (!parsed.TryGetValue(message.Id, out var entry))
                    continue;

                var isAnchor = message.Id == request.Batch.AnchorMessageId;
                if (
                    !isAnchor
                    && ChatTranslationTextPreprocessor.AreLanguagesEquivalent(
                        entry.DetectedSourceLanguage,
                        request.Batch.TargetLanguage
                    )
                )
                {
                    continue;
                }

                var cleaned = NormalizeTranslation(entry.Text);
                if (cleaned is null)
                {
                    if (isAi || isAnchor)
                        translationCache.Remove(request.Session.ContentId, message.Cursor);
                    continue;
                }

                if (IsSameAsSource(message.Body, cleaned, isAi))
                {
                    if (isAi || isAnchor)
                        translationCache.Remove(request.Session.ContentId, message.Cursor);
                    continue;
                }

                translationCache.Set(request.Session.ContentId, message, cleaned);
            }

            Interlocked.Increment(ref translationRevision);
            translationStates.Remove(request.Batch.Conversation.Key);
        }
    }

    private static string? NormalizeTranslation(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    private static bool IsSameAsSource(string sourceBody, string normalizedTranslation, bool isAi)
    {
        var trimmedSource = sourceBody.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        if (string.Equals(trimmedSource, normalizedTranslation, StringComparison.OrdinalIgnoreCase))
            return true;

        if (isAi)
            return false;

        var preprocessedSource = ChatTranslationTextPreprocessor.PrepareForTraditionalTranslation(sourceBody);
        return string.Equals(preprocessedSource, normalizedTranslation, StringComparison.OrdinalIgnoreCase);
    }

    private void CommitTranslationError(
        PlayerSession capturedSession,
        ConversationKey key,
        long generationId,
        AiNotice errorMessage
    )
    {
        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, capturedSession))
                return;

            if (!translationStates.TryGetValue(key, out var state) || state.GenerationId != generationId)
                return;

            state.Status = TranslationStatus.Error;
            state.ErrorMessage = errorMessage;
            state.Cts = null;
        }
    }

    private sealed class ConversationTranslationState
    {
        public TranslationProviderKind ProviderKind { get; set; }

        public TranslationStatus Status { get; set; }

        public long? AnchorMessageId { get; set; }

        public AiNotice? ErrorMessage { get; set; }

        public long GenerationId { get; set; }

        public CancellationTokenSource? Cts { get; set; }
    }

    private sealed record ActiveTranslationRequest(
        PlayerSession Session,
        ITranslationProvider Provider,
        TranslationBatchRequest Batch,
        long GenerationId,
        CancellationTokenSource Cts
    );
}
