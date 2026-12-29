using Dalamud.Interface.Textures.TextureWraps;

namespace FFXIVMomoTalk.Chat;

internal interface ISocialDirectory
{
    SocialSnapshot Current { get; }

    void OpenNativeList(PlayerSession owner, ConversationKind kind);

    void ReloadStatics();

    void ReloadCachedLists();

    Task<StaticGroup?> CreateStaticAsync(PlayerSession owner, ActiveParty party, string rawName);

    Task<StaticGroup?> CreateStaticAsync(PlayerSession owner, IReadOnlyList<PlayerIdentity> rawMembers, string rawName);

    Task<StaticGroup?> RenameStaticAsync(PlayerSession owner, string stableKey, string rawName);

    Task<bool> DisbandStaticAsync(PlayerSession owner, string stableKey);
}

internal interface IAvatarProvider
{
    IDalamudTextureWrap? GetTexture(PlayerIdentity player);

    string GetLodestoneUrl(PlayerIdentity player);

    string? TryGetCachedAvatarUrl(PlayerIdentity player, bool triggerWarmup) => null;
}

internal interface IChatSender
{
    bool TrySubmit(PlayerSession session, SendTarget target, string draft, out Task<bool> submission, out string error);

    bool TrySubmitDraft(
        PlayerSession session,
        SendTarget target,
        string draft,
        IReadOnlyList<DraftAutoTranslateToken>? autoTranslateTokens,
        out Task<bool> submission,
        out string error
    ) => TrySubmit(session, target, draft, out submission, out error);

    SendWarning? TakeWarning();

    void InvalidateConversation(PlayerSession session, ConversationKey conversation);
}

internal enum TranslationProviderKind
{
    Ai,
    Google,
    Bing,
    DeepL,
}

internal enum TranslationStatus
{
    Idle,
    Loading,
    Error,
}

internal readonly record struct TranslationSnapshot(
    TranslationStatus Status,
    long? AnchorMessageId,
    AiNotice? ErrorMessage
)
{
    public static TranslationSnapshot Idle { get; } = new(TranslationStatus.Idle, null, null);
}

internal readonly record struct TranslationEntry(string? Text, string? DetectedSourceLanguage = null);

internal sealed record TranslationBatchRequest(
    ConversationDescriptor Conversation,
    string ChannelTag,
    string TargetLanguage,
    ChatMessage[] Messages,
    long AnchorMessageId
)
{
    public string? LlmEndpoint { get; init; }

    public string? LlmApiKey { get; init; }

    public string? LlmModel { get; init; }

    public string? DeepLApiKey { get; init; }

    internal ChatMessage? FindAnchorMessage()
    {
        foreach (var message in Messages)
        {
            if (message.Id == AnchorMessageId)
                return message;
        }

        return null;
    }
}

internal interface ITranslationProvider
{
    TranslationProviderKind Kind { get; }

    bool SupportsBatchTranslation { get; }

    Task<IReadOnlyDictionary<long, TranslationEntry>> TranslateAsync(
        TranslationBatchRequest request,
        CancellationToken ct
    );

    Task WarmUpAsync(CancellationToken ct) => Task.CompletedTask;
}

internal interface IChatTranslationService
{
    long TranslationRevision { get; }

    string? GetTranslation(ulong ownerContentId, ChatMessage message);

    TranslationSnapshot GetTranslationState(ConversationKey key);

    void ClearTranslationState(ConversationKey key);

    void CancelProviderTranslations(TranslationProviderKind providerKind);

    void SyncSession(PlayerSession? session);

    void SyncTranslationLanguage();

    void WarmUpConfiguredTraditionalProvider();

    bool TryTranslateMessages(
        PlayerSession session,
        ConversationDescriptor conversation,
        string channelTag,
        IReadOnlyList<ChatMessage> visibleMessages,
        long anchorMessageId,
        TranslationProviderKind providerKind
    );
}

internal interface IAiReplyService
{
    bool IsConfigured { get; }

    AiReplySnapshot GetState(ConversationKey key);

    void Clear(ConversationKey key);

    void ClearAll();

    void SyncSession(PlayerSession? session);

    bool TryGenerate(
        PlayerSession session,
        ConversationDescriptor conversation,
        SendTarget target,
        string channelTag,
        IReadOnlyList<ChatMessage> messages,
        string? note,
        string? forcedLanguageCode = null
    );

    AiConnectionTestSnapshot GetConnectionTestState();

    void ResetConnectionTest();

    bool TryTestConnection();
}

internal interface IChatWriteStatus
{
    ulong FailedWriteOwner { get; }

    void ClearFailedWrite(ulong contentId);
}

internal interface IChatCompletionService
{
    bool IsReady { get; }

    IReadOnlyList<CompletionCategory> Categories { get; }

    CompletionSearchResult SearchAtCursor(string text, int cursorCharIndex);

    bool TryEncodeCommand(
        string commandPrefix,
        string body,
        IReadOnlyList<DraftAutoTranslateToken>? tokens,
        out byte[] encodedCommand,
        out string error
    );
}
