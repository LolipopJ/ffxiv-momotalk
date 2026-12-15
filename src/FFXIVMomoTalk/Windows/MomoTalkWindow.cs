using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow : Window, IDisposable
{
    private const float NarrowThreshold = 640f;
    private const string LogoResourceName = "FFXIVMomoTalk.Assets.momo-logo.png";
    private const string CoverResourceName = "FFXIVMomoTalk.Assets.momotalk-cover.png";
    private const float NativeListButtonHeight = 28f;
    private const float IntroSolidDuration = 0.62f;
    private const float IntroTotalDuration = 0.84f;
    private const float SettingsTransitionDuration = 0.20f;

    private readonly ISocialDirectory directory;
    private readonly MessageStore messages;
    private readonly NotesStore notesStore;
    private readonly StaticStore staticsStore;
    private readonly CacheStore cache;
    private readonly FriendProfileStore friendProfileStore;
    private readonly GroupProfileStore groupProfileStore;
    private readonly IChatWriteStatus capture;
    private readonly IChatSender sender;
    private readonly IAvatarProvider avatars;
    private readonly IAiReplyService aiReply;
    private readonly Configuration config;
    private readonly Action saveConfig;
    private readonly IPluginLog log;
    private readonly ISharedImmediateTexture logoTexture;
    private readonly ISharedImmediateTexture coverTexture;
    private readonly ThemeMascotRenderer themeMascots;
    private readonly ThemeEasterEggTextures easterEggTextures;
    private readonly Stopwatch introTimer = new();
    private readonly Dictionary<ConversationKey, Draft> drafts = new();
    private readonly Dictionary<ConversationKey, string> notes = new();
    private readonly Dictionary<ConversationKey, NoteEdit> noteEdits = new();
    private readonly Dictionary<ulong, List<string>> friendTags = new();
    private readonly Dictionary<ulong, uint> friendColors = new();
    private readonly Dictionary<ConversationKey, uint> groupNameColors = new();
    private readonly Dictionary<ConversationKey, uint> groupAvatarColors = new();
    private readonly Dictionary<ConversationKey, GroupAvatarIcon> groupAvatarIcons = new();
    private readonly Dictionary<ConversationKey, uint> groupAvatarIconColors = new();
    private readonly List<string> activeTagFilters = [];
    private readonly HashSet<ConversationKey> hidden = new();
    private readonly HashSet<PinKey> pinned = new();
    private readonly Dictionary<
        long,
        (string Body, string? Footer, float WrapWidth, Vector2 TextSize, Vector2 FooterSize)
    > bubbleMeasurements = new();
    private nint bubbleFont;
    private float bubbleFontSize;

    private PlayerSession? session;
    private NavTab activeTab = NavTab.Chats;
    private PlayerIdentity? inspectedFriend;
    private ConversationDescriptor? inspectedGroup;
    private ConversationDescriptor? selected;
    private ConversationHistory? conversation;
    private IReadOnlyList<ConversationSummary> summaries = [];
    private ConversationSummary[] rows = [];
    private ConversationSummary[] hiddenRows = [];
    private Task<IReadOnlyList<ConversationSummary>>? summaryQuery;
    private Task<IReadOnlyDictionary<ConversationKey, string>>? notesQuery;
    private Task<FriendCustomizations>? friendProfilesQuery;
    private Task<GroupCustomizations>? groupProfilesQuery;
    private Task<HashSet<ConversationKey>>? hiddenQuery;
    private Task<HashSet<PinKey>>? pinnedQuery;
    private long summaryRevision = -1;
    private long notesRevision = -1;
    private long friendProfilesRevision = -1;
    private long groupProfilesRevision = -1;
    private long hiddenRevision = -1;
    private long pinnedRevision = -1;
    private bool hiddenLoaded;
    private bool summariesLoaded;
    private bool summaryFailed;
    private bool notesLoaded;
    private bool notesLoadFailed;
    private bool sortByRecent = true;
    private bool sortAscending;
    private bool narrowShowingDetail;
    private string contactsSearch = string.Empty;
    private string chatsSearch = string.Empty;
    private string groupsSearch = string.Empty;
    private string hiddenChatsSearch = string.Empty;
    private float firstMessageY;
    private SendWarning? unassignedWarning;
    private Vector2 dragWindowOrigin;
    private Vector2 dragMouseOrigin;
    private bool playingIntro;
    private bool introWaitingCover;
    private bool suppressNextIntro;
    private bool settingsOpen;
    private bool settingsOpenedThisFrame;
    private float settingsAnim;
    private bool showApiKey;
    private int aiExampleEditorRevision;
    private readonly WrappedPromptEditor aiPromptEditor = new();
    private float entrySwitchAnim;
    private float introSwitchAnim;
    private float selfAvatarSwitchAnim;
    private float friendAnniversariesSwitchAnim;
    private readonly float[] themeSelectAnim = new float[ChatVisuals.Themes.Count];
    private readonly float[] themePopAnim = new float[ChatVisuals.Themes.Count];
    private bool staticModalOpenedThisFrame;
    private bool focusStaticNameInput;
    private ActiveParty? createStaticParty;
    private string? renameStaticKey;
    private StaticGroup? disbandStaticGroup;
    private ConversationDescriptor? deleteChatTarget;
    private string staticNameDraft = string.Empty;
    private bool staticSaveFailed;
    private Task<StaticGroup?>? staticSave;
    private Task<bool>? staticDisbandTask;
    private Task<bool>? deleteChatTask;
    private readonly HashSet<ulong> staticFriendSelection = new();
    private string staticFriendSearch = string.Empty;
    private string? staticHistoryQueryKey;
    private Task<StaticHistoryInfo?>? staticHistoryQuery;
    private StaticHistoryInfo? staticHistoryInfo;
    private bool staticNameUserEdited;
    private IReadOnlyDictionary<string, StaticGroup>? lastStatics;
    private ConversationKey? editingNoteFor;
    private bool focusNoteInput;
    private string tagDraft = string.Empty;
    private bool focusTagInput;
    private ulong? tagPopupFriendId;
    private Vector2 tagPopupAnchor;
    private ulong? tagSaveFriendId;
    private Task<IReadOnlyList<string>>? tagSaveTask;
    private bool tagSaveFailed;
    private ColorPickerTarget colorPickerTarget;
    private GroupAvatarTab groupAvatarTab = GroupAvatarTab.Background;
    private bool colorPickerOpen;
    private bool colorPickerLivePreview;
    private bool colorPickerDirty;
    private Vector3 colorPickerRgb;
    private string colorPickerHex = string.Empty;
    private bool colorPickerHexInvalid;
    private Vector2 colorPopupAnchor;
    private Task? friendColorSaveTask;
    private Task? groupColorSaveTask;
    private bool colorSaveFailed;
    private Vector2 filterPopupAnchor;
    private ulong? contextTagFriendId;
    private string? contextTagValue;
    private PlayerIdentity? contextFriend;
    private ConversationDescriptor? contextConversation;
    private ConversationDescriptor? contextHiddenConversation;
    private ConversationDescriptor? contextGroup;
    private StaticGroup? contextStatic;
    private PlayerIdentity? contextStaticMember;
    private ChatMessage? contextMessage;
    private ConversationKey? inputFocusedConversation;
    private bool inputFocused;
    private bool wasShowingTyping;
    private ConversationKey? lastTimelineConv;
    private float lastTimelineScrollY;
    private bool wasTimelineAtBottom;
    private ConversationKey? lastReplyStateConv;
    private AiReplyStatus lastReplyStatus;
    private long lastReplyGenerationId;
    private long lastTranslationRevision;
    private string? dismissedUnavailableStores;
    private readonly CharacterSqliteStore[] stores;
    private readonly Dictionary<CharacterSqliteStore, Task> migrationRetries = new();

    public MomoTalkWindow(
        ISocialDirectory directory,
        MessageStore messages,
        NotesStore notesStore,
        StaticStore staticsStore,
        CacheStore cache,
        FriendProfileStore friendProfileStore,
        GroupProfileStore groupProfileStore,
        IChatWriteStatus capture,
        IChatSender sender,
        IAvatarProvider avatars,
        IAiReplyService aiReply,
        Configuration config,
        Action saveConfig,
        ITextureProvider textures,
        IPluginLog log
    )
        : base("FFXIV MomoTalk")
    {
        this.directory = directory;
        this.messages = messages;
        this.notesStore = notesStore;
        this.staticsStore = staticsStore;
        this.cache = cache;
        this.friendProfileStore = friendProfileStore;
        stores = [messages, notesStore, staticsStore, cache, friendProfileStore, groupProfileStore];
        this.groupProfileStore = groupProfileStore;
        this.capture = capture;
        this.sender = sender;
        this.avatars = avatars;
        this.aiReply = aiReply;
        this.config = config;
        this.saveConfig = saveConfig;
        this.log = log;
        logoTexture = textures.GetFromManifestResource(typeof(Plugin).Assembly, LogoResourceName);
        coverTexture = textures.GetFromManifestResource(typeof(Plugin).Assembly, CoverResourceName);
        themeMascots = new ThemeMascotRenderer(textures);
        easterEggTextures = new ThemeEasterEggTextures(textures);
        RestorePermanentEasterEgg();
        SyncThemeAnimations(triggerPop: false);
        entrySwitchAnim = config.ShowFloatingEntry ? 1f : 0f;
        introSwitchAnim = config.ShowIntroAnimation ? 1f : 0f;
        selfAvatarSwitchAnim = config.ShowSelfAvatar ? 1f : 0f;
        friendAnniversariesSwitchAnim = config.ShowFriendAnniversaries ? 1f : 0f;

        Flags = BaseWindowFlags;
        Size = new Vector2(DefaultExpandedWidth, DefaultExpandedHeight);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = ExpandedSizeConstraints;
    }

    public void PreloadAssets()
    {
        _ = logoTexture.GetWrapOrDefault();
        _ = coverTexture.GetWrapOrDefault();
        themeMascots.Preload();
        easterEggTextures.Preload();
    }

    public void Dispose() => easterEggTextures.Dispose();

    private void OpenImmediate()
    {
        if (!IsOpen)
        {
            suppressNextIntro = true;
            IsOpen = true;
        }

        ExpandWindowImmediate();
        BringToFront();
        playingIntro = false;
        introWaitingCover = false;
        introTimer.Reset();
    }

    public override void OnOpen()
    {
        ResolveEasterEggOnOpen();
        if (suppressNextIntro)
        {
            suppressNextIntro = false;
            playingIntro = false;
            introWaitingCover = false;
            introTimer.Reset();
            return;
        }

        if (config.ShowIntroAnimation)
        {
            playingIntro = true;
            introWaitingCover = coverTexture.GetWrapOrDefault() is null;
            introTimer.Restart();
        }
    }

    public override void OnClose()
    {
        playingIntro = false;
        introWaitingCover = false;
        suppressNextIntro = false;
        introTimer.Reset();
#if DEBUG
        screenshotCaptureNextFrame = false;
#endif
        CancelAliceCinematics();
        ResetAemeathIdleState();
        ResetCollapseOnClose();
        CloseSettings(immediate: true);
        settingsOpenedThisFrame = false;
        if (!staticSaveFailed)
            CloseStaticModal();
        CommitActiveNote();
        CommitPendingColor();
        ClearComposerFocus();
    }

    public override void PreDraw()
    {
        UpdateCollapseBeforeDraw();
        RespectCloseHotkey =
            !settingsOpen
            && staticModalMode == StaticModalMode.None
            && editingNoteFor is null
            && !ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup);
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleColor(ImGuiCol.Text, ChatVisuals.Ink);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, ChatVisuals.Placeholder);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, ChatVisuals.White);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, ChatVisuals.White);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, ChatVisuals.White);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, ChatVisuals.White);
        ImGui.PushStyleColor(ImGuiCol.Border, ChatVisuals.WindowBorder);
        ImGui.PushStyleColor(ImGuiCol.Separator, ChatVisuals.Divider);
        ImGui.PushStyleColor(ImGuiCol.Header, ChatVisuals.ListHover);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, ChatVisuals.ListHover);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, ChatVisuals.ListHover);
        ImGui.PushStyleColor(ImGuiCol.Button, ChatVisuals.SystemBg);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ChatVisuals.InputBorder);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, ChatVisuals.BadgeBorder);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.28f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.48f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.68f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.20f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripHovered, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.45f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripActive, ChatVisuals.WithAlpha(ChatVisuals.RailBg, 0.70f));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 10f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 7f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 6f * scale);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(6);
        ImGui.PopStyleColor(23);
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        var draw = ImGui.GetWindowDrawList();
        DrawWindowContent(draw, winPos, winSize, scale);
#if DEBUG
        UpdateDebugPromoTools(draw, winPos, winSize, scale);
#endif
    }

    private void DrawWindowContent(ImDrawListPtr draw, Vector2 winPos, Vector2 winSize, float scale)
    {
        SyncExpandedWindowSize(winSize, scale);
        currentWindowBottom = winPos.Y + winSize.Y;

        var snapshot = directory.Current;
        SyncSession(snapshot.Session);
        ApplySendWarnings();
        if (session is not null)
        {
            UpdateMigrationRetry();
            SyncLiveState(snapshot);
            UpdateHidden(snapshot);
            UpdatePinned(snapshot);
            UpdateSummaries(snapshot);
            UpdateNotes();
            UpdateFriendProfiles();
            UpdateGroupProfiles();
        }

        if (playingIntro && introWaitingCover)
        {
            if (coverTexture.GetWrapOrDefault() is not null || introTimer.Elapsed.TotalSeconds >= 0.5)
            {
                introWaitingCover = false;
                introTimer.Restart();
            }
            else
            {
                DrawIntroCover(draw, winPos, winSize, elapsed: 0f, alpha: 1f, scale);
                DrawWindowOuterBorder(draw, winPos, winSize, scale, collapseProgress: 0f);
                return;
            }
        }

        var introElapsed = playingIntro ? (float)introTimer.Elapsed.TotalSeconds : IntroTotalDuration;
        if (playingIntro && introElapsed >= IntroTotalDuration)
        {
            playingIntro = false;
            introTimer.Reset();
        }

        if (playingIntro && introElapsed < IntroSolidDuration)
        {
            DrawIntroCover(draw, winPos, winSize, introElapsed, alpha: 1f, scale);
            DrawWindowOuterBorder(draw, winPos, winSize, scale, collapseProgress: 0f);
            return;
        }

        var headerHeight = MathF.Round(HeaderLogicalHeight * scale);
        var visibleBodyHeight = MathF.Max(0f, winSize.Y - headerHeight);
        var barOnly = IsFullyCollapsed || visibleBodyHeight <= 1f;
        DrawHeader(draw, winPos, winSize.X, barOnly ? winSize.Y : headerHeight, scale, roundAllCorners: barOnly);
        if (barOnly)
        {
            DrawWindowOuterBorder(draw, winPos, winSize, scale, collapseProgress: 1f);
            return;
        }

        var layoutBodyHeight = collapseTransitionActive
            ? MathF.Max(visibleBodyHeight, expandedLogicalHeight * scale - headerHeight)
            : visibleBodyHeight;
        var bodyPos = winPos + new Vector2(0, headerHeight);
        var bodySize = new Vector2(winSize.X, MathF.Max(1f, layoutBodyHeight));

        if (collapseTransitionActive)
            draw.PushClipRect(bodyPos, winPos + winSize, true);

        if (session is null)
        {
            DrawLoggedOut(draw, bodyPos, bodySize, scale);
        }
        else
        {
            if (GetUnavailableStores(session.ContentId, out var hasMigrationFailure) is { } unavailableStores)
            {
                if (!StringComparer.Ordinal.Equals(unavailableStores, dismissedUnavailableStores))
                {
                    var storageError = Loc.Format("DatabaseError", unavailableStores);
                    var barHeight = DrawStorageErrorBar(
                        draw,
                        bodyPos,
                        bodySize.X,
                        storageError,
                        hasMigrationFailure,
                        migrationRetries.Count != 0,
                        scale,
                        out var retryStorage,
                        out var dismissed
                    );
                    if (retryStorage)
                        StartMigrationRetry(session.ContentId);
                    if (dismissed)
                        dismissedUnavailableStores = unavailableStores;
                    bodyPos.Y += barHeight;
                    bodySize.Y = MathF.Max(1f, bodySize.Y - barHeight);
                }
            }
            else
            {
                dismissedUnavailableStores = null;
            }

            var narrow = bodySize.X < NarrowThreshold * scale;
            if (narrow)
                DrawNarrowLayout(draw, snapshot, bodyPos, bodySize, scale);
            else
                DrawWideLayout(draw, snapshot, bodyPos, bodySize, scale);
        }

        if (collapseTransitionActive)
        {
            draw.PopClipRect();
            var veilAlpha = collapseAnim * collapseAnim * 0.45f;
            if (veilAlpha > 0.001f)
            {
                draw.AddRectFilled(
                    bodyPos,
                    winPos + winSize,
                    ChatVisuals.Color(ChatVisuals.WithAlpha(ChatVisuals.White, veilAlpha)),
                    10f * scale,
                    ImDrawFlags.RoundCornersBottom
                );
            }
        }

        if (playingIntro)
        {
            var fadeT = Math.Clamp(
                (introElapsed - IntroSolidDuration) / (IntroTotalDuration - IntroSolidDuration),
                0f,
                1f
            );
            var smoothFade = fadeT * fadeT * (3f - 2f * fadeT);
            DrawIntroOverlay(winPos, winSize, introElapsed, 1f - smoothFade, scale);
            DrawWindowOuterBorder(draw, winPos, winSize, scale, collapseProgress: 0f);
            return;
        }

        var dt = MathF.Max(0.0001f, ImGui.GetIO().DeltaTime);
        UpdateEasterEggReveal(dt);
        var settingsTarget = settingsOpen && (!collapseTransitionActive || collapseAnim <= 0.30f) ? 1f : 0f;
        var settingsStep = dt / SettingsTransitionDuration;
        settingsAnim =
            settingsAnim < settingsTarget
                ? MathF.Min(settingsTarget, settingsAnim + settingsStep)
                : MathF.Max(settingsTarget, settingsAnim - settingsStep);
        if (settingsOpen && collapseTransitionActive && collapseAnim > 0.30f)
            settingsAnim = 0f;

        if (!collapseTransitionActive)
            DrawAliceWindowEffects(winPos, winSize, scale);

        DrawWindowOuterBorder(draw, winPos, winSize, scale, collapseAnim);

        if (!collapseTransitionActive)
            UpdateAndDrawAemeathIdle(winPos, winSize, bodyPos.Y - winPos.Y, dt, scale);

        if (!collapseTransitionActive && (settingsOpen || settingsAnim > 0.001f))
        {
            DrawSettingsOverlay(winPos, winSize, scale);
            DrawFloatingThemeEasterEggMenu();
        }
        else if (!collapseTransitionActive && session is not null && staticModalMode != StaticModalMode.None)
        {
            DrawStaticModalOverlay(snapshot, winPos, winSize, scale);
        }

        if (!collapseTransitionActive)
        {
            DrawEasterEggRevealOverlay(winPos, winSize, scale);
            UpdateAndDrawAliceBlackout(winPos, winSize, dt, scale);
        }
    }

    private void DrawHeader(
        ImDrawListPtr draw,
        Vector2 winPos,
        float width,
        float height,
        float scale,
        bool roundAllCorners
    )
    {
        var rounding = 10f * scale;
        draw.AddRectFilled(
            winPos,
            winPos + new Vector2(width, height),
            ChatVisuals.Color(ChatVisuals.HeaderPink),
            rounding,
            roundAllCorners ? ImDrawFlags.RoundCornersAll : ImDrawFlags.RoundCornersTop
        );
        DrawAliceHeaderDecoration(draw, winPos, width, height, scale);

        var btnSize = 30f * scale;
        var btnY = winPos.Y + (height - btnSize) * 0.5f;
        var closePos = new Vector2(winPos.X + width - btnSize - 10f * scale, btnY);
        var collapsePos = new Vector2(closePos.X - btnSize - 4f * scale, btnY);
        var settingsPos = new Vector2(collapsePos.X - btnSize - 4f * scale, btnY);
        var dragWidth = MathF.Max(1f, settingsPos.X - winPos.X - 6f * scale);

        ImGui.SetCursorScreenPos(winPos);
        ImGui.InvisibleButton("##header-drag", new Vector2(dragWidth, height));
        var headerHovered = ImGui.IsItemHovered();
        var headerActive = ImGui.IsItemActive();
        if (ImGui.IsItemActivated())
        {
            dragWindowOrigin = ImGui.GetWindowPos();
            dragMouseOrigin = ImGui.GetIO().MousePos;
        }

        if (headerActive && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f))
            ImGui.SetWindowPos(dragWindowOrigin + (ImGui.GetIO().MousePos - dragMouseOrigin));

        DrawHeaderIdentity(draw, winPos, height, settingsPos.X, scale, headerHovered, headerActive);

        ImGui.SetCursorScreenPos(settingsPos);
        if (ImGui.InvisibleButton("##window-settings", new Vector2(btnSize)))
        {
            if (settingsOpen || !HasPendingStaticModalTask)
            {
                CommitActiveNote();
                CommitPendingColor();
                CloseStaticModal();
                if (windowCollapsed)
                {
                    SetWindowCollapsed(false);
                    BeginOpenSettings();
                }
                else if (settingsOpen)
                {
                    CloseSettings();
                }
                else
                {
                    BeginOpenSettings();
                }
            }
        }

        var settingsHovered = ImGui.IsItemHovered();
        var settingsActive = ImGui.IsItemActive();
        if (settingsOpen || settingsHovered || settingsActive)
        {
            var bg = settingsActive || settingsOpen ? ChatVisuals.HeaderPinkActive : ChatVisuals.HeaderPinkHover;
            draw.AddRectFilled(settingsPos, settingsPos + new Vector2(btnSize), ChatVisuals.Color(bg), 6f * scale);
        }

        ChatVisuals.DrawSettingsIcon(
            draw,
            settingsPos + new Vector2(btnSize * 0.5f),
            17f * scale,
            ChatVisuals.Color(ChatVisuals.White),
            scale
        );
        if (settingsHovered)
            ImGui.SetTooltip(Loc.Text("Settings"));

        DrawCollapseHeaderButton(draw, collapsePos, btnSize, scale);

        ImGui.SetCursorScreenPos(closePos);
        if (ImGui.InvisibleButton("##window-close", new Vector2(btnSize)))
            IsOpen = false;

        var closeHovered = ImGui.IsItemHovered();
        var closeActive = ImGui.IsItemActive();
        if (!TryDrawCloseButtonOverride(draw, closePos, btnSize, closeHovered, closeActive, scale))
        {
            if (closeHovered || closeActive)
            {
                var bg = closeActive ? ChatVisuals.HeaderPinkActive : ChatVisuals.HeaderPinkHover;
                draw.AddRectFilled(closePos, closePos + new Vector2(btnSize), ChatVisuals.Color(bg), 6f * scale);
            }

            ChatVisuals.DrawCloseIcon(
                draw,
                closePos + new Vector2(btnSize * 0.5f),
                14f * scale,
                ChatVisuals.Color(ChatVisuals.White),
                MathF.Max(1.6f, 1.8f * scale)
            );
        }
    }

    private static void DrawWindowOuterBorder(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        float scale,
        float collapseProgress
    )
    {
        var thickness = MathF.Max(1f, scale);
        var half = thickness * 0.5f;
        var borderColor = Vector4.Lerp(
            ChatVisuals.White,
            ChatVisuals.WindowBorder,
            Math.Clamp(collapseProgress, 0f, 1f)
        );
        draw.AddRect(
            winPos + new Vector2(half, half),
            winPos + winSize - new Vector2(half, half),
            ChatVisuals.Color(borderColor),
            MathF.Max(0f, 10f * scale - half),
            ImDrawFlags.RoundCornersAll,
            thickness
        );
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private void DrawLoggedOut(ImDrawListPtr draw, Vector2 bodyPos, Vector2 bodySize, float scale)
    {
        var bottom = MathF.Min(bodyPos.Y + bodySize.Y, currentWindowBottom);
        if (bottom > bodyPos.Y)
        {
            draw.AddRectFilled(
                bodyPos,
                new Vector2(bodyPos.X + bodySize.X, bottom),
                ChatVisuals.Color(ChatVisuals.White),
                10f * scale,
                ImDrawFlags.RoundCornersBottom
            );
        }
        var message = Loc.Text("LoginToViewChats");
        var fontSize = ImGui.GetFontSize();
        var maxTextWidth = MathF.Max(60f * scale, bodySize.X - 48f * scale);
        var textSize = ChatVisuals.CalcTextSize(message, fontSize, maxTextWidth);
        var pos = bodyPos + (bodySize - textSize) * 0.5f;
        ChatVisuals.AddText(draw, pos, fontSize, ChatVisuals.Color(ChatVisuals.Muted), message, maxTextWidth);
    }

    private static ConversationDescriptor LocalizeChannelName(
        SocialSnapshot snapshot,
        ConversationDescriptor conversation
    )
    {
        var key = conversation.Key;
        var channel = key.Kind switch
        {
            ConversationKind.FreeCompany => snapshot.FreeCompany,
            ConversationKind.Linkshell => snapshot.Linkshells.Values.FirstOrDefault(item => item.Key == key),
            ConversationKind.CrossWorldLinkshell => snapshot.CrossWorldLinkshells.Values.FirstOrDefault(item =>
                item.Key == key
            ),
            _ => null,
        };
        if (channel is not { HasRealName: false } || channel.Key != key || channel.Name != conversation.DisplayName)
            return conversation;

        var name = Loc.Text(
            key.Kind switch
            {
                ConversationKind.FreeCompany => "FreeCompany",
                ConversationKind.Linkshell => "Linkshell",
                _ => "CrossWorldLinkshell",
            }
        );
        if (channel.Slot is { } slot)
            name = $"{name} {slot}";

        return conversation with
        {
            DisplayName = name,
        };
    }

    private static string FormatChannelTag(SocialSnapshot snapshot, ConversationDescriptor conversation)
    {
        var label = conversation.Key.Kind switch
        {
            ConversationKind.Tell => conversation.WorldName,
            ConversationKind.FreeCompany => Loc.Text("FreeCompanyTag"),
            ConversationKind.Linkshell => Loc.Text("LinkshellTag"),
            ConversationKind.CrossWorldLinkshell => Loc.Text("CrossWorldLinkshellTag"),
            ConversationKind.Static => Loc.Text("Static"),
            _ => string.Empty,
        };
        return snapshot.FindActiveSlot(conversation.Key) is { } slot ? $"{label} {slot}" : label;
    }
}
