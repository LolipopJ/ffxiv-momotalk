using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Integrations;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow : Window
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
    private readonly DiscordSyncStore? discordSyncStore;
    private readonly IDiscordSyncService discordSync;
    private readonly IChatWriteStatus capture;
    private readonly IChatSender sender;
    private readonly IAvatarProvider avatars;
    private readonly IAiReplyService aiReply;
    private readonly IChatTranslationService chatTranslation;
    private readonly IPluginIntegrationService integrations;
    private readonly Configuration config;
    private readonly ConfigHostActions configActions;
    private readonly IPluginLog log;
    private readonly ISharedImmediateTexture logoTexture;
    private readonly ISharedImmediateTexture coverTexture;
    private readonly ThemeMascotRenderer themeMascots;
    private readonly ThemeEasterEggTextures easterEggTextures;
    private readonly Stopwatch introTimer = new();
    private nint bubbleFont;
    private float bubbleFontSize;

    private WindowSessionState sessionState = new();
    private NavTab activeTab = NavTab.Chats;
    private bool sortByRecent = true;
    private bool sortAscending;
    private Vector2 dragWindowOrigin;
    private Vector2 dragMouseOrigin;
    private bool playingIntro;
    private bool introWaitingCover;
    private bool suppressNextIntro;
    private bool settingsOpen;
    private bool settingsOpenedThisFrame;
    private float settingsAnim;
    private bool showApiKey;
    private bool showDeepLApiKey;
    private int aiExampleEditorRevision;
    private readonly WrappedPromptEditor aiPromptEditor = new();
    private float entrySwitchAnim;
    private float introSwitchAnim;
    private float clickEffectsSwitchAnim;
    private float edgeAutoHideSwitchAnim;
    private float selfAvatarSwitchAnim;
    private float friendAnniversariesSwitchAnim;
    private float enableAiTranslationSwitchAnim;
    private readonly float[] themeSelectAnim = new float[ChatVisuals.Themes.Count];
    private readonly float[] themePopAnim = new float[ChatVisuals.Themes.Count];
    private readonly CharacterSqliteStore[] stores;
    private readonly ClickEffectEngine clickEffects = new();
    private int lastClickEffectsFrame = -1;

    private PlayerSession? CurrentSession => sessionState.Session;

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
        IChatTranslationService chatTranslation,
        IPluginIntegrationService integrations,
        Configuration config,
        ConfigHostActions configActions,
        ITextureProvider textures,
        IPluginLog log,
        DiscordSyncStore? discordSyncStore = null,
        IDiscordSyncService? discordSync = null
    )
        : base("FFXIV MomoTalk")
    {
        this.directory = directory;
        this.messages = messages;
        this.notesStore = notesStore;
        this.staticsStore = staticsStore;
        this.cache = cache;
        this.friendProfileStore = friendProfileStore;
        this.groupProfileStore = groupProfileStore;
        this.discordSyncStore = discordSyncStore;
        this.discordSync = discordSync ?? NullDiscordSyncService.Instance;
        stores = discordSyncStore is not null
            ? [messages, notesStore, staticsStore, cache, friendProfileStore, groupProfileStore, discordSyncStore]
            : [messages, notesStore, staticsStore, cache, friendProfileStore, groupProfileStore];
        this.capture = capture;
        this.sender = sender;
        this.avatars = avatars;
        this.aiReply = aiReply;
        this.chatTranslation = chatTranslation;
        this.integrations = integrations;
        this.config = config;
        this.configActions = configActions;
        this.log = log;
        logoTexture = textures.GetFromManifestResource(typeof(Plugin).Assembly, LogoResourceName);
        coverTexture = textures.GetFromManifestResource(typeof(Plugin).Assembly, CoverResourceName);
        themeMascots = new ThemeMascotRenderer(textures);
        easterEggTextures = new ThemeEasterEggTextures(textures);
        RestorePermanentEasterEgg();
        SyncThemeAnimations(triggerPop: false);
        entrySwitchAnim = config.ShowFloatingEntry ? 1f : 0f;
        introSwitchAnim = config.ShowIntroAnimation ? 1f : 0f;
        clickEffectsSwitchAnim = config.ShowClickEffects ? 1f : 0f;
        edgeAutoHideSwitchAnim = config.EnableEdgeAutoHide ? 1f : 0f;
        selfAvatarSwitchAnim = config.ShowSelfAvatar ? 1f : 0f;
        friendAnniversariesSwitchAnim = config.ShowFriendAnniversaries ? 1f : 0f;
        enableAiTranslationSwitchAnim = config.EnableAiTranslation ? 1f : 0f;
        SyncIntegrationSwitchAnimations();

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
        if (sessionEasterEgg is { } activeEgg)
        {
            easterEggTextures.Preload(activeEgg);
            easterEggNeedsPreload = false;
        }
    }

    private void OpenImmediate()
    {
        if (!IsOpen)
        {
            suppressNextIntro = true;
            IsOpen = true;
        }

        ExpandWindowImmediate();
        RevealOnExplicitOpen();
        BringToFront();
        playingIntro = false;
        introWaitingCover = false;
        introTimer.Reset();
    }

    public override void OnOpen()
    {
        edgeDockNeedsViewportClamp = true;
        RevealOnExplicitOpen();
        chatTranslation.WarmUpConfiguredTraditionalProvider();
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
        ExpandWindowImmediate();
        OnEdgeDockWindowClosed();
        CloseSettings(immediate: true);
        settingsOpenedThisFrame = false;
        CloseStaticModal();
        CommitActiveNote();
        CloseColorPicker();
        sessionState.TagEditor.PopupFriendId = null;
        sessionState.TagEditor.FocusInput = false;
        sessionState.ContextTagFriendId = null;
        sessionState.ContextTagValue = null;
        ResetCompletionState();
        sessionState.ClearComposerFocus();
        clickEffects.Clear();
        lastClickEffectsFrame = -1;
        (directory as SocialDirectory)?.TempSessions.SetViewed(null);
    }

    public override void PreDraw()
    {
        UpdateCollapseBeforeDraw();
        UpdateEdgeDockBeforeDraw();
        RespectCloseHotkey =
            !IsEdgeDockHiddenOrTransitioning
            && !IsSettingsVisible
            && !IsStaticModalOpen
            && sessionState.EditingNoteFor is null
            && !completionPopup.IsOpen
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
        DrawEdgeDockForeground();
    }

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        winPos = ObserveWindowBoundsInDraw(winPos, winSize, scale);
        var draw = ImGui.GetWindowDrawList();
        DrawWindowContent(draw, winPos, winSize, scale);
        UpdateAndDrawClickEffects(scale);
#if DEBUG
        if (!IsEdgeDockHidden)
            UpdateDebugPromoTools(winPos, winSize, scale);
#endif
    }

    private void UpdateAndDrawClickEffects(float scale)
    {
        if (!IsOpen || !config.ShowClickEffects || IsEdgeDockHiddenOrTransitioning)
        {
            if (clickEffects.HasActiveEffects || lastClickEffectsFrame >= 0)
            {
                clickEffects.Clear();
                lastClickEffectsFrame = -1;
            }

            return;
        }

        var currentFrame = ImGui.GetFrameCount();
        if (lastClickEffectsFrame >= 0 && currentFrame - lastClickEffectsFrame > 2)
            clickEffects.Clear();
        lastClickEffectsFrame = currentFrame;

        if (
            ImGui.IsWindowHovered(
                ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem
            )
        )
            ChatVisuals.NoteClickEffectSurfaceHovered();

        var onSurface = !playingIntro && ChatVisuals.IsClickEffectSurfaceHoveredThisFrame();
        var mousePos = ImGui.GetIO().MousePos;
        if (onSurface && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            clickEffects.SpawnClick(mousePos, scale);
            clickEffects.BeginDrag(mousePos);
        }
        else if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            clickEffects.EndDrag();
        }
        else if (onSurface)
        {
            clickEffects.UpdateDrag(mousePos, scale);
        }

        clickEffects.Update(MathF.Max(0f, ImGui.GetIO().DeltaTime));
        ChatVisuals.DrawClickEffects(clickEffects);
    }

    private void DrawWindowContent(ImDrawListPtr draw, Vector2 winPos, Vector2 winSize, float scale)
    {
        SyncExpandedWindowSize(winSize, scale);
        currentWindowBottom = winPos.Y + winSize.Y;

        var snapshot = directory.Current;
        SyncSession(snapshot.Session);
        ApplySendWarnings();
        if (CurrentSession is not null)
        {
            UpdateMigrationRetry();
            SyncLiveState(snapshot);
            UpdateHidden(snapshot);
            UpdatePinned(snapshot);
            UpdateSummaries(snapshot);
            UpdateNotes();
            UpdateFriendProfiles();
            UpdateGroupProfiles();
            UpdateStaticModal(snapshot);
        }

        if (IsEdgeDockHidden)
            return;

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

        var dt = MathF.Max(0.0001f, ImGui.GetIO().DeltaTime);
        if (!playingIntro)
            UpdateEasterEggReveal(dt);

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
        var bodyOrigin = winPos + new Vector2(0, headerHeight);
        var bodyPos = bodyOrigin;
        var bodySize = new Vector2(winSize.X, MathF.Max(1f, layoutBodyHeight));

        var collapseClipPushed = collapseTransitionActive;
        if (collapseClipPushed)
            draw.PushClipRect(bodyOrigin, winPos + winSize, true);

        try
        {
            if (CurrentSession is null)
            {
                DrawLoggedOut(draw, bodyPos, bodySize, scale);
            }
            else
            {
                if (GetUnavailableStores(CurrentSession.ContentId, out var canRetry) is { } unavailableStores)
                {
                    if (!StringComparer.Ordinal.Equals(unavailableStores, sessionState.DismissedUnavailableStores))
                    {
                        var storageError = Loc.Format("DatabaseError", unavailableStores);
                        var barHeight = DrawStorageErrorBar(
                            draw,
                            bodyPos,
                            bodySize.X,
                            storageError,
                            canRetry,
                            sessionState.MigrationRetries.Count != 0,
                            scale,
                            out var retryStorage,
                            out var dismissed
                        );
                        if (retryStorage)
                            StartMigrationRetry(CurrentSession.ContentId);
                        if (dismissed)
                            sessionState.DismissedUnavailableStores = unavailableStores;
                        bodyPos.Y += barHeight;
                        bodySize.Y = MathF.Max(1f, bodySize.Y - barHeight);
                    }
                }
                else
                {
                    sessionState.DismissedUnavailableStores = null;
                }

                var narrow = bodySize.X < NarrowThreshold * scale;
                if (narrow)
                    DrawNarrowLayout(draw, snapshot, bodyPos, bodySize, scale);
                else
                    DrawWideLayout(draw, snapshot, bodyPos, bodySize, scale);
            }
        }
        finally
        {
            if (collapseClipPushed)
                draw.PopClipRect();
        }

        if (collapseClipPushed)
        {
            var veilAlpha = collapseAnim * collapseAnim * 0.45f;
            var veilBottom = winPos.Y + winSize.Y;
            if (veilAlpha > 0.001f && veilBottom > bodyOrigin.Y)
            {
                draw.AddRectFilled(
                    bodyOrigin,
                    new Vector2(winPos.X + winSize.X, veilBottom),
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

        if (!collapseTransitionActive && IsSettingsVisible)
        {
            DrawSettingsOverlay(winPos, winSize, scale);
            DrawFloatingThemeEasterEggMenu();
        }
        else if (!collapseTransitionActive && CurrentSession is not null && IsStaticModalOpen)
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
        var headerWindowPos = ImGui.GetWindowPos();
        var headerWindowSize = ImGui.GetWindowSize();
        if (ImGui.IsItemActivated())
        {
            dragWindowOrigin = headerWindowPos;
            dragMouseOrigin = ImGui.GetIO().MousePos;
            OnHeaderDragStarted(headerWindowPos);
        }

        if (headerActive && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f))
        {
            var nextPos = dragWindowOrigin + (ImGui.GetIO().MousePos - dragMouseOrigin);
            ImGui.SetWindowPos(nextPos);
            OnHeaderDragMoved(nextPos, headerWindowSize, scale);
            headerWindowPos = nextPos;
        }

        if (ImGui.IsItemDeactivated())
            OnHeaderDragEnded(headerWindowPos, headerWindowSize, scale);

        DrawHeaderIdentity(draw, winPos, height, settingsPos.X, scale, headerHovered, headerActive);

        ImGui.SetCursorScreenPos(settingsPos);
        if (ImGui.InvisibleButton("##window-settings", new Vector2(btnSize)))
        {
            if (settingsOpen || !HasPendingStaticModalTask)
            {
                CommitActiveNote();
                CloseColorPicker();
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
        if (settingsHovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var settingsVtxStart = draw.VtxBuffer.Size;
        var settingsHoverBlend = ChatVisuals.UpdateHoverBlend("##window-settings", settingsHovered || settingsActive);
        if (settingsOpen || settingsActive || settingsHoverBlend > 0.001f)
        {
            var bg =
                settingsActive || settingsOpen
                    ? ChatVisuals.HeaderPinkActive
                    : ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPinkHover, settingsHoverBlend);
            draw.AddRectFilled(settingsPos, settingsPos + new Vector2(btnSize), ChatVisuals.Color(bg), 6f * scale);
        }

        ChatVisuals.DrawSettingsIcon(
            draw,
            settingsPos + new Vector2(btnSize * 0.5f),
            17f * scale,
            ChatVisuals.Color(ChatVisuals.White)
        );
        ChatVisuals.ApplyPressScale(
            draw,
            settingsVtxStart,
            settingsPos + new Vector2(btnSize * 0.5f),
            ChatVisuals.UpdatePressScale("##window-settings", enabled: true, settingsActive)
        );
        if (settingsHovered)
            ChatVisuals.SetTooltip(Loc.Text("Settings"));

        DrawCollapseHeaderButton(draw, collapsePos, btnSize, scale);

        ImGui.SetCursorScreenPos(closePos);
        if (ImGui.InvisibleButton("##window-close", new Vector2(btnSize)))
            IsOpen = false;

        var closeHovered = ImGui.IsItemHovered();
        var closeActive = ImGui.IsItemActive();
        if (closeHovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var closeVtxStart = draw.VtxBuffer.Size;
        var closeHoverBlend = ChatVisuals.UpdateHoverBlend("##window-close", closeHovered || closeActive);
        if (!TryDrawCloseButtonOverride(draw, closePos, btnSize, closeHovered, closeActive, scale))
        {
            if (closeActive || closeHoverBlend > 0.001f)
            {
                var bg = closeActive
                    ? ChatVisuals.HeaderPinkActive
                    : ChatVisuals.ScaleAlpha(ChatVisuals.HeaderPinkHover, closeHoverBlend);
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

        ChatVisuals.ApplyPressScale(
            draw,
            closeVtxStart,
            closePos + new Vector2(btnSize * 0.5f),
            ChatVisuals.UpdatePressScale("##window-close", enabled: true, closeActive)
        );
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
            ChatVisuals.DrawEmptyCanvasBackdrop(
                draw,
                bodyPos,
                new Vector2(bodySize.X, MathF.Max(0f, bottom - bodyPos.Y)),
                scale,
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
        if (key.IsTemporary && !conversation.IsCustomNamed)
            return conversation with { DisplayName = Loc.TempName(conversation) };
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
            ConversationKind.TempParty => Loc.Text("TempParty"),
            ConversationKind.TempAlliance => Loc.Text("TempAlliance"),
            _ => string.Empty,
        };
        return snapshot.FindActiveSlot(conversation.Key) is { } slot ? $"{label} {slot}" : label;
    }
}
