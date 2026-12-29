namespace FFXIVMomoTalk.Chat;

internal enum DiscordSyncVisualState
{
    Unbound,
    Active,
    Paused,
    Error,
}

internal readonly record struct DiscordSyncStatusSnapshot(
    bool IsBound,
    bool Enabled,
    DiscordSyncVisualState VisualState,
    string? ErrorSummary,
    int DroppedCount
)
{
    public static DiscordSyncStatusSnapshot Unbound { get; } =
        new(false, false, DiscordSyncVisualState.Unbound, null, 0);
}

internal readonly record struct DiscordWebhookTestResult(bool Success, int? ElapsedMs, string? ErrorSummary);

internal interface IDiscordSyncService
{
    bool IsMasterEnabled { get; }

    long Revision { get; }

    bool IsStoreFailed { get; }

    DiscordSyncStatusSnapshot GetStatus(ConversationKey key);

    DiscordSyncBinding? GetBinding(ConversationKey key);

    IReadOnlyList<DiscordSyncBinding> GetAllBindings();

    void SyncSession(PlayerSession? session);

    void OnMasterToggleChanged(bool enabled);

    void ReloadBindings();

    Task<DiscordSyncBinding> SaveBindingAsync(
        ConversationKey key,
        string webhookUrl,
        bool enabled,
        bool includeSelf,
        bool includeSystem,
        string sourcePrefix
    );

    Task<bool> SetBindingEnabledAsync(ConversationKey key, bool enabled);

    Task<bool> DeleteBindingAsync(ConversationKey key);

    Task<DiscordWebhookTestResult> TestWebhookAsync(
        string rawUrl,
        string testMessage,
        CancellationToken cancellationToken
    );
}

internal sealed class NullDiscordSyncService : IDiscordSyncService
{
    public static NullDiscordSyncService Instance { get; } = new();

    private NullDiscordSyncService() { }

    public bool IsMasterEnabled => false;

    public long Revision => 0;

    public bool IsStoreFailed => false;

    public DiscordSyncStatusSnapshot GetStatus(ConversationKey key) => DiscordSyncStatusSnapshot.Unbound;

    public DiscordSyncBinding? GetBinding(ConversationKey key) => null;

    public IReadOnlyList<DiscordSyncBinding> GetAllBindings() => [];

    public void SyncSession(PlayerSession? session) => _ = session;

    public void OnMasterToggleChanged(bool enabled) => _ = enabled;

    public void ReloadBindings() { }

    public Task<DiscordSyncBinding> SaveBindingAsync(
        ConversationKey key,
        string webhookUrl,
        bool enabled,
        bool includeSelf,
        bool includeSystem,
        string sourcePrefix
    ) => Task.FromException<DiscordSyncBinding>(new InvalidOperationException("Discord sync is unavailable."));

    public Task<bool> SetBindingEnabledAsync(ConversationKey key, bool enabled) => Task.FromResult(false);

    public Task<bool> DeleteBindingAsync(ConversationKey key) => Task.FromResult(false);

    public Task<DiscordWebhookTestResult> TestWebhookAsync(
        string rawUrl,
        string testMessage,
        CancellationToken cancellationToken
    ) => Task.FromResult(new DiscordWebhookTestResult(false, null, "ERR:UNAVAILABLE"));
}
