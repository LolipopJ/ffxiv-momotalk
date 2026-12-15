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
}

internal interface IChatSender
{
    bool TrySubmit(PlayerSession session, SendTarget target, string draft, out Task<bool> submission, out string error);

    SendWarning? TakeWarning();

    void InvalidateConversation(PlayerSession session, ConversationKey conversation);
}

internal interface IAiReplyService
{
    bool IsConfigured { get; }

    long TranslationRevision { get; }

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

    string? GetTranslation(ulong ownerContentId, ChatMessage message);

    AiTranslationSnapshot GetTranslationState(ConversationKey key);

    void ClearTranslationState(ConversationKey key);

    bool TryTranslateMessages(
        PlayerSession session,
        ConversationDescriptor conversation,
        string channelTag,
        IReadOnlyList<ChatMessage> visibleMessages,
        long anchorMessageId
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
