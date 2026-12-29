using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed class StaticHistoryLookup
{
    private string? queryKey;
    private Task<StaticHistoryInfo?>? query;
    private StaticHistoryInfo? info;

    public StaticHistoryInfo? Info => info;

    public void Poll(MessageStore messages, ulong owner, string? rosterKey, ref string nameDraft, bool nameUserEdited)
    {
        if (!StringComparer.Ordinal.Equals(queryKey, rosterKey))
        {
            queryKey = rosterKey;
            info = null;
            if (!nameUserEdited)
                nameDraft = string.Empty;
            query = rosterKey is not null ? ObserveFault(messages.ReadStaticHistoryInfoAsync(owner, rosterKey)) : null;
        }

        if (query is { IsCompleted: true } completed)
        {
            query = null;
            if (completed.IsCompletedSuccessfully && completed.Result is { MessageCount: > 0 } resolved)
            {
                info = resolved;
                if (!nameUserEdited)
                    nameDraft = resolved.DisplayName;
            }
        }
    }

    private static Task<StaticHistoryInfo?> ObserveFault(Task<StaticHistoryInfo?> task)
    {
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
        return task;
    }
}

internal abstract class StaticModal
{
    public bool OpenedThisFrame = true;
    public bool ActionFailed;
    public float AnimProgress;

    public abstract bool IsBusy { get; }
}

internal sealed class CreateStaticFromPartyModal(ActiveParty party) : StaticModal
{
    public ActiveParty Party { get; } = party;
    public string NameDraft = string.Empty;
    public bool NameUserEdited;
    public bool FocusNameInput = true;
    public StaticHistoryLookup History { get; } = new();
    public Task<StaticGroup?>? SaveTask;

    public override bool IsBusy => SaveTask is not null;
}

internal sealed class RenameStaticModal(string stableKey, string currentName) : StaticModal
{
    public ConversationDescriptor? Temporary { get; init; }
    public string StableKey { get; } = stableKey;
    public string NameDraft = currentName;
    public bool FocusNameInput = true;
    public Task<StaticGroup?>? SaveTask;

    public override bool IsBusy => SaveTask is not null;
}

internal sealed class CreateStaticFromFriendsModal : StaticModal
{
    public HashSet<ulong> SelectedFriends { get; } = new();
    public string FriendSearch = string.Empty;
    public string NameDraft = string.Empty;
    public bool NameUserEdited;
    public bool FocusNameInput;
    public StaticHistoryLookup History { get; } = new();
    public Task<StaticGroup?>? SaveTask;

    public override bool IsBusy => SaveTask is not null;
}

internal sealed class DisbandStaticModal(StaticGroup group) : StaticModal
{
    public StaticGroup Group { get; } = group;
    public Task<bool>? DisbandTask;

    public override bool IsBusy => DisbandTask is not null;
}

internal sealed class DeleteChatModal(ConversationDescriptor target) : StaticModal
{
    public ConversationDescriptor Target { get; } = target;
    public Task<bool>? DeleteTask;

    public override bool IsBusy => DeleteTask is not null;
}

internal sealed class DeleteMessageModal(
    ConversationKey conversation,
    ChatMessage target,
    IReadOnlyList<long>? messageIds = null
) : StaticModal
{
    public ConversationKey Conversation { get; } = conversation;
    public ChatMessage Target { get; } = target;
    public IReadOnlyList<long> MessageIds { get; } = messageIds is { Count: > 0 } ? messageIds : [target.Id];
    public Task<MessageDeleteResult>? DeleteTask;

    public override bool IsBusy => DeleteTask is not null;
}

internal sealed class CrossDcTravelModal(PlayerIdentity target, string worldName) : StaticModal
{
    public PlayerIdentity Target { get; } = target;
    public string WorldName { get; } = worldName;

    public override bool IsBusy => false;
}

internal sealed class DiscordSyncModal : StaticModal
{
    public DiscordSyncModal(
        ConversationDescriptor target,
        string displayName,
        string channelTag,
        DiscordSyncBinding? existing,
        bool isEndedTemporary
    )
    {
        Target = target;
        DisplayName = displayName;
        ChannelTag = channelTag;
        HasExistingBinding = existing is not null;
        IsEndedTemporary = isEndedTemporary;
        Enabled = existing?.Enabled ?? !isEndedTemporary;
        WebhookUrl = existing?.WebhookUrl ?? string.Empty;
        IncludeSelf = existing?.IncludeSelf ?? true;
        IncludeSystem = existing?.IncludeSystem ?? false;
        SourcePrefix = existing?.SourcePrefix ?? string.Empty;
        AutoPausedReason = existing?.AutoPausedReason;
        EnabledAnim = Enabled ? 1f : 0f;
        IncludeSelfAnim = IncludeSelf ? 1f : 0f;
        IncludeSystemAnim = IncludeSystem ? 1f : 0f;
    }

    public ConversationDescriptor Target { get; }
    public string DisplayName { get; }
    public string ChannelTag { get; }
    public bool HasExistingBinding { get; }
    public bool IsEndedTemporary { get; }

    public bool Enabled;
    public string WebhookUrl;
    public bool ShowWebhookUrl;
    public bool IncludeSelf;
    public bool IncludeSystem;
    public string SourcePrefix;
    public string? AutoPausedReason;

    public float EnabledAnim;
    public float IncludeSelfAnim;
    public float IncludeSystemAnim;

    public string? ValidationError;
    public DiscordWebhookTestResult? TestResult;
    public Task<DiscordWebhookTestResult>? TestTask;
    public CancellationTokenSource? TestCts;
    public Task<DiscordSyncBinding>? SaveTask;
    public Task<bool>? DeleteTask;

    public bool IsTesting => TestTask is not null;

    public override bool IsBusy => SaveTask is not null || DeleteTask is not null;

    public void CancelTest()
    {
        if (TestCts is not null)
        {
            try
            {
                TestCts.Cancel();
            }
            catch (ObjectDisposedException) { }
            TestCts.Dispose();
            TestCts = null;
        }

        TestTask = null;
    }
}
