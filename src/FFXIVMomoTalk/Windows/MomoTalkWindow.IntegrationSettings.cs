using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly float[] integrationSwitchAnims = new float[13];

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
        var sectionTitleH = labelFontSize + 6f * uiScale;
        var dividerH = 20f * uiScale;
        var itemGap = 12f * uiScale;
        var switchW = 44f * uiScale;
        var rowH = 30f * uiScale;
        var descFont = subLabelFontSize;
        var childIndent = 12f * uiScale;
        var childPad = 10f * uiScale;
        var childInnerW = MathF.Max(60f * uiScale, innerWidth - childIndent - childPad * 2f);
        var childRowGap = 8f * uiScale;
        var childGapTop = 6f * uiScale;

        float MeasureChildBox(string[] labels)
        {
            var maxLabelW = MathF.Max(40f * uiScale, childInnerW - switchW - 10f * uiScale);
            var h = childPad * 2f;
            for (var i = 0; i < labels.Length; i++)
            {
                if (i > 0)
                    h += childRowGap;
                var textH = ChatVisuals.CalcTextSize(labels[i], descFont, maxLabelW).Y;
                h += MathF.Max(26f * uiScale, textH + 4f * uiScale);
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

        var bodyHeight =
            sectionTitleH
            + nativeHeader.HeaderHeight
            + nativeChildrenH
            + itemGap
            + lodestoneHeader.HeaderHeight
            + dividerH
            + sectionTitleH
            + ffLogsHeader.HeaderHeight
            + itemGap
            + lifestreamHeader.HeaderHeight
            + lifestreamChildrenH
            + itemGap
            + playerTrackHeader.HeaderHeight
            + playerTrackChildrenH
            + dividerH
            + sectionTitleH
            + tomestoneHeader.HeaderHeight
            + dividerH
            + inputHeight;

        return new IntegrationSettingsMetrics(
            innerWidth,
            labelFontSize,
            descFont,
            inputHeight,
            uiScale,
            sectionTitleH,
            dividerH,
            itemGap,
            childIndent,
            childPad,
            childRowGap,
            childGapTop,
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
            bodyHeight
        );
    }

    private float DrawIntegrationSettings(
        ImDrawListPtr draw,
        float leftX,
        float cursorY,
        IntegrationSettingsMetrics m,
        float alpha,
        bool interactive
    )
    {
        var cfg = config.Integrations;
        var mutedCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, alpha));
        var dividerCol = ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ModalDivider, alpha));

        void DrawSectionHeader(string label)
        {
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(leftX, cursorY),
                m.LabelFontSize * 0.94f,
                mutedCol,
                label,
                m.UiScale
            );
            cursorY += m.SectionTitleHeight;
        }

        void DrawDivider()
        {
            var y = MathF.Round(cursorY + m.DividerHeight * 0.5f);
            draw.AddLine(
                new Vector2(leftX, y),
                new Vector2(leftX + m.InnerWidth, y),
                dividerCol,
                MathF.Max(1f, m.UiScale)
            );
            cursorY += m.DividerHeight;
        }

        bool DrawIntegrationRow(
            string id,
            in IntegrationHeaderMetrics header,
            bool value,
            IntegrationToggleIndex animIndex
        )
        {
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
            var toggled = ChatVisuals.DrawToggleSwitch(
                draw,
                id,
                switchPos,
                value,
                ref integrationSwitchAnims[(int)animIndex],
                m.UiScale,
                alpha,
                interactive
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
            draw.AddRectFilled(
                boxPos,
                boxPos + new Vector2(boxW, actualBoxH),
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.ListBg, alpha)),
                8f * m.UiScale
            );

            var switchW = 44f * m.UiScale;
            var switchH = 24f * m.UiScale;
            var innerLeft = boxPos.X + m.ChildPad;
            var innerW = MathF.Max(60f * m.UiScale, boxW - m.ChildPad * 2f);
            var maxLabelW = MathF.Max(40f * m.UiScale, innerW - switchW - 10f * m.UiScale);
            var rowY = boxPos.Y + m.ChildPad;

            for (var i = 0; i < items.Length; i++)
            {
                if (i > 0)
                    rowY += m.ChildRowGap;

                var item = items[i];
                var textSize = ChatVisuals.CalcTextSize(item.Label, m.DescFontSize, maxLabelW);
                var rowH = MathF.Max(26f * m.UiScale, textSize.Y + 4f * m.UiScale);
                ChatVisuals.AddText(
                    draw,
                    new Vector2(innerLeft, rowY + (rowH - textSize.Y) * 0.5f),
                    m.DescFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
                    item.Label,
                    maxLabelW
                );
                var switchPos = new Vector2(innerLeft + innerW - switchW, rowY + (rowH - switchH) * 0.5f);
                if (
                    ChatVisuals.DrawToggleSwitch(
                        draw,
                        item.Id,
                        switchPos,
                        item.Value,
                        ref integrationSwitchAnims[(int)item.AnimIndex],
                        m.UiScale,
                        alpha,
                        interactive
                    )
                )
                {
                    item.Toggle();
                    saveConfig();
                }

                rowY += rowH;
            }

            cursorY += actualBoxH;
        }

        // Section 1: Built-in
        DrawSectionHeader(Loc.Text("IntegrationGroupBuiltIn"));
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
            saveConfig();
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
            saveConfig();
        }

        // Section 2: Third-party plugins
        DrawDivider();
        DrawSectionHeader(Loc.Text("IntegrationGroupThirdParty"));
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
            saveConfig();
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
            saveConfig();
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
            saveConfig();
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

        // Section 3: Other integrations
        DrawDivider();
        DrawSectionHeader(Loc.Text("IntegrationGroupOther"));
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
            saveConfig();
        }

        // Reset defaults
        DrawDivider();
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##int-reset-defaults",
                Loc.Text("ResetIntegrationsToDefaults"),
                new Vector2(leftX, cursorY),
                new Vector2(m.InnerWidth, m.InputHeight),
                primary: false,
                enabled: interactive && !cfg.IsAtDefaults(),
                m.UiScale,
                alpha
            )
        )
        {
            cfg.ResetToDefaults();
            integrations.ClearPlayerTrackCache();
            SyncIntegrationSwitchAnimations();
            saveConfig();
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
        float DescFontSize,
        float InputHeight,
        float UiScale,
        float SectionTitleHeight,
        float DividerHeight,
        float ItemGap,
        float ChildIndent,
        float ChildPad,
        float ChildRowGap,
        float ChildGapTop,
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
        float BodyHeight
    );
}
