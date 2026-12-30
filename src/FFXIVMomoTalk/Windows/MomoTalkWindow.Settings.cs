using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const float SettingsSidebarThreshold = 580f;
    private const float SettingsSidebarWidth = 138f;
    private const float SettingsSidebarItemHeight = 40f;
    private const float SettingsOuterPad = 10f;
    private const float SettingsCardGap = 10f;
    private const float SettingsCardPadX = 12f;
    private const float SettingsCardPadTop = 10f;
    private const float SettingsCardPadBottom = 12f;
    private const float SettingsChildIndent = 12f;
    private const float SettingsChildPad = 10f;
    private const float SettingsChildGapTop = 6f;
    private const float SettingsChildMinRowHeight = 26f;

    private static readonly (SettingsTab Tab, string Id, string Label)[] SettingsTabs =
    [
        (SettingsTab.General, "##settings-tab-general", "General"),
        (SettingsTab.AiSettings, "##settings-tab-aisettings", "AiSettings"),
        (SettingsTab.Integrations, "##settings-tab-integrations", "Integrations"),
        (SettingsTab.Advanced, "##settings-tab-advanced", "Advanced"),
        (SettingsTab.About, "##settings-tab-about", "About"),
#if DEBUG
        (SettingsTab.Debug, "##settings-tab-debug", "DebugTab"),
#endif
    ];

    private SettingsTab settingsTab = SettingsTab.General;
    private int? pendingContextMinutes;
    private int? pendingContextMaxMessages;
    private int? pendingContextMinMessages;
    private bool edgeHandleOpacityDirty;
    private bool deepLKeyWarmupPending;
    private bool confirmConfigReset;
    private string? configRecoveryError;

    private bool IsSettingsVisible => settingsOpen || settingsAnim > 0.001f;

    public void OpenSettings()
    {
        if (HasPendingStaticModalTask)
            return;

        CommitActiveNote();
        CloseColorPicker();
        OpenImmediate();
        CloseStaticModal();
        BeginOpenSettings();
    }

    private void BeginOpenSettings()
    {
        settingsOpen = true;
        settingsOpenedThisFrame = true;
        integrations.RefreshPluginAvailability(force: true);
        SyncIntegrationSwitchAnimations();
        SyncThemeAnimations(triggerPop: true);
        showApiKey = false;
        showDeepLApiKey = false;
        pendingContextMinutes = null;
        pendingContextMaxMessages = null;
        pendingContextMinMessages = null;
        confirmConfigReset = false;
        configRecoveryError = null;
        ResetCompletionState();
        sessionState.ClearComposerFocus();
    }

    private void CloseSettings(bool immediate = false)
    {
        settingsOpen = false;
        showApiKey = false;
        showDeepLApiKey = false;
        pendingContextMinutes = null;
        pendingContextMaxMessages = null;
        pendingContextMinMessages = null;
        confirmConfigReset = false;
        configRecoveryError = null;
        FlushPendingSettingsEdits();
        ClearHoveredEggMenu();
        ResetAboutLogoClicks();
        aiReply.ResetConnectionTest();
        if (immediate)
            settingsAnim = 0f;
    }

    private void DrawSettingsOverlay(Vector2 winPos, Vector2 winSize, float scale)
    {
        var eased = settingsAnim * settingsAnim * (3f - 2f * settingsAnim);
        if (eased <= 0.001f)
            return;

        var justOpened = settingsOpenedThisFrame;
        settingsOpenedThisFrame = false;

        var interactive = settingsOpen;
        if (
            interactive
            && !justOpened
            && ImGui.IsKeyPressed(ImGuiKey.Escape)
            && !ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)
        )
        {
            CloseSettings();
            interactive = false;
        }

        var overlayFlags =
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        if (!interactive)
            overlayFlags |= ImGuiWindowFlags.NoInputs;

        ImGui.SetCursorScreenPos(winPos);
        using var pad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var overlay = ImRaii.Child("##settings-overlay", winSize, false, overlayFlags);
        if (!overlay)
            return;

        var draw = ImGui.GetWindowDrawList();
        ChatVisuals.DrawModalBackdrop(draw, winPos, winSize, 10f * scale, eased);

        var cardScale = Lerp(0.96f, 1f, eased);
        var cardOffsetY = Lerp(8f * scale, 0f, eased);
        var uiScale = scale * cardScale;

        var useSidebar = winSize.X >= SettingsSidebarThreshold * scale;
        var cardWidth = useSidebar
            ? MathF.Min(590f * scale, MathF.Max(460f * scale, winSize.X - 32f * scale)) * cardScale
            : MathF.Min(440f * scale, MathF.Max(280f * scale, winSize.X - 32f * scale)) * cardScale;
        var headerHeight = 50f * uiScale;
        var tabBarHeight = useSidebar ? 0f : 38f * uiScale;
        var sidebarWidth = useSidebar ? SettingsSidebarWidth * uiScale : 0f;
        var contentAreaW = MathF.Max(180f * uiScale, cardWidth - sidebarWidth);
        var outerPad = SettingsOuterPad * uiScale;
        var cardGap = SettingsCardGap * uiScale;
        var cardPadX = SettingsCardPadX * uiScale;
        var cardBoxW = MathF.Max(120f * uiScale, contentAreaW - outerPad * 2f - 8f * uiScale);
        var innerW = MathF.Max(80f * uiScale, cardBoxW - cardPadX * 2f);

        var configErrorText = Loc.Text("ConfigReadError");
        ChatVisuals.BannerLayout? configErrorLayout = config.PreserveExistingFile
            ? ChatVisuals.MeasureSystemBanner(configErrorText, cardBoxW, uiScale)
            : null;

        var rowHeight = 32f * uiScale;
        var rowGap = 10f * uiScale;
        var themeRowHeight = 50f * uiScale;
        var sectionFontSize = ImGui.GetFontSize() * 0.96f * cardScale;
        var labelFontSize = ImGui.GetFontSize() * 0.92f * cardScale;
        var labelHeight = labelFontSize + 5f * uiScale;
        var subLabelFontSize = ImGui.GetFontSize() * 0.84f * cardScale;
        var subLabelHeight = subLabelFontSize + 3f * uiScale;
        var inputHeight = 32f * uiScale;
        var fieldGap = 10f * uiScale;
        var testBtnHeight = inputHeight;
        var shownTab = settingsTab;
        var aiSettings = new AiSettingsMetrics(innerW, inputHeight, labelFontSize, labelHeight, uiScale);
        List<AiReplyExample>? customExamples = null;
        ChatVisuals.AiExamplePreview[] previewCards = [];
        var examplesHeight = 0f;
        if (shownTab == SettingsTab.AiSettings)
        {
            if (config.IsCustomPreset)
            {
                customExamples = config.LlmCustomExamples;
                examplesHeight =
                    customExamples.Count == 0
                        ? ChatVisuals.CalcTextSize(Loc.Text("NoExamplesYet"), labelFontSize, innerW).Y
                        : customExamples.Sum(example =>
                            aiSettings.EditorHeight(example.Replies.Count) + aiSettings.Gap
                        );
            }
            else
            {
                previewCards = config
                    .EffectiveLlmExamples.Select(example =>
                        ChatVisuals.MeasureAiExamplePreview(example, innerW, labelHeight, labelFontSize, uiScale)
                    )
                    .ToArray();
                examplesHeight = previewCards.Sum(card => card.Height + aiSettings.Gap);
            }
        }

        var testState = aiReply.GetConnectionTestState();
        var isTestingConnection = testState.Status == AiConnectionTestStatus.Testing;
        var testBannerText = testState.Status is AiConnectionTestStatus.Success or AiConnectionTestStatus.Error
            ? testState.Message?.Format()
            : null;
        ChatVisuals.BannerLayout? testBannerLayout = !string.IsNullOrEmpty(testBannerText)
            ? ChatVisuals.MeasureSystemBanner(testBannerText, innerW, uiScale)
            : null;
        var testBannerHeight = testBannerLayout is { } tbl ? tbl.Height + 6f * uiScale : 0f;
        var showDeepLKeyField = config.TraditionalTranslationEngine == Configuration.TraditionalEngineDeepL;
        var deepLHintText = showDeepLKeyField ? Loc.Text("DeepLApiKeyHint") : null;
        var deepLHintHeight = deepLHintText is not null
            ? ChatVisuals.CalcTextSize(deepLHintText, subLabelFontSize, innerW).Y
            : 0f;
        var deepLKeyHeight = showDeepLKeyField
            ? rowGap + labelHeight + inputHeight + 4f * uiScale + deepLHintHeight
            : 0f;
        var retentionHint = config.TempConversationRetentionDays == 0 ? Loc.Text("TempRetentionHint") : null;
        var retentionHintHeight = retentionHint is not null
            ? 4f * uiScale + ChatVisuals.CalcTextSize(retentionHint, subLabelFontSize, innerW).Y
            : 0f;
        var showEdgeHandleOpacity = config.EnableEdgeAutoHide;
        var childIndent = SettingsChildIndent * uiScale;
        var childPad = SettingsChildPad * uiScale;
        var childGapTop = SettingsChildGapTop * uiScale;
        var edgeHandleRowH = SettingsChildMinRowHeight * uiScale;
        var edgeHandleBoxH = childPad * 2f + edgeHandleRowH;
        var edgeHandleOpacityHeight = showEdgeHandleOpacity ? childGapTop + edgeHandleBoxH : 0f;

        var appearanceTitle = Loc.Text("SettingsSectionAppearance");
        var behaviorTitle = Loc.Text("SettingsSectionBehavior");
        var translationTitle = Loc.Text("SettingsSectionTranslation");
        var generalAppearanceCardH = MeasureSettingsSectionCardHeight(
            appearanceTitle,
            rowHeight + rowGap + themeRowHeight,
            sectionFontSize,
            uiScale
        );
        var generalBehaviorCardH = MeasureSettingsSectionCardHeight(
            behaviorTitle,
            rowHeight * 7f + rowGap * 6f + edgeHandleOpacityHeight + retentionHintHeight,
            sectionFontSize,
            uiScale
        );
        var generalTranslationCardH = MeasureSettingsSectionCardHeight(
            translationTitle,
            rowHeight * 2f + rowGap + deepLKeyHeight,
            sectionFontSize,
            uiScale
        );

        var connectionTitle = Loc.Text("SettingsSectionConnection");
        var contextTitle = Loc.Text("ChatContext");
        var promptTitle = Loc.Text("SystemPrompt");
        var aiConnectionCardH = MeasureSettingsSectionCardHeight(
            connectionTitle,
            (labelHeight + inputHeight + fieldGap) * 2f
                + labelHeight
                + inputHeight
                + 10f * uiScale
                + testBtnHeight
                + testBannerHeight
                + fieldGap
                + rowHeight,
            sectionFontSize,
            uiScale
        );
        var aiContextCardH = MeasureSettingsSectionCardHeight(
            contextTitle,
            subLabelHeight + inputHeight,
            sectionFontSize,
            uiScale
        );
        var aiPromptCardH = MeasureSettingsSectionCardHeight(
            promptTitle,
            aiSettings.HeaderHeight + examplesHeight,
            sectionFontSize,
            uiScale
        );

        if (shownTab == SettingsTab.Integrations)
            integrations.RefreshPluginAvailability(force: false);
        var integrationMetrics =
            shownTab == SettingsTab.Integrations
                ? MeasureIntegrationSettings(innerW, labelFontSize, subLabelFontSize, inputHeight, uiScale)
                : default;
        var advancedMetrics =
            shownTab == SettingsTab.Advanced
                ? MeasureAdvancedSettings(
                    innerW,
                    labelFontSize,
                    sectionFontSize,
                    labelHeight,
                    inputHeight,
                    fieldGap,
                    uiScale
                )
                : default;
        var aboutMetrics = shownTab == SettingsTab.About ? MeasureAboutSettings(innerW, cardScale, uiScale) : default;
#if DEBUG
        var debugMetrics =
            shownTab == SettingsTab.Debug
                ? MeasureDebugSettings(innerW, labelFontSize, labelHeight, inputHeight, fieldGap, uiScale)
                : default;
#endif

        var maxCardHeight = MathF.Max(240f * scale, winSize.Y - 28f * scale) * cardScale;
        var cardHeight = maxCardHeight;

        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f + new Vector2(0, cardOffsetY);
        var cardRounding = 11f * uiScale;

        ChatVisuals.DrawModalCardShell(draw, cardPos, cardSize, cardRounding, uiScale, eased, ChatVisuals.ModalInsetBg);
        ChatVisuals.DrawModalHeaderBand(
            draw,
            cardPos,
            cardWidth,
            headerHeight,
            Loc.Text("Settings"),
            "##settings-close",
            closeEnabled: true,
            uiScale,
            cardScale,
            eased,
            out _,
            out var closeClicked,
            interactive: interactive
        );
        if (closeClicked)
        {
            CloseSettings();
            interactive = false;
        }

        var dividerY = cardPos.Y + headerHeight;
        var bodyPos = new Vector2(cardPos.X + sidebarWidth, dividerY + tabBarHeight);
        var bodySize = new Vector2(contentAreaW, MathF.Max(40f * uiScale, cardHeight - headerHeight - tabBarHeight));

        if (useSidebar)
        {
            var sidebarPos = new Vector2(cardPos.X, dividerY);
            var sidebarH = MathF.Max(40f * uiScale, cardHeight - headerHeight);
            draw.AddRectFilled(
                sidebarPos,
                sidebarPos + new Vector2(sidebarWidth, sidebarH),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ThemeSidebarBg(), eased)),
                cardRounding,
                ImDrawFlags.RoundCornersBottomLeft
            );
            draw.AddLine(
                new Vector2(cardPos.X + sidebarWidth, dividerY),
                new Vector2(cardPos.X + sidebarWidth, cardPos.Y + cardHeight),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ModalDivider, eased)),
                MathF.Max(1f, uiScale)
            );

            var itemH = SettingsSidebarItemHeight * uiScale;
            var itemPadX = 8f * uiScale;
            var itemGapY = 2f * uiScale;
            var sideY = dividerY + 8f * uiScale;
            for (var i = 0; i < SettingsTabs.Length; i++)
            {
                var (tab, id, label) = SettingsTabs[i];
                if (
                    DrawSettingsSidebarItem(
                        draw,
                        id,
                        Loc.Text(label),
                        new Vector2(cardPos.X + itemPadX, sideY),
                        new Vector2(sidebarWidth - itemPadX * 2f, itemH - itemGapY),
                        shownTab == tab,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    )
                )
                {
                    SelectSettingsTab(tab);
                }

                sideY += itemH;
            }

            var remainingSidebarH = cardPos.Y + cardHeight - sideY;
            if (remainingSidebarH >= 36f * uiScale)
            {
                ChatVisuals.DrawQuartetMotifs(
                    draw,
                    new Vector2(cardPos.X, cardPos.Y + cardHeight - 30f * uiScale),
                    sidebarWidth,
                    22f * uiScale,
                    uiScale,
                    eased
                );
            }
        }
        else
        {
            draw.AddRectFilled(
                new Vector2(cardPos.X, dividerY),
                new Vector2(cardPos.X + cardWidth, dividerY + tabBarHeight),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, eased))
            );
            var tabW = MathF.Floor(cardWidth / SettingsTabs.Length);
            for (var i = 0; i < SettingsTabs.Length; i++)
            {
                var (tab, id, label) = SettingsTabs[i];
                var offset = tabW * i;
                var width = i == SettingsTabs.Length - 1 ? cardWidth - offset : tabW;
                if (
                    DrawSettingsTab(
                        draw,
                        id,
                        Loc.Text(label),
                        new Vector2(cardPos.X + offset, dividerY),
                        new Vector2(width, tabBarHeight),
                        shownTab == tab,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    )
                )
                {
                    SelectSettingsTab(tab);
                }
            }

            var tabBottomY = dividerY + tabBarHeight;
            draw.AddLine(
                new Vector2(cardPos.X, tabBottomY),
                new Vector2(cardPos.X + cardWidth, tabBottomY),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ModalDivider, eased)),
                MathF.Max(1f, uiScale)
            );
        }

        var bodyFlags = ImGuiWindowFlags.NoBackground;
        if (!interactive)
            bodyFlags |= ImGuiWindowFlags.NoInputs;

        var bodyChildId = shownTab switch
        {
            SettingsTab.General => "##settings-body-general",
            SettingsTab.AiSettings => "##settings-body-aisettings",
            SettingsTab.Integrations => "##settings-body-integrations",
            SettingsTab.About => "##settings-body-about",
#if DEBUG
            SettingsTab.Debug => "##settings-body-debug",
#endif
            _ => "##settings-body-advanced",
        };
        ImGui.SetCursorScreenPos(bodyPos);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.Alpha, eased))
        using (var body = ImRaii.Child(bodyChildId, bodySize, false, bodyFlags))
        {
            if (body)
            {
                var bodyDraw = ImGui.GetWindowDrawList();
                var contentOrigin = ImGui.GetCursorScreenPos();
                var cardLeftX = contentOrigin.X + outerPad;
                var cursorY = contentOrigin.Y + outerPad;

                if (configErrorLayout is { } errorLayout)
                {
                    cursorY = DrawConfigRecoveryBanner(
                        bodyDraw,
                        cardLeftX,
                        cursorY,
                        cardBoxW,
                        inputHeight,
                        subLabelFontSize,
                        uiScale,
                        eased,
                        interactive,
                        configErrorText,
                        errorLayout
                    );
                    cursorY += cardGap;
                }

                if (shownTab == SettingsTab.General)
                {
                    // Card 1: Appearance
                    var c1Top = cursorY;
                    var c1Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c1Top),
                        cardBoxW,
                        generalAppearanceCardH,
                        appearanceTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    var leftX = c1Pos.X;
                    cursorY = c1Pos.Y;
                    DrawLanguageSetting(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        innerW,
                        rowHeight,
                        inputHeight,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    );
                    cursorY += rowHeight + rowGap;
                    DrawThemeSetting(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        innerW,
                        themeRowHeight,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    );

                    // Card 2: Behavior
                    var c2Top = c1Top + generalAppearanceCardH + cardGap;
                    var c2Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c2Top),
                        cardBoxW,
                        generalBehaviorCardH,
                        behaviorTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    leftX = c2Pos.X;
                    cursorY = c2Pos.Y;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-floating-entry",
                            Loc.Text("ShowFloatingEntry"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.ShowFloatingEntry,
                            ref entrySwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.ShowFloatingEntry = !config.ShowFloatingEntry;
                        SaveConfig();
                    }
                    cursorY += rowHeight + rowGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-intro-anim",
                            Loc.Text("ShowIntroAnimation"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.ShowIntroAnimation,
                            ref introSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.ShowIntroAnimation = !config.ShowIntroAnimation;
                        SaveConfig();
                    }
                    cursorY += rowHeight + rowGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-click-effects",
                            Loc.Text("ShowClickEffects"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.ShowClickEffects,
                            ref clickEffectsSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.ShowClickEffects = !config.ShowClickEffects;
                        if (!config.ShowClickEffects)
                            clickEffects.Clear();
                        SaveConfig();
                    }
                    cursorY += rowHeight + rowGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-edge-auto-hide",
                            Loc.Text("EnableEdgeAutoHide"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.EnableEdgeAutoHide,
                            ref edgeAutoHideSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.EnableEdgeAutoHide = !config.EnableEdgeAutoHide;
                        if (!config.EnableEdgeAutoHide)
                        {
                            DisableEdgeAutoHideAndReveal();
                            edgeHandleOpacityDirty = false;
                        }
                        SaveConfig();
                    }
                    cursorY += rowHeight;
                    if (showEdgeHandleOpacity)
                    {
                        cursorY += childGapTop;
                        var childBoxPos = new Vector2(leftX + childIndent, cursorY);
                        var childBoxW = MathF.Max(80f * uiScale, innerW - childIndent);
                        DrawSettingsChildBox(bodyDraw, childBoxPos, childBoxW, edgeHandleBoxH, uiScale, eased);

                        var opacity = config.EdgeDockHandleOpacity;
                        if (
                            DrawSettingSliderRow(
                                bodyDraw,
                                "##setting-edge-handle-opacity",
                                Loc.Text("EdgeDockHandleOpacity"),
                                childBoxPos + new Vector2(childPad, childPad),
                                MathF.Max(60f * uiScale, childBoxW - childPad * 2f),
                                edgeHandleRowH,
                                ref opacity,
                                Configuration.MinEdgeDockHandleOpacity,
                                Configuration.MaxEdgeDockHandleOpacity,
                                uiScale,
                                subLabelFontSize,
                                eased,
                                interactive,
                                out var sliderActive
                            )
                        )
                        {
                            config.EdgeDockHandleOpacity = opacity;
                            edgeHandleOpacityDirty = true;
                        }

                        if (edgeHandleOpacityDirty && !sliderActive)
                        {
                            edgeHandleOpacityDirty = false;
                            SaveConfig();
                        }

                        cursorY += edgeHandleBoxH;
                    }
                    cursorY += rowGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-self-avatar",
                            Loc.Text("ShowSelfAvatar"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.ShowSelfAvatar,
                            ref selfAvatarSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.ShowSelfAvatar = !config.ShowSelfAvatar;
                        SaveConfig();
                    }
                    cursorY += rowHeight + rowGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-friend-anniversaries",
                            Loc.Text("ShowFriendAnniversaries"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.ShowFriendAnniversaries,
                            ref friendAnniversariesSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.ShowFriendAnniversaries = !config.ShowFriendAnniversaries;
                        SaveConfig();
                    }
                    cursorY += rowHeight + rowGap;
                    DrawTempRetentionSetting(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        innerW,
                        rowHeight,
                        inputHeight,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    );
                    cursorY += rowHeight;
                    if (retentionHint is not null)
                    {
                        cursorY += 4f * uiScale;
                        ChatVisuals.AddText(
                            bodyDraw,
                            new Vector2(leftX, cursorY),
                            subLabelFontSize,
                            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.AlertText, eased)),
                            retentionHint,
                            innerW
                        );
                    }

                    // Card 3: Translation
                    var c3Top = c2Top + generalBehaviorCardH + cardGap;
                    var c3Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c3Top),
                        cardBoxW,
                        generalTranslationCardH,
                        translationTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    leftX = c3Pos.X;
                    cursorY = c3Pos.Y;

                    DrawTranslationLanguageSetting(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        innerW,
                        rowHeight,
                        inputHeight,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    );
                    cursorY += rowHeight + rowGap;

                    DrawTranslationEngineSetting(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        innerW,
                        rowHeight,
                        inputHeight,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    );
                    cursorY += rowHeight;

                    if (showDeepLKeyField)
                    {
                        cursorY += rowGap;
                        ChatVisuals.AddText(
                            bodyDraw,
                            new Vector2(leftX, cursorY),
                            labelFontSize,
                            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                            Loc.Text("DeepLApiKey")
                        );
                        cursorY += labelHeight;
                        var keyToggleWidth = 58f * uiScale;
                        var keyToggleGap = 6f * uiScale;
                        var deepLKeyWidth = MathF.Max(60f * uiScale, innerW - keyToggleWidth - keyToggleGap);
                        var deepLKeyValue = config.DeepLApiKey;
                        if (
                            DrawSettingTextField(
                                bodyDraw,
                                "##deepl-apikey",
                                "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx:fx",
                                new Vector2(leftX, cursorY),
                                deepLKeyWidth,
                                inputHeight,
                                ref deepLKeyValue,
                                256,
                                showDeepLApiKey ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.Password,
                                uiScale,
                                eased,
                                interactive,
                                out var deepLKeyDeactivated
                            )
                        )
                        {
                            config.DeepLApiKey = deepLKeyValue;
                            deepLKeyWarmupPending = true;
                            SaveConfigDebounced();
                        }

                        if (deepLKeyDeactivated)
                            FlushPendingSettingsEdits();

                        var keyTogglePos = new Vector2(leftX + deepLKeyWidth + keyToggleGap, cursorY);
                        if (
                            ChatVisuals.DrawModalButton(
                                bodyDraw,
                                "##deepl-apikey-toggle",
                                showDeepLApiKey ? Loc.Text("Hide") : Loc.Text("Show"),
                                keyTogglePos,
                                new Vector2(keyToggleWidth, inputHeight),
                                primary: false,
                                enabled: interactive,
                                uiScale,
                                eased
                            )
                        )
                        {
                            showDeepLApiKey = !showDeepLApiKey;
                        }

                        cursorY += inputHeight + 4f * uiScale;
                        if (deepLHintText is not null)
                        {
                            ChatVisuals.AddText(
                                bodyDraw,
                                new Vector2(leftX, cursorY),
                                subLabelFontSize,
                                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, eased)),
                                deepLHintText,
                                innerW
                            );
                        }
                    }

                    cursorY = c3Top + generalTranslationCardH;
                }
                else if (shownTab == SettingsTab.AiSettings)
                {
                    // Card 1: Connection
                    var c1Top = cursorY;
                    var c1Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c1Top),
                        cardBoxW,
                        aiConnectionCardH,
                        connectionTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    var leftX = c1Pos.X;
                    cursorY = c1Pos.Y;

                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        labelFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                        Loc.Text("Endpoint")
                    );
                    cursorY += labelHeight;
                    var endpointValue = config.LlmEndpoint;
                    if (
                        DrawSettingTextField(
                            bodyDraw,
                            "##ai-endpoint",
                            "https://api.openai.com/v1",
                            new Vector2(leftX, cursorY),
                            innerW,
                            inputHeight,
                            ref endpointValue,
                            512,
                            ImGuiInputTextFlags.None,
                            uiScale,
                            eased,
                            interactive,
                            out var endpointDeactivated
                        )
                    )
                    {
                        config.LlmEndpoint = endpointValue;
                        SaveAiConfig(debounced: true);
                    }

                    if (endpointDeactivated)
                        FlushConfig();

                    cursorY += inputHeight + fieldGap;
                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        labelFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                        Loc.Text("ApiKey")
                    );
                    cursorY += labelHeight;
                    var toggleWidth = 58f * uiScale;
                    var toggleGap = 6f * uiScale;
                    var apiKeyWidth = MathF.Max(60f * uiScale, innerW - toggleWidth - toggleGap);
                    var apiKeyValue = config.LlmApiKey;
                    if (
                        DrawSettingTextField(
                            bodyDraw,
                            "##ai-apikey",
                            "sk-...",
                            new Vector2(leftX, cursorY),
                            apiKeyWidth,
                            inputHeight,
                            ref apiKeyValue,
                            512,
                            showApiKey ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.Password,
                            uiScale,
                            eased,
                            interactive,
                            out var apiKeyDeactivated
                        )
                    )
                    {
                        config.LlmApiKey = apiKeyValue;
                        SaveAiConfig(debounced: true);
                    }

                    if (apiKeyDeactivated)
                        FlushConfig();

                    var togglePos = new Vector2(leftX + apiKeyWidth + toggleGap, cursorY);
                    if (
                        ChatVisuals.DrawModalButton(
                            bodyDraw,
                            "##ai-apikey-toggle",
                            showApiKey ? Loc.Text("Hide") : Loc.Text("Show"),
                            togglePos,
                            new Vector2(toggleWidth, inputHeight),
                            primary: false,
                            enabled: interactive,
                            uiScale,
                            eased
                        )
                    )
                    {
                        showApiKey = !showApiKey;
                    }

                    cursorY += inputHeight + fieldGap;
                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        labelFontSize,
                        ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                        Loc.Text("Model")
                    );
                    cursorY += labelHeight;
                    var modelValue = config.LlmModel;
                    if (
                        DrawSettingTextField(
                            bodyDraw,
                            "##ai-model",
                            "gpt-4o-mini",
                            new Vector2(leftX, cursorY),
                            innerW,
                            inputHeight,
                            ref modelValue,
                            256,
                            ImGuiInputTextFlags.None,
                            uiScale,
                            eased,
                            interactive,
                            out var modelDeactivated
                        )
                    )
                    {
                        config.LlmModel = modelValue;
                        SaveAiConfig(debounced: true);
                    }

                    if (modelDeactivated)
                        FlushConfig();

                    cursorY += inputHeight + 10f * uiScale;
                    var canTestConnection = interactive && aiReply.IsConfigured && !isTestingConnection;
                    if (
                        ChatVisuals.DrawModalButton(
                            bodyDraw,
                            "##ai-test-connection",
                            isTestingConnection ? Loc.Text("Testing") : Loc.Text("TestConnection"),
                            new Vector2(leftX, cursorY),
                            new Vector2(innerW, testBtnHeight),
                            primary: true,
                            enabled: canTestConnection,
                            uiScale,
                            eased,
                            loading: isTestingConnection
                        )
                    )
                    {
                        aiReply.TryTestConnection();
                    }

                    cursorY += testBtnHeight;
                    if (testBannerLayout is { } bannerLayout && !string.IsNullOrEmpty(testBannerText))
                    {
                        cursorY += 6f * uiScale;
                        var isSuccess = testState.Status == AiConnectionTestStatus.Success;
                        ChatVisuals.DrawSystemBanner(
                            bodyDraw,
                            new Vector2(leftX, cursorY),
                            innerW,
                            testBannerText,
                            isAlert: !isSuccess,
                            uiScale,
                            bannerLayout,
                            eased,
                            bgOverride: isSuccess ? ChatVisuals.MatchSuccessBg : null,
                            textOverride: isSuccess ? ChatVisuals.MatchSuccessText : null
                        );
                        cursorY += bannerLayout.Height;
                    }

                    cursorY += fieldGap;
                    if (
                        DrawSettingToggleRow(
                            bodyDraw,
                            "##setting-enable-ai-translation",
                            Loc.Text("EnableAiTranslation"),
                            new Vector2(leftX, cursorY),
                            innerW,
                            rowHeight,
                            config.EnableAiTranslation,
                            ref enableAiTranslationSwitchAnim,
                            uiScale,
                            cardScale,
                            eased,
                            interactive
                        )
                    )
                    {
                        config.EnableAiTranslation = !config.EnableAiTranslation;
                        if (!config.EnableAiTranslation)
                            chatTranslation.CancelProviderTranslations(TranslationProviderKind.Ai);
                        SaveConfig();
                    }

                    // Card 2: Chat Context
                    var c2Top = c1Top + aiConnectionCardH + cardGap;
                    var c2Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c2Top),
                        cardBoxW,
                        aiContextCardH,
                        contextTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    leftX = c2Pos.X;
                    cursorY = c2Pos.Y;

                    var colGap = 8f * uiScale;
                    var colW = MathF.Max(40f * uiScale, (innerW - colGap * 2f) / 3f);
                    var minColX = leftX + colW + colGap;
                    var maxColX = leftX + (colW + colGap) * 2f;
                    var subLabelCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, eased));

                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        subLabelFontSize,
                        subLabelCol,
                        Loc.Text("Minutes")
                    );
                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(minColX, cursorY),
                        subLabelFontSize,
                        subLabelCol,
                        Loc.Text("Maximum")
                    );
                    ChatVisuals.AddText(
                        bodyDraw,
                        new Vector2(maxColX, cursorY),
                        subLabelFontSize,
                        subLabelCol,
                        Loc.Text("Minimum")
                    );
                    cursorY += subLabelHeight;

                    var minutesValue = pendingContextMinutes ?? config.LlmContextWindowMinutes;
                    var minutesChanged = ChatVisuals.DrawIntStepper(
                        bodyDraw,
                        "##ai-ctx-minutes",
                        new Vector2(leftX, cursorY),
                        colW,
                        inputHeight,
                        ref minutesValue,
                        Configuration.MinContextWindowMinutes,
                        Configuration.MaxContextWindowMinutes,
                        Loc.Text("ContextMinutesHint"),
                        uiScale,
                        eased,
                        interactive,
                        out var minutesActive,
                        out var minutesDeactivated
                    );
                    var saveContextImmediate = false;
                    var saveContextDebounced = false;
                    if (minutesDeactivated)
                    {
                        pendingContextMinutes = null;
                        config.LlmContextWindowMinutes = minutesValue;
                        saveContextImmediate = true;
                    }
                    else if (minutesChanged)
                    {
                        pendingContextMinutes = minutesValue;
                        if (
                            minutesValue
                            is >= Configuration.MinContextWindowMinutes
                                and <= Configuration.MaxContextWindowMinutes
                        )
                        {
                            config.LlmContextWindowMinutes = minutesValue;
                            saveContextDebounced = true;
                        }
                    }
                    else if (!minutesActive)
                    {
                        pendingContextMinutes = null;
                    }

                    var maxMessagesValue = pendingContextMaxMessages ?? config.LlmContextMaxMessages;
                    var maxChanged = ChatVisuals.DrawIntStepper(
                        bodyDraw,
                        "##ai-ctx-max",
                        new Vector2(minColX, cursorY),
                        colW,
                        inputHeight,
                        ref maxMessagesValue,
                        Configuration.MinContextMaxMessages,
                        Configuration.MaxContextMaxMessages,
                        Loc.Text("ContextMaximumHint"),
                        uiScale,
                        eased,
                        interactive,
                        out var maxActive,
                        out var maxDeactivated
                    );
                    if (maxDeactivated)
                    {
                        pendingContextMaxMessages = null;
                        config.LlmContextMaxMessages = maxMessagesValue;
                        if (config.LlmContextMinMessages > config.LlmContextMaxMessages)
                        {
                            config.LlmContextMinMessages = config.LlmContextMaxMessages;
                            pendingContextMinMessages = null;
                        }

                        saveContextImmediate = true;
                    }
                    else if (maxChanged)
                    {
                        pendingContextMaxMessages = maxMessagesValue;
                        if (
                            maxMessagesValue
                            is >= Configuration.MinContextMaxMessages
                                and <= Configuration.MaxContextMaxMessages
                        )
                        {
                            config.LlmContextMaxMessages = maxMessagesValue;
                            if (config.LlmContextMinMessages > config.LlmContextMaxMessages)
                            {
                                config.LlmContextMinMessages = config.LlmContextMaxMessages;
                                pendingContextMinMessages = null;
                            }

                            saveContextDebounced = true;
                        }
                    }
                    else if (!maxActive)
                    {
                        pendingContextMaxMessages = null;
                    }

                    var minMessagesValue = pendingContextMinMessages ?? config.LlmContextMinMessages;
                    var minChanged = ChatVisuals.DrawIntStepper(
                        bodyDraw,
                        "##ai-ctx-min",
                        new Vector2(maxColX, cursorY),
                        MathF.Max(40f * uiScale, innerW - (colW + colGap) * 2f),
                        inputHeight,
                        ref minMessagesValue,
                        Configuration.MinContextMinMessages,
                        config.LlmContextMaxMessages,
                        Loc.Text("ContextMinimumHint"),
                        uiScale,
                        eased,
                        interactive,
                        out var minActive,
                        out var minDeactivated
                    );
                    if (minDeactivated)
                    {
                        pendingContextMinMessages = null;
                        config.LlmContextMinMessages = Math.Min(minMessagesValue, config.LlmContextMaxMessages);
                        saveContextImmediate = true;
                    }
                    else if (minChanged)
                    {
                        pendingContextMinMessages = minMessagesValue;
                        if (
                            minMessagesValue >= Configuration.MinContextMinMessages
                            && minMessagesValue <= config.LlmContextMaxMessages
                        )
                        {
                            config.LlmContextMinMessages = minMessagesValue;
                            saveContextDebounced = true;
                        }
                    }
                    else if (!minActive)
                    {
                        pendingContextMinMessages = null;
                    }

                    if (saveContextImmediate)
                        SaveConfig();
                    else if (saveContextDebounced)
                        SaveConfigDebounced();

                    // Card 3: System Prompt & Examples
                    var c3Top = c2Top + aiContextCardH + cardGap;
                    var c3Pos = DrawSettingsSectionCard(
                        bodyDraw,
                        new Vector2(cardLeftX, c3Top),
                        cardBoxW,
                        aiPromptCardH,
                        promptTitle,
                        sectionFontSize,
                        uiScale,
                        eased
                    );
                    DrawAiPromptSettings(bodyDraw, c3Pos, aiSettings, customExamples, previewCards, eased, interactive);
                    cursorY = c3Top + aiPromptCardH;
                }
                else if (shownTab == SettingsTab.Integrations)
                {
                    cursorY = DrawIntegrationSettings(
                        bodyDraw,
                        cardLeftX,
                        cardBoxW,
                        cursorY,
                        integrationMetrics,
                        eased,
                        interactive
                    );
                }
                else if (shownTab == SettingsTab.About)
                {
                    cursorY = DrawAboutSettings(
                        bodyDraw,
                        cardLeftX,
                        cardBoxW,
                        cursorY,
                        aboutMetrics,
                        eased,
                        interactive
                    );
                }
#if DEBUG
                else if (shownTab == SettingsTab.Debug)
                {
                    cursorY = DrawDebugSettings(
                        bodyDraw,
                        cardLeftX,
                        cardBoxW,
                        cursorY,
                        debugMetrics,
                        eased,
                        interactive
                    );
                }
#endif
                else
                {
                    cursorY = DrawAdvancedSettings(
                        bodyDraw,
                        cardLeftX,
                        cardBoxW,
                        cursorY,
                        advancedMetrics,
                        eased,
                        interactive
                    );
                }

                ImGui.SetCursorScreenPos(new Vector2(cardLeftX, cursorY));
                ImGui.Dummy(new Vector2(cardBoxW, outerPad));
            }
        }

        lastSettingsCardPos = cardPos;
        lastSettingsCardSize = cardSize;
        lastSettingsUiScale = uiScale;
        lastSettingsAlpha = eased;

        var inCard = ImGui.IsMouseHoveringRect(cardPos, cardPos + cardSize);
        if (
            interactive
            && !justOpened
            && !inCard
            && !isHoveringEggMenu
            && ImGui.IsWindowHovered()
            && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
        )
            CloseSettings();
    }

    private void SyncThemeAnimations(bool triggerPop)
    {
        var activeEgg = GetActiveEasterEgg();
        var isStandaloneActive = activeEgg?.IsStandalone == true;
        var activeId =
            activeEgg is { IsStandalone: false, BaseTheme: { } eggBase }
            && !activeEgg.MatchesTheme(ChatVisuals.CurrentTheme.Id)
                ? eggBase
                : ChatVisuals.CurrentTheme.Id;
        for (var i = 0; i < ChatVisuals.Themes.Count; i++)
        {
            var isSelected = !isStandaloneActive && ChatVisuals.Themes[i].Id == activeId;
            themeSelectAnim[i] = isSelected ? 1f : 0f;
            themePopAnim[i] = isSelected && triggerPop ? 0f : 1f;
        }
    }

    private void DrawThemeSetting(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float scale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.05f);
        var themes = ChatVisuals.Themes;
        var activeTheme = ChatVisuals.CurrentTheme;
        var activeEgg = GetActiveEasterEgg();
        var activeStandalone = activeEgg is { IsStandalone: true } ? activeEgg : null;
        var displayThemeId =
            activeEgg is { IsStandalone: false, BaseTheme: { } eggBase } && !activeEgg.MatchesTheme(activeTheme.Id)
                ? eggBase
                : activeTheme.Id;
        var unlockedStandalone = GetUnlockedStandaloneEasterEggs();
        var showMoreBtn = unlockedStandalone.Count > 0;
        var slotCount = themes.Count + (showMoreBtn ? 1 : 0);

        var buttonGap = 7f * scale;
        var maxSwatchesWidth = width * (showMoreBtn ? 0.78f : 0.74f);
        var buttonSize = MathF.Min(38f * scale, (maxSwatchesWidth - (slotCount - 1) * buttonGap) / slotCount);
        var swatchesWidth = slotCount * buttonSize + (slotCount - 1) * buttonGap;

        var fontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var label = ChatVisuals.TruncateSingleLine(
            Loc.Text("Theme"),
            fontSize,
            MathF.Max(36f * scale, width - swatchesWidth - 10f * scale)
        );
        ChatVisuals.AddText(
            draw,
            pos + new Vector2(0f, (height - fontSize) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            label
        );

        var startX = pos.X + width - swatchesWidth;
        var centerY = pos.Y + height * 0.5f;
        var rounding = 10f * scale;

        for (var i = 0; i < themes.Count; i++)
        {
            var theme = themes[i];
            var isSelected = activeStandalone is null && theme.Id == displayThemeId;
            var targetSelect = isSelected ? 1f : 0f;
            var step = dt / 0.22f;
            themeSelectAnim[i] =
                themeSelectAnim[i] < targetSelect
                    ? MathF.Min(targetSelect, themeSelectAnim[i] + step)
                    : MathF.Max(targetSelect, themeSelectAnim[i] - step);
            themePopAnim[i] = MathF.Min(1f, themePopAnim[i] + dt / 0.34f);

            var btnPos = new Vector2(startX + i * (buttonSize + buttonGap), centerY - buttonSize * 0.5f);
            var btnMax = btnPos + new Vector2(buttonSize, buttonSize);
            var btnCenter = btnPos + new Vector2(buttonSize * 0.5f, buttonSize * 0.5f);

            ImGui.SetCursorScreenPos(btnPos);
            var clicked =
                interactive
                && ImGui.InvisibleButton($"##setting-theme-{theme.Key}", new Vector2(buttonSize, buttonSize));
            var hovered = interactive && ImGui.IsItemHovered();

            var hasUnlockedEggs = GetUnlockedEasterEggs(theme.Id).Count > 0;
            if (clicked && (!isSelected || config.ActiveEasterEgg is not null || sessionEasterEgg is not null))
            {
                config.Theme = theme.Key;
                config.ActiveEasterEgg = null;
                ChatVisuals.SetTheme(theme.Id);
                ActivateEasterEgg(null);
                themePopAnim[i] = 0f;
                SaveConfig();
            }

            if (hovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (hasUnlockedEggs)
                    hoveredEggMenu = HoveredEggMenuState.ForTheme(theme.Id, btnPos, btnMax);
                else
                {
                    ClearHoveredEggMenu();
                    ChatVisuals.SetTooltip(Loc.Text(theme.LocKey));
                }
            }

            var easedSelect = ThemeMascotRenderer.SmoothStep(themeSelectAnim[i]);

            // Soft outer glow for selected state
            if (easedSelect > 0.01f)
            {
                var glowPad = (2.2f + 1.4f * easedSelect) * scale;
                draw.AddRectFilled(
                    btnPos - new Vector2(glowPad, glowPad),
                    btnMax + new Vector2(glowPad, glowPad),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(theme.Palette.Accent, alpha * 0.24f * easedSelect)),
                    rounding + glowPad * 0.8f
                );
            }

            // Button background smoothly shifts from neutral to soft character tint
            var idleBg = hovered ? theme.Palette.PinnedRowBg : ChatVisuals.ListBg;
            var bg = Vector4.Lerp(idleBg, theme.Palette.AnniversaryBadgeBg, easedSelect);
            draw.AddRectFilled(btnPos, btnMax, ChatVisuals.Color(ChatVisuals.ScaleAlpha(bg, alpha)), rounding);

            // Subtle border when unselected / hovered
            if (easedSelect < 0.99f)
            {
                var idleBorder = hovered ? theme.Palette.Accent : ChatVisuals.ModalButtonBorder;
                draw.AddRect(
                    btnPos,
                    btnMax,
                    ChatVisuals.Color(
                        ChatVisuals.ScaleAlpha(idleBorder, alpha * (1f - easedSelect) * (hovered ? 0.85f : 0.75f))
                    ),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.15f * scale)
                );
            }

            // Character sprite with smooth off <-> on cross-fade and bounce
            themeMascots.DrawButtonSprite(
                draw,
                theme,
                btnCenter,
                buttonSize * 0.88f,
                themeSelectAnim[i],
                themePopAnim[i],
                hovered,
                alpha
            );

            // Layered crisp selected border + inner white highlight + bottom accent pill
            if (easedSelect > 0.01f)
            {
                var innerInset = 1.4f * scale;
                draw.AddRect(
                    btnPos + new Vector2(innerInset, innerInset),
                    btnMax - new Vector2(innerInset, innerInset),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha * 0.92f * easedSelect)),
                    MathF.Max(2f, rounding - innerInset),
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.2f * scale)
                );
                draw.AddRect(
                    btnPos,
                    btnMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(theme.Palette.AccentActive, alpha * easedSelect)),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1.6f, 2.1f * scale)
                );

                var pillW = 14f * scale * easedSelect;
                var pillH = 2.8f * scale;
                var pillMin = new Vector2(btnCenter.X - pillW * 0.5f, btnMax.Y - pillH * 0.5f);
                var pillMax = new Vector2(btnCenter.X + pillW * 0.5f, btnMax.Y + pillH * 0.5f);
                draw.AddRectFilled(
                    pillMin,
                    pillMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(theme.Palette.AccentActive, alpha * easedSelect)),
                    pillH * 0.5f
                );
            }
            if (HasUnseenEasterEggs(theme.Id))
                DrawThemeCornerRedDot(draw, btnPos, btnMax, scale, alpha);
        }

        if (showMoreBtn)
        {
            var morePos = new Vector2(startX + themes.Count * (buttonSize + buttonGap), centerY - buttonSize * 0.5f);
            var moreMax = morePos + new Vector2(buttonSize, buttonSize);
            var moreCenter = morePos + new Vector2(buttonSize * 0.5f, buttonSize * 0.5f);
            var moreSelected = activeStandalone is not null;
            var morePalette = activeStandalone?.EffectivePalette ?? ChatVisuals.ActivePalette;

            ImGui.SetCursorScreenPos(morePos);
            if (interactive)
                ImGui.InvisibleButton("##setting-theme-more-eggs", new Vector2(buttonSize, buttonSize));
            var moreHovered = interactive && ImGui.IsItemHovered();
            if (moreHovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                hoveredEggMenu = HoveredEggMenuState.ForStandalone(morePos, moreMax);
            }

            if (moreSelected)
            {
                var glowPad = 3.6f * scale;
                draw.AddRectFilled(
                    morePos - new Vector2(glowPad, glowPad),
                    moreMax + new Vector2(glowPad, glowPad),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(morePalette.Accent, alpha * 0.24f)),
                    rounding + glowPad * 0.8f
                );
            }

            var moreBg =
                moreSelected ? morePalette.AnniversaryBadgeBg
                : moreHovered ? ChatVisuals.ListHover
                : ChatVisuals.ListBg;
            draw.AddRectFilled(morePos, moreMax, ChatVisuals.Color(ChatVisuals.ScaleAlpha(moreBg, alpha)), rounding);

            if (moreSelected)
            {
                var innerInset = 1.4f * scale;
                draw.AddRect(
                    morePos + new Vector2(innerInset, innerInset),
                    moreMax - new Vector2(innerInset, innerInset),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha * 0.92f)),
                    MathF.Max(2f, rounding - innerInset),
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.2f * scale)
                );
                draw.AddRect(
                    morePos,
                    moreMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(morePalette.AccentActive, alpha)),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1.6f, 2.1f * scale)
                );

                var pillW = 14f * scale;
                var pillH = 2.8f * scale;
                var pillMin = new Vector2(moreCenter.X - pillW * 0.5f, moreMax.Y - pillH * 0.5f);
                var pillMax = new Vector2(moreCenter.X + pillW * 0.5f, moreMax.Y + pillH * 0.5f);
                draw.AddRectFilled(
                    pillMin,
                    pillMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(morePalette.AccentActive, alpha)),
                    pillH * 0.5f
                );
            }
            else
            {
                var borderCol = moreHovered ? morePalette.Accent : ChatVisuals.ModalButtonBorder;
                draw.AddRect(
                    morePos,
                    moreMax,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(borderCol, alpha * (moreHovered ? 0.85f : 0.75f))),
                    rounding,
                    ImDrawFlags.None,
                    MathF.Max(1f, 1.15f * scale)
                );
            }

            var dotCol =
                moreSelected ? morePalette.AccentActive
                : moreHovered ? ChatVisuals.Ink
                : ChatVisuals.Muted;
            var dotU32 = ChatVisuals.Color(ChatVisuals.ScaleAlpha(dotCol, alpha));
            var dotRadius = MathF.Max(1.8f, 2.2f * scale);
            var dotSpacing = 6.5f * scale;
            draw.AddCircleFilled(new Vector2(moreCenter.X - dotSpacing, moreCenter.Y), dotRadius, dotU32, 12);
            draw.AddCircleFilled(moreCenter, dotRadius, dotU32, 12);
            draw.AddCircleFilled(new Vector2(moreCenter.X + dotSpacing, moreCenter.Y), dotRadius, dotU32, 12);

            if (HasUnseenStandaloneEasterEggs())
                DrawThemeCornerRedDot(draw, morePos, moreMax, scale, alpha);
        }
    }

    private static void DrawThemeCornerRedDot(
        ImDrawListPtr draw,
        Vector2 btnPos,
        Vector2 btnMax,
        float scale,
        float alpha
    )
    {
        var dotPos = new Vector2(btnMax.X - 3.5f * scale, btnPos.Y + 3.5f * scale);
        draw.AddCircleFilled(
            dotPos,
            3.4f * scale,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            12
        );
        draw.AddCircleFilled(
            dotPos,
            2.2f * scale,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.NotificationDot, alpha)),
            12
        );
    }

    private void DrawLanguageSetting(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float comboHeight,
        float scale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var comboWidth = width * 0.4f;
        var fontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var label = ChatVisuals.TruncateSingleLine(Loc.Text("Language"), fontSize, width - comboWidth - 10f * scale);
        ChatVisuals.AddText(
            draw,
            pos + new Vector2(0, (height - fontSize) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            label
        );

        var selected = config.UiLanguage;
        var followClient = Loc.Text("FollowClient");
        var preview = Loc.Languages.FirstOrDefault(language => language.Code == selected).Name ?? followClient;
        var comboPos = pos + new Vector2(width - comboWidth, (height - comboHeight) * 0.5f);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(comboHeight, scale);
        using var combo = ChatVisuals.BeginSettingsCombo("##setting-language", preview, comboPos, comboWidth);
        if (!combo || !interactive)
            return;

        if (ChatVisuals.SelectSettingsOption(followClient, "follow-client", selected is null, comboHeight))
            config.UiLanguage = null;
        foreach (var (code, name) in Loc.Languages)
        {
            if (ChatVisuals.SelectSettingsOption(name, code, selected == code, comboHeight))
                config.UiLanguage = code;
        }

        if (config.UiLanguage != selected)
        {
            configActions.OnUiLanguageChanged();
            SaveConfig();
        }
    }

    private void DrawTranslationLanguageSetting(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float comboHeight,
        float scale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var comboWidth = width * 0.4f;
        var fontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var label = ChatVisuals.TruncateSingleLine(
            Loc.Text("TranslationLanguage"),
            fontSize,
            width - comboWidth - 10f * scale
        );
        ChatVisuals.AddText(
            draw,
            pos + new Vector2(0, (height - fontSize) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            label
        );

        var selected = config.LlmTranslationLanguage;
        var followPlugin = Loc.Text("FollowPluginLanguage");
        var preview = Loc.Languages.FirstOrDefault(language => language.Code == selected).Name ?? followPlugin;
        var comboPos = pos + new Vector2(width - comboWidth, (height - comboHeight) * 0.5f);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(comboHeight, scale);
        using var combo = ChatVisuals.BeginSettingsCombo("##ai-translation-language", preview, comboPos, comboWidth);
        if (!combo || !interactive)
            return;

        if (ChatVisuals.SelectSettingsOption(followPlugin, "follow-plugin", selected is null, comboHeight))
            config.LlmTranslationLanguage = null;
        foreach (var (code, name) in Loc.Languages)
        {
            if (ChatVisuals.SelectSettingsOption(name, code, selected == code, comboHeight))
                config.LlmTranslationLanguage = code;
        }

        if (config.LlmTranslationLanguage != selected)
        {
            chatTranslation.SyncTranslationLanguage();
            SaveConfig();
        }
    }

    private void DrawTempRetentionSetting(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float comboHeight,
        float scale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var comboWidth = width * 0.4f;
        var fontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var label = ChatVisuals.TruncateSingleLine(
            Loc.Text("TempRetention"),
            fontSize,
            width - comboWidth - 10f * scale
        );
        ChatVisuals.AddText(
            draw,
            pos + new Vector2(0, (height - fontSize) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            label
        );

        var selected = config.TempConversationRetentionDays;
        var preview = FormatTempRetentionOption(selected);
        var comboPos = pos + new Vector2(width - comboWidth, (height - comboHeight) * 0.5f);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(comboHeight, scale);
        using var combo = ChatVisuals.BeginSettingsCombo("##temp-retention", preview, comboPos, comboWidth);
        if (!combo || !interactive)
            return;

        foreach (var option in Configuration.TempRetentionOptions)
        {
            if (
                ChatVisuals.SelectSettingsOption(
                    FormatTempRetentionOption(option),
                    option.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    selected == option,
                    comboHeight
                )
            )
                config.TempConversationRetentionDays = option;
        }

        if (config.TempConversationRetentionDays != selected)
            SaveConfig();
    }

    private static string FormatTempRetentionOption(int days) =>
        days == 0 ? Loc.Text("TempRetentionNone") : Loc.Format("TempRetentionDays", days);

    private void DrawTranslationEngineSetting(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float comboHeight,
        float scale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var comboWidth = width * 0.4f;
        var fontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var label = ChatVisuals.TruncateSingleLine(
            Loc.Text("TranslationEngine"),
            fontSize,
            width - comboWidth - 10f * scale
        );
        ChatVisuals.AddText(
            draw,
            pos + new Vector2(0, (height - fontSize) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            label
        );

        var selected = config.TraditionalTranslationEngine;
        var options = new (string Key, string Label)[]
        {
            (Configuration.TraditionalEngineNone, Loc.Text("TranslationEngineNone")),
            (Configuration.TraditionalEngineGoogle, Loc.Text("TranslationEngineGoogle")),
            (Configuration.TraditionalEngineBing, Loc.Text("TranslationEngineBing")),
            (Configuration.TraditionalEngineDeepL, Loc.Text("TranslationEngineDeepL")),
        };
        var preview = options.FirstOrDefault(option => option.Key == selected).Label ?? options[1].Label;
        var comboPos = pos + new Vector2(width - comboWidth, (height - comboHeight) * 0.5f);
        using var colors = ChatVisuals.PushSettingsComboColors();
        using var style = ChatVisuals.PushSettingsComboStyle(comboHeight, scale);
        using var combo = ChatVisuals.BeginSettingsCombo("##translation-engine", preview, comboPos, comboWidth);
        if (!combo || !interactive)
            return;

        foreach (var (key, labelText) in options)
        {
            if (ChatVisuals.SelectSettingsOption(labelText, key, selected == key, comboHeight))
                config.TraditionalTranslationEngine = key;
        }

        if (config.TraditionalTranslationEngine != selected)
        {
            SaveConfig();
            chatTranslation.WarmUpConfiguredTraditionalProvider();
        }
    }

    private void SelectSettingsTab(SettingsTab tab)
    {
        settingsTab = tab;
        if (tab == SettingsTab.Integrations)
        {
            integrations.RefreshPluginAvailability(force: true);
            SyncIntegrationSwitchAnimations();
        }

        ClearHoveredEggMenu();
        ResetAboutLogoClicks();
    }

    private static float MeasureSettingsSectionCardHeight(
        string? title,
        float contentHeight,
        float headerFontSize,
        float uiScale
    )
    {
        var headerH = title is not null
            ? ChatVisuals.MeasureSectionCardHeaderHeight(headerFontSize, uiScale) + 6f * uiScale
            : 0f;
        return SettingsCardPadTop * uiScale + headerH + contentHeight + SettingsCardPadBottom * uiScale;
    }

    private static Vector2 DrawSettingsSectionCard(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        string? title,
        float headerFontSize,
        float uiScale,
        float alpha
    )
    {
        var rounding = 8f * uiScale;
        draw.AddRectFilled(
            pos,
            pos + new Vector2(width, height),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            rounding
        );
        draw.AddRect(
            pos,
            pos + new Vector2(width, height),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.InputBorder, alpha)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, uiScale)
        );

        var innerX = pos.X + SettingsCardPadX * uiScale;
        var innerY = pos.Y + SettingsCardPadTop * uiScale;
        var innerW = MathF.Max(60f * uiScale, width - SettingsCardPadX * 2f * uiScale);
        if (title is not null)
        {
            innerY +=
                ChatVisuals.DrawSectionCardHeader(
                    draw,
                    new Vector2(innerX, innerY),
                    innerW,
                    title,
                    headerFontSize,
                    uiScale,
                    alpha
                )
                + 6f * uiScale;
        }

        return new Vector2(innerX, innerY);
    }

    private static bool DrawSettingsSidebarItem(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        Vector2 size,
        bool active,
        float uiScale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var clicked = false;
        var hovered = false;
        var pressed = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            pressed = ImGui.IsItemActive();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var vtxStart = draw.VtxBuffer.Size;
        var hoverBlend = ChatVisuals.UpdateHoverBlend(id, interactive && !active && (hovered || pressed));
        var rounding = 7f * uiScale;
        if (active)
        {
            draw.AddRectFilled(
                pos,
                pos + size,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
                rounding
            );
        }
        else if (hoverBlend > 0.001f || pressed)
        {
            var bgAlpha = pressed ? 0.72f : 0.52f * hoverBlend;
            draw.AddRectFilled(
                pos,
                pos + size,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha * bgAlpha)),
                rounding
            );
        }

        var fontSize = ImGui.GetFontSize() * 0.94f * fontScale;
        var padX = 8f * uiScale;
        var visibleLabel = ChatVisuals.TruncateSingleLine(
            label,
            fontSize,
            MathF.Max(20f * uiScale, size.X - padX * 2f)
        );
        var textSize = ChatVisuals.CalcTextSize(visibleLabel, fontSize);
        var textPos = pos + (size - textSize) * 0.5f;
        var textTint = active || pressed ? 1f : hoverBlend;
        var textCol = ChatVisuals.Color(
            ChatVisuals.ScaleAlpha(Vector4.Lerp(ChatVisuals.Muted, ChatVisuals.Ink, textTint), alpha)
        );
        ChatVisuals.AddBoldText(draw, textPos, fontSize, textCol, visibleLabel, uiScale);

        ChatVisuals.ApplyPressScale(
            draw,
            vtxStart,
            pos + size * 0.5f,
            ChatVisuals.UpdatePressScale(id, interactive, pressed)
        );

        if (hovered && visibleLabel != label)
            ChatVisuals.SetTooltip(label);

        return clicked;
    }

    private static bool DrawSettingsTab(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        Vector2 size,
        bool active,
        float uiScale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var clicked = false;
        var hovered = false;
        var pressed = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, size);
            hovered = ImGui.IsItemHovered();
            pressed = ImGui.IsItemActive();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var vtxStart = draw.VtxBuffer.Size;
        var hoverBlend = ChatVisuals.UpdateHoverBlend(id, interactive && !active && (hovered || pressed));
        if (!active && (hoverBlend > 0.001f || pressed))
        {
            var tabBg = pressed
                ? ChatVisuals.ScaleAlpha(ChatVisuals.ModalButtonActive, alpha)
                : ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, alpha * 0.80f * hoverBlend);
            draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(tabBg));
        }

        var fontSize = ImGui.GetFontSize() * 0.96f * fontScale;
        var visibleLabel = ChatVisuals.TruncateSingleLine(
            label,
            fontSize,
            MathF.Max(20f * uiScale, size.X - 10f * uiScale)
        );
        var textSize = ChatVisuals.CalcTextSize(visibleLabel, fontSize);
        var textPos = pos + (size - textSize) * 0.5f;
        var textTint = active || pressed ? 1f : hoverBlend * 0.65f;
        var textCol = ChatVisuals.Color(
            ChatVisuals.ScaleAlpha(Vector4.Lerp(ChatVisuals.Muted, ChatVisuals.Ink, textTint), alpha)
        );
        if (active)
            ChatVisuals.AddBoldText(draw, textPos, fontSize, textCol, visibleLabel, uiScale);
        else
            ChatVisuals.AddText(draw, textPos, fontSize, textCol, visibleLabel);

        if (active)
        {
            var barH = MathF.Max(2f, 2.5f * uiScale);
            var insetX = MathF.Min(18f * uiScale, size.X * 0.18f);
            draw.AddRectFilled(
                new Vector2(pos.X + insetX, pos.Y + size.Y - barH),
                new Vector2(pos.X + size.X - insetX, pos.Y + size.Y),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ThemeAccentOnLight(), alpha)),
                barH * 0.5f
            );
        }

        ChatVisuals.ApplyPressScale(
            draw,
            vtxStart,
            pos + size * 0.5f,
            ChatVisuals.UpdatePressScale(id, interactive, pressed)
        );

        if (hovered && visibleLabel != label)
            ChatVisuals.SetTooltip(label);

        return clicked;
    }

    private static bool DrawSettingToggleRow(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        float width,
        float height,
        bool value,
        ref float anim,
        float uiScale,
        float fontScale,
        float alpha,
        bool interactive
    )
    {
        var switchWidth = 44f * uiScale;
        var switchHeight = 24f * uiScale;
        var clicked = false;
        var hovered = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(pos);
            clicked = ImGui.InvisibleButton(id, new Vector2(width, height));
            hovered = ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        var hoverBlend = ChatVisuals.UpdateHoverBlend(id, interactive && hovered);
        if (hoverBlend > 0.001f)
        {
            var pad = 4f * uiScale;
            draw.AddRectFilled(
                pos - new Vector2(pad, 0f),
                pos + new Vector2(width + pad, height),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, alpha * 0.55f * hoverBlend)),
                6f * uiScale
            );
        }

        var labelFontSize = ImGui.GetFontSize() * 0.92f * fontScale;
        var maxLabelWidth = MathF.Max(40f * uiScale, width - switchWidth - 14f * uiScale);
        var labelText = ChatVisuals.TruncateSingleLine(label, labelFontSize, maxLabelWidth);
        var labelSize = ChatVisuals.CalcTextSize(labelText, labelFontSize);
        var labelPos = new Vector2(pos.X, pos.Y + (height - labelSize.Y) * 0.5f);
        ChatVisuals.AddText(
            draw,
            labelPos,
            labelFontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            labelText
        );

        var switchPos = new Vector2(pos.X + width - switchWidth, pos.Y + (height - switchHeight) * 0.5f);
        ChatVisuals.DrawToggleSwitch(
            draw,
            $"{id}-sw",
            switchPos,
            value,
            ref anim,
            uiScale,
            alpha,
            interactive: false,
            hoveredOverride: hovered
        );
        return clicked;
    }

    private static void DrawSettingsChildBox(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        float height,
        float uiScale,
        float alpha
    ) =>
        draw.AddRectFilled(
            pos,
            pos + new Vector2(width, height),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListBg, alpha)),
            8f * uiScale
        );

    private static bool DrawSettingSliderRow(
        ImDrawListPtr draw,
        string id,
        string label,
        Vector2 pos,
        float width,
        float height,
        ref int value,
        int min,
        int max,
        float uiScale,
        float fontSize,
        float alpha,
        bool interactive,
        out bool isActive
    )
    {
        var valueGap = 8f * uiScale;
        var valueWidth = ChatVisuals.CalcTextSize("100%", fontSize).X;
        var controlTotalW = MathF.Max(110f * uiScale, width * 0.48f);
        var sliderW = MathF.Max(68f * uiScale, controlTotalW - valueWidth - valueGap);
        var maxLabelW = MathF.Max(40f * uiScale, width - controlTotalW - 10f * uiScale);

        var labelText = ChatVisuals.TruncateSingleLine(label, fontSize, maxLabelW);
        var labelSize = ChatVisuals.CalcTextSize(labelText, fontSize);
        var labelPos = new Vector2(pos.X, pos.Y + (height - labelSize.Y) * 0.5f);
        ChatVisuals.AddText(
            draw,
            labelPos,
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            labelText
        );
        if (interactive && labelText != label && ImGui.IsWindowHovered())
        {
            var mouse = ImGui.GetIO().MousePos;
            if (mouse.X >= pos.X && mouse.X <= pos.X + maxLabelW && mouse.Y >= pos.Y && mouse.Y <= pos.Y + height)
                ChatVisuals.SetTooltip(label);
        }

        var sliderPos = new Vector2(pos.X + width - valueWidth - valueGap - sliderW, pos.Y);
        var changed = ChatVisuals.DrawBaSlider(
            draw,
            id,
            sliderPos,
            new Vector2(sliderW, height),
            ref value,
            min,
            max,
            uiScale,
            alpha,
            interactive,
            out isActive
        );

        var valueText = $"{value}%";
        var valueSize = ChatVisuals.CalcTextSize(valueText, fontSize);
        var valuePos = new Vector2(pos.X + width - valueSize.X, pos.Y + (height - valueSize.Y) * 0.5f);
        ChatVisuals.AddText(
            draw,
            valuePos,
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
            valueText
        );
        return changed;
    }

    private void SaveConfig() => configActions.SaveImmediate();

    private void SaveConfigDebounced() => configActions.SaveDebounced();

    private void FlushConfig() => configActions.FlushPending();

    private void FlushPendingSettingsEdits()
    {
        if (edgeHandleOpacityDirty)
        {
            edgeHandleOpacityDirty = false;
            SaveConfig();
        }
        else
        {
            FlushConfig();
        }

        if (deepLKeyWarmupPending)
        {
            deepLKeyWarmupPending = false;
            chatTranslation.WarmUpConfiguredTraditionalProvider();
        }
    }

    private float DrawConfigRecoveryBanner(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        float width,
        float buttonHeight,
        float noteFontSize,
        float uiScale,
        float alpha,
        bool interactive,
        string configErrorText,
        ChatVisuals.BannerLayout errorLayout
    )
    {
        ChatVisuals.DrawSystemBanner(
            draw,
            new Vector2(leftX, cursorY),
            width,
            configErrorText,
            isAlert: true,
            uiScale,
            errorLayout,
            alpha
        );
        cursorY += errorLayout.Height + 6f * uiScale;

        var btnGap = 8f * uiScale;
        var halfW = MathF.Max(60f * uiScale, (width - btnGap) * 0.5f);
        if (!confirmConfigReset)
        {
            if (
                ChatVisuals.DrawModalButton(
                    draw,
                    "##config-open-folder",
                    Loc.Text("OpenConfigFolder"),
                    new Vector2(leftX, cursorY),
                    new Vector2(halfW, buttonHeight),
                    primary: false,
                    enabled: interactive && configActions.OpenConfigFolder is not null,
                    uiScale,
                    alpha
                )
            )
            {
                configActions.OpenConfigFolder!();
            }

            if (
                ChatVisuals.DrawModalButton(
                    draw,
                    "##config-reset-start",
                    Loc.Text("BackupAndResetConfig"),
                    new Vector2(leftX + halfW + btnGap, cursorY),
                    new Vector2(width - halfW - btnGap, buttonHeight),
                    primary: false,
                    enabled: interactive && configActions.TryResetProtectedConfig is not null,
                    uiScale,
                    alpha,
                    danger: true
                )
            )
            {
                confirmConfigReset = true;
                configRecoveryError = null;
            }

            cursorY += buttonHeight;
        }
        else
        {
            var hint = Loc.Text("ConfigResetConfirmHint");
            cursorY += ChatVisuals.DrawOptionNote(
                draw,
                new Vector2(leftX, cursorY),
                width,
                hint,
                noteFontSize,
                uiScale,
                alpha
            );
            cursorY += 6f * uiScale;

            if (
                ChatVisuals.DrawModalButton(
                    draw,
                    "##config-reset-cancel",
                    Loc.Text("Cancel"),
                    new Vector2(leftX, cursorY),
                    new Vector2(halfW, buttonHeight),
                    primary: false,
                    enabled: interactive,
                    uiScale,
                    alpha
                )
            )
            {
                confirmConfigReset = false;
                configRecoveryError = null;
            }

            if (
                ChatVisuals.DrawModalButton(
                    draw,
                    "##config-reset-confirm",
                    Loc.Text("ConfirmResetConfig"),
                    new Vector2(leftX + halfW + btnGap, cursorY),
                    new Vector2(width - halfW - btnGap, buttonHeight),
                    primary: false,
                    enabled: interactive && configActions.TryResetProtectedConfig is not null,
                    uiScale,
                    alpha,
                    danger: true
                )
            )
            {
                var result = configActions.TryResetProtectedConfig!();
                if (result.Succeeded)
                    SyncSettingsAfterRecovery();
                else
                    configRecoveryError = result.ErrorMessage ?? Loc.Text("ConfigResetFailed");
            }

            cursorY += buttonHeight;
        }

        if (!string.IsNullOrEmpty(configRecoveryError))
        {
            cursorY += 6f * uiScale;
            var recoveryLayout = ChatVisuals.MeasureSystemBanner(configRecoveryError, width, uiScale);
            ChatVisuals.DrawSystemBanner(
                draw,
                new Vector2(leftX, cursorY),
                width,
                configRecoveryError,
                isAlert: true,
                uiScale,
                recoveryLayout,
                alpha
            );
            cursorY += recoveryLayout.Height;
        }

        return cursorY;
    }

    private void SyncSettingsAfterRecovery()
    {
        confirmConfigReset = false;
        configRecoveryError = null;
        edgeHandleOpacityDirty = false;
        deepLKeyWarmupPending = false;
        pendingContextMinutes = null;
        pendingContextMaxMessages = null;
        pendingContextMinMessages = null;
        aiExampleEditorRevision++;
        entrySwitchAnim = config.ShowFloatingEntry ? 1f : 0f;
        introSwitchAnim = config.ShowIntroAnimation ? 1f : 0f;
        clickEffectsSwitchAnim = config.ShowClickEffects ? 1f : 0f;
        edgeAutoHideSwitchAnim = config.EnableEdgeAutoHide ? 1f : 0f;
        selfAvatarSwitchAnim = config.ShowSelfAvatar ? 1f : 0f;
        friendAnniversariesSwitchAnim = config.ShowFriendAnniversaries ? 1f : 0f;
        enableAiTranslationSwitchAnim = config.EnableAiTranslation ? 1f : 0f;
        SyncIntegrationSwitchAnimations();
        ActivateEasterEgg(null);
        SyncThemeAnimations(triggerPop: false);
    }

    private void SaveAiConfig(bool debounced = false)
    {
        if (debounced)
            SaveConfigDebounced();
        else
            SaveConfig();
        aiReply.ResetConnectionTest();
        if (!aiReply.IsConfigured)
        {
            aiReply.ClearAll();
            chatTranslation.CancelProviderTranslations(TranslationProviderKind.Ai);
        }
    }

    private enum SettingsTab
    {
        General,
        AiSettings,
        Integrations,
        Advanced,
        About,
#if DEBUG
        Debug,
#endif
    }
}
