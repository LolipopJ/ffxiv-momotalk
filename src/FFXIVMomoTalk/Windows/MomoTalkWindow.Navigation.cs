using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawWideLayout(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        Vector2 bodyPos,
        Vector2 bodySize,
        float scale
    )
    {
        var railWidth = MathF.Round(54f * scale);
        var remaining = MathF.Max(1f, bodySize.X - railWidth);
        var listWidth = Math.Clamp(remaining * 0.42f, 236f * scale, 340f * scale);
        if (listWidth > remaining * 0.58f)
            listWidth = remaining * 0.58f;
        listWidth = MathF.Round(listWidth);

        var rightWidth = MathF.Max(1f, remaining - listWidth);

        DrawLeftNavRail(draw, bodyPos, new Vector2(railWidth, bodySize.Y), scale);

        var listPos = bodyPos + new Vector2(railWidth, 0);
        DrawListPane(draw, snapshot, listPos, new Vector2(listWidth, bodySize.Y), scale);

        var dividerX = listPos.X + listWidth;
        draw.AddLine(
            new Vector2(dividerX, bodyPos.Y),
            new Vector2(dividerX, bodyPos.Y + bodySize.Y),
            ChatVisuals.Color(ChatVisuals.Divider),
            MathF.Max(1f, scale)
        );

        var rightPos = new Vector2(dividerX, bodyPos.Y);
        var rightSize = new Vector2(rightWidth, bodySize.Y);
        switch (activeTab)
        {
            case NavTab.Contacts:
                DrawContactProfile(draw, snapshot, rightPos, rightSize, narrow: false, scale);
                break;
            case NavTab.Groups:
                DrawGroupDetail(draw, snapshot, rightPos, rightSize, narrow: false, scale);
                break;
            default:
                DrawConversationPane(draw, snapshot, rightPos, rightSize, narrow: false, scale);
                break;
        }
    }

    private void DrawNarrowLayout(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        Vector2 bodyPos,
        Vector2 bodySize,
        float scale
    )
    {
        if (!sessionState.NarrowShowingDetail)
        {
            var navHeight = MathF.Round(48f * scale);
            var listHeight = MathF.Max(1f, MathF.Round(bodySize.Y - navHeight));
            var roundListBottom = collapseTransitionActive && currentWindowBottom < bodyPos.Y + bodySize.Y;
            DrawListPane(draw, snapshot, bodyPos, new Vector2(bodySize.X, listHeight), scale, roundListBottom);
            DrawBottomNavBar(
                draw,
                bodyPos + new Vector2(0, listHeight),
                new Vector2(bodySize.X, MathF.Max(1f, bodySize.Y - listHeight)),
                scale
            );
            return;
        }

        switch (activeTab)
        {
            case NavTab.Contacts:
                DrawContactProfile(draw, snapshot, bodyPos, bodySize, narrow: true, scale);
                break;
            case NavTab.Groups:
                DrawGroupDetail(draw, snapshot, bodyPos, bodySize, narrow: true, scale);
                break;
            default:
                DrawConversationPane(draw, snapshot, bodyPos, bodySize, narrow: true, scale);
                break;
        }
    }

    private void DrawLeftNavRail(ImDrawListPtr draw, Vector2 pos, Vector2 size, float scale)
    {
        var bottom = MathF.Min(pos.Y + size.Y, currentWindowBottom);
        if (bottom > pos.Y)
        {
            draw.AddRectFilled(
                pos,
                new Vector2(pos.X + size.X, bottom),
                ChatVisuals.Color(ChatVisuals.RailBg),
                10f * scale,
                ImDrawFlags.RoundCornersBottomLeft
            );
        }

        var tabHeight = 54f * scale;
        DrawNavTabButton(
            draw,
            "##nav-contacts",
            NavTab.Contacts,
            pos,
            new Vector2(size.X, tabHeight),
            ImDrawFlags.None,
            scale
        );
        DrawNavTabButton(
            draw,
            "##nav-groups",
            NavTab.Groups,
            pos + new Vector2(0, tabHeight),
            new Vector2(size.X, tabHeight),
            ImDrawFlags.None,
            scale
        );
        DrawNavTabButton(
            draw,
            "##nav-chats",
            NavTab.Chats,
            pos + new Vector2(0, tabHeight * 2f),
            new Vector2(size.X, tabHeight),
            ImDrawFlags.None,
            scale
        );

        var hiddenY = size.Y >= tabHeight * 4f ? pos.Y + size.Y - tabHeight : pos.Y + tabHeight * 3f;
        var hiddenCorners = size.Y >= tabHeight * 4f ? ImDrawFlags.RoundCornersBottomLeft : ImDrawFlags.None;
        DrawNavTabButton(
            draw,
            "##nav-hidden",
            NavTab.HiddenChats,
            new Vector2(pos.X, hiddenY),
            new Vector2(size.X, tabHeight),
            hiddenCorners,
            scale
        );
    }

    private void DrawBottomNavBar(ImDrawListPtr draw, Vector2 pos, Vector2 size, float scale)
    {
        draw.AddRectFilled(
            pos,
            pos + size,
            ChatVisuals.Color(ChatVisuals.RailBg),
            10f * scale,
            ImDrawFlags.RoundCornersBottom
        );
        draw.AddLine(
            pos,
            pos + new Vector2(size.X, 0f),
            ChatVisuals.Color(ChatVisuals.WithAlpha(ChatVisuals.White, 0.14f)),
            MathF.Max(1f, scale)
        );

        var quarter = MathF.Floor(size.X / 4f);
        DrawNavTabButton(
            draw,
            "##bnav-contacts",
            NavTab.Contacts,
            pos,
            new Vector2(quarter, size.Y),
            ImDrawFlags.RoundCornersBottomLeft,
            scale
        );
        DrawNavTabButton(
            draw,
            "##bnav-groups",
            NavTab.Groups,
            pos + new Vector2(quarter, 0),
            new Vector2(quarter, size.Y),
            ImDrawFlags.None,
            scale
        );
        DrawNavTabButton(
            draw,
            "##bnav-chats",
            NavTab.Chats,
            pos + new Vector2(quarter * 2f, 0),
            new Vector2(quarter, size.Y),
            ImDrawFlags.None,
            scale
        );
        DrawNavTabButton(
            draw,
            "##bnav-hidden",
            NavTab.HiddenChats,
            pos + new Vector2(quarter * 3f, 0),
            new Vector2(size.X - quarter * 3f, size.Y),
            ImDrawFlags.RoundCornersBottomRight,
            scale
        );
    }

    private void DrawNavTabButton(
        ImDrawListPtr draw,
        string id,
        NavTab tab,
        Vector2 pos,
        Vector2 size,
        ImDrawFlags roundCorners,
        float scale
    )
    {
        ImGui.SetCursorScreenPos(pos);
        if (ImGui.InvisibleButton(id, size))
        {
            CommitActiveNote();
            CloseColorPicker();
            if (activeTab != tab)
            {
                ResetCompletionState();
                OnNavTabSwitched();
                var enteringHidden = tab == NavTab.HiddenChats;
                var leavingHidden = activeTab == NavTab.HiddenChats;
                if (
                    sessionState.Selected is { } currentSelected
                    && (
                        (enteringHidden && !sessionState.Hidden.Contains(currentSelected.Key))
                        || (leavingHidden && sessionState.Hidden.Contains(currentSelected.Key))
                    )
                )
                {
                    ClearConversationSelection();
                }
            }

            activeTab = tab;
            sessionState.NarrowShowingDetail = false;
        }

        var selectedTab = activeTab == tab;
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var hoverBlend = ChatVisuals.UpdateHoverBlend(id, hovered && !selectedTab);
        var bg = selectedTab
            ? ChatVisuals.RailActive
            : Vector4.Lerp(ChatVisuals.RailBg, ChatVisuals.RailActive, 0.55f * hoverBlend);

        if (selectedTab || hoverBlend > 0.001f)
        {
            var rounding = roundCorners == ImDrawFlags.None ? 0f : 10f * scale;
            draw.AddRectFilled(pos, pos + size, ChatVisuals.Color(bg), rounding, roundCorners);
        }

        // Blend an opaque secondary color against bg instead of alpha transparency so overlapping icon primitives render uniformly.
        var iconStrength = selectedTab ? 1f : float.Lerp(0.50f, 0.85f, hoverBlend);
        var iconColor = ChatVisuals.Color(Vector4.Lerp(bg, ChatVisuals.White, iconStrength));
        var bgCol = ChatVisuals.Color(bg);
        var center = pos + size * 0.5f;
        var iconSize = 24f * scale;
        var iconVtxStart = draw.VtxBuffer.Size;
        switch (tab)
        {
            case NavTab.Contacts:
                ChatVisuals.DrawContactsIcon(draw, center, iconSize, iconColor);
                break;
            case NavTab.Groups:
                ChatVisuals.DrawGroupsIcon(draw, center, iconSize, iconColor, bgCol);
                break;
            case NavTab.Chats:
                ChatVisuals.DrawChatIcon(draw, center, iconSize, iconColor, bgCol);
                break;
            case NavTab.HiddenChats:
                ChatVisuals.DrawHiddenChatsIcon(draw, center, iconSize, iconColor, bgCol);
                break;
        }

        ChatVisuals.ApplyPressScale(
            draw,
            iconVtxStart,
            center,
            ChatVisuals.UpdatePressScale(id, enabled: true, active)
        );

        if (hovered)
        {
            ChatVisuals.SetTooltip(
                tab switch
                {
                    NavTab.Contacts => Loc.Text("Friends"),
                    NavTab.Groups => Loc.Text("Groups"),
                    NavTab.Chats => Loc.Text("Chats"),
                    NavTab.HiddenChats => Loc.Text("HiddenChats"),
                    _ => string.Empty,
                }
            );
        }
    }

    private enum NavTab
    {
        Contacts,
        Groups,
        Chats,
        HiddenChats,
    }
}
