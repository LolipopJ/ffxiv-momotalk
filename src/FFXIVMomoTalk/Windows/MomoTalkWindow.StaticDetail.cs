using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void DrawStaticDetailBody(
        SocialSnapshot snapshot,
        ConversationDescriptor group,
        StaticGroup staticInfo,
        Vector2 contentPos,
        Vector2 contentSize,
        float scale
    )
    {
        ImGui.SetCursorScreenPos(contentPos);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var detailChild = ImRaii.Child("##group-detail-body", contentSize, false);
        if (!detailChild)
            return;

        var scrollDraw = ImGui.GetWindowDrawList();
        var childOrigin = ImGui.GetCursorScreenPos();
        var startY = childOrigin.Y + 20f * scale;
        var centerX = childOrigin.X + contentSize.X * 0.5f;
        var maxCardTextWidth = MathF.Max(60f * scale, contentSize.X - 36f * scale);

        var avatarSize = Math.Clamp(MathF.Min(contentSize.X * 0.30f, contentSize.Y * 0.24f), 58f * scale, 88f * scale);
        var avatarPos = new Vector2(centerX - avatarSize * 0.5f, startY);
        DrawInteractiveGroupAvatar(scrollDraw, group, staticInfo.Name, avatarPos, avatarSize, scale);

        var nameFontSize = ImGui.GetFontSize() * 1.24f;
        var nameText = ChatVisuals.TruncateSingleLine(staticInfo.Name, nameFontSize, maxCardTextWidth);
        var nameSize = ChatVisuals.CalcTextSize(nameText, nameFontSize);
        var namePos = new Vector2(centerX - nameSize.X * 0.5f, startY + avatarSize + 14f * scale);
        DrawInteractiveGroupName(
            scrollDraw,
            group.Key,
            nameText,
            nameFontSize,
            namePos,
            nameSize,
            maxCardTextWidth,
            scale
        );

        var maxEditHeight = Math.Clamp(contentSize.Y * 0.36f, 68f * scale, 200f * scale);
        var noteLayout = MeasureProfileNote(group.Key, maxCardTextWidth, maxEditHeight, scale);
        var notePos = new Vector2(centerX - noteLayout.BoxSize.X * 0.5f, namePos.Y + nameSize.Y + 8f * scale);
        DrawProfileNote(scrollDraw, group.Key, notePos, noteLayout, scale);

        var cursorY = notePos.Y + noteLayout.Height + 12f * scale;
        cursorY = DrawStaticMetadataPills(scrollDraw, staticInfo, centerX, cursorY, maxCardTextWidth, scale);
        cursorY += 10f * scale;
        cursorY = DrawStaticPartyStatusPill(
            scrollDraw,
            snapshot,
            staticInfo,
            centerX,
            cursorY,
            maxCardTextWidth,
            scale
        );
        cursorY += 16f * scale;

        var rosterW = MathF.Min(380f * scale, maxCardTextWidth);
        var rosterPadX = 10f * scale;
        var rosterPadY = 9f * scale;
        var rosterInnerW = MathF.Max(40f * scale, rosterW - rosterPadX * 2f);
        var twoCols = rosterInnerW >= 240f * scale;
        var colGap = 10f * scale;
        var colW = twoCols ? (rosterInnerW - colGap) * 0.5f : rosterInnerW;
        var rowH = 32f * scale;
        var rowsCount = twoCols ? (staticInfo.Members.Count + 1) / 2 : staticInfo.Members.Count;
        var rosterH = MathF.Max(140f * scale, rowsCount * rowH + 18f * scale);
        var rosterBoxPos = new Vector2(centerX - rosterW * 0.5f, cursorY);
        var rosterBoxSize = new Vector2(rosterW, rosterH);
        scrollDraw.AddRectFilled(
            rosterBoxPos,
            rosterBoxPos + rosterBoxSize,
            ChatVisuals.Color(ChatVisuals.ListBg),
            10f * scale
        );

        var memberStartX = rosterBoxPos.X + rosterPadX;
        var memberStartY = rosterBoxPos.Y + rosterPadY;
        var avatarCellSize = 22f * scale;
        var memberFontSize = ImGui.GetFontSize() * 0.90f;

        for (var i = 0; i < staticInfo.Members.Count; i++)
        {
            var col = twoCols ? i % 2 : 0;
            var row = twoCols ? i / 2 : i;
            var cellOrigin = new Vector2(memberStartX + col * (colW + colGap), memberStartY + row * rowH);
            var cellSize = new Vector2(colW, rowH);
            DrawInteractiveStaticMemberCell(
                scrollDraw,
                snapshot,
                staticInfo.Members[i],
                cellOrigin,
                cellSize,
                avatarCellSize,
                memberFontSize,
                scale
            );
        }

        var bottomY = rosterBoxPos.Y + rosterH + 20f * scale;
        ImGui.SetCursorScreenPos(new Vector2(childOrigin.X, bottomY));
        ImGui.Dummy(new Vector2(MathF.Max(1f, contentSize.X - 16f * scale), 1f));

        using var memberMenu = ChatVisuals.BeginContextMenu("##static-member-menu", scale);
        if (memberMenu.IsOpen && sessionState.ContextStaticMemberIntegrations.Player is { } menuMember)
        {
            var menuFriend = ResolveStaticMemberFriend(snapshot, menuMember);
            var menuWidth = 156f * scale;
            if (menuFriend is not null)
            {
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("OpenChat"), scale, hasIcon: true);
                menuWidth = MeasureMenuLabelWidth(menuWidth, Loc.Text("ViewFriendProfile"), scale, hasIcon: true);
            }
            menuWidth = MeasurePlayerIntegrationMenuWidth(
                sessionState.ContextStaticMemberIntegrations,
                menuWidth,
                scale
            );

            if (menuFriend is not null)
            {
                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-sm-chat",
                        Loc.Text("OpenChat"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.OpenChat
                    )
                )
                {
                    CommitActiveNote();
                    CloseColorPicker();
                    OpenConversation(ConversationDescriptor.FromFriend(menuFriend));
                }

                if (
                    ChatVisuals.ContextMenuItem(
                        "##ctx-sm-profile",
                        Loc.Text("ViewFriendProfile"),
                        menuWidth,
                        scale,
                        icon: ContextMenuIcon.ViewProfile
                    )
                )
                {
                    SelectInspectedFriend(menuFriend, switchToContacts: true);
                }
            }

            DrawPlayerIntegrationMenuSections(
                sessionState.ContextStaticMemberIntegrations,
                hasPreviousSection: menuFriend is not null,
                menuWidth,
                scale
            );
        }

        DrawGroupColorPopup(group.Key, staticInfo.Name, scale);
    }

    private static float DrawStaticMetadataPills(
        ImDrawListPtr draw,
        StaticGroup staticInfo,
        float centerX,
        float topY,
        float maxCardTextWidth,
        float scale
    )
    {
        var maxRowWidth = MathF.Min(360f * scale, maxCardTextWidth);
        var fontSize = ImGui.GetFontSize() * 0.90f;
        var padX = 11f * scale;
        var padY = 4.5f * scale;
        var pillHeight = ImGui.GetFontSize() * 0.96f + padY * 2f;
        var gap = 6f * scale;
        var borderThickness = MathF.Max(1.4f, 1.5f * scale);

        var membersLabel = ChatVisuals.TruncateSingleLine(
            Loc.Format("StaticMembers", staticInfo.Members.Count),
            fontSize,
            MathF.Max(30f * scale, maxRowWidth - padX * 2f)
        );
        var membersTextSize = ChatVisuals.CalcTextSize(membersLabel, fontSize);
        var membersSize = new Vector2(MathF.Min(maxRowWidth, membersTextSize.X + padX * 2f), pillHeight);

        if (staticInfo.CreatedAt <= 0)
        {
            var membersPos = new Vector2(centerX - membersSize.X * 0.5f, topY);
            DrawStaticOutlinePill(
                draw,
                membersPos,
                membersSize,
                membersLabel,
                membersTextSize,
                fontSize,
                borderThickness
            );
            return topY + pillHeight;
        }

        var createdDate = FriendDates.ToLocalDateFromMilliseconds(staticInfo.CreatedAt);
        var dateStr = createdDate.ToString("d", Loc.Culture);
        var iconSize = 13f * scale;
        var iconGap = 6f * scale;
        var dateLabel = ChatVisuals.TruncateSingleLine(
            dateStr,
            fontSize,
            MathF.Max(30f * scale, maxRowWidth - padX * 2f - iconSize - iconGap)
        );
        var dateTextSize = ChatVisuals.CalcTextSize(dateLabel, fontSize);
        var dateSize = new Vector2(MathF.Min(maxRowWidth, padX * 2f + iconSize + iconGap + dateTextSize.X), pillHeight);

        Vector2 membersOrigin;
        Vector2 dateOrigin;
        float bottomY;
        if (membersSize.X + gap + dateSize.X <= maxRowWidth)
        {
            var rowWidth = membersSize.X + gap + dateSize.X;
            membersOrigin = new Vector2(centerX - rowWidth * 0.5f, topY);
            dateOrigin = new Vector2(membersOrigin.X + membersSize.X + gap, topY);
            bottomY = topY + pillHeight;
        }
        else
        {
            membersOrigin = new Vector2(centerX - membersSize.X * 0.5f, topY);
            dateOrigin = new Vector2(centerX - dateSize.X * 0.5f, topY + pillHeight + gap);
            bottomY = topY + pillHeight * 2f + gap;
        }

        DrawStaticOutlinePill(
            draw,
            membersOrigin,
            membersSize,
            membersLabel,
            membersTextSize,
            fontSize,
            borderThickness
        );

        var dateRounding = pillHeight * 0.5f;
        draw.AddRectFilled(dateOrigin, dateOrigin + dateSize, ChatVisuals.Color(ChatVisuals.White), dateRounding);
        draw.AddRect(
            dateOrigin,
            dateOrigin + dateSize,
            ChatVisuals.Color(ChatVisuals.BadgeBorder),
            dateRounding,
            ImDrawFlags.None,
            borderThickness
        );

        var iconCenter = new Vector2(dateOrigin.X + padX + iconSize * 0.5f, dateOrigin.Y + pillHeight * 0.5f);
        ChatVisuals.DrawCalendarIcon(draw, iconCenter, iconSize, ChatVisuals.Color(ChatVisuals.BadgeText));

        var dateTextPos = new Vector2(
            dateOrigin.X + padX + iconSize + iconGap,
            dateOrigin.Y + (pillHeight - dateTextSize.Y) * 0.5f
        );
        ChatVisuals.AddText(draw, dateTextPos, fontSize, ChatVisuals.Color(ChatVisuals.BadgeText), dateLabel);

        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(dateOrigin, dateOrigin + dateSize))
            ChatVisuals.SetTooltip(FormatStaticDuration(createdDate, DateOnly.FromDateTime(DateTime.Now)));

        return bottomY;
    }

    private static void DrawStaticOutlinePill(
        ImDrawListPtr draw,
        Vector2 pos,
        Vector2 size,
        string label,
        Vector2 textSize,
        float fontSize,
        float borderThickness
    )
    {
        draw.AddRect(
            pos,
            pos + size,
            ChatVisuals.Color(ChatVisuals.BadgeBorder),
            size.Y * 0.5f,
            ImDrawFlags.None,
            borderThickness
        );
        ChatVisuals.AddText(
            draw,
            pos + (size - textSize) * 0.5f,
            fontSize,
            ChatVisuals.Color(ChatVisuals.BadgeText),
            label
        );
    }

    private static float DrawStaticPartyStatusPill(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        StaticGroup staticInfo,
        float centerX,
        float topY,
        float maxCardTextWidth,
        float scale
    )
    {
        var match = snapshot.EvaluateStaticParty(staticInfo);
        Vector4 statusBg;
        Vector4 statusFg;
        string statusLabel;
        if (match.IsFullMatch)
        {
            statusBg = ChatVisuals.MatchSuccessBg;
            statusFg = ChatVisuals.MatchSuccessText;
            statusLabel = Loc.Text("StaticPartyMatched");
        }
        else if (match.HasMultiplePresent)
        {
            statusBg = ChatVisuals.PartyBannerBg;
            statusFg = ChatVisuals.OutgoingBubble;
            statusLabel =
                match.ExtraCount > 0
                    ? Loc.Format("StaticPartyPartialWithExtra", match.PresentCount, match.TotalCount, match.ExtraCount)
                    : Loc.Format("StaticPartyPartial", match.PresentCount, match.TotalCount);
        }
        else
        {
            statusBg = ChatVisuals.SystemBg;
            statusFg = ChatVisuals.SystemText;
            statusLabel = Loc.Text("StaticPartyNotMatched");
        }

        var statusFontSize = ImGui.GetFontSize() * 0.88f;
        var statusPad = new Vector2(12f, 4f) * scale;
        var statusText = ChatVisuals.TruncateSingleLine(
            statusLabel,
            statusFontSize,
            MathF.Max(40f * scale, maxCardTextWidth - statusPad.X * 2f)
        );
        var statusTextSize = ChatVisuals.CalcTextSize(statusText, statusFontSize);
        var statusSize = statusTextSize + statusPad * 2f;
        var statusPos = new Vector2(centerX - statusSize.X * 0.5f, topY);
        draw.AddRectFilled(statusPos, statusPos + statusSize, ChatVisuals.Color(statusBg), statusSize.Y * 0.5f);
        ChatVisuals.AddText(draw, statusPos + statusPad, statusFontSize, ChatVisuals.Color(statusFg), statusText);

        if (
            statusText != statusLabel
            && ImGui.IsWindowHovered()
            && ImGui.IsMouseHoveringRect(statusPos, statusPos + statusSize)
        )
            ChatVisuals.SetTooltip(statusLabel);

        return topY + statusSize.Y;
    }

    private void DrawInteractiveStaticMemberCell(
        ImDrawListPtr draw,
        SocialSnapshot snapshot,
        PlayerIdentity member,
        Vector2 cellOrigin,
        Vector2 cellSize,
        float avatarSize,
        float fontSize,
        float scale
    )
    {
        ImGui.SetCursorScreenPos(cellOrigin);
        var clicked = ImGui.InvisibleButton($"##static-member-{member.ContentId:X16}", cellSize);
        var hovered = ImGui.IsItemHovered();
        var doubleClicked = hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left);
        var rightClicked = hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right);

        var isSelf = member.ContentId != 0 && member.ContentId == CurrentSession?.ContentId;
        var friend = ResolveStaticMemberFriend(snapshot, member);
        var inParty = snapshot.IsMemberInCurrentParty(member.ContentId);

        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            draw.AddRectFilled(cellOrigin, cellOrigin + cellSize, ChatVisuals.Color(ChatVisuals.ListHover), 6f * scale);
        }

        var padX = 4f * scale;
        var avatarPos = new Vector2(cellOrigin.X + padX, cellOrigin.Y + (cellSize.Y - avatarSize) * 0.5f);
        ChatVisuals.Avatar(draw, avatars, member, avatarPos, avatarSize);

        if (inParty)
        {
            var dotRadius = 3.6f * scale;
            var dotCenter = avatarPos + new Vector2(avatarSize - 2f * scale, avatarSize - 2f * scale);
            draw.AddCircleFilled(dotCenter, dotRadius + 1.5f * scale, ChatVisuals.Color(ChatVisuals.White), 16);
            draw.AddCircleFilled(dotCenter, dotRadius, ChatVisuals.Color(ChatVisuals.MatchSuccessText), 16);
        }

        var nameCol = isSelf ? ChatVisuals.Ink : GetFriendNameColor(member.ContentId);
        var textX = avatarPos.X + avatarSize + 7f * scale;
        var maxTextW = MathF.Max(20f * scale, cellOrigin.X + cellSize.X - padX - textX);
        var label = ChatVisuals.TruncateSingleLine(member.Name, fontSize, maxTextW);
        var textSize = ChatVisuals.CalcTextSize(label, fontSize);
        ChatVisuals.AddText(
            draw,
            new Vector2(textX, cellOrigin.Y + (cellSize.Y - textSize.Y) * 0.5f),
            fontSize,
            ChatVisuals.Color(nameCol),
            label
        );

        if (hovered && !ImGui.IsPopupOpen("##static-member-menu"))
        {
            var tooltip = isSelf ? $"{member.DisplayName} ({Loc.Text("You")})" : member.DisplayName;
            if (inParty)
                tooltip = $"{tooltip}\n{Loc.Text("MemberInCurrentParty")}";

            ChatVisuals.SetTooltip(tooltip);
        }

        if (rightClicked)
        {
            var effectiveMember = friend ?? member;
            var menuIntegrations = CapturePlayerMenuIntegrations(
                effectiveMember,
                isFriend: friend is not null,
                allowTravel: !isSelf
            );
            if (friend is not null || menuIntegrations.HasAny)
            {
                sessionState.ContextStaticMemberIntegrations = menuIntegrations;
                ImGui.OpenPopup("##static-member-menu");
            }
        }
        else if (doubleClicked && friend is not null)
        {
            CommitActiveNote();
            CloseColorPicker();
            OpenConversation(ConversationDescriptor.FromFriend(friend));
        }
        else if (clicked && friend is not null)
        {
            SelectInspectedFriend(friend, switchToContacts: true);
        }
    }

    private PlayerIdentity? ResolveStaticMemberFriend(SocialSnapshot snapshot, PlayerIdentity member) =>
        member.ContentId != 0
        && member.ContentId != CurrentSession?.ContentId
        && snapshot.Friends is not null
        && snapshot.Friends.TryGetValue(member.ContentId, out var resolvedFriend)
            ? resolvedFriend
            : null;
}
