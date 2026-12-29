using System.Globalization;
using System.Numerics;
using System.Text;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;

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

internal enum ColorPickerPhase
{
    Closed,
    Opening,
    Open,
}

internal sealed class ColorPickerState
{
    private readonly List<(ColorSaveTarget Target, Task Task)> friendSaves = [];
    private readonly List<(ColorSaveTarget Target, Task Task)> groupSaves = [];
    private readonly HashSet<ColorSaveTarget> failedSaves = [];

    public ColorPickerTarget Target;
    public GroupAvatarTab AvatarTab = GroupAvatarTab.Background;
    public ColorPickerPhase Phase;
    public int OpenedFrame = -1;
    public bool IsOpen => Phase == ColorPickerPhase.Open;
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
        GroupAvatarTab avatarTab = GroupAvatarTab.Background,
        int openedFrame = -1
    )
    {
        Target = target;
        AvatarTab = avatarTab;
        PopupAnchor = anchor;
        Phase = ColorPickerPhase.Opening;
        OpenedFrame = openedFrame;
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
        ClearFailure(CurrentSaveTarget);
        Target = default;
        AvatarTab = GroupAvatarTab.Background;
        Phase = ColorPickerPhase.Closed;
        OpenedFrame = -1;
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

internal sealed class NoteEdit
{
    private readonly string? fallback;
    private readonly Dictionary<string, string> inputEscapes = [];

    public WrappedPromptEditor Editor { get; } = new();
    public string InputId { get; } = $"##note-input-{Guid.NewGuid():N}";

    public string Input = string.Empty;
    public int InputCapacity { get; private set; }
    public Task? Write;
    public bool Failed;

    public NoteEdit(string? note, string? fallback)
    {
        var normalizedNote = NormalizeNoteLineEndings(note);
        var normalizedFallback = NormalizeNoteLineEndings(fallback);
        var hasLocal = !string.IsNullOrEmpty(normalizedNote);
        this.fallback = hasLocal ? null : normalizedFallback?.Trim();
        var original = hasLocal ? normalizedNote! : (normalizedFallback ?? string.Empty);
        Input = EncodeInput(original);
    }

    // ImGui uses 16-bit ImWchar. Escape before both initial focus and native paste.
    public string EncodeInput(string text)
    {
        var encoded = new StringBuilder();
        foreach (var rune in NormalizeNoteLineEndings(text)!.EnumerateRunes())
        {
            if (rune.IsBmp && rune.Value is not (0 or 0x2063))
            {
                encoded.Append((char)rune.Value);
                continue;
            }

            // Reserve the prefix itself so literal [U+...] text remains literal across pastes.
            var marker = $"\u2063[U+{rune.Value:X4}]";
            if (rune.Value != 0x2063)
                inputEscapes.TryAdd(marker, rune.ToString());
            encoded.Append(marker);
        }
        var result = encoded.ToString();
        InputCapacity = Math.Max(
            InputCapacity,
            Encoding.UTF8.GetByteCount(Input) + Encoding.UTF8.GetByteCount(result) + 1024
        );
        return result;
    }

    private static ReadOnlySpan<byte> EscapePrefixUtf8 => [0xE2, 0x81, 0xA3, (byte)'[', (byte)'U', (byte)'+'];

    public string DecodeInput(string text)
    {
        foreach (var (marker, value) in inputEscapes)
            text = text.Replace(marker, value, StringComparison.Ordinal);
        return text.Replace("\u2063[U+2063]", "\u2063", StringComparison.Ordinal);
    }

    internal static bool TryExpandEscapeRange(ReadOnlySpan<byte> utf8, ref int start, ref int end)
    {
        var newStart = start;
        var newEnd = end;
        var scan = 0;
        while (scan < utf8.Length)
        {
            var rel = utf8[scan..].IndexOf(EscapePrefixUtf8);
            if (rel < 0)
                break;

            var markerStart = scan + rel;
            if (!TryMatchEscapeMarkerEnd(utf8, markerStart, out var markerEnd))
            {
                scan = markerStart + EscapePrefixUtf8.Length;
                continue;
            }

            var touches =
                start < end ? start < markerEnd && end > markerStart : markerStart < start && start < markerEnd;
            if (touches)
            {
                newStart = Math.Min(newStart, markerStart);
                newEnd = Math.Max(newEnd, markerEnd);
            }

            scan = markerEnd;
        }

        if (newStart == start && newEnd == end)
            return false;

        start = newStart;
        end = newEnd;
        return true;
    }

    private static bool TryMatchEscapeMarkerEnd(ReadOnlySpan<byte> utf8, int markerStart, out int markerEnd)
    {
        markerEnd = 0;
        var digitsStart = markerStart + EscapePrefixUtf8.Length;
        var cursor = digitsStart;
        var codePoint = 0;
        while (cursor < utf8.Length && cursor - digitsStart < 6)
        {
            var b = utf8[cursor];
            int digit;
            if (b is >= (byte)'0' and <= (byte)'9')
                digit = b - (byte)'0';
            else if (b is >= (byte)'A' and <= (byte)'F')
                digit = b - (byte)'A' + 10;
            else
                break;

            codePoint = (codePoint << 4) | digit;
            cursor++;
        }

        var digitCount = cursor - digitsStart;
        if (digitCount is < 4 or > 6 || cursor >= utf8.Length || utf8[cursor] != (byte)']')
            return false;

        if (!Rune.IsValid(codePoint))
            return false;

        markerEnd = cursor + 1;
        return true;
    }

    public string GetNote() => NormalizeNoteLineEndings(DecodeInput(Input))!.Trim();

    internal static string? NormalizeNoteLineEndings(string? text) =>
        text?.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);

    public bool ShouldSave(string text, string? savedNote, bool confirmed) =>
        text != (savedNote ?? string.Empty) && (confirmed || text != fallback);
}

internal readonly record struct PendingDraftSubmission(long Revision, Task<bool> Submission, bool ClearDraftOnSuccess);

internal sealed class Draft
{
    public string Text = string.Empty;
    public List<DraftAutoTranslateToken> AutoTranslateTokens { get; } = [];
    public long Revision;
    public PendingDraftSubmission? Pending;
    public SendWarning? Warning;
}

internal readonly record struct PlayerMenuIntegrationState(
    PlayerIdentity Player,
    bool AllowTravel,
    bool ShowLodestone,
    bool ShowTomestone,
    bool ShowFFLogs,
    WorldTravelKind WorldTravel,
    string TravelWorldName,
    bool ShowFriendHousing,
    bool LifestreamBusy
)
{
    public bool HasInfoSection => ShowLodestone || ShowTomestone || ShowFFLogs;
    public bool HasTravelSection => WorldTravel != WorldTravelKind.None || ShowFriendHousing;
    public bool HasAny => HasInfoSection || HasTravelSection;
}

internal readonly record struct GroupMenuIntegrationState(
    ConversationDescriptor Conversation,
    string? PartyRosterKey,
    bool ShowFcHouse,
    bool LifestreamBusy
)
{
    public bool ShowFFLogsParty => PartyRosterKey is not null;
    public bool HasAny => ShowFFLogsParty || ShowFcHouse;
}

internal readonly record struct PlayerContextMenuState(
    PlayerIdentity? ResolvedFriend,
    bool ShowOpenChat,
    bool ShowViewProfile,
    PlayerMenuIntegrationState Integrations,
    ConversationDescriptor? DiscordSyncTarget = null
);

internal readonly record struct GroupContextMenuState(
    bool ShowViewProfile,
    GroupMenuIntegrationState Integrations,
    ConversationDescriptor? DiscordSyncTarget = null
);

internal readonly record struct BubbleMeasurement(
    string Body,
    string WrappedBody,
    string? Footer,
    string? WrappedFooter,
    float WrapWidth,
    Vector2 TextSize,
    Vector2 FooterSize
);

internal readonly record struct FriendAnniversaryEntry(PlayerIdentity Friend, UpcomingAnniversary Anniversary);

internal readonly record struct ContactsListCacheKey(
    IReadOnlyDictionary<ulong, PlayerIdentity> Friends,
    IReadOnlyDictionary<ulong, long>? FriendAddedAt,
    string Search,
    long TagFiltersVersion,
    long FriendTagsVersion,
    long NotesVersion,
    long PinnedVersion,
    bool ShowAnniversaries,
    bool PlayerTrackLoaded,
    bool UsePlayerTrackFallbackNotes,
    long PlayerTrackNotesRevision,
    DateOnly Today,
    bool DiscordSyncEnabled,
    long DiscordSyncRevision
);

internal sealed record ContactsListCache(
    ContactsListCacheKey Key,
    FriendAnniversaryEntry[] Anniversaries,
    PlayerIdentity[] RegularFriends
);

internal readonly record struct CachedChatRow(
    ConversationDescriptor ConversationDesc,
    ConversationDescriptor Display,
    string Tag,
    string Subtitle
);

internal readonly record struct ChatsListCacheKey(
    ConversationSummary[] Rows,
    SocialSnapshot Snapshot,
    string Search,
    long NotesVersion,
    long FriendTagsVersion,
    CultureInfo Culture,
    bool DiscordSyncEnabled,
    long DiscordSyncRevision
);

internal sealed record ChatsListCache(ChatsListCacheKey Key, CachedChatRow[] FilteredRows);

internal sealed record GroupListItem(
    ConversationDescriptor Conversation,
    string Subtitle,
    string Tag,
    StaticGroup? Static,
    bool IsMatched = false
);

internal readonly record struct CachedGroupRow(GroupListItem Item, ConversationDescriptor Display, string Subtitle);

internal readonly record struct GroupsListCacheKey(
    SocialSnapshot Snapshot,
    string Search,
    long NotesVersion,
    long PinnedVersion,
    CultureInfo Culture,
    bool DiscordSyncEnabled,
    long DiscordSyncRevision
);

internal sealed record GroupsListCache(GroupsListCacheKey Key, bool HasAnyGroups, CachedGroupRow[] FilteredItems);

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
    public Dictionary<long, BubbleMeasurement> BubbleMeasurements { get; } = new();
    public long NotesVersion;
    public long PinnedVersion;
    public long FriendTagsVersion;
    public long TagFiltersVersion;
    public ContactsListCache? ContactsListCache;
    public ChatsListCache? ChatsListCache;
    public GroupsListCache? GroupsListCache;
    public ChatsListCache? HiddenChatsListCache;
    public object? TimelineLayout;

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
    public PlayerMenuIntegrationState ContextFriendIntegrations;
    public ConversationDescriptor? ContextConversation;
    public PlayerMenuIntegrationState ContextConversationPlayerIntegrations;
    public GroupMenuIntegrationState ContextConversationGroupIntegrations;
    public ConversationDescriptor? ContextHiddenConversation;
    public PlayerMenuIntegrationState ContextHiddenPlayerIntegrations;
    public StaticGroup? ContextStatic;
    public GroupMenuIntegrationState ContextGroupIntegrations;
    public PlayerMenuIntegrationState ContextStaticMemberIntegrations;
    public PlayerContextMenuState? ContextTimelinePlayer;
    public PlayerContextMenuState? ContextProfilePlayer;
    public PlayerContextMenuState? ContextSubHeaderPlayer;
    public GroupContextMenuState? ContextSubHeaderGroup;
    public GroupMenuIntegrationState ContextPartyBannerIntegrations;
    public GroupMenuIntegrationState ContextDetailGroupIntegrations;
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
        TimelineLayout = null;
        TimelineAnimations.Reset();
    }

    public void ClearConversationSelection(bool clearNarrowDetail = true)
    {
        Selected = null;
        Conversation = null;
        BubbleMeasurements.Clear();
        TimelineLayout = null;
        ContextMessage = null;
        if (clearNarrowDetail)
            NarrowShowingDetail = false;
        ClearComposerFocus();
        ResetTimelineScrollState();
    }
}
