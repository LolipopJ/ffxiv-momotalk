using System.Numerics;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal enum ColorPickerKind
{
    None,
    FriendName,
    GroupName,
    GroupAvatar,
}

internal enum GroupAvatarTab
{
    Background,
    Icon,
    IconColor,
}

internal readonly record struct ColorPickerTarget(
    ColorPickerKind Kind,
    ulong FriendContentId = 0,
    ConversationKey GroupKey = default
);

internal readonly record struct ColorSaveTarget(
    ColorPickerKind Kind,
    ulong FriendContentId = 0,
    ConversationKey GroupKey = default,
    GroupAvatarTab AvatarTab = GroupAvatarTab.Background
)
{
    public static ColorSaveTarget FriendName(ulong friendContentId) =>
        new(ColorPickerKind.FriendName, FriendContentId: friendContentId);

    public static ColorSaveTarget GroupName(ConversationKey groupKey) =>
        new(ColorPickerKind.GroupName, GroupKey: groupKey);

    public static ColorSaveTarget GroupAvatar(ConversationKey groupKey, GroupAvatarTab avatarTab) =>
        new(ColorPickerKind.GroupAvatar, GroupKey: groupKey, AvatarTab: avatarTab);
}

internal sealed class ColorPickerState
{
    private readonly List<(ColorSaveTarget Target, Task Task)> friendSaves = [];
    private readonly List<(ColorSaveTarget Target, Task Task)> groupSaves = [];
    private readonly HashSet<ColorSaveTarget> failedSaves = [];

    public ColorPickerTarget Target;
    public GroupAvatarTab AvatarTab = GroupAvatarTab.Background;
    public bool IsOpen;
    public bool LivePreview;
    public bool Dirty;
    public Vector3 Rgb;
    public string Hex = string.Empty;
    public bool HexInvalid;
    public Vector2 PopupAnchor;

    public ColorSaveTarget CurrentSaveTarget =>
        Target.Kind switch
        {
            ColorPickerKind.FriendName => ColorSaveTarget.FriendName(Target.FriendContentId),
            ColorPickerKind.GroupName => ColorSaveTarget.GroupName(Target.GroupKey),
            ColorPickerKind.GroupAvatar => ColorSaveTarget.GroupAvatar(Target.GroupKey, AvatarTab),
            _ => default,
        };

    public bool HasPendingFriendSaves => friendSaves.Count > 0;

    public bool HasPendingGroupSaves => groupSaves.Count > 0;

    public bool IsSaving(ColorSaveTarget target) =>
        target.Kind == ColorPickerKind.FriendName
            ? friendSaves.Any(save => save.Target == target)
            : groupSaves.Any(save => save.Target == target);

    public bool IsSavingGroupAvatar(ConversationKey groupKey) =>
        groupSaves.Any(save => save.Target.Kind == ColorPickerKind.GroupAvatar && save.Target.GroupKey == groupKey);

    public bool HasFailed(ColorSaveTarget target) => failedSaves.Contains(target);

    public void ClearFailure(ColorSaveTarget target) => failedSaves.Remove(target);

    public void Open(
        ColorPickerTarget target,
        uint? storedRgb,
        uint defaultRgb,
        Vector2 anchor,
        GroupAvatarTab avatarTab = GroupAvatarTab.Background
    )
    {
        Target = target;
        AvatarTab = avatarTab;
        PopupAnchor = anchor;
        LoadColor(storedRgb, defaultRgb);
    }

    public void LoadColor(uint? storedRgb, uint defaultRgb)
    {
        Dirty = false;
        HexInvalid = false;
        ClearFailure(CurrentSaveTarget);
        if (storedRgb is { } rgb)
        {
            Rgb = RgbToVec3(rgb);
            Hex = FriendProfileStore.FormatHexColor(rgb);
            LivePreview = true;
        }
        else
        {
            Rgb = RgbToVec3(defaultRgb);
            Hex = FriendProfileStore.FormatHexColor(defaultRgb);
            LivePreview = false;
        }
    }

    public void Close()
    {
        Target = default;
        AvatarTab = GroupAvatarTab.Background;
        IsOpen = false;
        LivePreview = false;
        Dirty = false;
        HexInvalid = false;
    }

    public void TrackFriendSave(ColorSaveTarget target, Task task)
    {
        failedSaves.Remove(target);
        friendSaves.Add((target, task));
    }

    public void TrackGroupSave(ColorSaveTarget target, Task task)
    {
        failedSaves.Remove(target);
        groupSaves.Add((target, task));
    }

    public bool HarvestFriendSaves(out bool anyFailed) => HarvestSaves(friendSaves, out anyFailed);

    public bool HarvestGroupSaves(out bool anyFailed) => HarvestSaves(groupSaves, out anyFailed);

    private bool HarvestSaves(List<(ColorSaveTarget Target, Task Task)> saves, out bool anyFailed)
    {
        var anyCompleted = false;
        anyFailed = false;
        for (var i = 0; i < saves.Count; )
        {
            var save = saves[i];
            if (!save.Task.IsCompleted)
            {
                i++;
                continue;
            }

            saves.RemoveAt(i);
            anyCompleted = true;
            if (save.Task.IsCompletedSuccessfully)
            {
                failedSaves.Remove(save.Target);
            }
            else
            {
                _ = save.Task.Exception;
                failedSaves.Add(save.Target);
                anyFailed = true;
            }
        }

        return anyCompleted;
    }

    internal static Vector3 RgbToVec3(uint rgb) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
}

internal sealed record PendingTagSave(ulong FriendId, Task<IReadOnlyList<string>> Task, bool ClearDraftOnSuccess);

internal sealed class TagEditorState
{
    public string Draft = string.Empty;
    public bool FocusInput;
    public ulong? PopupFriendId;
    public Vector2 PopupAnchor;
    public PendingTagSave? PendingSave;
    public HashSet<ulong> FailedFriends { get; } = new();

    public bool IsSaving => PendingSave is not null;

    public bool HasFailed(ulong friendId) => FailedFriends.Contains(friendId);

    public void OpenPopup(ulong friendId, Vector2 anchor)
    {
        Draft = string.Empty;
        FocusInput = true;
        PopupFriendId = friendId;
        PopupAnchor = anchor;
    }
}

internal sealed class NoteEdit(string text)
{
    public string Text = text;
    public Task? Write;
    public bool Failed;
}

internal sealed class Draft
{
    public string Text = string.Empty;
    public List<DraftAutoTranslateToken> AutoTranslateTokens { get; } = [];
    public long Revision;
    public (long Revision, Task<bool> Submission)? Pending;
    public SendWarning? Warning;
}

internal sealed class WindowSessionState(PlayerSession? session = null, long translationRevision = 0)
{
    public PlayerSession? Session { get; } = session;

    public Dictionary<ConversationKey, long> HiddenTimes = [];
    public ConversationDescriptor? LastParty;
    public ConversationDescriptor? LastAlliance;
    public StoreSync<Dictionary<ConversationKey, long>> HiddenSync { get; } = new();
    public StoreSync<HashSet<PinKey>> PinnedSync { get; } = new();
    public StoreSync<IReadOnlyList<ConversationSummary>> SummariesSync { get; } = new();
    public StoreSync<IReadOnlyDictionary<ConversationKey, string>> NotesSync { get; } = new();
    public StoreSync<FriendCustomizations> FriendProfilesSync { get; } = new();
    public StoreSync<GroupCustomizations> GroupProfilesSync { get; } = new();

    public Dictionary<CharacterSqliteStore, Task> MigrationRetries { get; } = new();
    public string? DismissedUnavailableStores;

    public IReadOnlyList<ConversationSummary> Summaries = [];
    public ConversationSummary[] Rows = [];
    public ConversationSummary[] HiddenRows = [];
    public HashSet<ConversationKey> Hidden { get; } = new();
    public HashSet<PinKey> Pinned { get; } = new();
    public Dictionary<ConversationKey, string> Notes { get; } = new();
    public Dictionary<ConversationKey, NoteEdit> NoteEdits { get; } = new();
    public Dictionary<ulong, List<string>> FriendTags { get; } = new();
    public Dictionary<ulong, uint> FriendColors { get; } = new();
    public Dictionary<ConversationKey, uint> GroupNameColors { get; } = new();
    public Dictionary<ConversationKey, uint> GroupAvatarColors { get; } = new();
    public Dictionary<ConversationKey, GroupAvatarIcon> GroupAvatarIcons { get; } = new();
    public Dictionary<ConversationKey, uint> GroupAvatarIconColors { get; } = new();
    public IReadOnlyDictionary<string, StaticGroup>? LastStatics;

    public PlayerIdentity? InspectedFriend;
    public ConversationDescriptor? InspectedGroup;
    public ConversationDescriptor? Selected;
    public ConversationHistory? Conversation;
    public bool NarrowShowingDetail;

    public string ContactsSearch = string.Empty;
    public string ChatsSearch = string.Empty;
    public string GroupsSearch = string.Empty;
    public string HiddenChatsSearch = string.Empty;
    public List<string> ActiveTagFilters { get; } = [];
    public Vector2 FilterPopupAnchor;

    public Dictionary<ConversationKey, Draft> Drafts { get; } = new();
    public SendWarning? UnassignedWarning;
    public Dictionary<
        long,
        (string Body, string? Footer, float WrapWidth, Vector2 TextSize, Vector2 FooterSize)
    > BubbleMeasurements { get; } = new();

    public ConversationKey? InputFocusedConversation;
    public bool InputFocused;
    public bool WasShowingTyping;

    public float FirstMessageY;
    public ConversationKey? LastTimelineConv;
    public float LastTimelineScrollY;
    public bool WasTimelineAtBottom;
    public TimelineAnimations TimelineAnimations { get; } = new();

    public ConversationKey? LastReplyStateConv;
    public AiReplyStatus LastReplyStatus;
    public long LastReplyGenerationId;
    public long LastTranslationRevision = translationRevision;

    public ConversationKey? EditingNoteFor;
    public bool FocusNoteInput;
    public TagEditorState TagEditor { get; } = new();
    public ColorPickerState ColorPicker { get; } = new();
    public StaticModal? ActiveModal;

    public ulong? ContextTagFriendId;
    public string? ContextTagValue;
    public PlayerIdentity? ContextFriend;
    public ConversationDescriptor? ContextConversation;
    public ConversationDescriptor? ContextHiddenConversation;
    public ConversationDescriptor? ContextGroup;
    public StaticGroup? ContextStatic;
    public PlayerIdentity? ContextStaticMember;
    public ChatMessage? ContextMessage;

    public void ClearComposerFocus()
    {
        InputFocused = false;
        InputFocusedConversation = null;
        WasShowingTyping = false;
    }

    public void ResetTimelineScrollState()
    {
        FirstMessageY = 0;
        LastTimelineConv = null;
        LastTimelineScrollY = 0;
        WasTimelineAtBottom = false;
        TimelineAnimations.Reset();
    }

    public void ClearConversationSelection()
    {
        Selected = null;
        Conversation = null;
        BubbleMeasurements.Clear();
        ContextMessage = null;
        NarrowShowingDetail = false;
        ClearComposerFocus();
        ResetTimelineScrollState();
    }
}
