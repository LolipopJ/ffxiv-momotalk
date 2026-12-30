using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly float[] integrationSwitchAnims = new float[14];

    private enum IntegrationToggleIndex
    {
        NativeContextMenu,
        NativeFriendChat,
        NativeStaticGroup,
        Lodestone,
        FFLogsViewer,
        Lifestream,
        LifestreamWorldTravel,
        LifestreamFriendHousing,
        LifestreamFcHouse,
        PlayerTrack,
        PlayerTrackFallbackNotes,
        PlayerTrackNameHistory,
        Tomestone,
        DiscordWebhookSync,
    }

    private void SyncIntegrationSwitchAnimations()
    {
        var cfg = config.Integrations;
        integrationSwitchAnims[(int)IntegrationToggleIndex.NativeContextMenu] = cfg.EnableNativeContextMenu ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.NativeFriendChat] = cfg.NativeContextMenuFriendChat
            ? 1f
            : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.NativeStaticGroup] = cfg.NativeContextMenuStaticGroup
            ? 1f
            : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.Lodestone] = cfg.EnableLodestone ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.FFLogsViewer] = cfg.EnableFFLogsViewer ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.Lifestream] = cfg.EnableLifestream ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.LifestreamWorldTravel] = cfg.LifestreamWorldTravel ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.LifestreamFriendHousing] = cfg.LifestreamFriendHousing
            ? 1f
            : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.LifestreamFcHouse] = cfg.LifestreamFcHouse ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.PlayerTrack] = cfg.EnablePlayerTrack ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.PlayerTrackFallbackNotes] = cfg.PlayerTrackFallbackNotes
            ? 1f
            : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.PlayerTrackNameHistory] = cfg.PlayerTrackNameHistory
            ? 1f
            : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.Tomestone] = cfg.EnableTomestone ? 1f : 0f;
        integrationSwitchAnims[(int)IntegrationToggleIndex.DiscordWebhookSync] = cfg.EnableDiscordWebhookSync ? 1f : 0f;
    }

    private IntegrationSettingsMetrics MeasureIntegrationSettings(
        float innerWidth,
        float labelFontSize,
        float subLabelFontSize,
        float inputHeight,
        float uiScale
    )
    {
        var cfg = config.Integrations;
        var sectionFontSize = labelFontSize * 1.04f;
        var itemGap = 10f * uiScale;
        var rowH = 30f * uiScale;
        var descFont = subLabelFontSize;
        var childIndent = SettingsChildIndent * uiScale;
        var childPad = SettingsChildPad * uiScale;
        var childInnerW = MathF.Max(60f * uiScale, innerWidth - childIndent - childPad * 2f);
        var childRowGap = 8f * uiScale;
        var childGapTop = SettingsChildGapTop * uiScale;
        var optionOnText = Loc.Text("OptionOn");
        var optionOffText = Loc.Text("OptionOff");
        var radioGroupW = ChatVisuals.MeasureBaRadioBooleanGroup(
            optionOnText,
            optionOffText,
            descFont,
            uiScale,
            out _,
            out _
        );
        var labelGap = 10f * uiScale;
        var stackRadio = childInnerW - radioGroupW - labelGap < 90f * uiScale;
        var radioRowH = SettingsChildMinRowHeight * uiScale;
        var stackGap = 4f * uiScale;

        float MeasureChildBox(string[] labels)
        {
            var maxLabelW = stackRadio ? childInnerW : MathF.Max(40f * uiScale, childInnerW - radioGroupW - labelGap);
            var h = childPad * 2f;
            for (var i = 0; i < labels.Length; i++)
            {
                if (i > 0)
                    h += childRowGap;
                var textH = ChatVisuals.CalcTextSize(labels[i], descFont, maxLabelW).Y;
                h += stackRadio ? textH + stackGap + radioRowH : MathF.Max(radioRowH, textH + 4f * uiScale);
            }
            return h;
        }

        IntegrationHeaderMetrics MeasureHeader(string title, bool hasStatusIcon, bool loaded, string? statusTooltip) =>
            new(title, hasStatusIcon, loaded, statusTooltip, rowH);

        var loadedText = Loc.Text("IntegrationStatusLoaded");
        var notLoadedText = Loc.Text("IntegrationStatusNotLoaded");

        var nativeHeader = MeasureHeader(Loc.Text("IntegrationNativeContextMenu"), false, false, null);
        string[] nativeChildren = [Loc.Text("IntegrationNativeFriendChat"), Loc.Text("IntegrationNativeStaticGroup")];
        var nativeChildrenH = cfg.EnableNativeContextMenu ? childGapTop + MeasureChildBox(nativeChildren) : 0f;

        var lodestoneHeader = MeasureHeader(Loc.Text("IntegrationLodestone"), false, false, null);

        var ffLogsHeader = MeasureHeader(
            Loc.Text("IntegrationFFLogsViewer"),
            true,
            integrations.IsFFLogsViewerLoaded,
            integrations.IsFFLogsViewerLoaded ? loadedText : notLoadedText
        );

        var lifestreamHeader = MeasureHeader(
            Loc.Text("IntegrationLifestream"),
            true,
            integrations.IsLifestreamLoaded,
            integrations.IsLifestreamLoaded ? loadedText : notLoadedText
        );
        string[] lifestreamChildren =
        [
            Loc.Text("IntegrationLifestreamWorldTravel"),
            Loc.Text("IntegrationLifestreamFriendHousing"),
            Loc.Text("IntegrationLifestreamFcHouse"),
        ];
        var lifestreamChildrenH = cfg.EnableLifestream ? childGapTop + MeasureChildBox(lifestreamChildren) : 0f;

        var playerTrackHeader = MeasureHeader(
            Loc.Text("IntegrationPlayerTrack"),
            true,
            integrations.IsPlayerTrackLoaded,
            integrations.IsPlayerTrackLoaded ? loadedText : notLoadedText
        );
        string[] playerTrackChildren =
        [
            Loc.Text("IntegrationPlayerTrackFallbackNotes"),
            Loc.Text("IntegrationPlayerTrackNameHistory"),
        ];
        var playerTrackChildrenH = cfg.EnablePlayerTrack ? childGapTop + MeasureChildBox(playerTrackChildren) : 0f;

        var tomestoneHeader = MeasureHeader(Loc.Text("IntegrationTomestone"), false, false, null);
        var discordSyncHeader = MeasureHeader(Loc.Text("IntegrationDiscordWebhookSync"), false, false, null);
        var discordSyncAudit = cfg.EnableDiscordWebhookSync
            ? MeasureDiscordSyncAudit(innerWidth, descFont, uiScale, childIndent, childPad, childGapTop)
            : (DiscordSyncAuditMetrics?)null;
        var discordSyncAuditH = discordSyncAudit is { } audit ? audit.ChildGapTop + audit.BoxHeight : 0f;

        var builtInTitle = Loc.Text("IntegrationGroupBuiltIn");
        var thirdPartyTitle = Loc.Text("IntegrationGroupThirdParty");
        var otherTitle = Loc.Text("IntegrationGroupOther");
        var builtInContentH = nativeHeader.HeaderHeight + nativeChildrenH + itemGap + lodestoneHeader.HeaderHeight;
        var thirdPartyContentH =
            ffLogsHeader.HeaderHeight
            + itemGap
            + lifestreamHeader.HeaderHeight
            + lifestreamChildrenH
            + itemGap
            + playerTrackHeader.HeaderHeight
            + playerTrackChildrenH;
        var otherContentH = tomestoneHeader.HeaderHeight + itemGap + discordSyncHeader.HeaderHeight + discordSyncAuditH;

        var cardGap = SettingsCardGap * uiScale;
        var builtInCardH = MeasureSettingsSectionCardHeight(builtInTitle, builtInContentH, sectionFontSize, uiScale);
        var thirdPartyCardH = MeasureSettingsSectionCardHeight(
            thirdPartyTitle,
            thirdPartyContentH,
            sectionFontSize,
            uiScale
        );
        var otherCardH = MeasureSettingsSectionCardHeight(otherTitle, otherContentH, sectionFontSize, uiScale);

        var bodyHeight = builtInCardH + cardGap + thirdPartyCardH + cardGap + otherCardH + cardGap + inputHeight;

        return new IntegrationSettingsMetrics(
            innerWidth,
            labelFontSize,
            sectionFontSize,
            descFont,
            inputHeight,
            uiScale,
            cardGap,
            itemGap,
            childIndent,
            childPad,
            childRowGap,
            childGapTop,
            optionOnText,
            optionOffText,
            radioGroupW,
            stackRadio,
            builtInTitle,
            builtInCardH,
            thirdPartyTitle,
            thirdPartyCardH,
            otherTitle,
            otherCardH,
            nativeHeader,
            nativeChildren,
            nativeChildrenH,
            lodestoneHeader,
            ffLogsHeader,
            lifestreamHeader,
            lifestreamChildren,
            lifestreamChildrenH,
            playerTrackHeader,
            playerTrackChildren,
            playerTrackChildrenH,
            tomestoneHeader,
            discordSyncHeader,
            discordSyncAudit,
            bodyHeight
        );
    }

    private float DrawIntegrationSettings(
        ImDrawListPtr draw,
        float cardLeftX,
        float cardWidth,
        float cursorY,
        IntegrationSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        var cfg = config.Integrations;
        var leftX = cardLeftX + SettingsCardPadX * m.UiScale;

        bool DrawIntegrationRow(
            string id,
            in IntegrationHeaderMetrics header,
            bool value,
            IntegrationToggleIndex animIndex
        )
        {
            var rowPos = new Vector2(leftX, cursorY);
            var rowSize = new Vector2(m.InnerWidth, header.HeaderHeight);
            var toggled = false;
            var rowHovered = false;
            if (interactive)
            {
                ImGui.SetCursorScreenPos(rowPos);
                toggled = ImGui.InvisibleButton(id, rowSize);
                rowHovered = ImGui.IsItemHovered();
                if (rowHovered)
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }

            if (rowHovered)
            {
                var pad = 4f * m.UiScale;
                draw.AddRectFilled(
                    rowPos - new Vector2(pad, 0f),
                    rowPos + new Vector2(m.InnerWidth + pad, header.HeaderHeight),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.MenuHoverBg, alpha * 0.55f)),
                    6f * m.UiScale
                );
            }

            var switchW = 44f * m.UiScale;
            var switchH = 24f * m.UiScale;
            var iconSize = 15f * m.UiScale;
            var iconGap = 7f * m.UiScale;
            var iconReserve = header.HasStatusIcon ? iconGap + iconSize : 0f;
            var maxLabelW = MathF.Max(40f * m.UiScale, m.InnerWidth - switchW - 12f * m.UiScale - iconReserve);
            var visibleTitle = ChatVisuals.TruncateSingleLine(header.Title, m.LabelFontSize, maxLabelW);
            var titleSize = ChatVisuals.CalcTextSize(visibleTitle, m.LabelFontSize);
            var titlePos = new Vector2(leftX, cursorY + (header.HeaderHeight - titleSize.Y) * 0.5f);
            ChatVisuals.AddBoldText(
                draw,
                titlePos,
                m.LabelFontSize,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
                visibleTitle,
                m.UiScale
            );

            if (header.HasStatusIcon)
            {
                var iconCenter = new Vector2(
                    leftX + titleSize.X + iconGap + iconSize * 0.5f,
                    cursorY + header.HeaderHeight * 0.5f
                );
                ChatVisuals.DrawPluginStatusIcon(draw, iconCenter, iconSize, header.Loaded, alpha);
                if (
                    interactive
                    && !string.IsNullOrEmpty(header.StatusTooltip)
                    && ImGui.IsWindowHovered()
                    && ImGui.IsMouseHoveringRect(
                        iconCenter - new Vector2(iconSize * 0.65f),
                        iconCenter + new Vector2(iconSize * 0.65f)
                    )
                )
                {
                    ChatVisuals.SetTooltip(header.StatusTooltip);
                }
            }

            var switchPos = new Vector2(
                leftX + m.InnerWidth - switchW,
                cursorY + (header.HeaderHeight - switchH) * 0.5f
            );
            ChatVisuals.DrawToggleSwitch(
                draw,
                $"{id}-sw",
                switchPos,
                value,
                ref integrationSwitchAnims[(int)animIndex],
                m.UiScale,
                alpha,
                interactive: false,
                hoveredOverride: rowHovered
            );

            cursorY += header.HeaderHeight;
            return toggled;
        }

        void DrawChildBox(
            float boxHeight,
            (string Id, string Label, bool Value, IntegrationToggleIndex AnimIndex, Action Toggle)[] items
        )
        {
            cursorY += m.ChildGapTop;
            var actualBoxH = boxHeight - m.ChildGapTop;
            var boxPos = new Vector2(leftX + m.ChildIndent, cursorY);
            var boxW = MathF.Max(80f * m.UiScale, m.InnerWidth - m.ChildIndent);
            DrawSettingsChildBox(draw, boxPos, boxW, actualBoxH, m.UiScale, alpha);

            var innerLeft = boxPos.X + m.ChildPad;
            var innerW = MathF.Max(60f * m.UiScale, boxW - m.ChildPad * 2f);
            var labelGap = 10f * m.UiScale;
            var radioRowH = SettingsChildMinRowHeight * m.UiScale;
            var stackGap = 4f * m.UiScale;
            var maxLabelW = m.StackRadio ? innerW : MathF.Max(40f * m.UiScale, innerW - m.RadioGroupWidth - labelGap);
            var rowY = boxPos.Y + m.ChildPad;

            for (var i = 0; i < items.Length; i++)
            {
                if (i > 0)
                    rowY += m.ChildRowGap;

                var item = items[i];
                var textSize = ChatVisuals.CalcTextSize(item.Label, m.DescFontSize, maxLabelW);
                var rowH = m.StackRadio
                    ? textSize.Y + stackGap + radioRowH
                    : MathF.Max(radioRowH, textSize.Y + 4f * m.UiScale);

                var labelPos = m.StackRadio
                    ? new Vector2(innerLeft, rowY)
                    : new Vector2(innerLeft, rowY + (rowH - textSize.Y) * 0.5f);
                ChatVisuals.AddText(
                    draw,
                    labelPos,
                    m.DescFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
                    item.Label,
                    maxLabelW
                );

                var radioPos = m.StackRadio
                    ? new Vector2(innerLeft + MathF.Max(0f, innerW - m.RadioGroupWidth), rowY + textSize.Y + stackGap)
                    : new Vector2(innerLeft + innerW - m.RadioGroupWidth, rowY);
                var radioHeight = m.StackRadio ? radioRowH : rowH;
                var animIndex = (int)item.AnimIndex;
                if (
                    ChatVisuals.DrawBaRadioBooleanGroup(
                        draw,
                        item.Id,
                        radioPos,
                        radioHeight,
                        m.OptionOnText,
                        m.OptionOffText,
                        m.DescFontSize,
                        item.Value,
                        ref integrationSwitchAnims[animIndex],
                        m.UiScale,
                        alpha,
                        interactive,
                        out _
                    )
                )
                {
                    item.Toggle();
                    SaveConfig();
                }

                rowY += rowH;
            }

            cursorY += actualBoxH;
        }

        // Card 1: Built-in
        var card1Top = cursorY;
        var card1Content = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, card1Top),
            cardWidth,
            m.BuiltInCardHeight,
            m.BuiltInTitle,
            m.SectionFontSize,
            m.UiScale,
            alpha
        );
        cursorY = card1Content.Y;
        if (
            DrawIntegrationRow(
                "##int-native-ctx",
                m.NativeHeader,
                cfg.EnableNativeContextMenu,
                IntegrationToggleIndex.NativeContextMenu
            )
        )
        {
            cfg.EnableNativeContextMenu = !cfg.EnableNativeContextMenu;
            SaveConfig();
        }

        if (m.NativeChildrenHeight > 0f)
        {
            DrawChildBox(
                m.NativeChildrenHeight,
                [
                    (
                        "##int-native-friend",
                        m.NativeChildren[0],
                        cfg.NativeContextMenuFriendChat,
                        IntegrationToggleIndex.NativeFriendChat,
                        () => cfg.NativeContextMenuFriendChat = !cfg.NativeContextMenuFriendChat
                    ),
                    (
                        "##int-native-static",
                        m.NativeChildren[1],
                        cfg.NativeContextMenuStaticGroup,
                        IntegrationToggleIndex.NativeStaticGroup,
                        () => cfg.NativeContextMenuStaticGroup = !cfg.NativeContextMenuStaticGroup
                    ),
                ]
            );
        }

        cursorY += m.ItemGap;
        if (
            DrawIntegrationRow(
                "##int-lodestone",
                m.LodestoneHeader,
                cfg.EnableLodestone,
                IntegrationToggleIndex.Lodestone
            )
        )
        {
            cfg.EnableLodestone = !cfg.EnableLodestone;
            SaveConfig();
        }

        // Card 2: Third-party plugins
        cursorY = card1Top + m.BuiltInCardHeight + m.CardGap;
        var card2Top = cursorY;
        var card2Content = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, card2Top),
            cardWidth,
            m.ThirdPartyCardHeight,
            m.ThirdPartyTitle,
            m.SectionFontSize,
            m.UiScale,
            alpha
        );
        cursorY = card2Content.Y;
        if (
            DrawIntegrationRow(
                "##int-fflogs",
                m.FFLogsHeader,
                cfg.EnableFFLogsViewer,
                IntegrationToggleIndex.FFLogsViewer
            )
        )
        {
            cfg.EnableFFLogsViewer = !cfg.EnableFFLogsViewer;
            SaveConfig();
        }

        cursorY += m.ItemGap;
        if (
            DrawIntegrationRow(
                "##int-lifestream",
                m.LifestreamHeader,
                cfg.EnableLifestream,
                IntegrationToggleIndex.Lifestream
            )
        )
        {
            cfg.EnableLifestream = !cfg.EnableLifestream;
            SaveConfig();
        }

        if (m.LifestreamChildrenHeight > 0f)
        {
            DrawChildBox(
                m.LifestreamChildrenHeight,
                [
                    (
                        "##int-ls-world",
                        m.LifestreamChildren[0],
                        cfg.LifestreamWorldTravel,
                        IntegrationToggleIndex.LifestreamWorldTravel,
                        () => cfg.LifestreamWorldTravel = !cfg.LifestreamWorldTravel
                    ),
                    (
                        "##int-ls-fh",
                        m.LifestreamChildren[1],
                        cfg.LifestreamFriendHousing,
                        IntegrationToggleIndex.LifestreamFriendHousing,
                        () => cfg.LifestreamFriendHousing = !cfg.LifestreamFriendHousing
                    ),
                    (
                        "##int-ls-fc",
                        m.LifestreamChildren[2],
                        cfg.LifestreamFcHouse,
                        IntegrationToggleIndex.LifestreamFcHouse,
                        () => cfg.LifestreamFcHouse = !cfg.LifestreamFcHouse
                    ),
                ]
            );
        }

        cursorY += m.ItemGap;
        if (
            DrawIntegrationRow(
                "##int-playertrack",
                m.PlayerTrackHeader,
                cfg.EnablePlayerTrack,
                IntegrationToggleIndex.PlayerTrack
            )
        )
        {
            cfg.EnablePlayerTrack = !cfg.EnablePlayerTrack;
            if (!cfg.EnablePlayerTrack)
                integrations.ClearPlayerTrackCache();
            SaveConfig();
        }

        if (m.PlayerTrackChildrenHeight > 0f)
        {
            DrawChildBox(
                m.PlayerTrackChildrenHeight,
                [
                    (
                        "##int-pt-notes",
                        m.PlayerTrackChildren[0],
                        cfg.PlayerTrackFallbackNotes,
                        IntegrationToggleIndex.PlayerTrackFallbackNotes,
                        () =>
                        {
                            cfg.PlayerTrackFallbackNotes = !cfg.PlayerTrackFallbackNotes;
                            if (!cfg.PlayerTrackFallbackNotes)
                                integrations.ClearPlayerTrackNotes();
                        }
                    ),
                    (
                        "##int-pt-history",
                        m.PlayerTrackChildren[1],
                        cfg.PlayerTrackNameHistory,
                        IntegrationToggleIndex.PlayerTrackNameHistory,
                        () =>
                        {
                            cfg.PlayerTrackNameHistory = !cfg.PlayerTrackNameHistory;
                            if (!cfg.PlayerTrackNameHistory)
                                integrations.ClearPlayerTrackNameHistory();
                        }
                    ),
                ]
            );
        }

        // Card 3: Other integrations
        cursorY = card2Top + m.ThirdPartyCardHeight + m.CardGap;
        var card3Top = cursorY;
        var card3Content = DrawSettingsSectionCard(
            draw,
            new Vector2(cardLeftX, card3Top),
            cardWidth,
            m.OtherCardHeight,
            m.OtherTitle,
            m.SectionFontSize,
            m.UiScale,
            alpha
        );
        cursorY = card3Content.Y;
        if (
            DrawIntegrationRow(
                "##int-tomestone",
                m.TomestoneHeader,
                cfg.EnableTomestone,
                IntegrationToggleIndex.Tomestone
            )
        )
        {
            cfg.EnableTomestone = !cfg.EnableTomestone;
            SaveConfig();
        }

        cursorY += m.ItemGap;
        if (
            DrawIntegrationRow(
                "##int-discord-sync",
                m.DiscordSyncHeader,
                cfg.EnableDiscordWebhookSync,
                IntegrationToggleIndex.DiscordWebhookSync
            )
        )
        {
            cfg.EnableDiscordWebhookSync = !cfg.EnableDiscordWebhookSync;
            discordSync.OnMasterToggleChanged(cfg.EnableDiscordWebhookSync);
            SaveConfig();
        }

        if (m.DiscordSyncAudit is { } audit)
        {
            cursorY = DrawDiscordSyncAudit(
                draw,
                leftX,
                m.InnerWidth,
                cursorY,
                audit,
                m.DescFontSize,
                m.UiScale,
                alpha,
                interactive
            );
        }

        // Reset defaults
        cursorY = card3Top + m.OtherCardHeight + m.CardGap;
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##int-reset-defaults",
                Loc.Text("ResetIntegrationsToDefaults"),
                new Vector2(cardLeftX, cursorY),
                new Vector2(cardWidth, m.InputHeight),
                primary: false,
                enabled: interactive && !cfg.IsAtDefaults(),
                m.UiScale,
                alpha
            )
        )
        {
            cfg.ResetToDefaults();
            discordSync.OnMasterToggleChanged(cfg.EnableDiscordWebhookSync);
            integrations.ClearPlayerTrackCache();
            SyncIntegrationSwitchAnimations();
            SaveConfig();
        }

        cursorY += m.InputHeight;
        return cursorY;
    }

    private readonly record struct IntegrationHeaderMetrics(
        string Title,
        bool HasStatusIcon,
        bool Loaded,
        string? StatusTooltip,
        float HeaderHeight
    );

    private readonly record struct IntegrationSettingsMetrics(
        float InnerWidth,
        float LabelFontSize,
        float SectionFontSize,
        float DescFontSize,
        float InputHeight,
        float UiScale,
        float CardGap,
        float ItemGap,
        float ChildIndent,
        float ChildPad,
        float ChildRowGap,
        float ChildGapTop,
        string OptionOnText,
        string OptionOffText,
        float RadioGroupWidth,
        bool StackRadio,
        string BuiltInTitle,
        float BuiltInCardHeight,
        string ThirdPartyTitle,
        float ThirdPartyCardHeight,
        string OtherTitle,
        float OtherCardHeight,
        IntegrationHeaderMetrics NativeHeader,
        string[] NativeChildren,
        float NativeChildrenHeight,
        IntegrationHeaderMetrics LodestoneHeader,
        IntegrationHeaderMetrics FFLogsHeader,
        IntegrationHeaderMetrics LifestreamHeader,
        string[] LifestreamChildren,
        float LifestreamChildrenHeight,
        IntegrationHeaderMetrics PlayerTrackHeader,
        string[] PlayerTrackChildren,
        float PlayerTrackChildrenHeight,
        IntegrationHeaderMetrics TomestoneHeader,
        IntegrationHeaderMetrics DiscordSyncHeader,
        DiscordSyncAuditMetrics? DiscordSyncAudit,
        float BodyHeight
    );
}
